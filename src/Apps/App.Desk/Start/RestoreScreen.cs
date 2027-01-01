using App.Desk.Connection;
using App.Desk.Parts;
using App.Desk.Words;
using App.Site.Recovery;
using App.Site.Registration;
using Engine.Contracts.Security;

namespace App.Desk.Start;

/// <summary>
/// Brings records back, from the online copy or from a backup. It says what gets lost before anything happens, and needs the PIN of an owner.
/// </summary>
/// <param name="desk">The app.</param>
/// <param name="begin">Looks for the site again.</param>
/// <param name="back">Where Escape leads.</param>
internal sealed class RestoreScreen(Desk desk, Action begin, Func<Task> back) : DeskScreen
{
    private const int Few = 3;
    private ListPart? _online;
    private ListPart? _backups;
    private RestoreChoices? _choices;
    private bool _showsAll;

    /// <summary>Whether the present records cannot be read.</summary>
    public bool IsDamaged { get; init; }

    public override string Title => desk.Words[IsDamaged ? "desk.restore.damaged" : "desk.restore.which"];

    public override IReadOnlyList<Fact> Facts => [new(string.Empty, desk.Words[IsDamaged ? "desk.restore.damaged-hint" : "desk.restore.hint"])];

    public override IReadOnlyList<Part> Parts => _choices is null ? [] : [Online, Backups];

    public override IReadOnlyList<DeskAction> Actions =>
    [
        .. _choices?.Backups.Count > Few && !_showsAll ? [new(desk.Words["desk.restore.all", ("count", _choices.Backups.Count)], DeskKey.F3, ShowAllAsync)] : Array.Empty<DeskAction>(),
        new(desk.Words["desk.restore.file"], DeskKey.F4, ChooseFileAsync, () => _choices is not null),
        new(desk.Words["back"], DeskKey.Escape, back),
    ];

    internal override Func<Task> Back => back;

    private ListPart Online => _online ??= new ListPart(desk.Words["copy"], _ => AskForLicenceKeyAsync()) { Shape = ListShape.Wide, Take = (_, _) => AskForLicenceKeyAsync() };

    private ListPart Backups => _backups ??= new ListPart(desk.Words["desk.restore.backups"], row => LookAsync((string)row.Subject!, null)) { Shape = ListShape.Wide, Take = (row, _) => LookAsync((string)row.Subject!, null) };

    internal override async Task OpenAsync()
    {
        // Somebody typed a licence key before, and then this computer was switched off. Its records are waiting online.
        if (await desk.Client.FindTakeoverAsync(desk.Session).ConfigureAwait(true) is { Step: not TakeoverStep.None } waiting)
        {
            await desk.GoAsync(new ReplaceScreen(desk, waiting, begin) { Leave = back }).ConfigureAwait(true);
            return;
        }

        _choices = await desk.Client.ReadBackupsAsync(desk.Session).ConfigureAwait(true);
        if (_choices.HasOnlineCopy) Online.Fill([new Row(desk.Words["copy"]) { Middle = desk.Words["desk.restore.online"], Choices = [new(desk.Words["desk.connect"], string.Empty, true)], Subject = nameof(Online) }]);
        Fill();
    }

    private void Fill()
    {
        Backups.WhenEmpty = desk.Words["desk.restore.none"];
        Backups.Fill(_choices!.Backups.Take(_showsAll ? int.MaxValue : Few).Select(b => new Row(Time(b.MadeAt)) { Choices = [new(desk.Words["desk.restore.go"], string.Empty, true)], Subject = b.File }));
        Refresh();
    }

    private Task ShowAllAsync()
    {
        _showsAll = true;
        Fill();
        return Task.CompletedTask;
    }

    private Task ChooseFileAsync() => desk.ChooseFile() is { } file ? LookAsync(file, null) : Task.CompletedTask;

    private string Time(DateTimeOffset moment) => DeskWords.DayAndTime(TimeZoneInfo.ConvertTime(moment, desk.Time.LocalTimeZone).DateTime);

