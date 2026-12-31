using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using App.Desk.Parts;
using App.Desk.Payments;
using DeskApp = App.Desk.Desk;

namespace App.Windows.Views;

/// <summary>
/// Draws any screen of the app. What people work in stands in the large column. What belongs to it, such as the order with its total and
/// its buttons, stands beside it.
/// </summary>
internal sealed class ScreenView : Decorator, IDisposable
{
    private const double SideWidth = 388;
    private const double RailWidth = 148;
    private const double PagesWidth = 232;
    private const double CodeWidth = 280;
    private const double PadShare = 2.4;
    private const int LongTitle = 12;
    private readonly DeskApp _desk;
    private readonly DeskScreen _screen;
    private readonly bool _isDialog;
    private readonly Dictionary<Part, PartView> _views = [];
    private readonly TextBlock _title = Look.Text(string.Empty, Look.Title, isBold: true);
    private readonly Button _back;
    private readonly DockPanel _top;
    private readonly FiguresView _figures = new();
    private readonly FactsView _facts = new();
    private readonly FactsView _hints = new();
    private readonly ActionStrip _strip;
    private readonly ActionsView _actions;
    private readonly ActionsView _mainActions;
    private readonly PictureView _picture = new();
    private readonly Grid _body = new();
    private readonly List<Panel> _panels = [];
    private readonly List<ScrollViewer> _scrollers = [];
    private Border? _sheet;
    private Part[] _shown = [];
    private bool? _hadPicture;
    private bool _isBill;
    private bool _hasRail;
    private bool _isWaiting;

    public ScreenView(DeskApp desk, DeskScreen screen, bool isDialog)
    {
        (_desk, _screen, _isDialog) = (desk, screen, isDialog);
        _actions = new ActionsView(() => HasMainBelow ? [.. _screen.Actions.Where(a => !a.IsMain)] : _screen.Actions, desk.Click);
        _mainActions = new ActionsView(() => [.. _screen.Actions.Where(a => a.IsMain)], desk.Click);
        _strip = new ActionStrip(() => _screen.Actions, desk.Click);
        _back = Look.Button(isDialog ? "✕  Esc" : desk.IsRightToLeft ? "→  Esc" : "←  Esc", () => desk.Press(DeskKey.Escape));
        _back.Margin = new Thickness(0, 0, Look.Gap, 0);
        DockPanel.SetDock(_back, isDialog ? Dock.Right : Dock.Left);

        _top = new DockPanel { Margin = new Thickness(0, 0, 0, Look.Gap), Children = { _back, _title } };
        DockPanel.SetDock(_top, Dock.Top);
        Child = _body;
        screen.PropertyChanged += Wait;
        Draw();
        Loaded += (_, _) => TakeKeyboard();
    }

    public void Dispose()
    {
        _screen.PropertyChanged -= Wait;
        foreach (var part in _views.Keys.ToArray()) Forget(part);
    }

