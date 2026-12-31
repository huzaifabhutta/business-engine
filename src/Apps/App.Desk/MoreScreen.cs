using App.Desk.Parts;

namespace App.Desk;

/// <summary>What nobody needs all day, under the name of the person who works here. Each row says its key, which also works without this list.</summary>
public sealed class MoreScreen : DeskScreen
{
    private readonly Desk _desk;
    private readonly ListPart _rows;

    internal MoreScreen(Desk desk)
    {
        _desk = desk;
        _rows = new ListPart(desk.Words["more-pages"], row => LeaveAsync((DeskAction)row.Subject!));
        _rows.Fill(desk.Navigation.Where(a => a.IsUnderName).Select(a => new Row(a.Label) { Key = a.Key, IsOn = a.IsCurrent, Subject = a }));
    }

    /// <inheritdoc/>
    public override string Title => _desk.Heading;

    /// <inheritdoc/>
    public override IReadOnlyList<Part> Parts => [_rows];

    /// <summary>The keys of this list and of the pages, and the one that opened it.</summary>
    internal override DeskStep? PressOther(DeskKey key) => key == DeskKey.ControlM
        ? DeskStep.Now((this, key), () => _desk.Close(this))
        : _desk.Navigation.FirstOrDefault(a => a.Key == key) is { } action ? new DeskStep((this, key), () => LeaveAsync(action)) : null;

    private Task LeaveAsync(DeskAction action)
    {
        _desk.Close(this);
        return action.RunAsync();
    }
}
