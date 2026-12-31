using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using App.Desk;
using App.Desk.Parts;
using App.Updates;
using App.Windows.Views;
using DeskApp = App.Desk.Desk;

namespace App.Windows;

/// <summary>The only window. It draws what <see cref="DeskApp"/> says, and gives it every key.</summary>
internal sealed class MainWindow : Window
{
    private const double MoreWidth = 380;
    private static readonly TimeSpan MessageTime = TimeSpan.FromSeconds(6);
    private readonly DeskApp _desk;
    private readonly Func<Task> _end;
    private readonly NavigationView _navigation;
    private readonly TextBlock _trouble = Look.Text(string.Empty, colour: Look.OnDark, isBold: true);
    private readonly Border _troubleLine;
    private readonly FactsView _warnings = new() { Margin = new Thickness(Look.Gap, Look.Gap, Look.Gap, 0) };
    private readonly ActionsView _guests;
    private readonly Border _guestLine;
    private readonly TextBlock _message = Look.Text(string.Empty, colour: Look.OnDark, isBold: true);
    private readonly Border _messageLine;
    private readonly EnvironmentView _environment;
    private readonly Border _screenPlace = new();
    private readonly Grid _dialogPlace = new() { Background = Look.Veil, Visibility = Visibility.Collapsed };
    private readonly DispatcherTimer _messageTimer = new() { Interval = MessageTime };
    private (DeskScreen Screen, ScreenView View)? _screen;
    private (DeskScreen Screen, ScreenView View)? _dialog;
    private bool _isRightToLeft;
    private bool _isEnding;
    private bool _mayClose;

    public MainWindow(DeskApp desk, Func<Task> end)
    {
        (_desk, _end) = (desk, end);
        (Title, Width, Height, MinWidth, MinHeight) = (ThisProgram.Product, 1280, 800, 960, 600);
        (WindowState, Background, Focusable) = (WindowState.Maximized, Look.Floor, true);
        (FontFamily, FontSize, Foreground, UseLayoutRounding) = (Look.Family, Look.Normal, Look.Ink, true);
        FontWeight = Look.Medium;
        FocusVisualStyle = null;

        _navigation = new NavigationView(desk);
        _troubleLine = new Border { Background = Look.Late, Padding = new Thickness(Look.Gap), Child = _trouble };
        _guests = new ActionsView(() => desk.Guests is { } waiting ? [waiting] : [], a => desk.Press(a.Key)) { HorizontalAlignment = HorizontalAlignment.Center };
        _guestLine = new Border { Background = Look.Wait, Padding = new Thickness(6), Child = _guests, Visibility = Visibility.Collapsed };
        _environment = new EnvironmentView(() => desk.Environment, () => desk.Press(DeskKey.ControlT));
        _messageLine = new Border { Padding = new Thickness(Look.Gap * 1.5), Child = _message, Visibility = Visibility.Collapsed };
        foreach (var line in new UIElement[] { _environment, _troubleLine, _guestLine, _warnings }) DockPanel.SetDock(line, Dock.Top);
        foreach (var line in new UIElement[] { _navigation, _messageLine }) DockPanel.SetDock(line, Dock.Bottom);
        var middle = new Grid { Children = { _screenPlace, _dialogPlace } };
        Content = new DockPanel { Children = { _environment, _troubleLine, _guestLine, _warnings, _navigation, _messageLine, middle } };

        _messageTimer.Tick += (_, _) => HideMessage();
        _messageLine.MouseLeftButtonUp += (_, _) => HideMessage();
        _dialogPlace.MouseLeftButtonUp += (_, e) =>
        {
            // This list closes when somebody presses beside it. A question stays, because it needs an answer.
            if (ReferenceEquals(e.OriginalSource, _dialogPlace) && desk.Dialog is MoreScreen) desk.Press(DeskKey.Escape);
        };
        desk.PropertyChanged += Change;
        Draw();
    }