    /// <summary>Draws a moment later, and only once if several things changed.</summary>
    private void Wait(object? sender, PropertyChangedEventArgs change)
    {
        if (_isWaiting) return;
        _isWaiting = true;
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
        {
            _isWaiting = false;
            Draw();
            TakeKeyboard();
        });
    }

    /// <summary>What ends the payment stands below the digits. While the order still grows, it stands below the order.</summary>
    private bool HasMainBelow => _isBill && !_hasRail;

    private void Draw()
    {
        _title.Text = Look.Clean(_screen.Title);
        _back.Visibility = _isDialog || (_screen.HasBack && _screen.Actions.All(a => a.Key != DeskKey.Escape)) ? Visibility.Visible : Visibility.Collapsed;
        _isBill = _screen.Parts.Any(p => p is ListPart { Shape: ListShape.Totals }) && !_screen.Parts.Any(p => p is ListPart { Shape: ListShape.Wide });
        _hasRail = _screen.Parts.Any(p => p is ListPart { Shape: ListShape.Rail });
        var facts = _screen.Facts;
        _figures.Draw([.. facts.Where(f => f.Kind == FactKind.Figure)]);
        _hints.Draw([.. facts.Where(f => _isBill && f.Kind == FactKind.Hint)]);
        _facts.Draw([.. facts.Where(f => f.Kind != FactKind.Figure && !(_isBill && f.Kind == FactKind.Hint))]);
        _actions.Draw();
        _mainActions.Draw();
        _strip.Draw();

        // The number of a table is read from far away. A long name would push the lines away.
        _title.FontSize = _isBill && _screen.Title.Length <= LongTitle ? Look.Huge : Look.Title;
        var pages = (_screen as IPictureScreen)?.Picture ?? [];
        _picture.Draw(pages);

        // A part that is hidden now may appear when another one changes, so all of them are followed.
        var parts = _screen.Parts;
        foreach (var part in _views.Keys.Except(parts).ToArray()) Forget(part);
        foreach (var part in parts.Where(p => !_views.ContainsKey(p)))
        {
            _views[part] = Create(part);
            part.PropertyChanged += Wait;
        }

        Part[] shown = [.. parts.Where(p => p.IsShown)];
        if (_hadPicture == pages.Count > 0 && shown.SequenceEqual(_shown)) return;
        (_shown, _hadPicture) = (shown, pages.Count > 0);
        Arrange([.. shown.Select(p => _views[p])], pages.Count > 0);
    }

    private PartView Create(Part part) => part switch
    {
        TextPart { IsSecret: true } secret => new PinView(_desk, secret),
        TextPart { HasPad: true } amount => new PadView(_desk, amount),
        TextPart field => new FieldView(_desk, field),
        ListPart { Shape: ListShape.Plan } plan => new PlanView(_desk, plan),
        ListPart list => new RowsView(_desk, list),
        TablePart table => new TableView(table),
        _ => throw new NotSupportedException($"Nothing draws {part.GetType().Name}."),
    };

    private void Forget(Part part)
    {
        part.PropertyChanged -= Wait;
        if (_views.Remove(part, out var view)) view.Dispose();
    }

    /// <summary>Puts everything in its place.</summary>
    private void Arrange(PartView[] views, bool hasPicture)
    {
        foreach (var scroller in _scrollers) scroller.Content = null;
        foreach (var panel in _panels) panel.Children.Clear();
        if (_sheet is not null) _sheet.Child = null;
        _scrollers.Clear();
        _panels.Clear();
        _body.Children.Clear();
        _body.ColumnDefinitions.Clear();
        if (_isDialog || (views.Length == 0 && !hasPicture))
        {
            var all = Follow(new StackPanel { MaxWidth = 640, Margin = new Thickness(Look.Gap * 1.5) });
            all.Children.Add(_top);
            all.Children.Add(_figures);
            all.Children.Add(_facts);
            foreach (var view in views) all.Children.Add(view);
            all.Children.Add(_actions);
            _body.Children.Add(Scroll(all));
            return;
        }

        if (_screen.HasPages && views.OfType<RowsView>().FirstOrDefault(v => v.IsRail) is { } pages)
        {
            ArrangePage(views, pages, hasPicture);
            return;
        }

        // Tiles and tables need the room. Another list, such as the lines of the order, stands beside them. A table that is still to
        // come keeps its place, so that nothing jumps.
        var large = views.Where(v => v.IsLarge).ToArray();
        var main = large.FirstOrDefault(v => v is TableView or PlanView or RowsView { IsTiled: true } or RowsView { IsWide: true })
            ?? (_isBill || _screen.Parts.OfType<TablePart>().Any() ? null : large.FirstOrDefault());
        _body.ColumnDefinitions.Add(new ColumnDefinition());
        _body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SideWidth) });
        _sheet = new Border { Background = Look.Sheet, Child = ArrangeSide(views, [.. large.Where(v => v != main)], main, hasPicture) };
        Grid.SetColumn(_sheet, 1);
        _body.Children.Add(ArrangeWork(views, main, hasPicture));
        _body.Children.Add(_sheet);
    }

    /// <summary>The names of the pages at the edge, and beside them everything on the open one, from top to bottom.</summary>
    private void ArrangePage(PartView[] views, RowsView pages, bool hasPicture)
    {
        _body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(PagesWidth) });
        _body.ColumnDefinitions.Add(new ColumnDefinition());
        _body.Children.Add(Scroll(pages));
        var page = Follow(new StackPanel { Margin = new Thickness(Look.Gap * 2), Children = { _top, _figures } });
        if (hasPicture)
        {
            // The code stands beside the steps that speak about it.
            var both = Follow(new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(CodeWidth) }, new ColumnDefinition() } });
            both.Children.Add(_picture);
            var steps = Follow(new StackPanel { Margin = new Thickness(Look.Gap * 1.5, 0, 0, 0), Children = { _facts } });
            Grid.SetColumn(steps, 1);
            both.Children.Add(steps);
            page.Children.Add(both);
        }
        else
        {
            page.Children.Add(_facts);
        }

        foreach (var view in views.Where(v => v != pages)) page.Children.Add(view);
        page.Children.Add(_actions);
        var all = Scroll(page);
        Grid.SetColumn(all, 1);
        _body.Children.Add(all);
    }

    /// <summary>What people work with, in the large column.</summary>
    private DockPanel ArrangeWork(PartView[] views, PartView? main, bool hasPicture)
    {
        // A drawing has its own names above it, and goes to the edge.
        var isPlan = main is PlanView;
        var work = Follow(new DockPanel { Margin = new Thickness(isPlan ? 0 : _isBill ? Look.Gap : Look.Gap * 1.5) });
        if (!isPlan && !_isBill) work.Children.Add(_top);
        DockPanel.SetDock(_figures, Dock.Top);
        work.Children.Add(_figures);
        if (HasMainBelow)
        {
            DockPanel.SetDock(_mainActions, Dock.Bottom);
            work.Children.Add(_mainActions);
        }

        var pad = views.OfType<PadView>().FirstOrDefault();
        var few = isPlan ? null : ArrangeFew(views);
        if (few is not null && (main is not null || hasPicture || pad is not null))
        {
            DockPanel.SetDock(few, Dock.Top);
            work.Children.Add(few);
        }

        if (pad is not null) work.Children.Add(ArrangePad(pad, views.OfType<RowsView>().FirstOrDefault(v => v.IsNotes)));
        else if (main is not null) work.Children.Add(main is TableView or PlanView ? main : Scroll(main));
        else if (hasPicture) work.Children.Add(_picture);
        else if (few is not null) work.Children.Add(Scroll(few));
        if (views.OfType<RowsView>().FirstOrDefault(v => v.IsRail) is not { } rail) return work;

        // The groups of items stand at the edge.
        var edge = Scroll(rail);
        var both = Follow(new DockPanel());
        edge.Width = RailWidth;
        DockPanel.SetDock(edge, Dock.Left);
        both.Children.Add(edge);
        both.Children.Add(work);
        return both;
    }

    /// <summary>What belongs to it, such as the order with its total and its buttons.</summary>
    private DockPanel ArrangeSide(PartView[] views, PartView[] lists, PartView? main, bool hasPicture)
    {
        var side = Follow(new DockPanel { Margin = new Thickness(Look.Gap * 1.5) });
        if (_isBill)
        {
            // What the order is called stands above its lines.
            var head = Follow(new StackPanel { Margin = new Thickness(0, 0, 0, Look.Gap), Children = { _top, _hints } });
            DockPanel.SetDock(head, Dock.Top);
            side.Children.Add(head);
        }

        var end = Follow(new StackPanel());
        if (main is PlanView) end.Children.Add(ArrangeFew(views));
        end.Children.Add(_facts);
        end.Children.Add(_actions);
        if (views.OfType<RowsView>().FirstOrDefault(v => v.IsTotals) is { } totals) end.Children.Add(totals);

        // Lists need the room more than a code that a tablet reads.
        if (hasPicture && main is not null) end.Children.Add(_picture);
        DockPanel.SetDock(end, lists.Length > 0 ? Dock.Bottom : Dock.Top);
        side.Children.Add(end);
        var all = Follow(new StackPanel());
        foreach (var view in lists)
        {
            if (view is RowsView rows) (rows.IsHeaded, rows.Below) = (!_isBill, _screen.Actions.Any(a => a.IsForRow) ? _strip : null);
            all.Children.Add(view);
        }

        side.Children.Add(Scroll(all));
        return side;
    }

    /// <summary>What needs no room of its own, such as fields and tabs.</summary>
    private StackPanel ArrangeFew(PartView[] views)
    {
        var few = Follow(new StackPanel());
        foreach (var view in views.Where(v => !v.IsLarge && v is not (PadView or RowsView { IsRail: true } or RowsView { IsNotes: true } or RowsView { IsTotals: true }))) few.Children.Add(view);
        return few;
    }

    /// <summary>The digits, and the banknotes beside them.</summary>
    private Grid ArrangePad(PadView pad, RowsView? notes)
    {
        var both = Follow(new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(PadShare, GridUnitType.Star) }, new ColumnDefinition() } });
        both.Children.Add(pad);
        if (notes is null) return both;
        Grid.SetColumn(notes, 1);
        both.Children.Add(notes);
        return both;
    }

    private T Follow<T>(T panel)
        where T : Panel
    {
        _panels.Add(panel);
        return panel;
    }

    private ScrollViewer Scroll(UIElement content)
    {
        var scroller = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, PanningMode = PanningMode.VerticalOnly };
        _scrollers.Add(scroller);
        return scroller;
    }

    /// <summary>Letters go into the active field. All other keys come to the window by themselves.</summary>
    public void TakeKeyboard()
    {
        if (!IsLoaded || !IsEnabled) return;
        if (_screen.Active is { } active && _views.TryGetValue(active, out var view) && view.TakeKeyboard()) return;
        Window.GetWindow(this)?.Focus();
    }
}
