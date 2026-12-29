using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace App.Windows.Views;

/// <summary>The colours and sizes of the app. They are those of the browser pages, so both look like one program.</summary>
internal static class Look
{
    public const double Small = 14;
    public const double Normal = 17;
    public const double Title = 22;
    public const double Huge = 40;
    public const double Gap = 10;
    private const double Corner = 8;

    public static readonly FontFamily Family = new("Segoe UI");
    public static readonly Brush Ink = Colour(0x14, 0x20, 0x1D);
    public static readonly Brush SoftInk = Colour(0x52, 0x62, 0x5E);
    public static readonly Brush Ground = Colour(0xE6, 0xEC, 0xEA);
    public static readonly Brush Card = Brushes.White;
    public static readonly Brush Line = Colour(0xCB, 0xD5, 0xD2);
    public static readonly Brush Green = Colour(0x0A, 0x6A, 0x55);
    public static readonly Brush GreenSoft = Colour(0xD8, 0xEB, 0xE5);
    public static readonly Brush Amber = Colour(0xF6, 0xBD, 0x4B);
    public static readonly Brush AmberSoft = Colour(0xFD, 0xEF, 0xCD);
    public static readonly Brush Red = Colour(0xA9, 0x26, 0x1C);
    private static readonly ControlTemplate Flat = CreateFlat();

    /// <summary>Words to read.</summary>
    public static TextBlock Text(string text, double size = Normal, Brush? colour = null, bool isBold = false) => new()
    {
        Text = Clean(text),
        FontSize = size,
        Foreground = colour ?? Ink,
        FontWeight = isBold ? FontWeights.SemiBold : FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>A button. The keyboard never goes to it, because keys work on the parts of the screen.</summary>
    public static Button Button(object content, Action click, Brush? colour = null, Brush? words = null, Brush? edge = null)
    {
        var button = new Button
        {
            Content = content,
            Template = Flat,
            Focusable = false,
            MinHeight = 48,
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(0, 0, Gap, Gap),
            Background = colour ?? Card,
            Foreground = words ?? Ink,
            BorderBrush = edge ?? Line,
            BorderThickness = new Thickness(1),
            FontSize = Normal,
            FontWeight = FontWeights.SemiBold,
        };
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>A white surface.</summary>
    public static Border Surface(UIElement content) => new()
    {
        Child = content,
        Background = Card,
        BorderBrush = Line,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(Corner),
        Padding = new Thickness(Gap),
    };

    /// <summary>
    /// Amounts between Urdu words carry marks that keep their order. The drawing of WPF only knows the older ones, which do the same.
    /// </summary>
    public static string Clean(string text) => text.Replace('\u2066', '\u202A').Replace('\u2067', '\u202B').Replace('\u2068', '\u202A').Replace('\u2069', '\u202C');

    private static SolidColorBrush Colour(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }

    private static ControlTemplate CreateFlat()
    {
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(ContentControl.ContentProperty));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(Corner));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        border.AppendChild(content);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        template.Triggers.Add(Faint(UIElement.IsEnabledProperty, false, 0.45));
        template.Triggers.Add(Faint(System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, true, 0.8));
        template.Seal();
        return template;

        static Trigger Faint(DependencyProperty property, bool value, double opacity)
        {
            var trigger = new Trigger { Property = property, Value = value };
            trigger.Setters.Add(new Setter(UIElement.OpacityProperty, opacity));
            return trigger;
        }
    }
}
