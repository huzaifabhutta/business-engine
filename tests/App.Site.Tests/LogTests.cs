using System.Text.Json;
using App.Site.Logs;
using Engine.Contracts.Cash;
using Engine.Contracts.Customers;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Modules.Clothing.Sample;

namespace App.Site.Tests;

public sealed class LogTests
{
    private const string Phone = "0300 1234567";

    [Fact]
    public async Task The_logs_of_a_full_day_contain_every_command_but_no_pin_key_code_or_phone_number()
    {
        await using var node = await TestNode.OpenAsync(new ClothingModule());
        var tablet = await node.AddTabletAsync();
        var customer = Guid.NewGuid();
        var sale = ApiAnswerTests.Sell(node, 2);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await node.Counter.SendAsync(new MoveCash(node.Counter.Device, CashMoveKind.PaidOut, 50, $"Phone card {Phone}"));
        await node.Counter.SendAsync(new SaveContact(customer, "Bilal", Phone));
        await node.Counter.SendAsync(sale);
        await node.Counter.SendAsync(new IssueReceipt(sale.Sale.SaleId, ReceiptMedium.Paper));
        await node.Counter.SendAsync(new ReturnGoods(new ReturnDraft(
            Guid.NewGuid(), sale.Sale.SaleId, [new(sale.Sale.Lines[0].LineId, 1, true)], [new Payment(PaymentMethod.Cash, 116, null)], $"Call {Phone}")));
        await node.Counter.SendAsync(new PlaceOrder(ApiAnswerTests.Order(node) with
        {
            Fulfilment = new Fulfilment(FulfilmentMethod.Delivery, customer, "Street 5", null),
        }));
        await node.Counter.SendAsync(new SaveVariant(Guid.NewGuid(), node.Tea.ItemId, "M", Phone, 1_800));
        await node.Counter.AskAsync(new RunReport("SalesSummary", [node.Site], today, today));

        // Mistakes are where secrets slip into logs most easily.
        const string wrongPin = "90817263";
        Assert.Equal(SignInStatus.WrongPin, (await tablet.SendAsync(new SignIn(new SecretText(wrongPin)))).Status);
        Assert.Equal("contact.name-missing", (await node.Counter.RefusalAsync(new SaveContact(customer, " ", Phone))).Code);
        using (await node.Counter.SendAsync(HttpMethod.Post, "/v1/commands/SignIn", new StringContent($"{{\"pin\":{wrongPin}"))) { }
        using (await node.Counter.SendAsync(HttpMethod.Get, $"/v1/changes?after={Phone}")) { }
        var command = Guid.NewGuid();
        await node.Counter.SendAsync(new SetPin(node.Staff[StaffRole.Manager], new SecretText("55512345")), command);
        await node.Node.DisposeAsync();

        var log = node.ReadLogs();
        string[] secrets =
        [
            TestNode.OwnerPin.Reveal(), TestNode.OperatorPin.Reveal(), wrongPin, "55512345", node.Counter.Key.Reveal(), node.Counter.Code!,
            tablet.Key.Reveal(), tablet.Code!, Phone, "03001234567", "1234567", "Bilal", "Street 5",
        ];
        Assert.All(secrets, s => Assert.DoesNotContain(s, WithoutIds(log), StringComparison.OrdinalIgnoreCase));

        var lines = log.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => JsonDocument.Parse(l).RootElement).ToArray();
        string[] expected = ["SetUpSite", "SignIn", "SaveContact", "CompleteSale", "IssueReceipt", "ReturnGoods", "PlaceOrder", "clothing.SaveVariant", "RunReport", "SetPin"];
        Assert.Subset(lines.Select(l => l.GetProperty("operation").GetString()!).ToHashSet(), expected.ToHashSet());
        var pin = Assert.Single(lines, l => l.TryGetProperty("commandId", out var id) && id.GetGuid() == command);
        Assert.Equal(("SetPin", "done", node.Staff[StaffRole.Owner]), (
            pin.GetProperty("operation").GetString(), pin.GetProperty("outcome").GetString(), pin.GetProperty("userId").GetGuid()));
    }

    [Fact]
    public async Task A_fault_is_explained_in_the_log_and_not_to_the_caller()
    {
        await using var node = await TestNode.OpenAsync();
        await node.DamageAsync("DROP TABLE contacts");
        using var response = await node.Counter.PostAsync(new SaveContact(Guid.NewGuid(), "Bilal", Phone));
        var answer = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("engine.failed", answer, StringComparison.Ordinal);
        Assert.DoesNotContain("contacts", answer, StringComparison.OrdinalIgnoreCase);

        await node.Node.DisposeAsync();
        Assert.Contains("no such table", node.ReadLogs(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Call 0300 1234567 now", "Call ***567 now")]
    [InlineData("+92 300-1234567", "***567")]
    [InlineData("(042) 35761234", "***234")]
    [InlineData("order 123456 of 2,204", "order 123456 of 2,204")]
    [InlineData("id 0199f3a2-7b10-7000-8000-123456789012", "id 0199f3a2-7b10-7000-8000-123456789012")]
    [InlineData("id 11111111-2222-7333-8444-555555555555", "id 11111111-2222-7333-8444-555555555555")]
    public void Long_numbers_are_hidden_but_ids_stay(string text, string expected) => Assert.Equal(expected, LogLine.Hide(text));

    [Fact]
    public void Logs_are_deleted_after_30_days_or_when_they_become_too_large()
    {
        var folder = Directory.CreateTempSubdirectory("engine-logs");
        try
        {
            var today = new DateOnly(2026, 12, 28);
            void Add(string name, long size)
            {
                using var file = File.Create(Path.Combine(folder.FullName, name));
                file.SetLength(size);
            }

            string Left() => string.Join(' ', folder.GetFiles().Select(f => f.Name).Order());
            Add("2026-11-28-001.log", 10);
            Add("2026-11-29-001.log", 10);
            Add("notes.txt", 10);
            Add("other.log", 10);
            LogFiles.Clean(folder.FullName, today);
            Assert.Equal("2026-11-29-001.log notes.txt other.log", Left());

            for (var day = 1; day <= 25; day++) Add($"2026-12-{day:00}-001.log", LogFiles.LargestFile);
            LogFiles.Clean(folder.FullName, today);
            Assert.True(folder.GetFiles("2026-*").Sum(f => f.Length) + LogFiles.LargestFile <= LogFiles.LargestTotal);
            Assert.StartsWith("2026-12-02-001.log", Left(), StringComparison.Ordinal);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void A_full_file_is_followed_by_another_and_a_new_day_starts_a_new_one()
    {
        var folder = Directory.CreateTempSubdirectory("engine-logs");
        try
        {
            var time = new ManualTime(new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero));
            using (var full = File.Create(Path.Combine(folder.FullName, "2026-12-28-001.log"))) full.SetLength(LogFiles.LargestFile);
            Write(time, "second file");
            time.Now += TimeSpan.FromDays(1);
            Write(time, "next day");
            Assert.Equal("second file\n", File.ReadAllText(Path.Combine(folder.FullName, "2026-12-28-002.log")));
            Assert.Equal("next day\n", File.ReadAllText(Path.Combine(folder.FullName, "2026-12-29-001.log")));
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        void Write(ManualTime time, string line)
        {
            using var files = new LogFiles(folder.FullName, time);
            files.Add(line);
        }
    }

    /// <summary>IDs are random, so by chance they can contain a PIN.</summary>
    private static string WithoutIds(string log) =>
        System.Text.RegularExpressions.Regex.Replace(log, "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}", "ID");
}
