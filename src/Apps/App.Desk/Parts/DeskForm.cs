namespace App.Desk.Parts;

/// <summary>A small screen in front of another one, to ask something.</summary>
/// <param name="title">What it is about.</param>
/// <param name="parts">What to fill in or choose from.</param>
public sealed class DeskForm(string title, params Part[] parts) : DeskScreen
{
    private IReadOnlyList<Fact> _facts = [];

    /// <inheritdoc/>
    public override string Title => title;

    /// <inheritdoc/>
    public override IReadOnlyList<Part> Parts => parts;

    /// <inheritdoc/>
    public override IReadOnlyList<Fact> Facts => _facts;

    /// <inheritdoc/>
    public override IReadOnlyList<DeskAction> Actions => Do;

    /// <summary>What can be done. The main one is Enter.</summary>
    internal IReadOnlyList<DeskAction> Do { get; set; } = [];

    internal void Say(params IReadOnlyList<Fact> facts)
    {
        _facts = facts;
        Changed(nameof(Facts));
    }

    internal void Update() => Refresh();
}
