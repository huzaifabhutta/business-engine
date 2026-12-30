using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using App.Site.Sharing;
using Microsoft.Playwright;
using Modules.Restaurant;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class SharingScreenTests(Browser browser)
{
    [Theory]
    [InlineData(1280, 800, "en")]
    [InlineData(390, 844, "ur")]
    public async Task A_manager_shares_the_program_on_the_main_computer_and_stops_it_again(int width, int height, string language)
    {
        await using var restaurant = await RestaurantNode.OpenAsync(browser);
        restaurant.Node.Change = options => options with { ReadNetworks = () => ["[::1]"], SharingPause = TimeSpan.FromMilliseconds(50) };
        await restaurant.Node.RestartAsync(null, new RestaurantModule());
        await using var manager = await restaurant.AddAsync("Hamza", RestaurantNode.StaffPin, width, height);
        await manager.GoToAsync("Settings");
        await manager.SeesAsync("Only this computer can connect at present.");
        await manager.PictureAsync($"sharing-off-{width}");
        await manager.PressAsync("Allow Wi-Fi devices");
        var address = $"http://[::1]:{restaurant.Node.Node.Address.Port}";
        await manager.SeesAsync(address);
        var code = (await restaurant.Node.Counter.AskAsync(new ReadSharing())).Fingerprint!;
        await manager.SeesAsync(code);

        if (language == "ur") await manager.PressAsync("اردو");
        await manager.PictureAsync($"sharing-on-{width}");
        await Readable.CheckAsync(manager, "sharing");
        await manager.Page.GetByRole(AriaRole.Button, new() { Name = language == "ur" ? "وائی فائی رسائی بند کریں" : "Stop Wi-Fi access" }).ClickAsync();
        await Assertions.Expect(manager.Page.GetByText(address)).ToHaveCountAsync(0);
        Assert.False(File.Exists(Path.Combine(restaurant.Node.Folder, "shared-over-network")));
    }

    [Theory]
    [InlineData("Mozilla/5.0 (Linux; Android 15; SM-X210) AppleWebKit/537.36 Chrome/143.0.0.0 Safari/537.36", "Android", "Install anyway", 800, 1280)]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 Version/26.0 Safari/605.1.15", "iPad, iPhone", "Certificate Trust Settings", 820, 1180)]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/143.0.0.0 Safari/537.36", "Windows", "Trusted Root Certification Authorities", 390, 844)]
    public async Task A_new_tablet_is_led_through_its_own_steps_and_goes_on_once_it_trusts_the_certificate(string agent, string kind, string words, int width, int height)
    {
        await using var restaurant = await RestaurantNode.OpenAsync(browser);
        restaurant.Node.Change = options => options with { ReadNetworks = () => ["[::1]"], SharingPause = TimeSpan.FromMilliseconds(50) };
        await restaurant.Node.RestartAsync(null, new RestaurantModule());
        await restaurant.Node.Counter.SendAsync(new ShareOverNetwork(true));
        for (var i = 0; restaurant.Node.Node.AddressForOthers is null && i < 200; i++) await Task.Delay(20, TestContext.Current.CancellationToken);

        await using var tablet = await browser.OpenAsync(new Uri(restaurant.Node.Node.AddressForOthers!), width, height, agent);
        await tablet.Page.GotoAsync("/");
        await Assertions.Expect(tablet.Page.GetByRole(AriaRole.Button, new() { Name = kind })).ToHaveAttributeAsync("aria-pressed", "true");
        await tablet.SeesAsync(words);
        await tablet.SeesAsync((await restaurant.Node.Counter.AskAsync(new ReadSharing())).Fingerprint!);
        await tablet.SeesAsync("The certificate is not installed on this device yet");
        await tablet.PictureAsync($"offer-{width}-en");
        await Readable.CheckAsync(tablet, "first connection");
        await tablet.PressAsync("اردو");
        await tablet.SeesAsync("اس ڈیوائس پر سرٹیفکیٹ ابھی انسٹال نہیں۔");
        await tablet.SeesAsync(words);
        Assert.True(await tablet.Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));
        await tablet.PictureAsync($"offer-{width}-ur");
        await Readable.CheckAsync(tablet, "first connection in Urdu");
        await tablet.PressAsync("English");

        // It tries again and again, and stays here as long as the browser would only show a warning.
        for (var i = 0; i < 2; i++) await tablet.Page.WaitForResponseAsync("**/screens/offer.json");
        await tablet.SeesAsync("The certificate is not installed on this device yet");
        Assert.StartsWith("http://", tablet.Page.Url, StringComparison.Ordinal);

        // The certificate is what the page says it is.
        var file = await tablet.Page.RunAndWaitForDownloadAsync(() => tablet.Page.GetByRole(AriaRole.Link, new() { Name = "Download certificate" }).ClickAsync());
        Assert.Equal("main-computer.crt", file.SuggestedFilename);
        using var certificate = X509CertificateLoader.LoadCertificateFromFile(await file.PathAsync());
        await tablet.SeesAsync(string.Join(' ', certificate.GetCertHashString(HashAlgorithmName.SHA256)[..20].Chunk(4).Select(c => new string(c))));
        if (kind == "iPad, iPhone") await tablet.SeesAsync(certificate.GetNameInfo(X509NameType.SimpleName, false));

        // A browser of a test cannot install it. Another way to trust it stands for that.
        var devtools = await tablet.Page.Context.NewCDPSessionAsync(tablet.Page);
        await devtools.SendAsync("Security.setIgnoreCertificateErrors", new() { ["ignore"] = true });
        await tablet.SeesAsync("Device name");
        Assert.StartsWith("https://[::1]:", tablet.Page.Url, StringComparison.Ordinal);
        await tablet.FillAsync("Device name", "Tablet 1");
        await tablet.PressAsync("Request approval");
        await tablet.SeesAsync("Waiting for approval");
    }

    [Fact]
    public async Task Every_word_of_the_page_is_there_in_english_and_urdu_with_the_same_words_of_the_device()
    {
        await using var restaurant = await RestaurantNode.OpenAsync(browser, isFilled: false);
        var tablet = await restaurant.AddUnknownAsync();
        var words = await tablet.Page.EvaluateAsync<Dictionary<string, string[]>>("async () => (await import('/screens/apps/offer/words.js')).allWords()");
        Assert.All(words.Where(w => w.Key != "language" && !w.Key.StartsWith("kind.", StringComparison.Ordinal)), word =>
        {
            Assert.Equal(2, word.Value.Length);
            Assert.Matches(@"\p{IsArabic}", word.Value[1]);
            var (english, urdu) = (word.Value[0].Split('|'), word.Value[1].Split('|'));
            Assert.Equal((1, 1), (english.Length % 2, urdu.Length % 2));
            Assert.Equal(english.Where((_, i) => i % 2 == 1), urdu.Where((_, i) => i % 2 == 1));
        });
    }

    [Fact]
    public async Task A_manager_at_a_tablet_sees_the_address_and_cannot_lock_themselves_out()
    {
        await using var restaurant = await RestaurantNode.OpenAsync(browser);
        restaurant.Node.Change = options => options with { ReadNetworks = () => ["[::1]"], SharingPause = TimeSpan.FromMilliseconds(50) };
        await restaurant.Node.RestartAsync(null, new RestaurantModule());
        await restaurant.Node.Counter.SendAsync(new ShareOverNetwork(true));

        await using var tablet = await browser.OpenAsync(new Uri($"http://{Browser.OtherName}:{restaurant.Node.Node.Address.Port}"));
        await tablet.Page.GotoAsync("/");
        await restaurant.ConnectAsync(tablet, "Hamza", RestaurantNode.StaffPin);
        await tablet.GoToAsync("Settings");
        await tablet.SeesAsync("Open this address on the tablet to connect it:");
        await Assertions.Expect(tablet.Page.GetByText("Stop Wi-Fi access")).ToHaveCountAsync(0);
    }
}
