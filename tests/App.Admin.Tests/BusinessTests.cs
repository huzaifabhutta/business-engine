using System.Text.Json;
using App.Cloud.Tests.Online;
using Engine.Storage.Tests;

namespace App.Admin.Tests;

/// <summary>What our team does for businesses.</summary>
public sealed class BusinessTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_business_stands_in_the_list_with_its_owner_and_one_branch_that_is_not_connected()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var added = await admin.AddAsync();
        Assert.Matches("^([A-Z2-7]{4}-){3}[A-Z2-7]{4}$", added.Key);

        var row = (await admin.DoAsync("ListBusinesses")).EnumerateArray().Single(b => b.GetProperty("businessId").GetGuid() == added.Business);
        Assert.Equal(("Karachi Darbar", "Nadia", "0300 1234567", 1), (Text(row, "name"), Text(row, "ownerName"), Text(row, "phone"), row.GetProperty("sites").GetArrayLength()));
        Assert.Empty(row.GetProperty("needs").EnumerateArray());

        var page = await ReadAsync(admin, added.Business);
        var branch = Assert.Single(page.GetProperty("sites").EnumerateArray());
        Assert.Equal((false, false, false), (branch.GetProperty("isConnected").GetBoolean(), branch.GetProperty("hasRecords").GetBoolean(), page.GetProperty("hasOwnerJoined").GetBoolean()));
        Assert.Equal(cloud.Time.Now.AddDays(7), branch.GetProperty("keyEndsAt").GetDateTimeOffset(), TimeSpan.FromMinutes(1));

        using (await admin.JoinAsOwnerAsync(added, "nadia@example.com")) Assert.True((await ReadAsync(admin, added.Business)).GetProperty("hasOwnerJoined").GetBoolean());
        await admin.DoAsync("ChangeContact", new { businessId = added.Business, ownerName = "Nadia Khan", phone = "+92 42 1112223" });
        Assert.Equal("Nadia Khan", Text((await ReadAsync(admin, added.Business)).GetProperty("business"), "ownerName"));
    }

    [Theory]
    [InlineData("businessName", "", "settings.name-invalid")]
    [InlineData("ownerName", "A name that is much longer than any name that fits on a receipt of 80 mm", "settings.name-invalid")]
    [InlineData("siteCode", "GUL-2", "settings.code-invalid")]
    [InlineData("area", "XYZ", "request.invalid")]
    [InlineData("language", "de", "request.invalid")]
    [InlineData("phone", "call me", "phone.invalid")]
    public async Task A_business_with_a_wrong_entry_is_refused_and_nothing_is_kept(string field, string value, string refusal)
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var before = await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM site_settings");
        Assert.Equal(refusal, await admin.RefusalAsync("AddBusiness", new Dictionary<string, string>(TeamAtWork.Form) { [field] = value }));
        Assert.Equal(before, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM site_settings"));
        Assert.Equal(0, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM business_contacts"));
    }

    [Fact]
    public async Task Another_branch_has_a_key_of_its_own_and_the_same_owner_sees_both_without_a_new_link()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var added = await admin.AddAsync();
        using var owner = await admin.JoinAsOwnerAsync(added, "nadia@example.com");
        await PayAsync(admin, added.Business, 12_000, cloud, 30);

        var branch = new { businessId = added.Business, siteName = "DHA", siteCode = "DHA", address = "Phase 5", area = "PRA" };
        var second = TeamAtWork.Read(await admin.DoAsync("AddBranch", branch));
        Assert.Equal((added.Business, true, true), (second.Business, second.Site != added.Site, second.Key != added.Key));
        Assert.Equal("settings.code-used", await admin.RefusalAsync("AddBranch", branch));
        Assert.Equal("settings.missing", await admin.RefusalAsync("AddBranch", branch with { businessId = Guid.NewGuid() }));

        Assert.Equal(2, (await owner.AskAsync("ListSites")).GetArrayLength());
        Assert.Equal(["DHA", "Gulberg"], (await ReadAsync(admin, added.Business)).GetProperty("sites").EnumerateArray().Select(s => Text(s, "name")));

        // It is paid as long as the first one.
        Assert.Equal(1, await cloud.Pair.Cloud.ReadAsync<int>($"SELECT COUNT(DISTINCT paid_until) FROM issued_licences WHERE business_id = '{added.Business}'"));
        Assert.Equal(2, await cloud.Pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM issued_licences WHERE business_id = '{added.Business}'"));
    }

    [Fact]
    public async Task A_payment_moves_the_paid_day_counts_once_and_a_correction_takes_its_place()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var added = await admin.AddAsync();
        var today = DateOnly.FromDateTime(cloud.Time.Now.UtcDateTime);
        var payment = new { paymentId = Guid.NewGuid(), businessId = added.Business, amount = 12_000.50m, way = "Bank", paidOn = today, paidUntil = today.AddDays(30), note = "January" };
        await admin.DoAsync("RecordPayment", payment);
        await admin.DoAsync("RecordPayment", payment);
        var page = await ReadAsync(admin, added.Business);
        var kept = Assert.Single(page.GetProperty("payments").EnumerateArray());
        Assert.Equal((12_000.50m, "Bank", "Huma", "January"), (decimal.Parse(kept.GetProperty("amount").ToString(), System.Globalization.CultureInfo.InvariantCulture), Text(kept, "way"), Text(kept, "recordedBy"), Text(kept, "note")));
        Assert.Equal($"{today.AddDays(30):yyyy-MM-dd}", Text(page.GetProperty("business"), "paidUntil"));

        // It was typed for the wrong month. Both entries stay, and the last one counts.
        await admin.DoAsync("RecordPayment", payment with { paymentId = Guid.NewGuid(), amount = -1_000m, paidUntil = today.AddDays(20) });
        page = await ReadAsync(admin, added.Business);
        Assert.Equal((2, $"{today.AddDays(20):yyyy-MM-dd}"), (page.GetProperty("payments").GetArrayLength(), Text(page.GetProperty("business"), "paidUntil")));

        foreach (var (wrong, refusal) in new[]
        {
            (payment with { paymentId = Guid.NewGuid(), amount = 0 }, "request.invalid"), (payment with { paymentId = Guid.NewGuid(), way = "Gold" }, "request.invalid"),
            (payment with { paymentId = Guid.NewGuid(), paidOn = today.AddDays(3) }, "payment.in-future"), (payment with { paymentId = Guid.NewGuid(), paidUntil = today.AddYears(20) }, "licence.date-invalid"),
            (payment with { paymentId = Guid.NewGuid(), businessId = Guid.NewGuid() }, "settings.missing"),
        })
        {
            Assert.Equal(refusal, await admin.RefusalAsync("RecordPayment", wrong));
        }

        Assert.Equal(2, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM licence_payments"));
    }

    [Fact]
    public async Task Whoever_is_late_with_a_payment_comes_first_and_whoever_is_due_soon_is_named_too()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var (fine, late, soon) = (await admin.AddAsync(name: "Alpha"), await admin.AddAsync(name: "Beta"), await admin.AddAsync(name: "Gamma"));
        await PayAsync(admin, fine.Business, 100, cloud, 60);
        await PayAsync(admin, late.Business, 100, cloud, -3);
        await PayAsync(admin, soon.Business, 100, cloud, 5);
        var names = new[] { fine.Business, late.Business, soon.Business };
        var rows = (await admin.DoAsync("ListBusinesses")).EnumerateArray().Where(b => names.Contains(b.GetProperty("businessId").GetGuid())).ToArray();
        Assert.Equal(["Beta payment.late 3", "Gamma payment.due 5", "Alpha"], rows.Select(r =>
            string.Join(' ', [Text(r, "name"), .. r.GetProperty("needs").EnumerateArray().Select(n => $"{Text(n, "code")} {n.GetProperty("count").GetInt64()}")])));
    }

    [Fact]
    public async Task A_stopped_licence_is_shown_and_goes_on_when_it_is_continued()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var added = await admin.AddAsync();
        foreach (var isStopped in new[] { true, false })
        {
            await admin.DoAsync("StopLicence", new { businessId = added.Business, siteId = added.Site, isStopped });
            Assert.Equal(isStopped, (await ReadAsync(admin, added.Business)).GetProperty("sites")[0].GetProperty("isStopped").GetBoolean());
        }

        // The owner finds it in the activity log of the branch.
        Assert.Equal(2, await cloud.Pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM audit_entries WHERE business_id = '{added.Business}' AND action IN ('licence.stopped', 'licence.continued')"));
    }

    [Fact]
    public async Task No_answer_shows_what_a_business_sold_or_any_secret()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await cloud.Pair.SendAllAsync();
        await using var admin = await TeamAtWork.StartAsync(cloud);
        var added = await admin.AddAsync();
        var business = cloud.Pair.Sender.BusinessId;
        var said = string.Concat(
            await admin.DoAsync("ListBusinesses"), await ReadAsync(admin, business), await ReadAsync(admin, added.Business), await admin.DoAsync("ListTeam"), await admin.DoAsync("ListActions"));
        Assert.Contains(added.Business.ToString(), said, StringComparison.Ordinal);
        foreach (var secret in new[] { added.Key, "pbkdf2", "PasswordHash", "sealed", "net_paisa", "\"staff\"", "invoice\"", TeamAtWork.Password }) Assert.DoesNotContain(secret, said, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, await cloud.Pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM team_actions WHERE details_json LIKE '%{added.Key}%'"));
    }

    private static string? Text(JsonElement of, string name) => of.GetProperty(name).GetString();

    private static Task<JsonElement> ReadAsync(TeamAtWork admin, Guid business) => admin.DoAsync("ReadBusiness", new { businessId = business });

    private static Task<JsonElement> PayAsync(TeamAtWork admin, Guid business, decimal amount, OnlineCloud cloud, int days)
    {
        Cancel.ThrowIfCancellationRequested();
        var today = DateOnly.FromDateTime(cloud.Time.Now.UtcDateTime);
        return admin.DoAsync("RecordPayment", new { paymentId = Guid.NewGuid(), businessId = business, amount, way = "Cash", paidOn = today, paidUntil = today.AddDays(days), note = (string?)null });
    }
}
