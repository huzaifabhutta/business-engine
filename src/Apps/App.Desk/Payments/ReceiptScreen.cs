using App.Desk.Connection;
using App.Desk.Parts;
using App.Desk.Words;
using App.Printing;
using App.Site.Printing;
using Engine.Contracts.Receipts;
using Engine.Contracts.Settings;
using Engine.Contracts.Tax;

namespace App.Desk.Payments;

/// <summary>
/// The change to give back, and the receipt. The site prints it at the printer of this computer. Each time it is given out is counted
/// by the engine, so a second one says that it is a copy.
/// </summary>
/// <param name="desk">The app.</param>
/// <param name="documentId">The sale.</param>
/// <param name="change">What the guest gets back.</param>
/// <param name="next">What comes afterwards if someone else is still to pay.</param>
/// <param name="done">Back to where people work.</param>
/// <param name="isKept">Whether the customer already has the invoice, so that nothing is given out again unless somebody asks for it.</param>
internal sealed class ReceiptScreen(Desk desk, Guid documentId, decimal change, NextStep? next, Func<Task> done, bool isKept = false) : DeskScreen, IPictureScreen
{
    // The tax authority usually answers within a second. Nobody at the counter waits longer than 5 seconds for it, with
    // a second of them left for a slow computer to save the sale and draw the receipt, and hardly at all when it is already
    // known why there is no answer.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan ShortPatience = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(200);
    private readonly DeskWords _words = desk.Words;
    private bool _isOpen = true;
    private bool _hasFailed;
    private string? _printer;
    private Receipt? _receipt;

    /// <summary>The words for the cash that the customer gets.</summary>
    public string ChangeWord { get; init; } = "pay.change";

    public override string Title => _receipt is null ? _words["desk.receipt"] : $"{_words["desk.receipt"]} {_receipt.InvoiceNumber}";

    public IReadOnlyList<DotImage> Picture { get; private set; } = [];

    public override IReadOnlyList<Fact> Facts
    {
        get
        {
            var facts = new List<Fact>();
            if (change > 0) facts.Add(new Fact(_words[ChangeWord], _words.Rupees(change), FactKind.Large));
            if (_receipt is null)
            {
                facts.Add(new Fact(string.Empty, _words[_hasFailed ? "receipt.missing" : isKept ? "receipt.kept" : "receipt.waiting"], _hasFailed ? FactKind.Warning : FactKind.Plain));
                return facts;
            }

            facts.Add(_receipt.Due is { } due
                ? new Fact(_words["pay.awaiting"], _words.Rupees(due), FactKind.Large)
                : new Fact(_words["pay.total"], _words.Rupees(_receipt.Total)));
            if (_receipt.CopyNumber > 1) facts.Add(new Fact(WordOf("Duplicate"), $"{_receipt.CopyNumber}"));
            facts.Add(_receipt.TaxResult.TaxNumber is { } number
                ? new Fact(WordOf("TaxNumber"), number)
                : new Fact(string.Empty, WordOf($"TaxStatus.{_receipt.TaxResult.Status}"), FactKind.Hint));
            facts.Add(_printer is { } printer
                ? new Fact(string.Empty, _words["desk.receipt-at", ("name", printer)])
                : new Fact(string.Empty, _words["desk.no-printer"], FactKind.Warning));
            return facts;
        }
    }

    public override IReadOnlyList<DeskAction> Actions =>
    [
        next is null ? new(_words["receipt.done"], DeskKey.Enter, done) { IsMain = true } : new(next.Title, DeskKey.Enter, next.GoAsync) { IsMain = true },
        new(_words[_receipt is null ? "receipt.print" : "desk.print-again"], DeskKey.F5, PrintAsync, () => _hasFailed || isKept || _receipt is not null),
        .. next is null ? Array.Empty<DeskAction>() : [new(_words["receipt.done"], DeskKey.Escape, done)],
    ];

