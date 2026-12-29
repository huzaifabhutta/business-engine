using System.Windows;
using System.Windows.Controls;
using App.Desk.Parts;

namespace App.Windows.Views;

/// <summary>Something to read, one line below the other.</summary>
internal sealed class FactsView : StackPanel
{
    private IReadOnlyList<Fact> _drawn = [];

    public void Draw(IReadOnlyList<Fact> facts)
    {
        if (facts.SequenceEqual(_drawn)) return;
        _drawn = facts;
        Children.Clear();
        foreach (var fact in facts) Children.Add(Create(fact));
    }

    private static UIElement Create(Fact fact)
    {
        if (fact.Kind == FactKind.Warning)
        {
            var words = fact.Label.Length == 0 ? fact.Value : fact.Value.Length == 0 ? fact.Label : $"{fact.Label} {fact.Value}";
            return new Border
            {
                Child = Look.Text(words, isBold: true),
                Background = Look.AmberSoft,
                BorderBrush = Look.Amber,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(Look.Gap),
                Margin = new Thickness(0, 0, 0, 6),
            };
        }

        var (size, colour) = fact.Kind switch { FactKind.Hint => (Look.Small, Look.SoftInk), FactKind.Large => (Look.Huge, Look.Ink), _ => (Look.Normal, Look.Ink) };
        var value = Look.Text(fact.Value, size, colour, isBold: fact.Kind != FactKind.Hint && (fact.Label.Length > 0 || fact.Kind == FactKind.Large));
        if (fact.Label.Length == 0)
        {
            value.Margin = new Thickness(0, 0, 0, 6);
            return value;
        }

        var label = Look.Text(fact.Label, fact.Kind == FactKind.Hint ? Look.Small : Look.Normal, Look.SoftInk);
        label.Margin = new Thickness(0, 0, Look.Gap, 0);
        if (fact.Kind == FactKind.Large) return new StackPanel { Margin = new Thickness(0, 0, 0, 6), Children = { label, value } };
        DockPanel.SetDock(value, Dock.Right);
        return new DockPanel { Margin = new Thickness(0, 0, 0, 6), Children = { value, label } };
    }
}
