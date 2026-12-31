using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using App.Desk.Parts;
using DeskApp = App.Desk.Desk;
using Shape = System.Windows.Shapes.Path;

namespace App.Windows.Views;

/// <summary>
/// A list whose rows stand where they are in a drawing. One drawing is open, as large as there is room, and the names above it open the
/// others. All sizes here are in the units of the drawing.
/// </summary>
internal sealed class PlanView : PartView
{
    private const double OutlineWidth = 9;
    private const double ThinWidth = 2.5;
    private const double PaidEdge = 4;
    private const double LinkWidth = 34;
    private const double SeatCover = 0.55;
    private const double NumberSize = 28;
    private const double NameSize = 17;
    private const double LabelSize = 16;
    private const double WordSize = 14;
    private const double Corner = 4;

    /// <summary>The mark around the chosen row lies between the table and its seats, where it is seen on every colour.</summary>
    private const double Mark = 4;

    /// <summary>Longer names are written smaller.</summary>
    private const int LongName = 4;
    private readonly DeskApp _desk;
    private readonly ListPart _part;
    private readonly WrapPanel _pages = new();
    private readonly TextBlock _summary = Look.Text(string.Empty, Look.Normal);
    private readonly TextBlock _empty = Look.Text(string.Empty, colour: Look.SoftInk);
    private readonly Canvas _shapes = new();
    private readonly Canvas _spots = new();
    private readonly Canvas _drawing;
    private readonly Border _mark = new() { BorderBrush = Look.Ready, BorderThickness = new Thickness(Mark), IsHitTestVisible = false };
    private readonly WrapPanel _others = new() { Margin = new Thickness(Look.Gap) };
    private readonly Dictionary<string, Button> _buttons = [];
    private IReadOnlyList<PlanPage>? _drawnPages;
    private string? _drawnPage;
    private IReadOnlyList<PlanShape>? _drawnShapes;
    private string? _drawnPlaces;

    public PlanView(DeskApp desk, ListPart part) : base(part)
    {
        (_desk, _part) = (desk, part);

        // The real room is not mirrored either, whatever language the app speaks.
        _drawing = new Canvas { FlowDirection = FlowDirection.LeftToRight, Children = { _shapes, _spots, _mark } };
        _summary.Margin = new Thickness(Look.Gap, 0, Look.Gap, 0);
        DockPanel.SetDock(_summary, Dock.Right);
        var top = new DockPanel { Margin = new Thickness(Look.Gap, Look.Gap, Look.Gap, 0), Children = { _summary, _pages } };
        foreach (var (line, side) in new (UIElement, Dock)[] { (top, Dock.Top), (_empty, Dock.Top), (_others, Dock.Bottom) }) DockPanel.SetDock(line, side);
        Child = new DockPanel { Children = { top, _empty, _others, new Viewbox { Child = _drawing, Stretch = Stretch.Uniform, Margin = new Thickness(Look.Gap) } } };
        Draw();
    }

    public override bool IsLarge => true;

    protected override void Draw()
    {
        _summary.Text = Look.Clean(_part.Summary ?? string.Empty);
        _summary.Visibility = _part.Rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _empty.Text = _part.Rows.Count == 0 ? _part.WhenEmpty ?? string.Empty : string.Empty;
        _empty.Margin = new Thickness(_empty.Text.Length > 0 ? Look.Gap * 2 : 0);
        DrawPages();
        if (_part.Page is not { } page)
        {
            _drawing.Visibility = _others.Visibility = Visibility.Collapsed;
            return;
        }

        _drawing.Visibility = _others.Visibility = Visibility.Visible;
        (_drawing.Width, _drawing.Height) = (page.Width, page.Height);
        DrawShapes(page);
        DrawRows([.. _part.Rows.Where(r => r.Group == page.Name)]);
        ShowMark();
    }

