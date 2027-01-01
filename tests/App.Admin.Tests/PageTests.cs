using System.Text.RegularExpressions;
using App.Cloud;
using App.Cloud.Releases;
using App.Cloud.Tests.Online;
using App.Release;
using App.Screens;
using App.Screens.Tests;
using App.Updates;
using Engine.Storage;
using Engine.Storage.Backups;
using Engine.Storage.Tests;
using Engine.Sync;
using Microsoft.Playwright;

namespace App.Admin.Tests;

/// <summary>The pages of our team, in a browser.</summary>
[Trait("Speed", "Slow")]
public sealed class PageTests(PostgresServer server, Browser browser) : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("admin-pages-");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task Adding_a_business_leads_to_its_licence_key_which_can_be_copied_or_sent_and_then_to_its_page()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        await using var tablet = await OpenAsync(cloud, admin);
        await tablet.Page.Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        await tablet.PressAsync("Add business");
        await Readable.CheckAsync(tablet, "add business", "admin-add");
        foreach (var (label, text) in new[]
        {
            ("Business name", "Chai Junction"), ("Owner", "Usman Tariq"), ("Phone", "0321 7654321"), ("First branch", "Cantt"), ("Branch code for invoices", "cnt"),
            ("Address on receipts", "12 Tufail Road, Lahore"),
        })
        {
            await Sheet(tablet).GetByLabel(label).FillAsync(text);
        }

        await tablet.PressAsync("Add and create key");

        var key = await Sheet(tablet).Locator(".key").TextContentAsync();
        Assert.Matches("^([A-Z2-7]{4}-){3}[A-Z2-7]{4}$", key);
        await Readable.CheckAsync(tablet, "licence key", "admin-key");
        await tablet.PressExactlyAsync("Copy");
        await tablet.SeesAsync("Copied");
        Assert.Equal(key, await tablet.Page.EvaluateAsync<string>("() => navigator.clipboard.readText()"));
        var chat = await Sheet(tablet).GetByRole(AriaRole.Link, new() { Name = "Send on WhatsApp" }).GetAttributeAsync("href");
        Assert.StartsWith("https://wa.me/923217654321?text=", chat, StringComparison.Ordinal);
        Assert.Contains(key!, chat, StringComparison.Ordinal);

        await tablet.PressExactlyAsync("Done");
        await Assertions.Expect(tablet.Page.Locator("h1")).ToHaveTextAsync("Chai Junction");
        await tablet.SeesAsync("Usman Tariq, 0321 7654321");
        await tablet.SeesAsync("Not connected yet. Its licence key works until");
        await Assertions.Expect(tablet.Page.GetByText(key!)).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Whoever_needs_us_stands_first_with_the_reason_and_a_payment_settles_it()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var today = DateOnly.FromDateTime(cloud.Time.Now.UtcDateTime);
        foreach (var (name, days) in new[] { ("Aangan", 60), ("Biryani Point", 4), ("Zaiqa House", -3) })
        {
            var added = await admin.AddAsync(name: name);
            await admin.DoAsync("RecordPayment", new { paymentId = Guid.NewGuid(), businessId = added.Business, amount = 12_000, way = "Cash", paidOn = today, paidUntil = today.AddDays(days), note = "" });
        }

        await using var tablet = await OpenAsync(cloud, admin);
        await Assertions.Expect(tablet.Page.Locator("h1")).ToHaveTextAsync("1 business needs you");
        var names = tablet.Page.Locator(".listing li b");
        await Assertions.Expect(names.First).ToHaveTextAsync("Zaiqa House");
        await Assertions.Expect(names.Nth(1)).ToHaveTextAsync("Biryani Point");
        await tablet.SeesAsync("Payment is 3 days late");
        await Readable.CheckAsync(tablet, "businesses", "admin-businesses");

        await tablet.PressExactlyAsync("Payment due");
        await Assertions.Expect(names).ToHaveTextAsync(["Zaiqa House", "Biryani Point"]);
        await tablet.PressExactlyAsync("All");
        await tablet.FillAsync("Name or phone", "aang");
        await Assertions.Expect(names).ToHaveTextAsync(["Aangan"]);
        await tablet.FillAsync("Name or phone", "0300-123");
        await Assertions.Expect(names).ToHaveCountAsync(3);

        await names.First.ClickAsync();
        await tablet.SeesAsync("New orders stop after");
        await Readable.CheckAsync(tablet, "a late business", "admin-late");
        await tablet.PressAsync("Record payment");
        await Assertions.Expect(Sheet(tablet).GetByLabel("Amount in Rs")).ToHaveValueAsync("12000.00");
        await Sheet(tablet).GetByLabel("Amount in Rs").FillAsync("36,000");
        await Sheet(tablet).GetByLabel("Now paid until").FillAsync($"{today.AddDays(90):yyyy-MM-dd}");
        await Readable.CheckAsync(tablet, "payment", "admin-payment");
        await tablet.PressExactlyAsync("Save");
        await tablet.SeesAsync("Rs 36,000");
        await Assertions.Expect(tablet.Page.Locator(".fix")).ToHaveCountAsync(0);
        await Assertions.Expect(tablet.Page.Locator(".listing .listed", new() { HasText = "recorded by Huma" })).ToHaveCountAsync(2);
    }

    [Fact]
    public async Task Somebody_from_support_replaces_a_computer_but_is_offered_nothing_about_payments_licences_updates_or_the_team()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        await using var support = await admin.AddMemberAsync("Bilal", "Support");
        await using var tablet = await OpenAsync(cloud, support);
        await Assertions.Expect(tablet.Page.Locator("nav a")).ToHaveTextAsync(["Businesses"]);
        await tablet.Page.Locator(".listing a").ClickAsync();
        await Assertions.Expect(tablet.Page.Locator("h1")).ToBeVisibleAsync();
        await Assertions.Expect(tablet.Page.Locator("main button")).ToHaveTextAsync(["Replace PC"]);
        await Assertions.Expect(tablet.Page.GetByText("Payments")).ToHaveCountAsync(0);

        // Nothing happens before somebody read what will happen.
        await tablet.PressExactlyAsync("Replace PC");
        await tablet.SeesAsync("The old PC works until then");
        await Readable.CheckAsync(tablet, "replace a computer", "admin-replace");
        await tablet.PressExactlyAsync("Cancel");
        Assert.DoesNotContain("computer.replacing", await ActionsAsync(admin));
        await tablet.PressExactlyAsync("Replace PC");
        await tablet.PressExactlyAsync("Create key");
        await Assertions.Expect(Sheet(tablet).Locator(".key")).ToBeVisibleAsync();
        Assert.Contains("computer.replacing", await ActionsAsync(admin));

        // An address that only an admin may open leads to what they may see.
        await tablet.PressExactlyAsync("Done");
        await tablet.Page.GotoAsync("/#/team");
        await tablet.SeesAsync("Nobody needs you");
    }

    [Fact]
    public async Task Stopping_a_licence_asks_first_and_says_what_happens_and_it_can_go_on_again()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        await using var tablet = await OpenAsync(cloud, admin);
        await tablet.Page.Locator(".listing a").ClickAsync();
        await tablet.PressExactlyAsync("Stop licence");
        await tablet.SeesAsync("at the latest after 35 days");
        await tablet.PressExactlyAsync("Cancel");
        await tablet.PressExactlyAsync("Stop licence");
        Assert.DoesNotContain("licence.stopped", await ActionsAsync(admin));
        await Sheet(tablet).GetByRole(AriaRole.Button, new() { Name = "Stop licence" }).ClickAsync();
        await tablet.SeesAsync("licence stopped");
        await tablet.PressExactlyAsync("Continue licence");
        await tablet.SeesAsync("The licence continues");
        await Assertions.Expect(tablet.Page.GetByText("licence stopped")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task An_admin_opens_the_recovery_key_of_a_branch_and_the_team_page_says_so()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        RecoveryKey[] keys = [RecoveryKey.Create(new SystemSecretSource()), RecoveryKey.Create(new SystemSecretSource())];
        using (var branch = new CloudConnection(cloud.Node.Address, cloud.Pair.Sender))
        {
            foreach (var key in keys)
            {
                cloud.Time.Now += TimeSpan.FromMinutes(1);
                await branch.KeepRecoveryKeyAsync(key.Text, Cancel);
            }
        }

        await using var tablet = await OpenAsync(cloud, admin);
        await tablet.Page.Locator(".listing a").ClickAsync();
        await tablet.PressExactlyAsync("Recovery key");
        await Assertions.Expect(Sheet(tablet).Locator(".key")).ToHaveTextAsync(keys[1].Text.Reveal());
        await tablet.Page.GetByText("Keys of older files").ClickAsync();
        await tablet.SeesAsync(keys[0].Text.Reveal());
        await Readable.CheckAsync(tablet, "recovery key", "admin-recovery");
        await tablet.PressExactlyAsync("Done");
        await tablet.Page.Locator("nav a", new() { HasText = "Team" }).ClickAsync();
        await tablet.SeesAsync("Looked at the recovery key of");
    }

    [Fact]
    public async Task A_version_goes_to_one_branch_then_to_all_and_is_withdrawn_only_after_a_question()
    {
        PackageWriter.CreateKey(In("private.pem"), In("public.pem"));
        Directory.CreateDirectory(In("built"));
        await File.WriteAllTextAsync(In("built/BusinessEngine"), "A program", Cancel);
        var shelf = new ReleaseShelf(In("shelf"));
        shelf.Add(PackageWriter.Pack(In("built"), "1.10.0", "x64", In("private.pem"), In("out"), ThisProgram.First));
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud, o => o with { Cloud = o.Cloud with { Releases = shelf } });
        await using var tablet = await OpenAsync(cloud, admin);
        await tablet.Page.Locator("nav a", new() { HasText = "Updates" }).ClickAsync();
        await tablet.SeesAsync("Sent to nobody. Installed at 0 of 1 branch.");
        await tablet.PressExactlyAsync("Send to selected");
        await Sheet(tablet).GetByRole(AriaRole.Checkbox).CheckAsync();
        await Readable.CheckAsync(tablet, "send to selected", "admin-send");
        await tablet.PressExactlyAsync("Send");
        await tablet.SeesAsync("Sent to 1 branch.");
        Assert.Equal([cloud.Pair.Sender.SiteId], shelf.List().Single().Offer.Sites);
        await tablet.PressExactlyAsync("Send to all");
        await Sheet(tablet).GetByRole(AriaRole.Button, new() { Name = "Send to all" }).ClickAsync();
        await tablet.SeesAsync("Sent to all. Installed at 0 of 1 branch");
        await Readable.CheckAsync(tablet, "updates", "admin-updates");
        await tablet.PressExactlyAsync("Withdraw");
        await tablet.SeesAsync("A branch that has it already keeps it.");
        Assert.True(shelf.List().Single().Offer.ToEveryone);
        await Sheet(tablet).GetByRole(AriaRole.Button, new() { Name = "Withdraw" }).ClickAsync();
        await tablet.SeesAsync("Sent to nobody.");
        Assert.False(shelf.List().Single().Offer.ToEveryone);
    }

    [Fact]
    public async Task A_new_person_joins_with_the_link_from_the_team_page_and_signs_in_again_with_the_keyboard_only()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        await using var tablet = await OpenAsync(cloud, admin);
        await tablet.Page.Locator("nav a", new() { HasText = "Team" }).ClickAsync();
        await tablet.PressAsync("Add person");
        await Sheet(tablet).GetByLabel("Name", new() { Exact = true }).FillAsync("Sana");
        await Sheet(tablet).GetByLabel("Signs in as").FillAsync("sana");
        await Readable.CheckAsync(tablet, "add person", "admin-person");
        await tablet.PressExactlyAsync("Add");
        var link = await Sheet(tablet).GetByLabel("Link").InputValueAsync();
        await Readable.CheckAsync(tablet, "link", "admin-link");
        await tablet.PressExactlyAsync("Done");
        await tablet.SeesAsync("has not joined yet");
        await tablet.SeesAsync("Invited Sana to the team");
        await Readable.CheckAsync(tablet, "team", "admin-team");

        await using var other = await browser.OpenAsync(admin.Node.Address);
        await other.Page.GotoAsync(link);
        await other.SeesAsync("Welcome, Sana");
        await Readable.CheckAsync(other, "join", "admin-join");
        var secret = (await other.Page.Locator(".secret").TextContentAsync())!.Replace(" ", "", StringComparison.Ordinal);
        await other.FillAsync("New password", TeamAtWork.Password);
        await other.FillAsync("The 6 digits", "000000");
        await other.PressExactlyAsync("Join");
        await other.SeesAsync("The 6-digit code is incorrect");
        await other.FillAsync("The 6 digits", TeamAtWork.StepOf(cloud, secret));
        await other.PressExactlyAsync("Join");
        await Assertions.Expect(other.Page.Locator("nav a")).ToHaveTextAsync(["Businesses"]);

        await other.PressExactlyAsync("Sign out");
        await other.SeesAsync("Password");
        await Readable.CheckAsync(other, "sign in", "admin-sign-in");
        foreach (var text in new[] { "sana", TeamAtWork.Password, TeamAtWork.StepOf(cloud, secret) })
        {
            await other.Page.Keyboard.TypeAsync(text);
            await other.Page.Keyboard.PressAsync("Tab");
        }

        await other.Page.Keyboard.PressAsync("Enter");
        await Assertions.Expect(other.Page.Locator(".me b")).ToHaveTextAsync("Sana");

        // Somebody who is removed is out at once.
        await tablet.Page.Locator(".listed", new() { HasText = "sana" }).GetByRole(AriaRole.Button, new() { Name = "Remove" }).ClickAsync();
        await Sheet(tablet).GetByRole(AriaRole.Button, new() { Name = "Remove" }).ClickAsync();
        await tablet.SeesAsync("Removed Sana from the team");
        await other.Page.Locator(".listing a").ClickAsync();
        await other.SeesAsync("Password");
    }

    [Fact]
    public async Task A_link_that_was_used_says_so()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        await using var tablet = await browser.OpenAsync(admin.Node.Address);
        await tablet.Page.GotoAsync("/#/join/ABCDEFGHIJKLMNOP");
        await tablet.SeesAsync("This link was already used or has expired.");
    }

    [Fact]
    public void The_pages_of_our_team_are_in_no_other_program()
    {
        var ours = new Regex("RecordPayment|WithdrawUpdate|InviteMember", RegexOptions.CultureInvariant);
        Assert.NotEmpty(ScreenPages.Files);
        Assert.DoesNotContain(ScreenPages.Files.Where(f => f.EndsWith(".js", StringComparison.Ordinal)), f => ours.IsMatch(System.Text.Encoding.UTF8.GetString(ScreenPages.Read(f))));
        foreach (var other in new[] { typeof(CloudNode).Assembly, typeof(App.Site.SiteNode).Assembly, typeof(App.Desk.Desk).Assembly })
            Assert.DoesNotContain(other.GetReferencedAssemblies(), a => a.Name == typeof(AdminNode).Assembly.GetName().Name);
    }

    private static ILocator Sheet(Tablet tablet) => tablet.Page.Locator("dialog[open]");

    private static async Task<IReadOnlyList<string>> ActionsAsync(TeamAtWork admin) =>
        [.. (await admin.DoAsync("ListActions")).EnumerateArray().Select(a => a.GetProperty("action").GetString()!)];

    /// <summary>Signs in on the page. The clock of the browser is the one of the service.</summary>
    private async Task<Tablet> OpenAsync(OnlineCloud cloud, TeamAtWork person)
    {
        var tablet = await browser.OpenAsync(person.Node.Address);
        await tablet.Page.GotoAsync("/");
        await tablet.FillAsync("Name", person.Name);
        await tablet.FillAsync("Password", TeamAtWork.Password);
        await tablet.FillAsync("Code from", person.NextStep());
        await tablet.Page.Clock.SetFixedTimeAsync(cloud.Time.Now.UtcDateTime);
        await tablet.PressExactlyAsync("Sign in");
        await Assertions.Expect(tablet.Page.Locator(".admin h1")).ToBeVisibleAsync();
        return tablet;
    }

    private string In(string file) => Path.Combine(_root.FullName, file);
}
