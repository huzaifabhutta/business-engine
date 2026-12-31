using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using App.Desk.Parts;
using App.Desk.Payments;
using App.Desk.Start;
using App.Desk.Tests;
using App.Desk.Words;
using App.Screens;
using App.Site;
using App.Site.Health;
using App.Site.Logs;
using App.Site.Printing;
using App.Site.Sharing;
using App.Site.Tests;
using Architecture.Tests;
using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Core.Licences;
using Engine.Runtime.Licences;
using Modules.Restaurant;

namespace App.Desk.Control.Tests;

/// <summary>The control panel of the main computer.</summary>
public sealed class ControlTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("control-");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public async Task A_manager_shares_over_Wi_Fi_and_lets_a_tablet_in()
    {
        await using var node = await OpenNodeAsync();
        await node.Counter.SendAsync(new SavePrinters([new("Till", "192.168.1.50", "80mm")], [], []));
        await using var manager = await SignInAsync(node, "Hamza");
        await manager.PressAsync(DeskKey.F10);
        await manager.SeesAsync("Everything works");
        await manager.SeesAsync("There is nothing to do here.");
        await manager.SeesAsync("Tax (SAMPLE)");
        Assert.Equal(["Phones and tablets", "Printers", "Tax (SAMPLE)", "Backup"], (await manager.RowsAsync("Status")).Select(r => r.Split(" · ")[0]));
        await manager.SeesAsync("No backup yet. The first backup runs tonight.");
        await manager.ClickAsync("Status", "Phones and tablets");
        await manager.SeesAsync("== Phones and tablets ==");
        await manager.SeesAsync("Only this computer can connect at present.");
        Assert.Empty(await PictureAsync(manager));
        await manager.PressAsync(DeskKey.F5);
        await manager.SeesAsync($"or open this address in its browser: http://[::1]:{node.Node.Address.Port}");
        await manager.SeesAsync("set this Wi-Fi to private");
        await manager.SeesAsync($"It must match this code: {(await node.Counter.AskAsync(new ReadSharing())).Fingerprint}");
        Assert.Single(await PictureAsync(manager));

        using var tablet = await Screen.ConnectAsync(node.Node.AddressForOthers!, node.Business, node.Site);
        await tablet.SendAsync(new RequestDevice("Waiter 1", tablet.Key));

        // Every page says that somebody waits, and leads there.
        await manager.PressAsync(DeskKey.Escape);
        await manager.SeesAsync("== Control panel ==");
        await manager.SeesAsync("Phones and tablets · Waiting for approval: 1");
        await manager.PressAsync(DeskKey.ControlD);
        await manager.SeesAsync("== Phones and tablets ==");
        await manager.SeesAsync("The device shows the same code.");
        await manager.SeesAsync($"Waiter 1 · {$"{tablet.Device}"[^4..].ToUpperInvariant()}");

        // Nobody blocks the computer that they work at.
        await manager.ChooseAsync("Counter PC");
        await manager.PressAsync(DeskKey.Enter);
        Assert.Null(await manager.LookAsync(d => d.Dialog));
        await manager.ChooseAsync("Waiter 1");
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("Counter code for payments");
        await manager.TypeAsync("w1");
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("Counter code for payments: W1");
        await tablet.SignInAsync(node.Staff[StaffRole.Manager], new SecretText(Cashier.StaffPin));

        // A screen in the kitchen, where nobody signs in.
        using var display = await Screen.ConnectAsync(node.Node.AddressForOthers!, node.Business, node.Site);
        await display.SendAsync(new RequestDevice("Kitchen wall", display.Key));
        await manager.SeesAsync("Kitchen wall");
        await manager.ChooseAsync("Kitchen wall");
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("Approve as display");
        await manager.PressAsync(DeskKey.F8);
        await manager.SeesAsync("Approved · Kitchen wall");
        Assert.Contains(await node.Counter.AskAsync(new ListDevices()), d => d is { Name: "Kitchen wall", Use: DeviceUse.Display, StationCode: null });

        // It was lost. Nothing happens without a reason.
        await manager.ChooseAsync("Waiter 1");
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("== Block: Waiter 1 ==");
        await manager.PressInVainAsync(DeskKey.Enter);
        await manager.TypeAsync("Lost");
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("Blocked · Waiter 1");
        Assert.Equal("device.blocked", (await tablet.RefusalAsync(new ListDevices())).Code);

        await manager.SeesAsync("open this address in its browser");
        await manager.PressAsync(DeskKey.F5);
        await manager.SeesAsync("Only this computer can connect at present.");
        Assert.Empty(await PictureAsync(manager));
    }

    [Fact]
    public async Task A_manager_sees_until_when_the_licence_is_valid_and_renews_it_and_reads_why_it_did_not_work()
    {
        using var service = LicenceKey.Create();
        await using var node = await OpenNodeAsync();
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "cloud-key"), new string('c', 40), TestContext.Current.CancellationToken);
        var own = node.Change;
        node.Change = options => own(options) with { LicenceKeys = [service.PublicKey], Cloud = new Uri("https://127.0.0.1:1") };
        await node.RestartAsync(
            () => node.DamageAsync("INSERT INTO site_settings (business_id, site_id, version, settings_json, applied_at) "
                + "SELECT business_id, site_id, version + 1, REPLACE(settings_json, '\"Test\"', '\"Live\"'), applied_at FROM site_settings"),
            new RestaurantModule());
        using var folder = App.Site.DataFolder.LookInto(node.Folder, null);
        var end = DateTimeOffset.UtcNow.AddDays(5);
        var licence = new Licence(node.Business, node.Site, folder.FindComputerKey([service.PublicKey])!, 1, end.AddDays(-35), end);
        await node.SendInsideAsync(new ReceiveLicence(service.Sign(licence)));

        await using var manager = await SignInAsync(node, "Hamza");
        await manager.PressAsync(DeskKey.F10);
        var day = $"{TimeZoneInfo.ConvertTime(end, TimeZoneInfo.Local):dd-MM-yyyy}";
        await manager.SeesAsync($"Ends on {day}");
        await manager.SeesAsync("Last renewal: The online service did not respond. Check the internet connection.");
        for (var i = 0; await manager.LookAsync(d => d.Warnings.All(w => w.Label != $"The licence ends on {day}.")) && i < 400; i++)
            await Task.Delay(20, TestContext.Current.CancellationToken);
        Assert.Contains(await manager.LookAsync(d => d.Warnings), w => w.Label == $"The licence ends on {day}." && w.Value.Contains("contact support", StringComparison.Ordinal));

        await manager.PressAsync(DeskKey.ControlH);
        await manager.SeesAsync("== Help ==");
        await manager.ChooseAsync("Licence");
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("Licence renewal requested.");
        Assert.Equal("1", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM audit_entries WHERE action = 'licence.asked'"));
    }

    [Fact]
    public async Task An_old_answer_does_not_bring_back_the_code_after_sharing_has_ended()
    {
        await using var node = await OpenNodeAsync();
        using var line = new BadLine();
        await using var manager = await SignInAsync(node, "Hamza", line);
        await manager.PressAsync(DeskKey.F10, DeskKey.ControlD);
        await manager.SeesAsync("Only this computer can connect at present.");
        await manager.PressAsync(DeskKey.F5);
        await manager.SeesAsync("open this address in its browser: ");

        // One answer from before is held back until sharing has ended.
        var (isHeld, goOn, held) = (new TaskCompletionSource(), new TaskCompletionSource(), 0);
        line.After = path =>
        {
            if (!path.EndsWith("/ReadSharing", StringComparison.Ordinal) || Interlocked.Increment(ref held) != 1) return Task.CompletedTask;
            isHeld.SetResult();
            return goOn.Task;
        };
        await isHeld.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
        await manager.PressAsync(DeskKey.F5);
        await manager.SeesAsync("Only this computer can connect at present.");
        var seen = new List<string>();
        await manager.LookAsync(d =>
        {
            d.Screen.PropertyChanged += (_, _) => seen.Add(string.Join('\n', d.Screen.Facts.Select(f => f.Value)));
            return true;
        });
        goOn.SetResult();

        // The screen is drawn again soon, and then the old answer had its chance too.
        for (var i = 0; await manager.LookAsync(_ => seen.Count) == 0 && i < 400; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
        await Task.Delay(500, TestContext.Current.CancellationToken);
        var shown = await manager.LookAsync(_ => seen.ToArray());
        Assert.NotEmpty(shown);
        Assert.All(shown, text => Assert.DoesNotContain("http://[::1]", text, StringComparison.Ordinal));
        Assert.Empty(await PictureAsync(manager));
    }

    [Fact]
    public async Task Staff_see_that_it_runs_and_nothing_that_only_managers_may_change()
    {
        await using var node = await OpenNodeAsync();
        await using var cashier = await SignInAsync(node, "Sana");
        await cashier.PressAsync(DeskKey.F10);
        await cashier.SeesAsync("Everything works");
        Assert.Equal(["Overview", "Phones and tablets", "Backup", "Help"], (await cashier.RowsAsync("Pages of the control panel")).Select(r => r.Split(" · ")[0]));
        await cashier.SeesAsync("Printers");
        await cashier.ClickAsync("Status", "Printers");
        await cashier.SeesAsync("! A manager or technician can open this page.");
        await cashier.PressAsync(DeskKey.ControlD);
        await cashier.SeesAsync("Only this computer can connect at present.");
        await cashier.PressInVainAsync(DeskKey.F5);
        await cashier.PressAsync(DeskKey.ControlB);
        await cashier.SeesAsync("Leave this computer switched on overnight.");
        await cashier.PressAsync(DeskKey.Enter);
        Assert.Null(await cashier.LookAsync(d => d.Dialog));
        await cashier.PressAsync(DeskKey.ControlH);
        await cashier.SeesAsync("The branch server was started outside this app");
        await cashier.SeesAsync($"Version {ProgramVersion.Current}");
        await cashier.PressInVainAsync(DeskKey.F6);
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("== Control panel ==");
        await cashier.PressInVainAsync(DeskKey.Escape);
    }

    [Fact]
    public async Task A_technician_reaches_only_the_control_panel_and_sees_no_sales()
    {
        await using var node = await OpenNodeAsync();
        await AddTechnicianAsync(node);
        await using var technician = await SignInAsync(node, "Usman");
        await technician.SeesAsync("== Control panel ==");
        await technician.SeesAsync("Tax (SAMPLE)");
        await technician.PressAsync(DeskKey.ControlD);
        await technician.SeesAsync("F5 Allow Wi-Fi devices");
        await technician.PressAsync(DeskKey.F5);
        await technician.SeesAsync("open this address in its browser");
        foreach (var key in new[] { DeskKey.F1, DeskKey.F2, DeskKey.F3, DeskKey.F4, DeskKey.F9, DeskKey.ControlR, DeskKey.ControlG }) await technician.PressInVainAsync(key);
        Assert.Equal(["Control panel", "اردو", "Sign out"], await technician.LookAsync(d => d.Navigation.Select(a => a.Label).ToArray()));
        await technician.PressAsync(DeskKey.F12);
        await technician.SeesAsync("== کنٹرول پینل ==");
        await technician.PressAsync(DeskKey.F12);
        await technician.SeesAsync("== Control panel ==");

        // Whoever is removed is signed out here as well, although nothing of the business is followed.
        await node.Counter.SendAsync(new RemoveStaffMember(node.Staff[StaffRole.Technician]));
        await technician.SeesAsync("Select your account");
        Assert.DoesNotContain("Usman", await technician.ReadAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_technician_is_not_offered_on_another_computer()
    {
        await using var node = await Cashier.OpenNodeAsync();
        await AddTechnicianAsync(node);
        await using var cashier = await Cashier.SignInAsync(node, "Hamza");
        await cashier.PressAsync(DeskKey.F11);
        await cashier.SeesAsync("Select your account");
        await cashier.SeesAsync("Sana");
        Assert.DoesNotContain("Usman", await cashier.ReadAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_system_is_stopped_and_started_while_nobody_is_signed_in()
    {
        await using var site = new OwnSite(Options(), new FakeService());
        await using var person = await StartAsync(site);
        await person.SeesAsync("Business profile, step 1 of 4");
        await person.PressAsync(DeskKey.F10, DeskKey.ControlH);
        await person.SeesAsync("Running since");
        await person.PressAsync(DeskKey.F6);
        await person.SeesAsync("== Stop the system ==");
        Assert.True(site.IsInside);
        await person.PressAsync(DeskKey.Enter);
        await person.SeesAsync("The system is stopped");
        Assert.False(site.IsInside);

        // It can be left and opened again while it is off.
        await person.PressAsync(DeskKey.Escape, DeskKey.Escape);
        await person.SeesAsync("No connection. Reconnecting");
        await person.PressAsync(DeskKey.F10);
        await person.SeesAsync("Stopped. No device can take orders or payments.");
        await person.PressAsync(DeskKey.F6);
        await person.DoesNotSeeAsync("The system is stopped");
        Assert.True(site.IsInside);
        await person.PressAsync(DeskKey.Escape);
        await person.SeesAsync("Business profile, step 1 of 4");
    }

    [Fact]
    public async Task A_service_is_switched_and_what_Windows_refuses_is_said()
    {
        var service = new FakeService { State = SiteState.Stopped, Refusal = "Access is denied." };
        await using var site = new OwnSite(Options(), service);
        await using var person = await StartAsync(site, prepares: false);
        await person.PressAsync(DeskKey.F10);
        await person.SeesAsync("The system is stopped");
        await person.PressAsync(DeskKey.F6);
        await person.SeesAsync("! Access is denied.");
        await person.SeesAsync("The system is stopped");
        service.Refusal = null;
        await person.PressAsync(DeskKey.F6);

        // This one only says that it runs. It knows no manager either, so nobody is asked for a PIN.
        await person.SeesAsync("Started, but it does not respond.");
        Assert.Equal(SiteState.Running, service.State);
        await person.PressAsync(DeskKey.ControlH, DeskKey.F6, DeskKey.Enter);
        await person.SeesAsync("The system is stopped");
        Assert.Equal(SiteState.Stopped, service.State);
        Assert.False(site.IsInside);
    }

    [Fact]
    public async Task Only_a_manager_stops_the_server_and_everyone_may_restart_it()
    {
        // Windows runs the server as a service here.
        await using var node = await OpenNodeAsync();
        var switched = new List<bool>();
        var service = new FakeService { State = SiteState.Running, Switched = switched.Add };
        await using var cashier = await SignInAsync(node, "Sana", service: service);
        await cashier.PressAsync(DeskKey.F10, DeskKey.ControlH);
        await cashier.SeesAsync("Running since");
        await cashier.PressAsync(DeskKey.F6);
        await cashier.SeesAsync("To solve a problem, restart the system instead.");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.TypeAsync("11111111");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Stop the system ==");
        Assert.Empty(switched);

        // The other button of the same question.
        await cashier.PressAsync(DeskKey.F8);
        await cashier.SeesAsync("Running since");
        Assert.Equal([false, true], switched);
        await cashier.PressAsync(DeskKey.F8);
        await cashier.SeesAsync("All devices lose the connection for a moment");
        await cashier.PressAsync(DeskKey.Enter);
        Assert.Equal([false, true, false, true], switched);

        await cashier.PressAsync(DeskKey.F6);
        await cashier.TypeAsync(Cashier.StaffPin);
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("The system is stopped");
        Assert.Equal([false, true, false, true, false], switched);
        await cashier.SeesAsync("· Sana");
    }

    [Fact]
    public async Task A_manager_makes_a_backup_and_prints_a_test_page()
    {
        await using var node = await OpenNodeAsync();
        await node.Counter.SendAsync(new SavePrinters([new("Till", "127.0.0.1:1", "80mm")], [], []));
        await using var manager = await SignInAsync(node, "Hamza");
        await manager.PressAsync(DeskKey.F10, DeskKey.ControlB);
        await manager.SeesAsync("Online copy");
        await manager.ClickAsync("Backup", "Backup", "Back up now");
        await manager.SeesAsync("The backup is made while work continues.");
        await manager.PressAsync(DeskKey.Enter);
        await manager.SeesAsync("Backup started.");
        await manager.SeesAsync("Last backup ");
        await manager.SeesAsync("The records are safe");
        Assert.Single(node.Node.Backups!.List());

        await manager.PressAsync(DeskKey.ControlP);
        await manager.SeesAsync("== Printers ==");
        await manager.SeesAsync("Connected · Till");
        await manager.ClickAsync("Printers", "Till", "Print test page");
        await manager.SeesAsync("== Did the test page come out? ==");
        await manager.SeesAsync("Till: not connected. Check the power and the cable.");
    }

    [Fact]
    public async Task The_report_for_support_is_shown_before_it_is_saved_and_names_nobody()
    {
        await using var node = await OpenNodeAsync();
        await node.Counter.SendAsync(new SavePrinters([new("Till of Hamza", "127.0.0.1:1", "80mm")], [], []));
        await node.Counter.SendAsync(new PrintTestPage("Till of Hamza"));
        (string Name, string Text)? saved = null;
        var now = DateTimeOffset.UtcNow;
        await using var manager = await SignInAsync(node, "Hamza", change: options => options with
        {
            ReadFaults = (since, _) => [new ReportedFault(now, 3, "Error", "Desk", "System.InvalidOperationException", "App.Desk.Desk.GoAsync")],
            SaveFile = (name, text) =>
            {
                saved = (name, text);
                return $"C:\\Desktop\\{name}";
            },
        });
        await manager.PressAsync(DeskKey.F10);
        await manager.SeesAsync("Till of Hamza: not connected");
        await manager.PressAsync(DeskKey.ControlH);
        await manager.ClickAsync("Help", "Send a report to support");
        await manager.SeesAsync("Sales, customers, names of employees, PINs, keys");
        await manager.SeesAsync("System.InvalidOperationException, App.Desk.Desk.GoAsync, 3 times");
        await manager.SeesAsync("Free storage");
        Assert.DoesNotContain("The system gave no details", await manager.ReadAsync(), StringComparison.Ordinal);
        Assert.Null(saved);
        await manager.PressAsync(DeskKey.F5);
        await manager.SeesAsync("Report saved: C:");
        Assert.Matches(@"^support-\d{4}-\d\d-\d\d-\d{4}\.txt$", saved!.Value.Name);
        foreach (var part in new[] { "Server ", "Sharing ", "Printers ", "Tax ", "Backup ", $"{node.Site}", ProgramVersion.Current, "Problem, Off, 1" }) Assert.Contains(part, saved.Value.Text, StringComparison.Ordinal);
        foreach (var hidden in new[] { "Hamza", "Ayesha", "Sana", "Sample Business", Cashier.StaffPin, Cashier.OwnerPin, "127.0.0.1", node.Counter.Key.Reveal() })
            Assert.DoesNotContain(hidden, saved.Value.Text, StringComparison.OrdinalIgnoreCase);
        await manager.PressAsync(DeskKey.Escape);
        await manager.SeesAsync("== Help ==");
    }

    [Fact]
    public async Task A_report_can_also_be_made_while_the_server_is_stopped()
    {
        Directory.CreateDirectory(Path.Combine(_folder.FullName, "logs"));
        await File.WriteAllTextAsync(
            Path.Combine(_folder.FullName, "logs", $"{DateTime.UtcNow:yyyy-MM-dd}-001.log"),
            $$"""{"time":"{{DateTime.UtcNow:O}}","level":"Error","source":"App.Site.SiteNode","message":"Bilal","code":"site.not-started"}""", TestContext.Current.CancellationToken);
        await using var site = new OwnSite(Options(), new FakeService { State = SiteState.Stopped });
        await using var person = await StartAsync(site, prepares: false);
        await person.PressAsync(DeskKey.F10);
        await person.SeesAsync("The system is stopped");
        await person.PressAsync(DeskKey.ControlH);
        await person.SeesAsync("Start the system to continue.");
        await person.ClickAsync("Help", "Send a report to support");
        await person.SeesAsync("The system gave no details.");
        await person.SeesAsync("App.Site.SiteNode, site.not-started");
        Assert.DoesNotContain("Bilal", await person.ReadAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_sign_beside_the_clock_knows_the_state_and_leads_to_the_control_panel()
    {
        var service = new FakeService { State = SiteState.Running };
        await using var node = await OpenNodeAsync();
        await using var cashier = await SignInAsync(node, "Sana", service: service);
        await WaitForSignAsync(cashier, SignLevel.Good, "Everything works");
        await node.Counter.SendAsync(new SavePrinters([new("Till", "127.0.0.1:1", "80mm")], [], []));
        await node.Counter.SendAsync(new PrintTestPage("Till"));
        await WaitForSignAsync(cashier, SignLevel.Attention, "Problems: 1");

        await cashier.LookAsync(d =>
        {
            d.AskToRestart();
            return true;
        });
        await cashier.SeesAsync("== Restart the system ==");

        // A question stays open, whatever somebody presses beside the clock.
        await cashier.LookAsync(d =>
        {
            d.ShowCode();
            return true;
        });
        await cashier.SeesAsync("== Restart the system ==");
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("== Control panel ==");
        await cashier.LookAsync(d =>
        {
            d.ShowCode();
            return true;
        });
        await cashier.SeesAsync("== Phones and tablets ==");
        service.State = SiteState.Stopped;
        await WaitForSignAsync(cashier, SignLevel.Stopped, "The system is stopped");
        Assert.False(await cashier.LookAsync(d => d.Sign!.MayRestart));

        await using var second = await Cashier.StartAsync(node.Node.Address);
        Assert.Null(await second.LookAsync(d => d.Sign));
    }

    [Fact]
    public async Task Whoever_closes_the_window_can_keep_the_server_running()
    {
        await using var site = new OwnSite(Options(), new FakeService());
        var (hidden, ended) = (0, 0);
        await using var person = await StartAsync(site, change: options => options with { Hide = () => hidden++ });
        await person.SeesAsync("Business profile, step 1 of 4");
        await person.LeaveAsync(() => ended++);
        await person.SeesAsync("use the icon beside the clock");
        await person.PressAsync(DeskKey.F8);
        Assert.Equal((1, 0, true), (hidden, ended, site.IsInside));
        Assert.Null(await person.LookAsync(d => d.Dialog));
        await person.LeaveAsync(() => ended++);
        await person.PressAsync(DeskKey.Enter);
        Assert.Equal((1, 1), (hidden, ended));
    }

    [Fact]
    public async Task Opening_the_app_starts_a_service_that_was_off()
    {
        var service = new FakeService { State = SiteState.Stopped };
        await using var site = new OwnSite(Options(), service);
        await site.StartAsync(TestContext.Current.CancellationToken);
        Assert.Equal((SiteState.Running, false), (service.State, site.IsInside));
    }

    [Fact]
    public async Task A_part_that_does_not_work_is_named_with_the_next_step()
    {
        await using var node = await OpenNodeAsync();
        await node.Counter.SendAsync(new SavePrinters([new("Till", "127.0.0.1:1", "80mm")], [], []));
        await node.Counter.SendAsync(new PrintTestPage("Till"));
        await using var cashier = await SignInAsync(node, "Sana");
        await cashier.PressAsync(DeskKey.F10);
        await cashier.SeesAsync("One thing needs attention");
        await cashier.SeesAsync("Till: not connected");
        await cashier.SeesAsync("Check the power and the cable. Waiting prints follow automatically.");
        await cashier.SeesAsync("Printers · Till: not connected · Needs attention");

        // A cashier cannot help there, so no button offers it. A manager has one button for exactly this.
        await cashier.PressInVainAsync(DeskKey.F5);
        await cashier.PressAsync(DeskKey.F11);
        await cashier.SignInAsync("Hamza", Cashier.StaffPin);
        await cashier.PressAsync(DeskKey.F10);
        await cashier.SeesAsync("F5 Print test page");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("== Did the test page come out? ==");
    }

    [Fact]
    public void Every_state_of_every_part_has_a_sentence_and_a_next_step_in_both_languages()
    {
        var source = File.ReadAllText(Path.Combine(Repository.Root, "src/Apps/App.Site/Health/PartsWatch.cs"));
        (SitePart Part, string Code)[] states =
        [
            .. Regex.Matches(source, """SitePart\.(\w+), PartLevel\.\w+, (?:last is null \? )?"([a-z-]+)"(?: : "([a-z-]+)")?""")
                .SelectMany(m => m.Groups.Values.Skip(2).Where(g => g.Success).Select(g => (Enum.Parse<SitePart>(m.Groups[1].Value), g.Value))),
            .. Regex.Matches(source, """Say\(PartLevel\.\w+, (?:[^"]*\? )?"([a-z-]+)"(?: : "([a-z-]+)")?""")
                .SelectMany(m => m.Groups.Values.Skip(1).Where(g => g.Success).Select(g => (SitePart.Tax, g.Value))),
            .. Regex.Matches(source, """SayLicence\(PartLevel\.\w+, "([a-z-]+)""").Select(m => (SitePart.Licence, m.Groups[1].Value)),
            .. PartsWatch.Damaged().Concat(PartRows.Stopped).Concat(PartRows.Silent).Select(p => (p.Part, p.Code)),
        ];
        Assert.True(states.Distinct().Count() > 30, $"Only {states.Distinct().Count()} were found.");
        foreach (var language in new[] { "en", "ur" })
        {
            var words = new DeskWords([]) { Language = language };
            Assert.All(states.Distinct(), state =>
            {
                var row = Assert.Single(PartRows.Describe(words, [new PartState(state.Part, PartLevel.Off, state.Code) { Name = state.Part == SitePart.Licence ? null : "PRA", Count = 2, At = DateTimeOffset.UnixEpoch }], TimeZoneInfo.Utc));
                Assert.DoesNotContain('{', $"{row.Title}{row.Middle}{row.Detail}");
                if (state.Code != "running") Assert.EndsWith(language == "ur" ? "۔" : ".", row.Detail, StringComparison.Ordinal);
            });
        }
    }

    [Fact]
    public async Task Another_computer_has_no_control_panel()
    {
        await using var node = await Cashier.OpenNodeAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Hamza");
        await cashier.PressInVainAsync(DeskKey.F10);
        Assert.DoesNotContain("Control panel", await cashier.ReadAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Everything_can_be_read_in_Urdu()
    {
        await using var node = await OpenNodeAsync();
        await using var manager = await SignInAsync(node, "Hamza");
        await manager.PressAsync(DeskKey.F12, DeskKey.F10);
        await manager.SeesAsync("== کنٹرول پینل ==");
        foreach (var (key, words) in new[] { (DeskKey.ControlD, "فون اور ٹیبلٹ"), (DeskKey.ControlP, "پرنٹر"), (DeskKey.F7, "کنکشن"), (DeskKey.ControlB, "پہلا بیک اپ آج رات ہو گا"), (DeskKey.ControlH, "ٹیکنیشن کے لیے") })
        {
            await manager.PressAsync(key);
            await manager.SeesAsync(words);
            Assert.DoesNotMatch("[a-z]{4,} [a-z]{2,}", await manager.ReadAsync());
        }
    }

    [Fact]
    public async Task The_app_on_a_second_computer_explains_the_certificate_and_then_works_with_encryption()
    {
        await using var node = await OpenNodeAsync();
        await node.Counter.SendAsync(new ShareOverNetwork(true));
        for (var i = 0; node.Node.AddressForOthers is null && i < 400; i++) await Task.Delay(20, TestContext.Current.CancellationToken);

        // For a computer in the building, as "::1" is this computer itself.
        var other = AppStart.Read(["--connect", node.Node.AddressForOthers!.Replace("[::1]", "192.168.1.10", StringComparison.Ordinal)])!.OtherComputer!;
        var address = new UriBuilder(other) { Host = "[::1]" }.Uri;

        // Nothing is sent before the main computer has proved who it is.
        await using (var stranger = await Cashier.StartAsync(address))
        {
            await stranger.SeesAsync("This computer does not trust the main computer yet.");
            await stranger.SeesAsync("in the browser of this computer");
        }

        using var http = new HttpClient();
        var authority = await http.GetByteArrayAsync(new Uri(new Uri(node.Node.AddressForOthers!), ScreenPages.CertificateAddress), TestContext.Current.CancellationToken);
        await using var second = await Cashier.StartAsync(address, line: new BadLine(Screen.CreateTrusting(authority)));
        await second.SeesAsync("Device name");
        await second.TypeAsync("Second PC");
        await second.PressAsync(DeskKey.Enter);
        await second.SeesAsync("Waiting for approval");
        await Cashier.ApproveAsync(node);
        await second.SignInAsync("Hamza", Cashier.StaffPin);
    }

    private static async Task WaitForSignAsync(Cashier person, SignLevel level, string text)
    {
        for (var i = 0; i < 400; i++)
        {
            if (await person.LookAsync(d => (d.Sign!.Level, d.Sign.Text)) is var now && now.Level == level && now.Text.Contains(text, StringComparison.Ordinal)) return;
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        Assert.Fail($"The sign never says {level}: {text}");
    }

    private static Task<IReadOnlyList<App.Printing.DotImage>> PictureAsync(Cashier manager) => manager.LookAsync(d => (d.Screen as IPictureScreen)?.Picture ?? []);

    private static async Task AddTechnicianAsync(TestNode node)
    {
        await node.Counter.SendAsync(new SaveStaffMember(node.Staff[StaffRole.Technician], "Usman", StaffRole.Technician));
        await node.Counter.SendAsync(new SetPin(node.Staff[StaffRole.Technician], new SecretText(Cashier.StaffPin)));
    }

    /// <summary>The second address of every computer stands for the network of the building.</summary>
    private static async Task<TestNode> OpenNodeAsync()
    {
        var node = await Cashier.OpenRestaurantAsync();
        node.Change = options => options with { ReadNetworks = () => ["[::1]"] };
        await node.RestartAsync(null, new RestaurantModule());
        return node;
    }

    /// <summary>The system runs beside the app.</summary>
    private async Task<Cashier> SignInAsync(TestNode node, string person, BadLine? line = null, FakeService? service = null, Func<DeskOptions, DeskOptions>? change = null)
    {
        var site = new OwnSite(new SiteNodeOptions(_folder.FullName) { Address = node.Node.Address.ToString() }, service ?? new FakeService());
        var cashier = await StartAsync(site, line: line, change: change);
        await cashier.SeesAsync("Device name");
        await cashier.TypeAsync("Counter PC");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Waiting for approval");
        await Cashier.ApproveAsync(node);
        await cashier.SignInAsync(person, Cashier.StaffPin);
        return cashier;
    }

    private static Task<Cashier> StartAsync(OwnSite site, bool prepares = true, BadLine? line = null, Func<DeskOptions, DeskOptions>? change = null) => Cashier.StartAsync(site.Address, line: line, change: options => (change?.Invoke(options) ?? options) with
    {
        Prepare = prepares ? site.StartAsync : _ => Task.CompletedTask,
        Control = site,
        HoldsSite = () => site.IsInside,
    });

    private SiteNodeOptions Options()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return new(_folder.FullName) { Address = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}", Modules = [new RestaurantModule()] };
    }
}