    /// <summary>The name of every drawing, and what somebody should know about the ones that are not open.</summary>
    private void DrawPages()
    {
        var open = _part.Page?.Name;
        if (open == _drawnPage && _drawnPages is not null && _drawnPages.Select(p => (p.Name, p.Sign)).SequenceEqual(_part.Pages.Select(p => (p.Name, p.Sign)))) return;
        (_drawnPages, _drawnPage) = (_part.Pages, open);
        _pages.Children.Clear();
        foreach (var page in _part.Pages)
        {
            var name = page.Name;
            var words = new StackPanel { Orientation = Orientation.Horizontal };
            words.Children.Add(Look.Text(name, Look.Title, name == open ? Look.Ink : Look.SoftInk, isBold: true));
            if (page.Sign is { } sign && name != open)
            {
                var badge = Look.Badge(sign, page.Tone);
                badge.Margin = new Thickness(Look.Gap / 2, 0, 0, 0);
                words.Children.Add(badge);
            }

            _pages.Children.Add(Look.Button(words, () => Open(name), Look.Floor));
        }
    }

    private void Open(string name)
    {
        if (_part.Pages.FirstOrDefault(p => p.Name == name) is not { } page) return;
        _desk.Activate(_part);
        _part.Show(page);
    }

    private void DrawShapes(PlanPage page)
    {
        if (_drawnShapes is not null && _drawnShapes.SequenceEqual(page.Shapes)) return;
        _drawnShapes = page.Shapes;
        _shapes.Children.Clear();
        foreach (var shape in page.Shapes)
        {
            _shapes.Children.Add(Create(shape));
            if (shape.Label is { } label) _shapes.Children.Add(Create(label));
        }
    }

    private static Shape Create(PlanShape shape)
    {
        var drawn = new Shape { Data = Geometry.Parse(shape.Path) };
        var tone = Look.Tone(shape.Tone).Fill;
        switch (shape.Kind)
        {
            case PlanShapeKind.Outline:
                (drawn.Stroke, drawn.StrokeThickness) = (Look.Sheet, OutlineWidth);
                break;
            case PlanShapeKind.Thin:
                (drawn.Stroke, drawn.StrokeThickness) = (Look.Sheet, ThinWidth);
                break;
            case PlanShapeKind.Link:
                (drawn.Stroke, drawn.StrokeThickness) = (tone, LinkWidth);
                break;
            case PlanShapeKind.Seat:
                (drawn.Fill, drawn.Opacity) = shape.Tone == RowTone.None ? (Look.Under, 1) : (tone, SeatCover);
                break;
            default:
                drawn.Fill = shape.Kind switch { PlanShapeKind.Gap => Look.Floor, PlanShapeKind.Fixture => Look.Fixture, _ => Look.Sheet };
                break;
        }

        return drawn;
    }

    private static TextBlock Create(PlanLabel label)
    {
        var words = Look.Text(label.Text, LabelSize, Look.InkOnFixture, isBold: true);
        words.TextWrapping = TextWrapping.NoWrap;
        if (label.IsUpright) words.LayoutTransform = new RotateTransform(-90);
        words.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(words, label.X - (words.DesiredSize.Width / 2));
        Canvas.SetTop(words, label.Y - (words.DesiredSize.Height / 2));
        return words;
    }

    private void DrawRows(Row[] rows)
    {
        // The same buttons stay while the minutes go on, so that a finger that is on one does not lose it.
        var places = string.Join('|', rows.Select(r => $"{r.Title} {r.Spot?.X} {r.Spot?.Y} {r.Spot?.Width} {r.Spot?.Height} {r.Spot?.IsRound}"));
        if (places != _drawnPlaces)
        {
            _drawnPlaces = places;
            _buttons.Clear();
            _spots.Children.Clear();
            _others.Children.Clear();
            foreach (var row in rows) Place(row);
        }

        _part.Columns = Math.Max(1, (int)(Math.Max(ActualWidth, RowsView.TileWidth) / RowsView.TileWidth));
        foreach (var row in rows)
        {
            var button = _buttons[row.Title];
            (button.Background, button.Foreground) = Look.Tone(row.Tone);
            (button.BorderBrush, button.BorderThickness) = (Look.Pay, new Thickness(row.Tone == RowTone.Paid ? PaidEdge : 0));
            button.Content = row.Spot is { } spot ? DrawSpot(row, spot) : RowsView.DrawTile(row);
        }
    }

