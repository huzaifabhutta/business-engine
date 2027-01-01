using System.Text.Json;
using App.Desk.Parts;
using App.Desk.Tests;
using App.Shipped;
using App.Site.Tests;
using Engine.Contracts.Security;
using Engine.Core.Taxes;
using Engine.Runtime.Json;
using Engine.Runtime.Online;
using Engine.Runtime.Settings;
using Engine.Storage.Tests;
using Engine.Sync;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace App.Desk.Control.Tests;

/// <summary>The business was registered online, and its main computer is set up with the code from there.</summary>
public sealed class ConnectTests
{
    private const string Code = "ABCD-EFGH-2345-WXYZ";
    private const string Pin = "5937";
    private readonly ConnectedSite _registered = Register();
    private readonly List<string> _keys = [];

    [Fact]
    public async Task The_code_fills_in_what_was_registered_and_the_computer_becomes_that_branch()
    {
        await using var online = await StartOnlineAsync();
        await using var node = await TestNode.StartAsync(null, [.. ShippedModules.All], o => o with { Cloud = new Uri(online.Urls.Single()) });
        await using var owner = await Cashier.StartAsync(node.Node.Address);
        await owner.SeesAsync("Business profile, step 1 of 4");
        await owner.PressAsync(DeskKey.F2);
        await owner.SeesAsync("Licence key");
        await owner.PressInVainAsync(DeskKey.Enter);
        await owner.TypeAsync("WRONG");
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("! This licence key is incorrect, was already used or has expired.");
        await owner.ReplaceAsync(Code);
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("Connected to Karachi Darbar.");
        var page = await owner.ReadAsync();
        foreach (var entry in new[] { "[Karachi Darbar]", "[Clifton]", "[Sea View]", "[KHI]" }) Assert.Contains(entry, page, StringComparison.Ordinal);

        // The rates belong to the province that was registered.
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("Taxes, step 2 of 4");
        Assert.Contains("[15]", await owner.ReadAsync(), StringComparison.Ordinal);
        await owner.GoToAsync("Sales tax, card and digital (%)");
        await owner.ReplaceAsync("8");
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("Owner, step 3 of 4");
        Assert.Contains("[Nadia]", await owner.ReadAsync(), StringComparison.Ordinal);
        await owner.GoToAsync("PIN");
        await owner.TypeAsync(Pin);
        await owner.PressAsync(DeskKey.Enter);
        await owner.TypeAsync(Pin);
        await owner.PressAsync(DeskKey.Enter);
        await owner.WriteDownKeyAsync();
        await owner.SeesAsync("Karachi Darbar · Nadia");

        Assert.Equal($"{_registered.SiteId}", await node.ReadTextAsync("SELECT site_id FROM site_settings"), ignoreCase: true);
        var settings = JsonSerializer.Deserialize<SiteSettings>((await node.ReadTextAsync("SELECT settings_json FROM site_settings"))!, EngineJson.Options)!;
        Assert.Equal((_registered.OwnerId, "SRB"), (settings.Staff.Single().UserId, settings.Authority.Code));

        // The key that the online service knows is the one for sending from now on, and the prepared one is gone.
        Assert.Single(_keys.Distinct());
        Assert.True(File.Exists(Path.Combine(node.Folder, "cloud-key")));
        Assert.False(File.Exists(Path.Combine(node.Folder, "cloud-key-prepared")));
    }

    [Fact]
    public async Task Who_goes_back_sets_up_a_branch_without_a_code()
    {
        await using var node = await TestNode.StartAsync([.. ShippedModules.All]);
        await using var owner = await Cashier.StartAsync(node.Node.Address);
        await owner.SeesAsync("Business profile, step 1 of 4");
        await owner.PressAsync(DeskKey.F2);
        await owner.TypeAsync(Code);
        await owner.PressAsync(DeskKey.Enter);
        await owner.SeesAsync("! This program is not connected to an online service.");
        await owner.PressAsync(DeskKey.Escape);
        await owner.SeesAsync("Business profile, step 1 of 4");
        await owner.SeesAsync("Business name");
    }

    private static ConnectedSite Register()
    {
        var owner = Guid.NewGuid();
        var settings = Sample.Settings(Enum.GetValues<StaffRole>().ToDictionary(r => r, _ => owner)) with
        {
            BusinessName = "Karachi Darbar",
            SiteName = "Clifton",
            SiteCode = "KHI",
            Address = "Sea View",
            TaxRules = [],
            Authority = new TaxAuthority("SRB", DiscountBasis.TaxBeforeDiscount),
            Staff = [new StaffMember(owner, "Nadia", StaffRole.Owner)],
        };
        return new ConnectedSite(Guid.NewGuid(), Guid.NewGuid(), owner, settings);
    }

    /// <summary>Answers as the online service does.</summary>
    private async Task<WebApplication> StartOnlineAsync()
    {
        var web = WebApplication.CreateSlimBuilder().Build();
        web.Urls.Add("http://127.0.0.1:0");
        web.MapPost(SyncHeaders.ConnectionPath, async (HttpContext http) =>
        {
            var question = (await http.Request.ReadFromJsonAsync<ConnectionQuestion>())!;
            _keys.Add(question.Key);
            if (question.Code == Code)
            {
                await http.Response.WriteAsJsonAsync(_registered, EngineJson.Options);
                return;
            }

            http.Response.StatusCode = StatusCodes.Status409Conflict;
            await http.Response.WriteAsJsonAsync(new { code = "connection.code-wrong", message = "No." });
        });
        await web.StartAsync(TestContext.Current.CancellationToken);
        return web;
    }
}
