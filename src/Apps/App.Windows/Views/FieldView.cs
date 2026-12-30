using System.Windows;
using System.Windows.Controls;
using App.Desk.Parts;
using DeskApp = App.Desk.Desk;

namespace App.Windows.Views;

/// <summary>A field to type into. It is a real text box, so that every keyboard and the clipboard work.</summary>
internal sealed class FieldView : PartView
{
    private const double NoteWidth = 140;
    private readonly TextPart _part;
    private readonly TextBox _box;
    private readonly TextBlock _label;
    private readonly TextBlock _sum = Look.Text(string.Empty, isBold: true);

    public FieldView(DeskApp desk, TextPart part) : base(part)
    {
        _part = part;
        _label = Look.Text(part.Label, Look.Small, isBold: true);
        _box = new TextBox
        {
            MinHeight = Look.Press,
            FontSize = Look.Normal,
            Padding = new Thickness(10, 8, 10, 8),
            MaxLength = part.Longest,
            VerticalContentAlignment = VerticalAlignment.Center,
            BorderThickness = new Thickness(0, 0, 0, Look.Focus),
            Text = part.Text,
        };
        if (part.IsLeftToRight) _box.FlowDirection = FlowDirection.LeftToRight;
        _box.TextChanged += (_, _) => part.Text = _box.Text;
        _box.GotKeyboardFocus += (_, _) => desk.Activate(part);

        var row = new DockPanel();
        if (part is PiecesPart { Worth: var worth })
        {
            // A banknote has its own colour, so that nobody types into the line beside it.
            _label.Foreground = Look.OnDark;
            var name = new Border { Child = _label, Background = Look.Notes.GetValueOrDefault(worth, Look.Ink), Width = NoteWidth, Padding = new Thickness(Look.Gap, 0, 0, 0) };
            (_sum.Width, _sum.TextAlignment) = (NoteWidth, TextAlignment.Right);
            DockPanel.SetDock(name, Dock.Left);
            DockPanel.SetDock(_sum, Dock.Right);
            row.Children.Add(name);
            row.Children.Add(_sum);
        }

        if (part is CountPart or PiecesPart)
        {
            var (less, more) = (Look.Button("−", () => Step(desk, DeskKey.Minus)), Look.Button("+", () => Step(desk, DeskKey.Plus)));
            more.Margin = new Thickness(Look.Gap, 0, 0, 0);
            less.Margin = new Thickness(0, 0, Look.Gap, 0);
            DockPanel.SetDock(less, Dock.Left);
            DockPanel.SetDock(more, Dock.Right);
            row.Children.Add(less);
            row.Children.Add(more);
        }

        row.Children.Add(_box);
        var all = new StackPanel { Margin = new Thickness(0, 0, 0, Look.Gap), MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Stretch };
        if (part is PiecesPart) all.Margin = new Thickness(0, 0, 0, 2);
        else all.Children.Add(_label);
        all.Children.Add(row);
        if (part.Hint is { } hint) all.Children.Add(Look.Text(hint, Look.Small, Look.SoftInk));
        Child = all;
        Draw();
    }

    public override bool TakeKeyboard()
    {
        if (!_box.IsKeyboardFocused) _box.Focus();
        ShowMark();
        return true;
    }

    protected override void Draw()
    {
        if (_box.Text != _part.Text)
        {
            _box.Text = _part.Text;
            _box.CaretIndex = _box.Text.Length;
        }

        if (_part is PiecesPart pieces) _sum.Text = pieces.Sum is { } sum ? $"{sum:#,0}" : "–";
        _box.BorderBrush = _part.IsActive ? Look.Ready : Look.Ink;
        ShowMark();
    }

    private void Step(DeskApp desk, DeskKey key)
    {
        desk.Activate(_part);
        desk.Press(key);
    }

    private void ShowMark()
    {
        if (_part.IsMarked && _box.IsKeyboardFocused) _box.SelectAll();
    }
}
