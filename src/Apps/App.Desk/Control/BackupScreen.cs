using App.Desk.Parts;
using App.Site.Health;

namespace App.Desk.Control;

/// <summary>The page of the control panel about the backup and the online copy.</summary>
internal sealed class BackupScreen : ControlScreen
{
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

    protected override void Fill() => _rows.Fill(new[] { SitePart.Backup, SitePart.OnlineCopy }.Select(Work.Describe).OfType<Row>()
        .Select(row => row.Subject is SitePart.Backup && Work.MayBackUp ? row with { Choices = [new(Words["desk.control.back-up"], string.Empty, true)] } : row));

    private Task OpenAsync(object? part) => part is SitePart.Backup && Work.MayBackUp ? Work.Forms.AskToBackUpAsync() : Task.CompletedTask;
}
