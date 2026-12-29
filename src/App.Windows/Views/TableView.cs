using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using App.Desk.Parts;

namespace App.Windows.Views;

/// <summary>A report. Only the rows that can be seen are drawn, so a long one is as quick as a short one.</summary>
internal sealed class TableView : PartView
{
    private const double Widest = 420;
    private const double CellEdge = 28;
    private const int Probes = 8;
    private readonly TablePart _part;
    private readonly ListView _rows = new() { Focusable = false, BorderThickness = new Thickness(0), FontSize = Look.Normal, SelectionMode = SelectionMode.Single };
    private object? _drawn;

    public TableView(TablePart part) : base(part)
    {
        _part = part;
        var style = new Style(typeof(ListViewItem));
        style.Setters.Add(new Setter(UIElement.FocusableProperty, false));
        style.Setters.Add(new Setter(UIElement.IsHitTestVisibleProperty, false));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 34.0));
        _rows.ItemContainerStyle = style;
        Child = Look.Surface(_rows);
        Draw();
    }

    public override bool IsLarge => true;

    protected override void Draw()
    {
        if (!ReferenceEquals(_drawn, _part.Rows))
        {
            _drawn = _part.Rows;
            _rows.View = CreateColumns();
            string[][] rows = [.. _part.Rows.Select(r => r.ToArray())];
            _rows.ItemsSource = _part.Totals.Count > 0 ? [.. rows, [.. _part.Totals]] : rows;
        }

        if (_part.Rows.Count == 0) return;
        _rows.SelectedIndex = _part.IsActive ? _part.Index : -1;

        // The total stands below the last row, so it is shown together with it.
        _rows.ScrollIntoView(_rows.Items[_part.Index == _part.Rows.Count - 1 ? _rows.Items.Count - 1 : _part.Index]);
    }

    private GridView CreateColumns()
    {
        var view = new GridView { AllowsColumnReorder = false };
        for (var i = 0; i < _part.Columns.Count; i++)
        {
            var (title, isNumber) = _part.Columns[i];
            var cell = new FrameworkElementFactory(typeof(TextBlock));
            cell.SetBinding(TextBlock.TextProperty, new Binding($"[{i}]") { Mode = BindingMode.OneTime, Converter = CleanText.Instance });
            cell.SetValue(TextBlock.TextAlignmentProperty, isNumber ? TextAlignment.Right : TextAlignment.Left);
            cell.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            view.Columns.Add(new GridViewColumn { Header = Look.Text(title, Look.Small, isBold: true), CellTemplate = new DataTemplate { VisualTree = cell }, Width = FindWidth(title, i) });
        }

        return view;
    }

    /// <summary>
    /// The room for the longest words. A column that finds its width by itself only looks at the first rows, and would cut off a larger
    /// amount further down.
    /// </summary>
    private double FindWidth(string title, int column)
    {
        var probe = new TextBlock { FontFamily = Look.Family, FontSize = Look.Normal, FontWeight = FontWeights.SemiBold };
        var widest = 0.0;
        foreach (var text in _part.Rows.Append(_part.Totals).Where(r => r.Count > column).Select(r => r[column]).Append(title).OrderByDescending(t => t.Length).Take(Probes))
        {
            probe.Text = Look.Clean(text);
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            widest = Math.Max(widest, probe.DesiredSize.Width);
        }

        return Math.Min(widest, Widest) + CellEdge;
    }

    /// <summary>Changes the marks that keep the order of amounts, as <see cref="Look.Clean"/> does.</summary>
    private sealed class CleanText : IValueConverter
    {
        public static CleanText Instance { get; } = new();

        public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => value is string text ? Look.Clean(text) : value;

        public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
    }
}
