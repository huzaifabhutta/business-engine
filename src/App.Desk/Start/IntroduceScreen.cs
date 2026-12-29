using App.Desk.Parts;

namespace App.Desk.Start;

/// <summary>A new computer asks a manager for approval.</summary>
internal sealed class IntroduceScreen(Desk desk, Action begin) : DeskScreen
{
    private readonly TextPart _name = new(desk.Words["connect.name"]) { Hint = desk.Words["connect.example"], Longest = 40 };

    public override string Title => desk.Words["connect.title"];

    public override IReadOnlyList<Fact> Facts => [new(string.Empty, desk.Words["connect.explain"])];

    public override IReadOnlyList<Part> Parts => [_name];

    public override IReadOnlyList<DeskAction> Actions =>
    [
        new(desk.Words["connect.ask"], DeskKey.Enter, AskAsync, () => _name.Trimmed.Length > 0) { IsMain = true },
        new(desk.Words["language"], DeskKey.F12, desk.SwitchLanguageAsync),
    ];

    internal override Task OpenAsync()
    {
        _name.Typed = () => Refresh();
        return Task.CompletedTask;
    }

    private async Task AskAsync()
    {
        await desk.Client.IntroduceAsync(_name.Trimmed, desk.Session).ConfigureAwait(true);
        begin();
    }
}
