using Microsoft.Playwright;


namespace App.Screens.Tests;

/// <summary>Measures in the browser whether people can read a page and hit its buttons.</summary>
internal static class Readable
{
    /// <summary>The usual limits: 4.5 to 1 for text, 3 to 1 for large text, 44 pixels for whatever is pressed, room for its words, no word broken in two, and nothing out of sight in navigation and payment. What is switched off may be paler.</summary>
    private const string Measure =
        """
        () => {
          const parse = text => { const [r, g, b, a = 1] = text.match(/[\d.]+/g).map(Number); return [r, g, b, a]; };
          const over = ([r, g, b, a], under) => [r, g, b].map((part, i) => part * a + under[i] * (1 - a));
          const light = rgb => rgb.map(part => part / 255).map(p => p <= 0.03928 ? p / 12.92 : ((p + 0.055) / 1.055) ** 2.4)
            .reduce((sum, p, i) => sum + p * [0.2126, 0.7152, 0.0722][i], 0);
          const behind = element => {
            const all = [];
            for (let e = element; e; e = e.parentElement) {
              const color = parse(getComputedStyle(e).backgroundColor);
              all.push(color);
              if (color[3] === 1) break;
              if (e.matches("dialog, [popover]")) break;
            }
            return all.reverse().reduce((under, color) => over(color, under), [255, 255, 255]);
          };
          const top = [...document.querySelectorAll("dialog[open]")].pop() ?? document.body;
          const isSeen = e => e.checkVisibility({ opacityProperty: true, visibilityProperty: true }) && e.getBoundingClientRect().width > 0;
          const name = e => `${e.tagName.toLowerCase()}.${e.className} "${(e.innerText || e.getAttribute("aria-label") || "").slice(0, 40)}"`;
          const found = [];
          const texts = document.createTreeWalker(top, NodeFilter.SHOW_TEXT);
          while (texts.nextNode()) {
            const e = texts.currentNode.parentElement;
            if (!texts.currentNode.data.trim() || !isSeen(e) || e.closest(":disabled, option, svg, .receipt, label:has(:disabled)")) continue;
            const style = getComputedStyle(e);
            let faint = 1;
            for (let p = e; p; p = p.parentElement) faint *= Number(getComputedStyle(p).opacity);
            const back = behind(e);
            const color = parse(style.color);
            const [a, b] = [light(over([...color.slice(0, 3), color[3] * faint], back)), light(back)];
            const ratio = (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);
            const size = parseFloat(style.fontSize);
            const isLarge = size >= 24 || (size >= 18.66 && Number(style.fontWeight) >= 700);
            if (ratio < (isLarge ? 3 : 4.5)) found.push(`${ratio.toFixed(2)} to 1: ${name(e)}`);

            // Very long words and numbers may be broken.
            for (const word of texts.currentNode.data.matchAll(/\p{L}{2,16}/gu)) {
              const range = document.createRange();
              range.setStart(texts.currentNode, word.index);
              range.setEnd(texts.currentNode, word.index + word[0].length);
              if (new Set([...range.getClientRects()].map(r => Math.round(r.top))).size > 1) found.push(`"${word[0]}" is broken in two: ${name(e)}`);
            }
          }
          for (const e of top.querySelectorAll("button, a[href], select, summary, input:not([type=radio], [type=checkbox], [type=file])")) {
            const { height, width } = e.getBoundingClientRect();
            if (isSeen(e) && (height < 43.5 || width < 43.5)) found.push(`${width.toFixed()} by ${height.toFixed()} pixels: ${name(e)}`);

            // Two pixels, because the tails of Urdu letters may touch the edge.
            if (isSeen(e) && e.matches("button, a") && (e.scrollHeight > e.clientHeight + 2 || e.scrollWidth > e.clientWidth + 2)) found.push(`The words do not fit: ${name(e)}`);
          }

          // Nobody looks for an entry or an amount that is out of sight. A strip of categories may be moved, as it is cut visibly.
          for (const e of top.querySelectorAll("header nav, .notes, .basket-head, .pay-foot")) {
            if (isSeen(e) && (e.scrollHeight > e.clientHeight + 2 || e.scrollWidth > e.clientWidth + 2)) found.push(`Part of it is out of sight: ${name(e)}`);
          }

          // The parts of a page stand beside or below each other.
          const parts = [...top.querySelectorAll(".page > *")].filter(e => isSeen(e) && !["fixed", "absolute", "sticky"].includes(getComputedStyle(e).position));
          for (const [i, one] of parts.entries()) for (const other of parts.slice(i + 1)) {
            const [a, b] = [one.getBoundingClientRect(), other.getBoundingClientRect()];
            const [across, down] = [Math.min(a.right, b.right) - Math.max(a.left, b.left), Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top)];
            if (across > 2 && down > 2) found.push(`${name(one)} and ${name(other)} cover each other by ${down.toFixed()} pixels`);
          }
          return [...new Set(found)];
        }
        """;

    /// <summary>A phone, an upright tablet, a tablet on its side and the screen of a counter.</summary>
    private static readonly (int Width, int Height)[] Devices = [(390, 844), (768, 1024), (1024, 768), (1366, 768)];

    /// <summary>Measures a page of the staff that is open in English, in both languages.</summary>
    /// <param name="tablet">The browser.</param>
    /// <param name="page">How the page is called if something is wrong.</param>
    /// <param name="picture">The beginning of the names of pictures in Urdu, one for each width, or null.</param>
    public static async Task CheckBothAsync(Tablet tablet, string page, string? picture = null)
    {
        await CheckAsync(tablet, page);
        await tablet.ChangeLanguageAsync("اردو");
        await Assertions.Expect(tablet.Page.Locator("html")).ToHaveAttributeAsync("lang", "ur");
        await CheckAsync(tablet, $"{page} in Urdu", picture);
        await tablet.ChangeLanguageAsync("English");
        await Assertions.Expect(tablet.Page.Locator("html")).ToHaveAttributeAsync("lang", "en");
        await Assertions.Expect(tablet.Page.GetByText("اردو", new() { Exact = true }).First.Or(tablet.Page.Locator(".kitchen-top h1"))).ToBeVisibleAsync();
    }

    /// <summary>Measures what is open on each kind of device, and leaves the window as it was.</summary>
    /// <param name="tablet">The browser.</param>
    /// <param name="page">How the page is called if something is wrong.</param>
    /// <param name="picture">The beginning of the names of pictures, one for each width, or null.</param>
    public static async Task CheckAsync(Tablet tablet, string page, string? picture = null)
    {
        var before = tablet.Page.ViewportSize!;
        List<string> problems = [];
        foreach (var (width, height) in Devices)
        {
            await tablet.Page.SetViewportSizeAsync(width, height);

            // A page that is still drawing itself has nothing to measure yet.
            await tablet.Page.WaitForTimeoutAsync(problems.Count == 0 && width == Devices[0].Width ? 250 : 100);
            problems.AddRange((await tablet.Page.EvaluateAsync<string[]>(Measure)).Select(p => $"{width}: {p}"));
            if (await tablet.Page.EvaluateAsync<bool>("() => [document.documentElement, ...document.querySelectorAll('.page, main, header nav, dialog[open]')].some(e => e.scrollWidth > e.clientWidth + 1)"))
                problems.Add($"{width}: The page is wider than the device.");
            if (picture is not null) await tablet.PictureAsync($"{picture}-{width}");
        }

        await tablet.Page.SetViewportSizeAsync(before.Width, before.Height);
        Assert.True(problems.Count == 0, $"{page}:\n{string.Join('\n', problems)}");
    }
}
