using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using App.Desk.Parts;

namespace App.Windows.Views;

/// <summary>The large amounts above what people work with, beside each other.</summary>
internal sealed class FiguresView : UniformGrid
{
    private IReadOnlyList<Fact> _drawn = [];

    public void Draw(IReadOnlyList<Fact> figures)
    {
        if (figures.SequenceEqual(_drawn)) return;
        (_drawn, Rows) = (figures, 1);
        Children.Clear();
        foreach (var figure in figures)
        {
            var place = new StackPanel { Margin = new Thickness(0, 0, Look.Gap, Look.Gap) };
            if (figure.Label.Length > 0) place.Children.Add(Look.Text(figure.Label, Look.Small, Look.SoftInk));
            place.Children.Add(Look.Text(figure.Value, figure.Label.Length > 0 ? Look.Huge : Look.Title, isBold: true));
            Children.Add(place);
        }
    }
}