    /// <summary>All records come from the online copy, in the same way as on a new computer.</summary>
    private Task AskForLicenceKeyAsync()
    {
        var key = new TextPart(desk.Words["desk.connect.code"]) { Longest = 24, IsLeftToRight = true };
        var form = new DeskForm(desk.Words["desk.connect.title"], key);
        form.Say(new(string.Empty, desk.Words["desk.connect.explain"]), new(string.Empty, desk.Words["desk.restore.kept"]));
        form.Do = [new(desk.Words["desk.connect.go"], DeskKey.Enter, ConnectAsync, () => key.Trimmed.Length > 0) { IsMain = true }];
        key.Typed = form.Update;
        desk.Open(form);
        return Task.CompletedTask;

        async Task ConnectAsync()
        {
            var site = await desk.Client.ConnectSiteAsync(key.Trimmed, desk.Session).ConfigureAwait(true);
            var takeover = await desk.Client.FindTakeoverAsync(desk.Session).ConfigureAwait(true);
            await desk.GoAsync(new ReplaceScreen(desk, takeover, begin) { Branch = site.Settings.SiteName, Leave = back }).ConfigureAwait(true);
        }
    }

    /// <summary>Opens a backup to see what is in it. Nothing changes yet.</summary>
    private async Task LookAsync(string file, string? key)
    {
        var wait = new DeskForm(desk.Words["desk.restore.opening"]);
        desk.Open(wait);
        Action next;
        try
        {
            var content = await desk.Client.LookIntoBackupAsync(file, key, desk.Session).ConfigureAwait(true);
            next = () => AskToRestore(file, key, content);
        }
        catch (SiteRefusedException refusal) when (refusal.Code == "backup.wrong-key" && key is null)
        {
            next = () => AskForRecoveryKey(file);
        }
        finally
        {
            if (!desk.IsOpen(wait)) next = () => { };
            desk.Close(wait);
        }

        next();
    }

    private void AskForRecoveryKey(string file)
    {
        var key = new TextPart(desk.Words["desk.key"]) { Longest = 40, IsLeftToRight = true };
        var form = new DeskForm(desk.Words["desk.key"], key);
        form.Say(new Fact(string.Empty, desk.Words["desk.restore.other-key"]));
        form.Do =
        [
            new(desk.Words["desk.restore.open"], DeskKey.Enter, async () =>
            {
                // A wrong key is said, and the form stays open to correct it.
                await LookAsync(file, key.Trimmed).ConfigureAwait(true);
                desk.Close(form);
            }, () => key.Trimmed.Length > 0) { IsMain = true },
        ];
        key.Typed = form.Update;
        desk.Open(form);
    }

    private void AskToRestore(string file, string? key, BackupContent content)
    {
        var pin = new TextPart(desk.Words["desk.restore.pin"]) { Longest = 8, IsSecret = true, IsLeftToRight = true };
        var form = new DeskForm(desk.Words["desk.restore.sure", ("time", Time(content.RecordsUntil))], pin);
        form.Say([.. Describe(content)]);
        form.Do = [new(desk.Words["desk.restore.go"], DeskKey.Enter, RestoreAsync, () => pin.Text.Length > 0) { IsDanger = true }];
        pin.Typed = form.Update;
        desk.Open(form);

        async Task RestoreAsync()
        {
            var typed = new SecretText(pin.Text);
            pin.Text = string.Empty;
            desk.Say(desk.Words["desk.restore.running"]);
            await desk.Client.RestoreAsync(content, file, key, typed, desk.Session).ConfigureAwait(true);
            desk.StartAgain(_choices!.Start);
        }
    }

    private IEnumerable<Fact> Describe(BackupContent content)
    {
        yield return new(string.Empty, content.SiteName, FactKind.Figure);
        if (content.LostInvoices is > 0 and var lost) yield return new(desk.Words["desk.restore.missing"], DeskWords.Count(lost), FactKind.Warning);
        else yield return new(string.Empty, desk.Words[content.LostInvoices is null ? "desk.restore.later" : "desk.restore.complete"]);

        // On a new computer, there is nothing yet that could be kept.
        if (IsDamaged || content.LostInvoices is not null) yield return new(string.Empty, desk.Words["desk.restore.kept"]);
        if (content.HasOnlineCopy) yield return new(string.Empty, desk.Words["desk.restore.older"], FactKind.Warning);
    }
}
