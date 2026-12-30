using System.Text.RegularExpressions;
using Architecture.Tests;
using Engine.Contracts.Catalog;

namespace App.Screens.Tests;

/// <summary>Colours and sizes are written down once, for the browser and for Windows.</summary>
public sealed partial class LookValueTests
{
    private static readonly string[] Styles = [.. PageFiles.All.Where(f => f.EndsWith(".css", StringComparison.Ordinal) && f != "shared/look.css")];

    [Fact]
    public void No_other_style_sheet_has_a_colour_or_a_font_of_its_own() => Assert.All(Styles, file =>
    {
        var text = Remark().Replace(ReadPage(file), string.Empty);
        Assert.False(Colour().IsMatch(text), $"{file}: {Colour().Match(text).Value}");
        Assert.DoesNotContain("@font-face", text, StringComparison.Ordinal);
        Assert.All(FontFamily().Matches(text), m => Assert.Matches(@"^inherit$|var\(--(letters|typed)\)", m.Groups[1].Value));
    });

    [Fact]
    public void Pages_scripts_and_the_icon_use_only_colours_of_the_look()
    {
        var known = ScreenLook.Values.Values.Select(v => v.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
        foreach (var file in PageFiles.All.Where(f => f.EndsWith(".js", StringComparison.Ordinal) || f.EndsWith(".html", StringComparison.Ordinal) || f.EndsWith(".svg", StringComparison.Ordinal)))
            Assert.All(HexColour().Matches(ReadPage(file)), m => Assert.True(known.Contains(m.Groups[1].Value.ToLowerInvariant()), $"{file}: {m.Value}"));
    }

    [Fact]
    public void Every_name_that_a_style_sheet_uses_is_in_the_look_and_none_is_there_for_nothing()
    {
        var used = Styles.SelectMany(f => Used().Matches(ReadPage(f))).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        var own = Styles.SelectMany(f => Defined().Matches(ReadPage(f))).Select(m => m.Groups[1].Value);
        Assert.Empty(used.Except(ScreenLook.Values.Keys).Except(own));
        Assert.Empty(ScreenLook.Values.Keys.Except(used).Except(NamesInWindows()));
    }

    [Fact]
    public void The_windows_app_takes_every_colour_from_the_same_file()
    {
        foreach (var file in Repository.Files("src/Apps/App.Windows", "*.cs").Where(f => !f.Contains("/obj/", StringComparison.Ordinal)))
        {
            var text = File.ReadAllText(file);
            Assert.False(WindowsColour().IsMatch(text), $"{Path.GetFileName(file)}: {WindowsColour().Match(text).Value}");
        }

        var names = NamesInWindows();
        Assert.True(names.Length > 8);
        Assert.Empty(names.Except(ScreenLook.Values.Keys));
    }

    [Fact]
    public void A_name_that_does_not_exist_is_refused_with_its_name()
    {
        Assert.Contains("--no-such", Assert.Throws<ArgumentException>(() => ScreenLook.Colour("no-such")).Message, StringComparison.Ordinal);
        Assert.Contains("--gap", Assert.Throws<ArgumentException>(() => ScreenLook.Colour("gap")).Message, StringComparison.Ordinal);
        Assert.Contains("--ink", Assert.Throws<ArgumentException>(() => ScreenLook.Size("ink")).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Words_can_be_read_on_every_colour_of_a_group()
    {
        var colours = Enum.GetNames<GroupColor>();
        Assert.Equal(colours.Select(c => $"group-{c.ToLowerInvariant()}").Order(StringComparer.Ordinal), ScreenLook.Values.Keys.Where(k => k.StartsWith("group-", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        Assert.All(colours, c => Assert.True(Contrast($"group-{c.ToLowerInvariant()}", c == "Yellow" ? "ink" : "on-dark") >= 4.5, c));

        static double Contrast(string one, string other)
        {
            var (a, b) = (LightOf(one), LightOf(other));
            return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
        }

        // As the accessibility guidelines count it.
        static double LightOf(string name)
        {
            var (red, green, blue, _) = ScreenLook.Colour(name);
            return (0.2126 * Part(red)) + (0.7152 * Part(green)) + (0.0722 * Part(blue));
        }

        static double Part(byte value) => value / 255.0 is var part && part <= 0.04045 ? part / 12.92 : Math.Pow((part + 0.055) / 1.055, 2.4);
    }

    [Fact]
    public void Colours_and_sizes_are_read_as_they_are_written()
    {
        Assert.Equal((0x19, 0x1A, 0x1A, 0xFF), ScreenLook.Colour("ink"));
        Assert.Equal((0x19, 0x1A, 0x1A, 0x99), ScreenLook.Colour("veil"));
        Assert.Equal(12, ScreenLook.Size("gap"));
    }

    private static string ReadPage(string file) => PageFiles.ReadText(file);

    private static string[] NamesInWindows() =>
        [.. NameInWindows().Matches(Repository.Read("src/Apps/App.Windows/Views/Look.cs")).Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal)];

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Remark();

    [GeneratedRegex(@"#[0-9a-f]{3,8}\b(?=[^{}]*[;}])|\b(?:rgba?|hsla?|oklch|color-mix)\(|(?<=[:\s])(?:white|black|red|green|blue|gr[ae]y|orange|yellow)(?=[\s;}])", RegexOptions.IgnoreCase)]
    private static partial Regex Colour();

    [GeneratedRegex(@"[""'](#[0-9a-f]{3,8})[""']", RegexOptions.IgnoreCase)]
    private static partial Regex HexColour();

    [GeneratedRegex(@"font(?:-family)?:\s*([^;}]+)")]
    private static partial Regex FontFamily();

    [GeneratedRegex(@"--([a-z0-9-]+):")]
    private static partial Regex Defined();

    [GeneratedRegex(@"var\(--([a-z0-9-]+)")]
    private static partial Regex Used();

    [GeneratedRegex(@"\bColors?\.(?!FromArgb\(colour)\w+|Brushes\.(?!Transparent)\w+|\bBrushConverter\b")]
    private static partial Regex WindowsColour();

    [GeneratedRegex(@"(?:Brush|Size)\(""([a-z0-9-]+)""\)")]
    private static partial Regex NameInWindows();
}