    internal override Func<Task> Back => done;

    /// <summary>The person can go on at once, so nothing waits for the receipt.</summary>
    internal override Task OpenAsync()
    {
        if (!isKept) desk.Run(new DeskStep(this, ShowFirstAsync));
        return Task.CompletedTask;
    }

    /// <summary>The number came after the receipt appeared. As long as it is not on paper, it is still the same receipt.</summary>
    internal override async Task UpdateAsync(string? type)
    {
        if (type is not (null or "tax.result") || _printer is not null || _receipt is not { TaxResult.TaxNumber: null } shown) return;
        var result = await desk.Client.AskAsync(new ReadTaxResult(documentId), desk.Session).ConfigureAwait(true);
        if (ReferenceEquals(_receipt, shown)) await ShowAsync(shown with { TaxResult = result }).ConfigureAwait(true);
    }

    internal override void Close() => _isOpen = false;

    /// <summary>The words of the receipt, which stay as they were on the day of the sale.</summary>
    private string WordOf(string name) => _receipt?.Labels.GetValueOrDefault(name) ?? name;

    private async Task ShowFirstAsync()
    {
        try
        {
            await WaitForTaxAsync().ConfigureAwait(true);

            // Also when the person already went on. The guest still waits for the paper.
            await IssueAsync().ConfigureAwait(true);
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException)
        {
            _hasFailed = true;
            Refresh();
            throw;
        }
    }

    private async Task WaitForTaxAsync()
    {
        var (start, patience) = (desk.Time.GetTimestamp(), Patience);
        while (_isOpen && desk.Time.GetElapsedTime(start) < patience)
        {
            var result = await desk.Client.AskAsync(new ReadTaxResult(documentId), desk.Session).ConfigureAwait(true);
            if (result.Status != TaxStatus.Pending) return;
            if (result.Message is not null) patience = ShortPatience;
            await Task.Delay(Pause, desk.Session).ConfigureAwait(true);
        }
    }

    private async Task PrintAsync()
    {
        if ((_receipt is not null || isKept) && _printer is null)
        {
            // It would be counted as a copy although nobody gets one. A printer may have been linked since.
            await FindPrinterAsync().ConfigureAwait(true);
            Refresh();
            if (_printer is null)
            {
                desk.Say(_words["desk.no-printer"], isBad: true);
                return;
            }
        }

        await IssueAsync().ConfigureAwait(true);
        _hasFailed = false;
    }

    private async Task IssueAsync()
    {
        await FindPrinterAsync().ConfigureAwait(true);
        await ShowAsync(await desk.Client.SendAsync(new IssueReceipt(documentId, ReceiptMedium.Paper), desk.Session).ConfigureAwait(true)).ConfigureAwait(true);
    }

    private async Task FindPrinterAsync() => _printer = await FindPrinterAsync(desk).ConfigureAwait(true);

    /// <summary>The printer of this computer, or null if none is linked.</summary>
    public static async Task<string?> FindPrinterAsync(Desk desk) =>
        (await desk.Client.AskAsync(new ReadPrinters(), desk.Session).ConfigureAwait(true)).Stations.FirstOrDefault(s => s.DeviceId == desk.Client.Identity.DeviceId)?.Printer;

    private async Task ShowAsync(Receipt receipt)
    {
        // In the language of the receipt, which can differ from that of the app.
        var words = (await desk.Client.ReadSiteAsync(receipt.Language, desk.Session).ConfigureAwait(true)).Labels;
        var design = await desk.Client.AskAsync(new ReadReceiptDesign(), desk.Session).ConfigureAwait(true);
        Picture = await Task.Run(() => ReceiptPicture.Draw(receipt, new ReceiptLook(PaperSize.Wide, desk.Time.LocalTimeZone, words, Logo.TryRead(design.Logo))), desk.Session).ConfigureAwait(true);
        _receipt = receipt;
        Refresh();
    }
}
