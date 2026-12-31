using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>A browser, used the way a person uses it: by what is written on the screen.</summary>
public sealed class Tablet : IAsyncDisposable
{
    /// <summary>Which application has which pages. The first name that fits is taken, because the counter and the tablets have the same ones.</summary>
    private static readonly (string Name, string[] Pages)[] Applications =
    [
        ("Back Office|بیک آفس", ["Dashboard", "Reports", "Insights", "Activity log", "Menu", "Floor plan", "Kitchen stations", "Settings", "رپورٹیں", "مینو", "ترتیبات"]),
        ("Kitchen display|کچن ڈسپلے", ["Kitchen", "کچن"]),
        ("Point of Sale|Waiter|پوائنٹ آف سیل|ویٹر", ["Tables", "Takeaway and phone", "Orders", "Cash drawer", "میزیں", "آرڈر", "کیش دراز"]),
    ];

    private readonly List<string> _problems = [];

    internal Tablet(IPage page)
    {
        Page = page;
        page.PageError += (_, problem) => _problems.Add(problem);
        page.Console += (_, message) =>
        {
            // The browser reports each refusal of the engine itself, also the expected ones.
            if (message.Type == "error" && !message.Text.StartsWith("Failed to load resource", StringComparison.Ordinal)) _problems.Add(message.Text);
        };
    }

    public IPage Page { get; }

    /// <summary>Presses the button whose words contain this.</summary>
    public Task PressAsync(string words) => Page.GetByRole(AriaRole.Button, new() { Name = words }).First.ClickAsync();

    /// <summary>Presses the button with exactly these words.</summary>
    public Task PressExactlyAsync(string words) => Page.GetByRole(AriaRole.Button, new() { Name = words, Exact = true }).First.ClickAsync();

    public Task FillAsync(string label, string text) => Page.GetByLabel(label).First.FillAsync(text);

    /// <summary>Opens a page, and waits until it is there. On a phone, some pages stand behind the last button.</summary>
    public async Task GoToAsync(string tab)
    {
        var name = new Regex($"^{Regex.Escape(tab)}$");
        var link = Page.Locator("header nav a", new() { HasTextRegex = name });
        if (Applications.FirstOrDefault(a => a.Pages.Contains(tab)).Name is { } application)
        {
            // The kitchen has the whole screen, without a navigation.
            var isKitchen = application.StartsWith("Kitchen", StringComparison.Ordinal);
            await OpenApplicationAsync(application, isKitchen ? KitchenTop : link);
            if (isKitchen)
            {
                await Assertions.Expect(KitchenTop).ToBeVisibleAsync();
                return;
            }
        }

        await link.WaitForAsync(new() { State = WaitForSelectorState.Attached });
        if (await Page.Locator("header nav").IsHiddenAsync())
        {
            // An application with one page has nothing to choose. That page is open.
        }
        else if (await link.IsVisibleAsync())
        {
            await link.ClickAsync();
        }
        else
        {
            await Page.Locator("header nav .more").ClickAsync();
            await Page.Locator("dialog a", new() { HasTextRegex = name }).ClickAsync();
        }

        await Assertions.Expect(link).ToHaveAttributeAsync("aria-current", "page");
    }

    /// <summary>Changes to another application, unless the page is in the open one already.</summary>
    private async Task OpenApplicationAsync(string application, ILocator link)
    {
        await Assertions.Expect(Page.Locator("header .who").Or(KitchenTop)).ToBeAttachedAsync();
        if (await link.CountAsync() > 0) return;
        if (await KitchenTop.CountAsync() > 0) await OpenKitchenMenuAsync();
        await Page.Locator(".applications").ClickAsync();
        await Page.Locator("dialog a", new() { HasTextRegex = new Regex(application) }).First.ClickAsync();
        await Page.WaitForLoadStateAsync();
    }

    private ILocator KitchenTop => Page.Locator(".kitchen-top");

    /// <summary>What a kitchen needs now and then: its station, the totals, what was finished, the sound and the way out.</summary>
    public Task OpenKitchenMenuAsync() => KitchenTop.GetByRole(AriaRole.Button).ClickAsync();

    /// <summary>Changes something in the menu of the kitchen, and closes it again.</summary>
    public async Task SetInKitchenAsync(string label, string choice)
    {
        await OpenKitchenMenuAsync();
        await Page.Locator("dialog").GetByLabel(label).SelectOptionAsync(choice);
        await CloseSheetAsync();
    }

