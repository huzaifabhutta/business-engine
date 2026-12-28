using Microsoft.Playwright;

[assembly: AssemblyFixture(typeof(App.Screens.Tests.Browser))]

namespace App.Screens.Tests;

/// <summary>The Chrome that is installed on this computer, without a window.</summary>
public sealed class Browser : IAsyncLifetime
{
    private IPlaywright? _playwright;
    private IBrowser? _chrome;

    /// <summary>A browser of its own, as if on another device.</summary>
    /// <param name="address">The site node.</param>
    /// <param name="width">In points.</param>
    /// <param name="height">In points.</param>
    /// <returns>The page. Problems in it make the test fail.</returns>
    public async Task<Tablet> OpenAsync(Uri address, int width = 1280, int height = 800)
    {
        var context = await _chrome!.NewContextAsync(new() { BaseURL = address.ToString(), ViewportSize = new() { Width = width, Height = height } });
        context.SetDefaultTimeout(8_000);
        return new Tablet(await context.NewPageAsync());
    }

    public async ValueTask InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync();
        _chrome = await _playwright.Chromium.LaunchAsync(new() { Channel = "chrome" });
    }

    public async ValueTask DisposeAsync()
    {
        if (_chrome is not null) await _chrome.DisposeAsync();
        _playwright?.Dispose();
    }
}
