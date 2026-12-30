using System.Windows;
using System.Windows.Controls.Primitives;
using App.Desk.Parts;

namespace App.Windows.Views;

/// <summary>What can be done with the chosen row of a list, in one dark line below it.</summary>
/// <param name="read">Reads what is possible now.</param>
/// <param name="click">Does one of them.</param>
internal sealed class ActionStrip(Func<IReadOnlyList<DeskAction>> read, Action<DeskAction> click) : UniformGrid
{
    private string[] _drawn = [];

    public void Draw()
    {
        DeskAction[] actions = [.. read().Where(a => a.IsForRow)];
        string[] signs = [.. actions.Select(a => $"{a.Key} {a.IsEnabled} {a.Label}")];
        if (signs.SequenceEqual(_drawn)) return;
        (_drawn, Rows, Background) = (signs, 1, Look.Ink);
        Children.Clear();
        foreach (var action in actions)
        {
            // The two signs say it faster than words, and they are the keys too.
            var isSign = action.Key is DeskKey.Plus or DeskKey.Minus;
            var pressed = action.Key;
            var label = Look.Text(isSign ? Keys.NameOf(action.Key) : action.Label, isSign ? Look.Title : Look.Small, Look.OnDark, isBold: true);
            label.TextAlignment = TextAlignment.Center;
            var button = Look.Button(label, () =>
            {
                if (read().FirstOrDefault(a => a.Key == pressed) is { } now) click(now);
            }, Look.Ink, Look.OnDark);
            (button.IsEnabled, button.Margin, button.Padding) = (action.IsEnabled, default, new Thickness(4, 0, 4, 0));
            System.Windows.Automation.AutomationProperties.SetName(button, action.Label);
            Children.Add(button);
        }
    }
}
