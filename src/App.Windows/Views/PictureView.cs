using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using App.Printing;

namespace App.Windows.Views;

/// <summary>Shows what is printed, dot by dot as on the paper.</summary>
internal sealed class PictureView : ScrollViewer
{
    private const double Widest = 420;
    private const double DotsPerInch = 96;
    private readonly StackPanel _pages = new() { MaxWidth = Widest };
    private IReadOnlyList<DotImage>? _drawn;

    public PictureView()
    {
        (VerticalScrollBarVisibility, Focusable, Content) = (ScrollBarVisibility.Auto, false, _pages);
    }

    public void Draw(IReadOnlyList<DotImage> pages)
    {
        if (ReferenceEquals(pages, _drawn)) return;
        _drawn = pages;
        _pages.Children.Clear();
        foreach (var page in pages)
        {
            // Never mirrored, although everything around it is in Urdu.
            var image = new Image { Source = CreateSource(page), Stretch = Stretch.Uniform, FlowDirection = FlowDirection.LeftToRight };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            _pages.Children.Add(new Border { Child = image, Background = Look.Card, BorderBrush = Look.Line, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, Look.Gap) });
        }
    }

    private static BitmapSource CreateSource(DotImage page)
    {
        // On paper, a set bit is black. On the screen, it is white.
        var dots = page.Rows(0, page.Height).ToArray();
        for (var i = 0; i < dots.Length; i++) dots[i] = (byte)~dots[i];
        var source = BitmapSource.Create(page.Width, page.Height, DotsPerInch, DotsPerInch, PixelFormats.BlackWhite, null, dots, page.BytesInRow);
        source.Freeze();
        return source;
    }
}
