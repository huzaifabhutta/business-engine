using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using App.Desk.Parts;
using DeskApp = App.Desk.Desk;

namespace App.Windows.Views;

/// <summary>A list, in every shape except a drawing.</summary>
internal sealed class RowsView : PartView
{
    /// <summary>How wide a tile is at least.</summary>
    public const double TileWidth = 200;
    private const double TileHeight = 104;
    private const double RailHeight = 64;
    private const double TotalHeight = 84;
    private static readonly double[] WideShares = [3, 4, 1.6, 1.8];
    private const double ChoiceHeight = 46;
    private const double KnobSize = 26;
    private const double MarkWidth = 8;
    private const double CountSize = 32;
    private readonly DeskApp _desk;
    private readonly ListPart _part;
    private readonly StackPanel _all = new();
    private readonly UniformGrid _column = new() { Columns = 1 };
    private readonly List<Button> _buttons = [];
    private IReadOnlyList<Row>? _drawn;

    public RowsView(DeskApp desk, ListPart part) : base(part)
    {
        (_desk, _part) = (desk, part);
        if (IsRail || IsNotes)
        {
            Child = _column;
        }
        else
        {
            Margin = new Thickness(0, 0, 0, IsTotals ? 0 : Look.Gap);
            Child = _all;
        }

        SizeChanged += (_, _) => Fit();
        Draw();
    }

    /// <summary>A few tabs need no room of their own.</summary>
    public override bool IsLarge => _part.Shape is ListShape.Rows or ListShape.Wide or ListShape.Tiles;

    public bool IsTiled => _part.Shape == ListShape.Tiles;

    public bool IsWide => _part.Shape == ListShape.Wide;

    public bool IsRail => _part.Shape == ListShape.Rail;

    public bool IsNotes => _part.Shape == ListShape.Notes;

    public bool IsTotals => _part.Shape == ListShape.Totals;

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

    /// <summary>What can be done with the chosen row. It stands below that row while keys work on this list.</summary>
    public FrameworkElement? Below
    {
        get;
        set
        {
            if (field == value) return;
            Detach();
            field = value;
            PlaceBelow();
        }
    }

    protected override void Draw()
    {
        // The same rows stay, so that a finger that is on one does not lose it.
        if (_drawn is null || !_drawn.SequenceEqual(_part.Rows)) DrawRows();
        for (var i = 0; i < _buttons.Count; i++) DrawChoice(_buttons[i], _part.Rows[i], _part.Shape is ListShape.Rows or ListShape.Wide && i % 2 == 0 ? Look.Under : Look.Sheet);
        PlaceBelow();
    }

    private void DrawRows()
    {
        Detach();
        _drawn = _part.Rows;
        _all.Children.Clear();
        _column.Children.Clear();
        _buttons.Clear();
        if (!IsRail && !IsNotes && !IsTotals && !IsWide) _all.Children.Add(Look.Text(_part.Label, IsHeaded ? Look.Title : Look.Small, isBold: true));
        if (_part.Rows.Count == 0 && _part.WhenEmpty is { } empty) _all.Children.Add(Look.Text(empty, colour: Look.SoftInk));
        string? group = null;
        Panel? place = null;
        foreach (var row in _part.Rows)
        {
            if (place is null || row.Group != group)
            {
                group = row.Group;
                if (group is not null) _all.Children.Add(Look.Text(group, Look.Small, Look.SoftInk, isBold: true));
                place = CreatePlace();
                if (place != _column) _all.Children.Add(place);
            }

            var button = Look.Button(DrawContent(row), () => Click(row));
            Shape(button);
            _buttons.Add(button);
            place.Children.Add(button);
        }
    }

    private FrameworkElement DrawContent(Row row) => _part.Shape switch
    {
        ListShape.Tiles => DrawTile(row, choice => _desk.Click(_part, row, choice)),
        ListShape.Wide => DrawWide(row, choice => _desk.Click(_part, row, choice)),
        ListShape.Tabs => DrawTab(row),
        ListShape.Rail => DrawPlace(row),
        ListShape.Totals => DrawTotal(row),
        ListShape.Notes => DrawNote(row),
        _ => DrawRow(row),
    };

