using System.Windows;
using System.Windows.Controls;
using App.Desk.Parts;
using DeskApp = App.Desk.Desk;

namespace App.Windows.Views;

/// <summary>The dark line at the bottom: the pages with their keys, what else there is, and who works here.</summary>
internal sealed class NavigationView : Border
{
    private const double LineHeight = 60;
    private readonly DeskApp _desk;
    private readonly WrapPanel _pages = new();
    private readonly WrapPanel _others = new();
    private readonly TextBlock _who = Look.Text(string.Empty, colour: Look.OnDark, isBold: true);
    private string[] _drawn = [];

    public NavigationView(DeskApp desk)
    {
        _desk = desk;
        _who.Margin = new Thickness(Look.Gap, 0, Look.Gap * 1.5, 0);
        foreach (var end in new UIElement[] { _who, _others }) DockPanel.SetDock(end, Dock.Right);
        (Background, MinHeight) = (Look.Ink, LineHeight);
        Child = new DockPanel { Children = { _who, _others, _pages } };
    }

    public void Draw()
    {
        _who.Text = Look.Clean(_desk.Heading);
        Visibility = _desk.Navigation.Count == 0 && _desk.Heading.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        string[] signs = [.. _desk.Navigation.Select(a => $"{a.Key} {a.Label} {a.IsCurrent} {a.Count}")];
        if (signs.SequenceEqual(_drawn)) return;
        _drawn = signs;
        _pages.Children.Clear();
        _others.Children.Clear();
        foreach (var action in _desk.Navigation) (action.IsPage ? _pages : _others).Children.Add(Create(action));
    }

    private Button Create(DeskAction action)
    {
        var (fill, colour) = action.IsCurrent ? (Look.Sheet, Look.Ink) : (Look.Ink, Look.OnDark);
        var words = new StackPanel { Orientation = Orientation.Horizontal, Children = { Look.Text(action.Label, colour: colour, isBold: true) } };
        if (action.Count is > 0 and var count)
        {
            words.Children.Add(new Border
            {
                Child = Look.Text($"{count}", Look.Tiny, fill, isBold: true),
                Background = colour,
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        var key = Look.Text(Keys.NameOf(action.Key), Look.Tiny, action.IsCurrent ? Look.SoftInk : Look.SoftOnDark);
        key.Margin = new Thickness(8, 0, 0, 0);
        words.Children.Add(key);
        var pressed = action.Key;
        var button = Look.Button(words, () => _desk.Press(pressed), fill, colour);
        (button.Margin, button.MinHeight, button.Padding) = (default, LineHeight, new Thickness(Look.Gap * 1.5, 0, Look.Gap * 1.5, 0));
        return button;
    }
}
