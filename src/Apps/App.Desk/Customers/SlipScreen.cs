using App.Desk.Connection;
using App.Desk.Parts;
using App.Desk.Payments;
using App.Desk.Words;
using App.Printing;
using Engine.Contracts.Customers;
using Engine.Contracts.Receipts;
using Engine.Contracts.Settings;

namespace App.Desk.Customers;

/// <summary>The slip for money towards a balance. The site prints it at the printer of this computer, and counts each one.</summary>
/// <param name="desk">The app.</param>
/// <param name="paymentId">The payment.</param>
/// <param name="done">Back to the customer.</param>
internal sealed class SlipScreen(Desk desk, Guid paymentId, Func<Task> done) : DeskScreen, IPictureScreen
{
    private readonly DeskWords _words = desk.Words;
    private string? _printer;
    private PaymentSlip? _slip;
    private bool _hasFailed;

    public override string Title => _words["customers.slip"];

    public IReadOnlyList<DotImage> Picture { get; private set; } = [];

    public override IReadOnlyList<Fact> Facts => _slip is null ? [] :
    [
        new(_slip.CustomerName, _words[$"method.{_slip.Method}"]),
        new(_words["customers.amount"], _words.Rupees(_slip.Amount), FactKind.Large),
        new(_words["customers.balance"], _words.Rupees(_slip.Balance)),
        .. _slip.IsDuplicate ? [new(_slip.Labels.GetValueOrDefault("Duplicate") ?? string.Empty, $"{_slip.CopyNumber}")] : Array.Empty<Fact>(),
        _printer is { } printer ? new(string.Empty, _words["desk.slip-at", ("name", printer)]) : new(string.Empty, _words["desk.no-printer"], FactKind.Warning),
    ];

    public override IReadOnlyList<DeskAction> Actions =>
    [
        new(_words["receipt.done"], DeskKey.Enter, done) { IsMain = true },
        new(_words[_slip is null ? "receipt.print" : "desk.print-again"], DeskKey.F5, PrintAsync, () => _hasFailed || _slip is not null),
    ];

    internal override Func<Task> Back => done;

    internal override Task OpenAsync()
    {
        desk.Run(new DeskStep(this, ShowFirstAsync));
        return Task.CompletedTask;
    }

    private async Task ShowFirstAsync()
    {
        try
        {
            await IssueAsync().ConfigureAwait(true);
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException)
        {
            _hasFailed = true;
            Refresh();
            throw;
        }
    }

    private async Task PrintAsync()
    {
        if (_slip is not null && await ReceiptScreen.FindPrinterAsync(desk).ConfigureAwait(true) is null)
        {
            desk.Say(_words["desk.no-printer"], isBad: true);
            return;
        }

        await IssueAsync().ConfigureAwait(true);
        _hasFailed = false;
    }

    private async Task IssueAsync()
    {
        _printer = await ReceiptScreen.FindPrinterAsync(desk).ConfigureAwait(true);
        var slip = await desk.Client.SendAsync(new IssuePaymentSlip(paymentId, ReceiptMedium.Paper), desk.Session).ConfigureAwait(true);

        // In the language of the receipts, which can differ from that of the app.
        var words = (await desk.Client.ReadSiteAsync(slip.Language, desk.Session).ConfigureAwait(true)).Labels;
        var design = await desk.Client.AskAsync(new ReadReceiptDesign(), desk.Session).ConfigureAwait(true);
        Picture = await Task.Run(() => SlipPicture.Draw(slip, new ReceiptLook(PaperSize.Wide, desk.Time.LocalTimeZone, words, Logo.TryRead(design.Logo))), desk.Session).ConfigureAwait(true);
        _slip = slip;
        Refresh();
    }
}