    /// <summary>Brings the window to the front, also if it was hidden.</summary>
    public void Bring()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Maximized;
        Activate();
    }

    /// <summary>Windows itself ends, so nobody is asked. The records survive that as they survive a power cut.</summary>
    public void EndAtOnce() => _mayClose = true;

    /// <inheritdoc/>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        // Windows calls F10 a key of its own, because other programs use it to reach their commands.
        var pressed = e.Key == Key.System ? e.SystemKey : e.Key;
        if (_isEnding || Keys.Find(pressed, e.KeyboardDevice.Modifiers) is not { } key) return;

        // A finger that rests on Enter or F5 does it once. In a field, Space and Delete go on as everywhere in Windows.
        e.Handled = e.IsRepeat && !Keys.GoesOn(key) ? key is not (DeskKey.Space or DeskKey.Delete) : _desk.Press(key);
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_isEnding || e.Key != Key.Back) return;
        _desk.Erase();
        e.Handled = true;
    }

    /// <summary>Letters that no field took. A list may stand above a field, and a PIN has no field of Windows.</summary>
    /// <param name="e">The letters.</param>
    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        base.OnTextInput(e);
        if (_isEnding || e.Handled || e.Text.Length == 0 || e.Text.Any(char.IsControl)) return;
        _desk.Type(e.Text);
        e.Handled = true;
    }

    /// <inheritdoc/>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_mayClose) return;
        e.Cancel = true;

        // A window cannot be closed while it is closing, so the end comes a moment later.
        if (!_isEnding) _desk.Leave(() => _ = Dispatcher.BeginInvoke(EndAsync));
    }

    private async Task EndAsync()
    {
        if (_isEnding) return;
        (_isEnding, IsEnabled) = (true, false);
        try
        {
            await _end().ConfigureAwait(true);
        }
        finally
        {
            _mayClose = true;
            Close();
        }
    }

    private void Change(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(DeskApp.Message)) ShowMessage(_desk.Message);
        else Draw();
    }

    private void Draw()
    {
        if (_isRightToLeft != _desk.IsRightToLeft)
        {
            _isRightToLeft = _desk.IsRightToLeft;
            FlowDirection = _isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        }

        _navigation.Draw();
        _trouble.Text = _desk.Trouble ?? string.Empty;
        _troubleLine.Visibility = _desk.Trouble is null ? Visibility.Collapsed : Visibility.Visible;
        _warnings.Draw(_desk.Warnings);
        _environment.Draw();
        _guests.Draw();
        _guestLine.Visibility = _desk.Guests is null ? Visibility.Collapsed : Visibility.Visible;
        if (_screen?.Screen != _desk.Screen)
        {
            _screen?.View.Dispose();
            _screen = (_desk.Screen, new ScreenView(_desk, _desk.Screen, isDialog: false));
            _screenPlace.Child = _screen.Value.View;
        }

        // What stands behind a question cannot be touched.
        _screenPlace.IsEnabled = _desk.Dialog is null;
        if (_dialog?.Screen == _desk.Dialog) return;
        _dialog?.View.Dispose();
        _dialogPlace.Children.Clear();
        _dialog = _desk.Dialog is { } dialog ? (dialog, new ScreenView(_desk, dialog, isDialog: true)) : null;
        _dialogPlace.Visibility = _dialog is null ? Visibility.Collapsed : Visibility.Visible;
        if (_dialog is { } open)
        {
            var card = Look.Surface(open.View);
            (card.Width, card.Margin, card.VerticalAlignment, card.HorizontalAlignment) = open.Screen is MoreScreen
                ? (MoreWidth, new Thickness(), VerticalAlignment.Bottom, HorizontalAlignment.Right)
                : (640, new Thickness(20), VerticalAlignment.Center, HorizontalAlignment.Center);
            _dialogPlace.Children.Add(card);
        }
        else
        {
            _screen.Value.View.TakeKeyboard();
        }
    }

    private void ShowMessage(DeskMessage? message)
    {
        HideMessage();
        if (message is null) return;
        _message.Text = Look.Clean(message.Text);
        _messageLine.Background = message.IsBad ? Look.Late : Look.Ink;
        _messageLine.Visibility = Visibility.Visible;
        _messageTimer.Start();
    }

    private void HideMessage()
    {
        _messageTimer.Stop();
        _messageLine.Visibility = Visibility.Collapsed;
    }
}
