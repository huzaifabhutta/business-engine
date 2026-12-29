using Microsoft.Playwright;

[assembly: AssemblyFixture(typeof(App.Screens.Tests.Browser))]

namespace App.Screens.Tests;

/// <summary>The Chrome that is installed on this computer, without a window.</summary>
public sealed class Browser : IAsyncLifetime
{
    /// <summary>The main computer as another device sees it.</summary>
    public const string OtherName = "main-computer.test";

    // Only started when a test needs it, because the quick tests do not.
    private readonly Lazy<Task<(IPlaywright Playwright, IBrowser Chrome)>> _chrome = new(StartAsync);

    /// <summary>A browser of its own, as if on another device.</summary>
    /// <param name="address">The site node.</param>
    /// <param name="width">In points.</param>
    /// <param name="height">In points.</param>
    /// <param name="kind">What the browser says about itself, or null for what it is.</param>
    /// <returns>The page. Problems in it make the test fail.</returns>
    public async Task<Tablet> OpenAsync(Uri address, int width = 1280, int height = 800, string? kind = null)
    {
        var context = await (await _chrome.Value).Chrome.NewContextAsync(
            new() { BaseURL = address.ToString(), ViewportSize = new() { Width = width, Height = height }, UserAgent = kind, HasTouch = kind is not null });
        context.SetDefaultTimeout(8_000);
        return new Tablet(await context.NewPageAsync());
    }

    /// <inheritdoc/>
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_chrome.IsValueCreated)
        {
            var (playwright, chrome) = await _chrome.Value;
            await chrome.DisposeAsync();
            playwright.Dispose();
        }
    }

    private static async Task<(IPlaywright Playwright, IBrowser Chrome)> StartAsync()
    {
        var playwright = await Playwright.CreateAsync();
        return (playwright, await playwright.Chromium.LaunchAsync(new()
        {
            Channel = "chrome",

            // A name that no browser takes for the main computer, although it leads there.
            Args = [$"--host-resolver-rules=MAP {OtherName} 127.0.0.1"],
        }));
    }
}
