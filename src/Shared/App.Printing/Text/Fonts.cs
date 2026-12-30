using System.Collections.Concurrent;
using SkiaSharp;

namespace App.Printing.Text;

/// <summary>The fonts inside this library. They are read once.</summary>
internal static class Fonts
{
    private static readonly ConcurrentDictionary<(bool IsUrdu, bool IsBold), Lazy<SKTypeface>> Loaded = new();

    public static SKTypeface Find(bool isUrdu, bool isBold) => Loaded.GetOrAdd((isUrdu, isBold), Load).Value;

    private static Lazy<SKTypeface> Load((bool IsUrdu, bool IsBold) font) => new(() =>
    {
        var name = $"Fonts/{(font.IsUrdu ? "NotoNaskhArabic" : "NotoSans")}-{(font.IsBold ? "Bold" : "Regular")}.ttf";
        using var file = typeof(Fonts).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"{name} is missing.");
        return SKTypeface.FromStream(file) ?? throw new InvalidOperationException($"{name} is no font.");
    });
}
