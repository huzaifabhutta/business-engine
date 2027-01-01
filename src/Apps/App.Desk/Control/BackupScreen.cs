using App.Desk.Parts;
using App.Desk.Start;
using App.Site.Health;
using Engine.Contracts.Security;

namespace App.Desk.Control;

/// <summary>The page of the control panel about the backup and the online copy, and about what to do when records are lost.</summary>
internal sealed class BackupScreen : ControlScreen
{
    private const string Key = "key";
    private const string Restore = "restore";
    private readonly ListPart _rows;

    public BackupScreen(ControlWork work)
        : base(work, ControlPage.Backup) => _rows = new ListPart(Words["part.Backup"], row => OpenAsync(row.Subject)) { Shape = ListShape.Wide, Take = (row, _) => OpenAsync(row.Subject) };

    public override IReadOnlyList<Fact> Facts => Work.Find(SitePart.Backup) switch
    {
        null => [new(string.Empty, Words["desk.state.Changing"])],
        { Code: "made" } => [new(string.Empty, Words["desk.control.safe"], FactKind.Figure)],
        _ => [],
    };

    protected override IReadOnlyList<Part> Main => Work.Status.Count == 0 ? [] : [_rows];

    /// <summary>Both ask for the PIN of an owner, because a technician can be here too.</summary>
    private bool MayRecover => Work.MayBackUp && Desk.Client.IsAtHome;

    protected override void Fill() => _rows.Fill(
    [
        .. new[] { SitePart.Backup, SitePart.OnlineCopy }.Select(Work.Describe).OfType<Row>()
            .Select(row => row.Subject is SitePart.Backup && Work.MayBackUp ? row with { Choices = [new(Words["desk.control.back-up"], string.Empty, true)] } : row),
        .. !MayRecover ? Array.Empty<Row>() :
        [
            new Row(Words["desk.key"]) { Middle = Words["desk.key.about"], Choices = [new(Words["desk.key.show"], string.Empty, true)], Subject = Key },
            new Row(Words["desk.restore"]) { Middle = Words["desk.restore.from"], Choices = [new(Words["desk.restore.go"], string.Empty, true)], Group = Words["desk.restore.if-lost"], Subject = Restore },
        ],
    ]);

    private Task OpenAsync(object? part) => part switch
    {
        SitePart.Backup when Work.MayBackUp => Work.Forms.AskToBackUpAsync(),
        Key when MayRecover => AskToShowKeyAsync(),
        Restore when MayRecover => Desk.GoAsync(new RestoreScreen(Desk, Desk.Begin, () => Work.GoAsync(ControlPage.Backup))),
        _ => Task.CompletedTask,
    };

    private Task AskToShowKeyAsync()
    {
        var pin = new TextPart(Words["desk.restore.pin"]) { Longest = 8, IsSecret = true, IsLeftToRight = true };
        var form = new DeskForm(Words["desk.key"], pin);
        form.Say(new Fact(string.Empty, Words["desk.key.about"]));
        form.Do = [new(Words["desk.key.show"], DeskKey.Enter, ShowAsync, () => pin.Text.Length > 0) { IsMain = true }];
        pin.Typed = form.Update;
        Desk.Open(form);
        return Task.CompletedTask;

        async Task ShowAsync()
        {
            var typed = new SecretText(pin.Text);
            pin.Text = string.Empty;
            var key = await Desk.Client.ReadRecoveryKeyAsync(typed, Desk.Session).ConfigureAwait(true);
            Desk.Close(form);
            var shown = new DeskForm(Words["desk.key"]);
            shown.Say(RecoveryKeyPage.Describe(Words, key));
            shown.Do = [new(Words["desk.key.done"], DeskKey.Enter, CloseAsync) { IsMain = true }];
            Desk.Open(shown);

            Task CloseAsync()
            {
                Desk.Close(shown);
                return Task.CompletedTask;
            }
        }
    }
}
