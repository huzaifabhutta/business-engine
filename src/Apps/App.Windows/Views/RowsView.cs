using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using App.Desk.Parts;
using DeskApp = App.Desk.Desk;

namespace App.Windows.Views;

/// <summary>A list, as rows, tiles or tabs.</summary>
internal sealed class RowsView : PartView
{
    /// <summary>How wide a tile is at least.</summary>
    public const double TileWidth = 200;
    private readonly DeskApp _desk;
    private readonly ListPart _part;
    private readonly StackPanel _all = new();
    private readonly List<Button> _buttons = [];
    private IReadOnlyList<Row>? _drawn;

    public RowsView(DeskApp desk, ListPart part) : base(part)
    {
        (_desk, _part) = (desk, part);
        Margin = new Thickness(0, 0, 0, Look.Gap);
        Child = _all;
        SizeChanged += (_, _) => Fit();
        Draw();
    }

    /// <summary>A few tabs need no room of their own.</summary>
    public override bool IsLarge => _part.Shape != ListShape.Tabs;

    public bool IsTiled => _part.Shape == ListShape.Tiles;

    /// <summary>Whether its name is the heading of what stands around it.</summary>
    public bool IsHeaded
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            DrawRows();
            Draw();
        }
    }

    protected override void Draw()
    {
        // The same rows stay, so that a finger that is on one does not lose it.
        if (_drawn is null || !_drawn.SequenceEqual(_part.Rows)) DrawRows();
        for (var i = 0; i < _buttons.Count; i++) DrawChoice(_buttons[i], _part.Rows[i], _part.Shape == ListShape.Rows && i % 2 == 0 ? Look.Under : Look.Sheet);
    }

    private void DrawRows()
    {
        _drawn = _part.Rows;
        _all.Children.Clear();
        _buttons.Clear();
        _all.Children.Add(Look.Text(_part.Label, IsHeaded ? Look.Title : Look.Small, isBold: true));
        if (_part.Rows.Count == 0 && _part.WhenEmpty is { } empty) _all.Children.Add(Look.Text(empty, colour: Look.SoftInk));
        string? group = null;
        Panel? place = null;
        foreach (var row in _part.Rows)
        {
            if (place is null || row.Group != group)
            {
                group = row.Group;
                if (group is not null) _all.Children.Add(Look.Text(group, Look.Small, Look.SoftInk, isBold: true));
                _all.Children.Add(place = CreatePlace());
            }

            var button = Look.Button(_part.Shape switch { ListShape.Tiles => DrawTile(row), ListShape.Tabs => DrawTab(row), _ => DrawRow(row) }, () => Click(row));
            if (_part.Shape != ListShape.Tabs) button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            if (_part.Shape == ListShape.Rows) button.Margin = default;
            if (_part.Shape == ListShape.Tiles) button.MinHeight = 84;
            _buttons.Add(button);
            place.Children.Add(button);
        }
    }

    private void Click(Row row)
    {
        // A row can have been filled again with the same words, and only the newest one is still in the list.
        if (_part.Rows.FirstOrDefault(r => r.Equals(row)) is { } now) _desk.Click(_part, now);
    }

    private Panel CreatePlace() => _part.Shape switch
    {
        ListShape.Tiles => new UniformGrid { Columns = _part.Columns },
        ListShape.Tabs => new WrapPanel(),
        _ => new StackPanel(),
    };

    /// <summary>Tells the list how many tiles stand beside each other, so that the arrows go where the eye expects.</summary>
    private void Fit()
    {
        if (_part.Shape != ListShape.Tiles) return;
        _part.Columns = Math.Max(1, (int)(ActualWidth / TileWidth));
        foreach (var grid in _all.Children.OfType<UniformGrid>()) grid.Columns = _part.Columns;
    }

    private void DrawChoice(Button button, Row row, Brush plain)
    {
        var isChosen = ReferenceEquals(row, _part.Chosen);

        // Black is chosen or occupied. The words inside take the colour of the button.
        var isDark = row.IsOn || (isChosen && _part.Shape == ListShape.Tabs);
        (button.Background, button.Foreground) = isDark ? (Look.Ink, Look.OnDark) : row.Color is { } color ? Look.Groups[color] : (plain, Look.Ink);
        button.BorderBrush = _part.IsActive ? Look.Ready : Look.Edge;

        // The same room in both cases, so that nothing jumps.
        var edge = isChosen ? Look.Focus : 0;
        button.BorderThickness = new Thickness(edge);
        button.Padding = new Thickness(Look.Gap - edge, 7 - edge, Look.Gap - edge, 7 - edge);
        if (!isChosen || !_part.IsActive) return;
        if (button.IsLoaded) button.BringIntoView();
        else button.Loaded += (_, _) => button.BringIntoView();
    }

    public static StackPanel DrawTile(Row row)
    {
        var tile = new StackPanel();
        tile.Children.Add(Write(WithCount(row), Look.Title));
        if (row.SecondTitle is { } second) tile.Children.Add(Write(second, Look.Normal));

        // On a colour, faint words are hard to read.
        if (row.Detail is { } detail) tile.Children.Add(Write(detail, Look.Small, isSoft: row.Color is null));
        if (row.Value is { } value) tile.Children.Add(Write(value, Look.Normal));
        if (row.Badge is { } badge) tile.Children.Add(Look.Badge(badge, row.Tone));
        return tile;
    }

    private static StackPanel DrawTab(Row row)
    {
        var tab = new StackPanel();
        tab.Children.Add(Write(WithCount(row), Look.Normal));
        if (row.SecondTitle is { } second) tab.Children.Add(Write(second, Look.Small));
        if (row.Value is { } value) tab.Children.Add(Write(value, Look.Title));
        if (row.Detail is { } detail) tab.Children.Add(Write(detail, Look.Small, isSoft: true));
        return tab;
    }

    private static DockPanel DrawRow(Row row)
    {
        var line = new DockPanel();
        if (row.Value is { } value)
        {
            var amount = Write(value, Look.Normal);
            amount.Margin = new Thickness(Look.Gap, 0, 0, 0);
            DockPanel.SetDock(amount, Dock.Right);
            line.Children.Add(amount);
        }

        if (row.Count is { } count)
        {
            var number = Write($"{count} ×", Look.Normal);
            number.MinWidth = 44;
            DockPanel.SetDock(number, Dock.Left);
            line.Children.Add(number);
        }

        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(Write(row.Title, Look.Normal));
        if (row.Detail is { } detail) words.Children.Add(Write(detail, Look.Small, isSoft: true));
        if (row.Badge is { } badge) words.Children.Add(Look.Badge(badge, row.Tone));
        line.Children.Add(words);
        return line;
    }

    /// <summary>Words that change their colour together with the button around them.</summary>
    private static TextBlock Write(string text, double size, bool isSoft = false)
    {
        var words = Look.Text(text, size, isBold: !isSoft);
        words.ClearValue(TextBlock.ForegroundProperty);
        if (isSoft) words.Opacity = 0.8;
        return words;
    }

    private static string WithCount(Row row) => row.Count is { } count ? $"{count} × {row.Title}" : row.Title;
}
