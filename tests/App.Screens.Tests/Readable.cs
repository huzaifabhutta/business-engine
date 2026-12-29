
namespace App.Screens.Tests;

/// <summary>Measures in the browser whether people can read a page and hit its buttons.</summary>
internal static class Readable
{
    /// <summary>The usual limits: 4.5 to 1 for text, 3 to 1 for large text, 44 pixels for whatever is pressed, room for its words, and no word broken in two. What is switched off may be paler.</summary>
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
            for (const word of texts.currentNode.data.matchAll(/\p{L}{2,12}/gu)) {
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
          return [...new Set(found)];
        }
        """;

    public static async Task CheckAsync(Tablet tablet, string page)
    {
        // A page that is still drawing itself has nothing to measure yet.
        await tablet.Page.WaitForTimeoutAsync(250);
        var problems = await tablet.Page.EvaluateAsync<string[]>(Measure);
        Assert.True(problems.Length == 0, $"{page}:\n{string.Join('\n', problems)}");
        Assert.False(
            await tablet.Page.EvaluateAsync<bool>("() => [document.documentElement, ...document.querySelectorAll('.page, header nav')].some(e => e.scrollWidth > e.clientWidth + 1)"),
            $"{page} is wider than the device.");
    }
}
