using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using App.Desk.Parts;

namespace App.Windows.Views;

/// <summary>Buttons with their keys.</summary>
/// <param name="read">Reads what is possible now.</param>
/// <param name="click">Does one of them.</param>
/// <param name="place">Where they stand.</param>
internal sealed class ActionsView(Func<IReadOnlyList<DeskAction>> read, Action<DeskAction> click, Panel place) : Decorator
{
    /// <summary>With more than these, two stand beside each other.</summary>
    private const int MostInOneColumn = 3;

    private string[] _drawn = [];

    /// <summary>Whether they stand on the dark line at the top.</summary>
    public bool IsOnDark { get; init; }

    public void Draw()
    {
        Child ??= place;
        var actions = read();

        // The same buttons stay, so that a finger that is on one does not lose it.
        string[] signs = [.. actions.Select(a => $"{a.Key} {a.IsEnabled} {a.IsMain} {a.IsDanger} {a.Label}")];
        if (signs.SequenceEqual(_drawn)) return;
        _drawn = signs;
        if (place is UniformGrid grid) grid.Columns = actions.Count > MostInOneColumn ? 2 : 1;
        place.Children.Clear();
        foreach (var action in actions) place.Children.Add(Create(action));
    }

    private Button Create(DeskAction action)
    {
        var words = action.IsMain || IsOnDark ? Brushes.White : action.IsDanger ? Look.Red : Look.Ink;
        var label = Look.Text(action.Label, colour: words, isBold: true);
        var key = Look.Text(Keys.NameOf(action.Key), 12, words);
        key.Opacity = 0.7;
        key.Margin = new Thickness(Look.Gap, 0, 0, 0);
        DockPanel.SetDock(key, Dock.Right);
        var content = new DockPanel();
        content.Children.Add(key);
        content.Children.Add(label);

        var (key1, name) = (action.Key, action.Label);
        var button = Look.Button(
            content, () =>
            {
                // The screen makes its actions again each time, and only the newest one knows how things are.
                if (read().FirstOrDefault(a => a.Key == key1 && a.Label == name) is { } now) click(now);
            },
            action.IsMain ? Look.Green : IsOnDark ? Look.Ink : Look.Card, words, action.IsMain ? Look.Green : action.IsDanger ? Look.Red : IsOnDark ? Look.SoftInk : Look.Line);
        button.IsEnabled = action.IsEnabled;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        if (IsOnDark) button.Margin = new Thickness(0, 0, 6, 0);
        return button;
    }
}
