using System.Windows;
using System.Windows.Controls;
using App.Desk;
using App.Desk.Parts;
using DeskApp = App.Desk.Desk;

namespace App.Windows.Views;

/// <summary>
/// The dark line at the bottom: the pages that people need all day, and the list under the name of the person. It is always one line,
/// because a second one would take the room of the page.
/// </summary>
internal sealed class NavigationView : Border
{
    private const double LineHeight = 60;
    private readonly DeskApp _desk;
    private const double NameWidth = 260;
    private readonly StackPanel _pages = new() { Orientation = Orientation.Horizontal };
    private readonly Border _more = new();
    private string[] _drawn = [];

    public NavigationView(DeskApp desk)
    {
        _desk = desk;
        DockPanel.SetDock(_more, Dock.Right);
        (Background, MinHeight) = (Look.Ink, LineHeight);
        Child = new DockPanel { Children = { _more, _pages } };
    }

    public void Draw()
    {
        Visibility = _desk.Navigation.Count == 0 && _desk.More is null ? Visibility.Collapsed : Visibility.Visible;
        var (shown, isOpen) = (_desk.Navigation.Where(a => !a.IsUnderName).ToArray(), _desk.Dialog is MoreScreen);
        string[] signs = [.. shown.Select(a => $"{a.Key} {a.Label} {a.IsCurrent} {a.Count}"), $"{_desk.More?.Label} {isOpen}"];
        if (signs.SequenceEqual(_drawn)) return;
        _drawn = signs;
        _pages.Children.Clear();
        foreach (var action in shown) _pages.Children.Add(Create(action, action.Label, action.IsCurrent));
        _more.Child = _desk.More is { } more ? Create(more, $"{more.Label} {(isOpen ? "▾" : "▴")}", isOpen) : null;
    }

    private Button Create(DeskAction action, string label, bool isOpen)
    {
        var (fill, colour) = isOpen ? (Look.Sheet, Look.Ink) : (Look.Ink, Look.OnDark);
        var name = Look.Text(label, colour: colour, isBold: true);
        (name.TextWrapping, name.TextTrimming, name.MaxWidth) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, NameWidth);
        var words = new StackPanel { Orientation = Orientation.Horizontal, Children = { name } };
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

        var key = Look.Text(Keys.NameOf(action.Key), Look.Tiny, isOpen ? Look.SoftInk : Look.SoftOnDark);
        key.Margin = new Thickness(8, 0, 0, 0);
        words.Children.Add(key);
        var pressed = action.Key;
        var button = Look.Button(words, () => _desk.Press(pressed), fill, colour);
        (button.Margin, button.MinHeight, button.Padding) = (default, LineHeight, new Thickness(Look.Gap * 1.5, 0, Look.Gap * 1.5, 0));
        return button;
    }
}
