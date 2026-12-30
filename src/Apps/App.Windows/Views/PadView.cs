using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using App.Desk.Parts;
using DeskApp = App.Desk.Desk;

namespace App.Windows.Views;

/// <summary>Large digits for an amount. What was typed stands above them, among the other figures. Whoever has a keyboard types all the same.</summary>
internal sealed class PadView : PartView
{
    private const string Back = "⌫";
    private readonly Border _edge;

    public PadView(DeskApp desk, TextPart part) : base(part)
    {
        // Digits stand as on a telephone, also between Urdu words.
        var pad = new UniformGrid { Columns = 3, FlowDirection = FlowDirection.LeftToRight };
        foreach (var key in new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "00", "0", Back })
        {
            var button = Look.Button(key, () =>
            {
                desk.Activate(part);
                if (key == Back) desk.Erase();
                else desk.Type(key);
            });
            button.FontSize = Look.Title;
            pad.Children.Add(button);
        }

        _edge = new Border { Child = pad, BorderThickness = new Thickness(Look.Focus) };
        Child = _edge;
        Draw();
    }

    protected override void Draw() => _edge.BorderBrush = IsUsed ? Look.Ready : Look.Floor;
}
