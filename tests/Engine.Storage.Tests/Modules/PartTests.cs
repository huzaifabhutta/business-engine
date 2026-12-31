using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Customers;
using Engine.Contracts.Events;
using Engine.Contracts.Modules;
using Engine.Contracts.Queries;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Runtime.Json;
using Engine.Runtime.Modules;
using Engine.Runtime.Settings;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Modules;

/// <summary>A business does without a part of a module or of the engine.</summary>
public sealed class PartTests(PostgresServer server)
{
    private const string Fitting = "shop.fitting";

    [Theory]
    [OnEachDatabase]
    public async Task While_a_part_is_off_nothing_of_it_works_or_is_seen_and_afterwards_everything_is_there_again(DatabaseKind kind)
    {
        var shop = new Shop();
        await using var till = await OpenAsync(kind, shop);
        await till.SendAsync(new WriteNote("before"));
        await SellAsync(till);
        Assert.Equal(["before", "sold"], await till.Site.AskAsync(new ReadNotes()));

        Assert.Equal([Fitting], await till.SendAsync(new SwitchPart(Fitting, false)));
        Assert.Equal("module.off", await till.RefusalAsync(new WriteNote("meanwhile")));
        Assert.Equal("module.off", await RefusalAsync(() => till.Site.AskAsync(new ReadNotes())));
        Assert.Equal("report.unknown", await RefusalAsync(() => till.Site.AskAsync(Report(till))));
        Assert.Empty((await SellAsync(till)).Notes);
        Assert.DoesNotContain(await till.Site.AskAsync(new ListReports()), r => r.Name == "shop.fittings");
        Assert.Equal("kept", await till.SendAsync(new DoOther()));

        Assert.Empty(await till.SendAsync(new SwitchPart(Fitting, true)));
        Assert.Equal(["before", "sold"], await till.Site.AskAsync(new ReadNotes()));
        Assert.Equal("fitted", Assert.Single((await SellAsync(till)).Notes).Value);
        Assert.NotNull(await till.Site.AskAsync(Report(till)));
    }

    [Fact]
    public async Task What_is_still_open_is_named_and_must_be_finished_first()
    {
        var shop = new Shop { Open = ["Room 3", "Room 5"] };
        await using var till = await OpenAsync(DatabaseKind.Sqlite, shop);
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => till.SendAsync(new SwitchPart(Fitting, false)));
        Assert.Equal(("module.in-use", "Still open: Room 3, Room 5."), (refusal.Code, refusal.Message));
        Assert.Equal(["Room 3", "Room 5"], (await FindAsync(till, Fitting)).StillOpen);

        // A whole module has the open work of its parts.
        Assert.Equal("module.in-use", await till.RefusalAsync(new SwitchModule("shop", false)));

