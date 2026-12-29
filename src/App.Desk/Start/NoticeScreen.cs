using App.Desk.Parts;

namespace App.Desk.Start;

/// <summary>Something to read. It goes away by itself when it is over.</summary>
/// <param name="title">What happens.</param>
/// <param name="facts">More about it.</param>
public sealed class NoticeScreen(string title, params IReadOnlyList<Fact> facts) : DeskScreen
{
    /// <inheritdoc/>
    public override string Title => title;

    /// <inheritdoc/>
    public override IReadOnlyList<Fact> Facts => facts;

    /// <inheritdoc/>
    public override IReadOnlyList<DeskAction> Actions => Do;

    internal IReadOnlyList<DeskAction> Do { get; init; } = [];
}
