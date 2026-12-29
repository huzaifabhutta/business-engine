using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using App.Desk.Parts;
using DeskApp = App.Desk.Desk;

namespace App.Windows.Views;

/// <summary>A secret, with large digits for a touch screen. What was typed is never drawn, and no other program can read it from the window.</summary>
internal sealed class PinView : PartView
{
    private const double PadWidth = 300;
    private const string Back = "⌫";
    private readonly TextPart _part;
    private readonly TextBlock _dots;
    private readonly Border _edge;

    public PinView(DeskApp desk, TextPart part) : base(part)
    {
        _part = part;
        _dots = Look.Text(string.Empty, Look.Title, isBold: true);
        _dots.HorizontalAlignment = HorizontalAlignment.Center;
        _edge = Look.Surface(_dots);
        _edge.MinHeight = 56;
        _edge.BorderThickness = new Thickness(2);
        _edge.Margin = new Thickness(0, 0, 0, Look.Gap);

        // Digits stand as on a telephone, also between Urdu words.
        var pad = new UniformGrid { Columns = 3, FlowDirection = FlowDirection.LeftToRight };
        foreach (var key in new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", string.Empty, "0", Back })
        {
            var button = Look.Button(key, () => Press(desk, key));
            button.MinHeight = 60;
            button.FontSize = Look.Title;
            if (key.Length == 0) button.Visibility = Visibility.Hidden;
            pad.Children.Add(button);
        }

        var all = new StackPanel { Width = PadWidth, HorizontalAlignment = HorizontalAlignment.Left };
        all.Children.Add(Look.Text(part.Label, Look.Small, isBold: true));
        all.Children.Add(_edge);
        all.Children.Add(pad);
        Child = all;
        Draw();
    }

    protected override void Draw()
    {
        _dots.Text = new string('●', _part.Text.Length);
        _edge.BorderBrush = _part.IsActive ? Look.Green : Look.Line;
    }

    private void Press(DeskApp desk, string key)
    {
        desk.Activate(_part);
        if (key == Back) desk.Erase();
        else desk.Type(key);
    }
}