    /// <summary>Changes the language with the button of the frame, which is in the menu of a kitchen.</summary>
    public async Task ChangeLanguageAsync(string to)
    {
        if (await KitchenTop.CountAsync() > 0) await OpenKitchenMenuAsync();
        await PressExactlyAsync(to);
    }

    public async Task CloseSheetAsync()
    {
        await Page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(Page.Locator("dialog[open]")).ToHaveCountAsync(0);
    }

    /// <summary>Opens a report from the list, for the period that is chosen there. The list is opened first, also from another report.</summary>
    public async Task OpenReportAsync(string name)
    {
        if (await Page.Locator(".page-reports").CountAsync() == 0) await GoToAsync("Reports");
        await Assertions.Expect(Page.Locator(".page-reports h1")).ToBeVisibleAsync();
        if (await Page.Locator(".page-reports .back").CountAsync() > 0) await Page.Locator(".page-reports .back").ClickAsync();
        await Page.Locator(".subjects a", new() { HasTextRegex = new Regex($"^{Regex.Escape(name)}$") }).ClickAsync();
        await Assertions.Expect(Page.Locator(".page-reports h1")).ToHaveTextAsync(name);
    }

    /// <summary>The period of the report that is open.</summary>
    public ILocator Period => Page.GetByLabel("Period", new() { Exact = true });

    public Task ChoosePeriodAsync(string name) => Period.SelectOptionAsync(name);

    /// <summary>At first a report hides the columns that its figures say already.</summary>
    public async Task ShowAllColumnsAsync()
    {
        await Assertions.Expect(Page.Locator(".report table")).ToBeVisibleAsync();
        var choice = Page.Locator(".column-choice > button");
        if (await choice.CountAsync() == 0) return;
        await choice.ClickAsync();
        var all = Page.GetByRole(AriaRole.Button, new() { Name = "Show all", Exact = true });
        if (await all.IsEnabledAsync()) await all.ClickAsync();
        await Page.Keyboard.PressAsync("Escape");
    }

    /// <summary>Opens a page behind the settings.</summary>
    public async Task OpenSetupAsync(string tab)
    {
        await GoToAsync("Settings");
        await Page.Locator(".tabs a", new() { HasText = tab }).ClickAsync();
        await Assertions.Expect(Page.Locator(".tabs a", new() { HasText = tab })).ToHaveAttributeAsync("aria-current", "page");
    }

    /// <summary>Chooses a size or an extra.</summary>
    public Task ChooseAsync(string words) => Page.Locator("dialog .segments label", new() { HasText = words }).First.ClickAsync();

    public Task SeesAsync(string words) => Assertions.Expect(Page.GetByText(words).First).ToBeVisibleAsync();

    /// <summary>Opens the room where a table stands. A phone lists all rooms at once.</summary>
    public async Task ShowTableAsync(string name)
    {
        await Assertions.Expect(Page.Locator("[data-table]").First).ToBeVisibleAsync();
        foreach (var room in await Page.Locator(".floor-head .groups button").AllAsync())
        {
            if (await TableCard(name).CountAsync() > 0) return;
            await room.ClickAsync();
            await Assertions.Expect(room).ToHaveAttributeAsync("aria-pressed", "true");
        }
    }

    public Task PressTableAsync(string name) => TableCard(name).ClickAsync();

    public ILocator TableCard(string name) => Page.Locator($"[data-table='{name}']");

    /// <summary>What a table says in words. A small one has room for its number and a sign only, and tells the rest to whoever cannot see the colours.</summary>
    public Task TableSaysAsync(string name, string words) =>
        Assertions.Expect(TableCard(name)).ToHaveAccessibleNameAsync(new Regex(Regex.Escape(words).Replace("\\ ", "\\s", StringComparison.Ordinal)));

    /// <summary>What was ordered, one text per line.</summary>
    public ILocator Lines => Page.Locator(".lines li");

    public async Task SignInAsync(string name, string pin)
    {
        await PressAsync(name);
        foreach (var digit in pin) await PressExactlyAsync($"{digit}");
        await PressExactlyAsync("✓");
        await Assertions.Expect(Page.Locator(".frame .page")).ToBeVisibleAsync();
    }

    /// <summary>Keeps a picture for a person to look at.</summary>
    public async Task PictureAsync(string name)
    {
        if (Environment.GetEnvironmentVariable("SCREEN_PICTURES") is { } folder)
            await Page.ScreenshotAsync(new() { Path = Path.Combine(folder, $"{name}.png"), Animations = ScreenshotAnimations.Disabled });
    }

    public async ValueTask DisposeAsync()
    {
        await Page.Context.DisposeAsync();
        Assert.True(_problems.Count == 0, string.Join('\n', _problems));
    }
}