    private void Shape(Button button)
    {
        if (_part.Shape != ListShape.Tabs) button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        switch (_part.Shape)
        {
            case ListShape.Rows or ListShape.Wide:
                button.Margin = default;
                break;
            case ListShape.Tiles:
                (button.MinHeight, button.VerticalContentAlignment, button.Margin) = (TileHeight, VerticalAlignment.Stretch, new Thickness(3));
                break;
            case ListShape.Rail:
                (button.MinHeight, button.Margin) = (RailHeight, default);
                break;
            case ListShape.Totals:
                button.MinHeight = TotalHeight;
                break;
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
        ListShape.Totals => new UniformGrid { Columns = 2 },
        ListShape.Tabs => new WrapPanel(),
        ListShape.Rail or ListShape.Notes => _column,
        _ => new StackPanel(),
    };

    private void Detach() => (Below?.Parent as Panel)?.Children.Remove(Below);

    private void PlaceBelow()
    {
        if (Below is null) return;
        var chosen = _part.IsActive && _part.Chosen is { } row ? _buttons.ElementAtOrDefault(_part.Rows.ToList().IndexOf(row)) : null;
        if (chosen?.Parent is not Panel place)
        {
            Detach();
            return;
        }

        // It stays if it is there already, so that a finger that is on it does not lose it.
        var index = place.Children.IndexOf(chosen) + 1;
        if (index < place.Children.Count && ReferenceEquals(place.Children[index], Below)) return;
        Detach();
        place.Children.Insert(place.Children.IndexOf(chosen) + 1, Below);
    }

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

        // Black is chosen or occupied, and in a rail the chosen part has the colour of what it opens. The words take the colour of the button.
        var isDark = row.IsOn || (isChosen && _part.Shape is ListShape.Tabs or ListShape.Wide);
        (button.Background, button.Foreground) = IsTotals ? row.IsFaint ? (Look.Floor, Look.InkOnFixture) : (Look.Pay, Look.OnDark)
            : IsNotes ? (row.Worth is { } worth ? Look.Notes.GetValueOrDefault(worth, Look.Ink) : Look.Ink, Look.OnDark)
            : IsRail && isChosen && !row.IsOn ? (Look.Sheet, Look.Ink)
            : isDark ? (Look.Ink, Look.OnDark)
            : row.Color is { } color ? Look.Groups[color] : (plain, Look.Ink);
        button.BorderBrush = _part.IsActive ? Look.Ready : Look.Edge;

        // The same room in both cases, so that nothing jumps.
        var edge = isChosen && (_part.IsActive || _part.Shape is ListShape.Tabs or ListShape.Tiles) ? Look.Focus : 0;
        button.BorderThickness = new Thickness(edge);
        button.Padding = new Thickness(Look.Gap - edge, 7 - edge, Look.Gap - edge, 7 - edge);
        if (!isChosen || !_part.IsActive) return;
        if (button.IsLoaded) button.BringIntoView();
        else button.Loaded += (_, _) => button.BringIntoView();
    }

    /// <summary>Something to press, with its names, its price or its sizes, and how many were taken already.</summary>
    /// <param name="row">What it is.</param>
    /// <param name="take">Takes one of its choices. Without it, they are not shown.</param>
    public static Grid DrawTile(Row row, Action<RowChoice>? take = null)
    {
        var top = DrawNames(row, Look.Normal);
        if (row.Taken is not null) top.Margin = new Thickness(0, 0, CountSize, 0);

        // On a colour, faint words are hard to read.
        if (row.Detail is { } detail && row.Color is null) top.Children.Add(Write(detail, Look.Small, isSoft: true));
        var end = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
        if (row.Badge is { } badge) end.Children.Add(Look.Badge(badge, row.Tone));
        if (take is not null && row.Choices.Count > 0) end.Children.Add(DrawChoices(row.Choices, take));
        else if (row.Value is { } value) end.Children.Add(Write(value, Look.Normal));
        var tile = new Grid { RowDefinitions = { new RowDefinition(), new RowDefinition { Height = GridLength.Auto } }, Children = { top, end } };
        Grid.SetRow(end, 1);
        if (row.Taken is { } taken)
        {
            var count = new Border
            {
                Child = new TextBlock { Text = taken, FontSize = Look.Normal, FontWeight = FontWeights.ExtraBold, Foreground = Look.Ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                Background = Look.Sheet,
                MinWidth = CountSize,
                Height = CountSize,
                Padding = new Thickness(6, 0, 6, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
            };
            tile.Children.Add(count);
        }

        return tile;
    }

    /// <summary>The sizes of an item, each with its price. One press takes it.</summary>
    private static UniformGrid DrawChoices(IReadOnlyList<RowChoice> choices, Action<RowChoice> take)
    {
        var place = new UniformGrid { Columns = Math.Min(choices.Count, 2), Margin = new Thickness(-6, 4, -6, 0) };
        foreach (var choice in choices)
        {
            var words = new StackPanel { Children = { Write(choice.Label, Look.Tiny), Write(choice.Value, Look.Normal) } };
            var button = Look.Button(words, () => take(choice), Look.Shade, Look.OnDark);
            (button.MinHeight, button.Padding, button.Margin) = (ChoiceHeight, new Thickness(6, 2, 6, 2), new Thickness(1));
            (button.HorizontalContentAlignment, button.IsEnabled) = (HorizontalAlignment.Stretch, choice.IsEnabled);
            place.Children.Add(button);
        }

        return place;
    }

    private static StackPanel DrawNames(Row row, double size)
    {
        var names = new StackPanel();
        names.Children.Add(Write(WithCount(row), size));
        if (row.SecondTitle is { } second) names.Children.Add(Write(second, Look.Small));
        return names;
    }

    /// <summary>A name at the edge. A page of the app also has its key there, and what waits on it.</summary>
    private static StackPanel DrawPlace(Row row)
    {
        var place = DrawNames(row, Look.Normal);
        if (row.Detail is { } detail) place.Children.Add(Look.Badge(detail, RowTone.Due));
        if (row.Key is { } key) place.Children.Add(Write(Keys.NameOf(key), Look.Tiny, isSoft: true));
        return place;
    }

    private static StackPanel DrawTab(Row row)
    {
        var tab = DrawNames(row, Look.Normal);
        if (row.Key is { } key) tab.Children.Add(Write(Keys.NameOf(key), Look.Tiny, isSoft: true));
        if (row.Value is { } value) tab.Children.Add(Write(value, Look.Title));
        if (row.Detail is { } detail) tab.Children.Add(Write(detail, Look.Small, isSoft: true));
        return tab;
    }

    /// <summary>An amount that takes money when it is pressed.</summary>
    private static StackPanel DrawTotal(Row row)
    {
        var total = new StackPanel();
        total.Children.Add(Write(row.Key is { } key ? $"{row.Title}   {Keys.NameOf(key)}" : row.Title, Look.Small));
        if (row.Value is { } value) total.Children.Add(Write(value, Look.Title));
        if (row.Detail is { } detail) total.Children.Add(Write(detail, Look.Tiny, isSoft: true));
        return total;
    }

    /// <summary>A row across the large part of a screen. The same things stand below each other.</summary>
    private static Grid DrawWide(Row row, Action<RowChoice> take)
    {
        var line = new Grid { MinHeight = Look.Press };
        if (row.Tone != RowTone.None) line.Children.Add(new Border { Background = row.Tone == RowTone.Ready ? Look.Pay : Look.Tone(row.Tone).Fill, Width = MarkWidth, Margin = new Thickness(-Look.Gap, -7, 0, -7), HorizontalAlignment = HorizontalAlignment.Left });
        foreach (var share in WideShares) line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(share, GridUnitType.Star) });
        var names = DrawNames(row, Look.Normal);
        names.VerticalAlignment = VerticalAlignment.Center;
        if (row.Detail is { } detail) names.Children.Add(Write(detail, Look.Small, isSoft: true));
        if (row.Key is { } key) names.Children.Add(Write(Keys.NameOf(key), Look.Tiny, isSoft: true));
        Put(names, 0);
        if (row.Middle is { } middle) Put(Write(middle, Look.Small), 1);
        if (row.Badge is { } badge) Put(Look.Badge(badge, row.Tone), 2);
        if (row.Choices.Count > 0)
        {
            var buttons = DrawButtons(row.Choices, take);
            Put(buttons, 2);
            Grid.SetColumnSpan(buttons, 2);
            return line;
        }

        if (row.Value is not { } value) return line;
        var amount = Write(value, Look.Normal);
        amount.HorizontalAlignment = HorizontalAlignment.Right;
        Put(amount, 3);
        return line;

        void Put(FrameworkElement content, int column)
        {
            content.Margin = new Thickness(0, 0, column < 3 ? Look.Gap : 0, 0);
            Grid.SetColumn(content, column);
            line.Children.Add(content);
        }
    }