    private void Place(Row row)
    {
        var title = row.Title;
        var button = Look.Button(string.Empty, () => Click(title), radius: row.Spot is { IsRound: true } round ? round.Width / 2 : Corner);
        _buttons[title] = button;
        if (row.Spot is not { } spot)
        {
            (button.Width, button.HorizontalContentAlignment) = (RowsView.TileWidth, HorizontalAlignment.Stretch);
            _others.Children.Add(button);
            return;
        }

        (button.Width, button.Height, button.MinHeight) = (spot.Width, spot.Height, 0);
        (button.Margin, button.Padding) = (default, default);
        (button.HorizontalContentAlignment, button.VerticalContentAlignment) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        Canvas.SetLeft(button, spot.X);
        Canvas.SetTop(button, spot.Y);
        _spots.Children.Add(button);
    }

    private void Click(string title)
    {
        if (_part.Rows.FirstOrDefault(r => r.Title == title && r.Group == _part.Page?.Name) is { } now) _desk.Click(_part, now);
    }

    /// <summary>The number in the middle, what matters most below it, and in a wide one who serves it and the amount.</summary>
    private static Grid DrawSpot(Row row, RowSpot spot)
    {
        var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        middle.Children.Add(Write(row.Title, row.Title.Length > LongName ? NameSize : NumberSize, TextAlignment.Center, FontWeights.ExtraBold));
        if (spot.Below is { } below) middle.Children.Add(Write(below, WordSize, TextAlignment.Center, Look.Bold));
        var all = new Grid { Children = { middle } };
        foreach (var (words, side) in new[] { (spot.Corner, TextAlignment.Left), (spot.OtherCorner, TextAlignment.Right) })
        {
            if (words is null) continue;
            var corner = Write(words, WordSize, side, Look.Bold);
            (corner.Margin, corner.VerticalAlignment, corner.MaxWidth) = (new Thickness(8, 4, 8, 0), VerticalAlignment.Top, spot.Width / 2);
            (corner.TextWrapping, corner.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
            corner.HorizontalAlignment = side == TextAlignment.Left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            all.Children.Add(corner);
        }

        return all;
    }

    /// <summary>Words that take the colour of the button around them.</summary>
    private static TextBlock Write(string text, double size, TextAlignment side, FontWeight weight)
    {
        var words = Look.Text(text, size);
        words.ClearValue(TextBlock.ForegroundProperty);
        (words.TextAlignment, words.FontWeight) = (side, weight);
        return words;
    }

    private void ShowMark()
    {
        foreach (var (title, button) in _buttons)
        {
            // Below the drawing there are no seats, so the button itself has the mark.
            var isChosen = _part.IsActive && title == _part.Chosen?.Title;
            if (button.Parent != _others) continue;
            (button.BorderBrush, button.BorderThickness) = (Look.Ready, new Thickness(isChosen ? Look.Focus : 0));
        }

        if (!_part.IsActive || _part.Chosen?.Spot is not { } spot)
        {
            _mark.Visibility = Visibility.Collapsed;
            return;
        }

        _mark.Visibility = Visibility.Visible;
        (_mark.Width, _mark.Height) = (spot.Width + (2 * Mark), spot.Height + (2 * Mark));
        _mark.CornerRadius = new CornerRadius(spot.IsRound ? _mark.Width / 2 : Corner + Mark);
        Canvas.SetLeft(_mark, spot.X - Mark);
        Canvas.SetTop(_mark, spot.Y - Mark);
    }
}
