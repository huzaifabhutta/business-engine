using App.Desk.Dialogs;
using App.Desk.Parts;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;

namespace App.Desk.Control;

/// <summary>Where the numbers and codes for the tax authority are typed.</summary>
/// <param name="desk">The app.</param>
/// <param name="person">Who is signed in.</param>
/// <param name="saved">What happens afterwards.</param>
internal sealed class TaxForms(Desk desk, StaffInfo person, Func<Task> saved)
{
    /// <summary>One number for each counter.</summary>
    /// <param name="known">What was entered so far.</param>
    public async Task EnterNumbersAsync(TaxConnection known)
    {
        if (known.Stations.Count == 0) return;
        var fields = NumberFields(known, isEmpty: false);
        await OpenAsync(
            desk.Words["tax-link.Numbers"], [new(string.Empty, desk.Words[known.IsTest ? "tax-link.test-numbers" : "tax-link.real-numbers", ("name", known.Authority)])],
            [.. fields.Values], known.IsTest ? EnginePermissions.ConnectTax : EnginePermissions.ChangeSettings, new(desk.Words["save"], false), () => true,
            helper => desk.Client.SendAsync(new SaveTaxConnection(Read(fields), CodesOf(known)), desk.Session, helper)).ConfigureAwait(true);
    }

    /// <summary>One code for each kind of tax.</summary>
    /// <param name="known">What was entered so far.</param>
    public async Task EnterCodesAsync(TaxConnection known)
    {
        if (known.Categories.Count == 0) return;
        var fields = known.Categories.ToDictionary(c => c.Category, c => new TextPart(
            desk.Words["tax-link.code-of", ("name", c.Category), ("count", c.ItemCount)], c.Classification ?? string.Empty)
        { IsLeftToRight = true, Longest = 20 });
        var numbers = known.Stations.Where(s => s.Registration is not null).ToDictionary(s => s.Code, s => s.Registration!);
        await OpenAsync(
            desk.Words["tax-link.Codes"], [new(string.Empty, desk.Words["tax-link.codes-hint", ("name", known.Authority)])],
            [.. fields.Values], known.IsTest ? EnginePermissions.ConnectTax : EnginePermissions.ChangeSettings, new(desk.Words["save"], false), () => true,
            helper => desk.Client.SendAsync(new SaveTaxConnection(numbers, Read(fields)), desk.Session, helper)).ConfigureAwait(true);
    }

    /// <summary>Ends the time of testing.</summary>
    /// <param name="known">What was entered so far.</param>
    public Task GoLiveAsync(TaxConnection known)
    {
        var fields = NumberFields(known, isEmpty: true);
        return OpenAsync(
            desk.Words["tax-link.go-live"],
            [
                new(string.Empty, desk.Words["tax-link.final", ("name", known.Authority)], FactKind.Warning),
                new(string.Empty, desk.Words["tax-link.copied"]),
                new(string.Empty, desk.Words["tax-link.real-program", ("name", known.Authority)]),
                new(string.Empty, desk.Words["tax-link.new-numbers", ("name", known.Authority)]),
            ],
            [.. fields.Values], EnginePermissions.ChangeSettings, new(desk.Words["tax-link.go-live"], true), () => fields.Values.All(f => f.Trimmed.Length > 0),
            helper => desk.Client.SendAsync(new GoLive(Read(fields)), desk.Session, helper));
    }

    /// <summary>Ends the time of testing for a business that sends no invoices.</summary>
    /// <param name="known">What was entered so far.</param>
    public Task GoLiveAloneAsync(TaxConnection known) => OpenAsync(
        desk.Words["tax-link.go-live-alone", ("name", known.Authority)],
        [
            new(string.Empty, desk.Words["tax-link.final-alone", ("name", known.Authority)], FactKind.Warning),
            new(string.Empty, desk.Words["tax-link.alone-allowed", ("name", known.Authority)]),
            new(string.Empty, desk.Words["tax-link.copied"]),
        ],
        [], EnginePermissions.ChangeSettings, new(desk.Words["tax-link.go-live"], true), () => true,
        helper => desk.Client.SendAsync(new GoLive(new Dictionary<string, string>(), IsConnected: false), desk.Session, helper));

    private Dictionary<string, TextPart> NumberFields(TaxConnection known, bool isEmpty) => known.Stations.ToDictionary(s => s.Code, s => new TextPart(
        desk.Words["tax-link.number-of", ("name", s.Name), ("code", s.Code)], isEmpty ? string.Empty : s.Registration ?? string.Empty)
    { IsLeftToRight = true, Longest = 20 });

    private static Dictionary<string, string> CodesOf(TaxConnection known) =>
        known.Categories.Where(c => c.Classification is not null).ToDictionary(c => c.Category, c => c.Classification!);

    private static Dictionary<string, string> Read(Dictionary<string, TextPart> fields) =>
        fields.Where(f => f.Value.Trimmed.Length > 0).ToDictionary(f => f.Key, f => f.Value.Trimmed);

    private async Task OpenAsync(
        string title, Fact[] facts, TextPart[] fields, string needs, (string Label, bool IsFinal) save, Func<bool> isComplete, Func<Connection.DeskPerson?, Task> send)
    {
        var staff = (await desk.Client.ReadSiteAsync(desk.Words.Language, desk.Session).ConfigureAwait(true)).Staff;
        var helper = new Helper(desk, staff, person, s => s.May(needs));
        var form = new DeskForm(title, [.. fields, .. helper.Parts]);
        form.Say(facts);
        form.Do = [new(save.Label, DeskKey.Enter, SaveAsync, () => isComplete() && helper.IsReady) { IsMain = true, IsDanger = save.IsFinal }];
        foreach (var field in form.Parts.OfType<TextPart>()) field.Typed = form.Update;
        desk.Open(form);

        async Task SaveAsync()
        {
            if (!await helper.DoAsync(form, send).ConfigureAwait(true)) return;
            desk.Close(form);
            if (save.IsFinal)
            {
                desk.StartAgain(desk.Words["tax-link.is-live"]);
                return;
            }

            desk.Say(desk.Words["tax-link.saved"]);
            await saved().ConfigureAwait(true);
        }
    }
}