    /// <summary>What can be done with a wide row at once, at its end.</summary>
    private static WrapPanel DrawButtons(IReadOnlyList<RowChoice> choices, Action<RowChoice> take)
    {
        var place = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        foreach (var choice in choices)
        {
            var button = Look.Button(Write(choice.Label, Look.Small), () => take(choice), Look.Floor, Look.Ink);
            (button.MinHeight, button.Margin, button.IsEnabled) = (ChoiceHeight, new Thickness(6, 2, 0, 2), choice.IsEnabled);
            place.Children.Add(button);
        }

        return place;
    }

    /// <summary>A banknote comes on top of those before.</summary>
    private static StackPanel DrawNote(Row row)
    {
        var note = new StackPanel();
        note.Children.Add(Write(row.Worth is null ? row.Title : $"+ {row.Title}", Look.Title));
        if (row.Value is { } value) note.Children.Add(Write(value, Look.Small));
        return note;
    }

    private static DockPanel DrawRow(Row row)
    {
        var line = new DockPanel();
        if (row.Key is { } key)
        {
            var hint = Write(Keys.NameOf(key), Look.Tiny, isSoft: true);
            hint.Margin = new Thickness(Look.Gap, 0, 0, 0);
            DockPanel.SetDock(hint, Dock.Right);
            line.Children.Add(hint);
        }

        if (row.Value is { } value)
        {
            var amount = Write(value, Look.Normal);
            amount.Margin = new Thickness(Look.Gap, 0, 0, 0);
            DockPanel.SetDock(amount, Dock.Right);
            line.Children.Add(amount);
        }

        if (row.Switch is { } isOn)
        {
            var knob = new Border { Background = Look.Sheet, Width = KnobSize, Height = KnobSize, HorizontalAlignment = isOn ? HorizontalAlignment.Right : HorizontalAlignment.Left };
            var track = new Border { Background = isOn ? Look.Ready : Look.SoftInk, Width = KnobSize * 2, Padding = new Thickness(3), VerticalAlignment = VerticalAlignment.Center, Child = knob };
            DockPanel.SetDock(track, Dock.Right);
            line.Children.Insert(0, track);
        }

        if (row.Count is { } count)
        {
            var number = Write(count, Look.Normal);
            number.MinWidth = 34;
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