        shop.Open = [];
        await till.SendAsync(new SwitchPart(Fitting, false));
        shop.Open = ["Room 7"];
        var off = await FindAsync(till, Fitting);
        Assert.Equal((false, false, 0), (off.IsModule, off.IsOn, off.StillOpen.Count));
        await till.SendAsync(new SwitchModule("shop", false));
    }

    [Fact]
    public async Task Only_an_owner_switches_and_only_parts_that_exist_and_twice_is_the_same_as_once()
    {
        await using var till = await OpenAsync(DatabaseKind.Sqlite, new Shop());
        for (var i = 0; i < 2; i++) Assert.Equal([Fitting], await till.SendAsync(new SwitchPart(Fitting, false)));
        for (var i = 0; i < 2; i++) Assert.Empty(await till.SendAsync(new SwitchPart(Fitting, true)));
        foreach (var unknown in new[] { "shop", "shop.other", "fitting", "" })
            Assert.Equal("module.missing", await till.RefusalAsync(new SwitchPart(unknown, false)));

        till.Site.Role = StaffRole.Manager;
        Assert.Equal("permission.missing", await till.RefusalAsync(new SwitchPart(Fitting, false)));
        Assert.Equal("permission.missing", await RefusalAsync(() => till.Site.AskAsync(new ReadParts())));
    }

    [Fact]
    public async Task Everything_is_on_with_settings_from_before_and_an_unknown_name_stops_nothing()
    {
        await using var till = await OpenAsync(DatabaseKind.Sqlite, new Shop());
        var parts = await till.Site.AskAsync(new ReadParts());
        Assert.Equal([("shop", true, true), (Fitting, false, true), (EngineParts.Credit, false, true), (EngineParts.Collecting, false, true)], parts.Select(p => (p.Name, p.IsModule, p.IsOn)));

        var settings = Sample.Settings(till.Site.Staff) with { Modules = ["shop"] };
        var before = JsonSerializer.SerializeToNode(settings, EngineJson.Options)!.AsObject();
        Assert.True(before.Remove("partsOff"));
        Assert.Empty(JsonSerializer.Deserialize<SiteSettings>(before, EngineJson.Options)!.PartsOff);

        await till.SendAsync(new ApplySettings(settings with { PartsOff = ["shop.from-a-newer-version", "another.part"] }));
        await till.SendAsync(new WriteNote("still works"));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Without_sales_on_account_nobody_buys_or_pays_that_way_and_first_everyone_pays_what_they_owe(DatabaseKind kind)
    {
        await using var till = await OpenAsync(kind, new Shop());
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.CustomerCredit, 2_204))));
        Assert.Equal("module.in-use", await till.RefusalAsync(new SwitchPart(EngineParts.Credit, false)));
        Assert.Single((await FindAsync(till, EngineParts.Credit)).StillOpen);

        await till.SendAsync(new ReceiveCustomerPayment(till.Customer, Till.Pay(PaymentMethod.Cash, 2_204)));
        await till.SendAsync(new SwitchPart(EngineParts.Credit, false));
        Assert.Equal("module.off", await till.RefusalAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.CustomerCredit, 2_204)))));
        Assert.Equal("module.off", await till.RefusalAsync(new ReceiveCustomerPayment(till.Customer, Till.Pay(PaymentMethod.Cash, 10))));
        await SellAsync(till);
    }

    [Fact]
    public void A_wrong_or_repeated_part_stops_the_start()
    {
        AssertStops("must be small letters", r => r.AddPart("Fitting Room"));
        AssertStops("two parts with the name 'shop.fitting'", r => { r.AddPart("fitting"); r.AddPart("fitting"); });
        AssertStops("cannot have parts", r => r.AddPart("fitting").AddPart("more"));
        AssertStops("must start with 'shop.'", r => r.AddPart("fitting").AddPermission("sales.fit", "Fit", StaffRole.Operator));
        AssertStops("define the attribute 'colour'", r =>
        {
            r.AddAttribute(new AttributeDefinition("colour", AttributeKind.Text, null));
            r.AddPart("fitting").AddAttribute(new AttributeDefinition("colour", AttributeKind.Text, null));
        });
    }

    private static void AssertStops(string reason, Action<IModuleRegistry> register) => Assert.Contains(
        reason, Assert.Throws<InvalidOperationException>(() => new ModuleHost([new FakeModule("shop", register)])).Message, StringComparison.Ordinal);

    private static async Task<PartInfo> FindAsync(Till till, string name) => Assert.Single(await till.Site.AskAsync(new ReadParts()), p => p.Name == name);

    private static async Task<string> RefusalAsync(Func<Task> ask) => (await Assert.ThrowsAsync<CommandRefusedException>(ask)).Code;

    private static RunReport Report(Till till) => new("shop.fittings", [till.Site.Site], new(2026, 12, 28), new(2026, 12, 28));

    private static async Task<Receipt> SellAsync(Till till)
    {
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sale));
        return await till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper));
    }

    private async Task<Till> OpenAsync(DatabaseKind kind, Shop shop) =>
        await Till.OpenAsync(await TestSite.CreateAsync(kind, server, [new FakeModule("shop", shop.Register)]), "shop");

    private sealed record WriteNote(string Text) : ICommand<string>;

    private sealed record DoOther : ICommand<string>;

    private sealed record ReadNotes : IQuery<IReadOnlyList<string>>;

    /// <summary>A shop whose fitting rooms are a part that it can do without.</summary>
    private sealed class Shop : IOpenWork, IReceiptNoteSource, IEventReaction, IReport, IModuleCommandHandler<WriteNote, string>, IModuleCommandHandler<DoOther, string>,
        IModuleQueryHandler<ReadNotes, IReadOnlyList<string>>
    {
        public IReadOnlyList<string> Open { get; set; } = [];

        public string Name => "shop.fittings";

        public string RequiredPermission => "shop.fit";

        string IModuleCommandHandler<WriteNote, string>.Permission => "shop.fit";

        string IModuleCommandHandler<DoOther, string>.Permission => "sales.sell";

        string IModuleQueryHandler<ReadNotes, IReadOnlyList<string>>.Permission => "shop.fit";

        public void Register(IModuleRegistry registry)
        {
            registry.AddCommand<DoOther, string>(this);
            var part = registry.AddPart("fitting");
            part.AddStructureStep("notes", FakeModule.Table("shop_notes"));
            part.AddPermission("shop.fit", "Fit", StaffRole.Operator);
            part.AddCommand<WriteNote, string>(this);
            part.AddQuery(this);
            part.AddEventReaction("sale.completed", this);
            part.AddReceiptNotes(this);
            part.AddReport(this);
            part.AddOpenWork(this);
        }

        public async Task<string> HandleAsync(WriteNote command, ModuleContext context, CancellationToken cancel)
        {
            await WriteAsync(command.Text, context, cancel);
            return command.Text;
        }

        public Task<string> HandleAsync(DoOther command, ModuleContext context, CancellationToken cancel) => Task.FromResult("kept");

        public Task<IReadOnlyList<string>> HandleAsync(ReadNotes query, ModuleContext context, CancellationToken cancel) => context.Tables.QueryAsync(
            "SELECT note FROM shop_notes WHERE business_id = @business ORDER BY note", r => r.Text("note"), cancel);

        public Task ReactAsync(EventEnvelope engineEvent, ModuleContext context, CancellationToken cancel) => WriteAsync("sold", context, cancel);

        public Task<IReadOnlyList<string>> FindAsync(ModuleContext context, CancellationToken cancel) => Task.FromResult(Open);

        public ValueTask<IReadOnlyList<ReceiptNote>> GetNotesAsync(Guid documentId, ModuleContext context, CancellationToken cancel) =>
            ValueTask.FromResult<IReadOnlyList<ReceiptNote>>([new ReceiptNote("Fitting", "fitted")]);

        public Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel) => Task.FromResult(new ReportTable([], []));

        private static Task<int> WriteAsync(string note, ModuleContext context, CancellationToken cancel) => context.Tables.ExecuteAsync(
            "INSERT INTO shop_notes (business_id, note) VALUES (@business, @note)", cancel, ("note", note));
    }
}
