using System.Windows;
using System.Windows.Controls;
using App.Desk.Parts;

namespace App.Windows.Views;

/// <summary>The line at the top that says that this is the sandbox, with the switch between real sales and the sandbox.</summary>
/// <param name="read">Reads how it is now, or null if there is nothing to say.</param>
/// <param name="change">Changes to the other one.</param>
internal sealed class EnvironmentView(Func<EnvironmentInfo?> read, Action change) : Border
{
    private EnvironmentInfo? _drawn;

    /// <summary>Draws it again if something is new.</summary>
    public void Draw()
    {
        var info = read();
        Visibility = info is null ? Visibility.Collapsed : Visibility.Visible;
        if (info is null || info == _drawn) return;
        _drawn = info;
        Background = info.IsSandbox ? Look.Ink : Look.Sheet;
        Padding = new Thickness(Look.Gap, 6, Look.Gap, 6);
        var line = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        if (info.Notice is { } notice)
        {
            var words = Look.Text(notice, colour: Look.OnDark, isBold: true);
            (words.VerticalAlignment, words.Margin) = (VerticalAlignment.Center, new Thickness(0, 0, Look.Gap, 0));
            line.Children.Add(words);
        }

        if (info.HasChoice)
        {
            line.Children.Add(CreateHalf(info.Live, !info.IsSandbox, info));
            line.Children.Add(CreateHalf(info.Sandbox, info.IsSandbox, info));
        }

        Child = line;
    }

    /// <summary>What is on is the opposite of the line behind it, and a press on it changes nothing.</summary>
    private Button CreateHalf(string name, bool isOn, EnvironmentInfo info) => Look.Button(
        name,
        () =>
        {
            if (!isOn) change();
        },
        (info.IsSandbox, isOn) switch { (true, true) => Look.Sheet, (true, false) => Look.Shade, (false, true) => Look.Ink, _ => Look.Under },
        info.IsSandbox == isOn ? Look.Ink : Look.OnDark);
}
