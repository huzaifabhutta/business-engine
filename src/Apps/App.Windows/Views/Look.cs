using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using App.Desk.Parts;
using App.Screens;
using Engine.Contracts.Catalog;

namespace App.Windows.Views;

/// <summary>The colours and sizes of the app. They come from the browser pages, so both look like one program, and no value stands here.</summary>
internal static class Look
{
    public static readonly double Tiny = Size("text-tiny");
    public static readonly double Small = Size("text-small");
    public static readonly double Normal = Size("text");
    public static readonly double Title = Size("text-title");
    public static readonly double Huge = Size("text-huge");
    public static readonly double Gap = Size("gap");
    public static readonly double Press = Size("press");
    public static readonly double Focus = Size("focus");

    public static readonly FontWeight Medium = FontWeights.Medium;
    public static readonly FontWeight Bold = FontWeights.Bold;
    public static readonly Brush Ink = Brush("ink");
    public static readonly Brush SoftInk = Brush("soft-ink");
    public static readonly Brush InkOnFixture = Brush("ink-2");
    public static readonly Brush OnDark = Brush("on-dark");
    public static readonly Brush SoftOnDark = Brush("soft-on-dark");
    public static readonly Brush Floor = Brush("floor");
    public static readonly Brush Sheet = Brush("sheet");
    public static readonly Brush Under = Brush("under");
    public static readonly Brush Fixture = Brush("fixture");
    public static readonly Brush Edge = Brush("edge");
    public static readonly Brush Veil = Brush("veil");
    public static readonly Brush Shade = Brush("shade");
    public static readonly Brush Pay = Brush("pay");
    public static readonly Brush Ready = Brush("ready");
    public static readonly Brush Late = Brush("late");
    public static readonly Brush Wait = Brush("wait");
    public static readonly Brush WaitSoft = Brush("wait-soft");

    /// <summary>The colours of groups, each with the colour of the words on it.</summary>
    public static readonly IReadOnlyDictionary<GroupColor, (Brush Fill, Brush Words)> Groups = new Dictionary<GroupColor, (Brush, Brush)>
    {
        [GroupColor.Red] = (Brush("group-red"), OnDark),
        [GroupColor.Gray] = (Brush("group-gray"), OnDark),
        [GroupColor.Yellow] = (Brush("group-yellow"), Ink),
        [GroupColor.Green] = (Brush("group-green"), OnDark),
        [GroupColor.Teal] = (Brush("group-teal"), OnDark),
        [GroupColor.Pink] = (Brush("group-pink"), OnDark),
    };

    /// <summary>The colours of the banknotes. Those of coins have none.</summary>
    public static readonly IReadOnlyDictionary<decimal, Brush> Notes = new Dictionary<decimal, Brush>
    {
        [5_000] = Brush("note-5000"),
        [1_000] = Brush("note-1000"),
        [500] = Brush("note-500"),
        [100] = Brush("note-100"),
        [50] = Brush("note-50"),
        [20] = Brush("note-20"),
        [10] = Brush("note-10"),
    };

    /// <summary>The fonts are inside the program. Letters that the first one does not have come from the next.</summary>
    public static readonly FontFamily Family = new(new Uri("pack://application:,,,/"), "./Fonts/#Archivo, ./Fonts/#Noto Nastaliq Urdu, Segoe UI");
    private static readonly Dictionary<double, ControlTemplate> Flat = [];

    /// <summary>Words to read.</summary>
    public static TextBlock Text(string text, double? size = null, Brush? colour = null, bool isBold = false) => new()
    {
        Text = Clean(text),
        FontSize = size ?? Normal,
        Foreground = colour ?? Ink,
        FontWeight = isBold ? Bold : Medium,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>A button. The keyboard never goes to it, because keys work on the parts of the screen.</summary>
    public static Button Button(object content, Action click, Brush? colour = null, Brush? words = null, Brush? edge = null, double edgeWidth = 0, double radius = 0)
    {
        if (!Flat.TryGetValue(radius, out var template)) Flat[radius] = template = CreateFlat(radius);
        var button = new Button
        {
            Content = content,
            Template = template,
            Focusable = false,
            MinHeight = Press,
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(0, 0, 2, 2),
            Background = colour ?? Sheet,
            Foreground = words ?? Ink,
            BorderBrush = edge ?? Edge,
            BorderThickness = new Thickness(edgeWidth),
            FontSize = Normal,
            FontWeight = Bold,
        };
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>The colours of a state, and of the words on it.</summary>
    public static (Brush Fill, Brush Words) Tone(RowTone tone) => tone switch
    {
        RowTone.Busy => (Ink, OnDark),
        RowTone.Ready => (Ready, OnDark),
        RowTone.Late => (Late, OnDark),
        RowTone.Due => (Wait, Ink),
        _ => (Sheet, Ink),
    };

    /// <summary>A few words that stand out. Without a state they wait for somebody.</summary>
    public static Border Badge(string words, RowTone tone = RowTone.None)
    {
        var (fill, colour) = tone == RowTone.Paid ? (Pay, OnDark) : Tone(tone is RowTone.Ready or RowTone.Late ? tone : RowTone.Due);
        return new Border
        {
            Child = Text(words, Tiny, colour, isBold: true),
            Background = fill,
            Padding = new Thickness(6, 1, 6, 1),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    /// <summary>A white surface.</summary>
    public static Border Surface(UIElement content) => new()
    {
        Child = content,
        Background = Sheet,
        BorderBrush = Edge,
        Padding = new Thickness(Gap),
    };

    /// <summary>
    /// Amounts between Urdu words carry marks that keep their order. The drawing of WPF only knows the older ones, which do the same.
    /// </summary>
    public static string Clean(string text) => text.Replace('\u2066', '\u202A').Replace('\u2067', '\u202B').Replace('\u2068', '\u202A').Replace('\u2069', '\u202C');

    private static double Size(string name) => ScreenLook.Size(name);

    private static SolidColorBrush Brush(string name)
    {
        var colour = ScreenLook.Colour(name);
        var brush = new SolidColorBrush(Color.FromArgb(colour.Cover, colour.Red, colour.Green, colour.Blue));
        brush.Freeze();
        return brush;
    }

    private static ControlTemplate CreateFlat(double radius)
    {
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(ContentControl.ContentProperty));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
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
