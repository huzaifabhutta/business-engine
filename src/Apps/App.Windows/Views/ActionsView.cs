using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using App.Desk.Parts;

namespace App.Windows.Views;

/// <summary>Buttons with their keys. What people do most often is large and dark, and stands below the rest.</summary>
/// <param name="read">Reads what is possible now.</param>
/// <param name="click">Does one of them.</param>
internal sealed class ActionsView(Func<IReadOnlyList<DeskAction>> read, Action<DeskAction> click) : StackPanel
{
    private const double MainHeight = 64;
    private readonly UniformGrid _others = new();
    private readonly UniformGrid _main = new();
    private string[] _drawn = [];

    public void Draw()
    {
        if (Children.Count == 0)
        {
            Children.Add(_others);
            Children.Add(_main);
        }

        DeskAction[] actions = [.. read().Where(a => !a.IsForRow && !a.IsKeyOnly)];

        // The same buttons stay, so that a finger that is on one does not lose it.
        string[] signs = [.. actions.Select(a => $"{a.Key} {a.IsEnabled} {a.IsMain} {a.IsPay} {a.IsDanger} {a.Label}")];
        if (signs.SequenceEqual(_drawn)) return;
        _drawn = signs;
        Fill(_others, [.. actions.Where(a => !a.IsMain)]);
        Fill(_main, [.. actions.Where(a => a.IsMain)]);
    }

    private void Fill(UniformGrid place, DeskAction[] actions)
    {
        place.Columns = actions.Length > 1 ? 2 : 1;
        place.Children.Clear();
        foreach (var action in actions) place.Children.Add(Create(action));
    }

    private Button Create(DeskAction action)
    {
        var words = action.IsMain ? Look.OnDark : action.IsDanger ? Look.Late : Look.Ink;
        var label = Look.Text(action.Label, colour: words, isBold: true);
        var key = Look.Text(Keys.NameOf(action.Key), Look.Tiny, words);
        key.Opacity = 0.8;
        key.Margin = new Thickness(Look.Gap, 0, 0, 0);
        DockPanel.SetDock(key, Dock.Right);
        var content = new DockPanel { Children = { key, label } };

        var (pressed, name) = (action.Key, action.Label);
        var button = Look.Button(
            content, () =>
            {
                // The screen makes its actions again each time, and only the newest one knows how things are.
                if (read().FirstOrDefault(a => a.Key == pressed && a.Label == name) is { } now) click(now);
            },
            !action.IsMain ? Look.Under : action.IsPay ? Look.Pay : action.IsDanger ? Look.Late : Look.Ink, words, Look.Late, action.IsDanger && !action.IsMain ? 2 : 0);
        (button.IsEnabled, button.HorizontalContentAlignment) = (action.IsEnabled, HorizontalAlignment.Stretch);
        if (action.IsMain) button.MinHeight = MainHeight;
        return button;
    }
}
