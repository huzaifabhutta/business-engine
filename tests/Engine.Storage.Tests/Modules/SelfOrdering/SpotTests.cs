using System.Buffers.Text;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Storage.Tests.Sales;
using Modules.Clothing.Sample;
using Modules.SelfOrdering;
using Modules.SelfOrdering.Spots;

namespace Engine.Storage.Tests.Modules.SelfOrdering;

public sealed class SpotTests(PostgresServer server)
{
    private const string Page = "https://orders.example.com/o";

    private static readonly Dictionary<string, string> Place = new() { ["room"] = "12", ["نوٹ"] = "کھڑکی" };

    [Theory]
    [OnEachDatabase]
    public async Task A_code_opens_its_spot_and_stays_the_same_when_the_name_changes(DatabaseKind kind)
    {
        await using var till = await OpenAsync(kind);
        var (window, door) = (Create(" Window "), Create("Door"));
        var code = await till.SendAsync(new SaveSpot(window));
        Assert.NotEqual(code, await till.SendAsync(new SaveSpot(door)));
        Assert.Equal(new SpotCode(till.Site.Business, till.Site.Site, window.SpotId), SpotCode.TryRead(code, out var read) ? read : null);

        var opened = await FindAsync(till, code);
        Assert.Equal((window.SpotId, "Window", "room"), (opened.SpotId, opened.Name, opened.Channel));
        Assert.Equal(Place, opened.Attributes);

        Assert.Equal(code, await till.SendAsync(new SaveSpot(window with { Name = "کھڑکی" })));
        Assert.Equal("کھڑکی", (await FindAsync(till, code)).Name);
        await till.SendAsync(new SaveSpot(Create("Room 10")));
        await till.SendAsync(new SaveSpot(Create("Room 2")));
        Assert.Equal(
            [("Door", false), ("Room 2", false), ("Room 10", false), ("کھڑکی", true)], (await till.Site.AskAsync(new ListSpots())).Select(s => (s.Spot.Name, s.Code == code)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_replaced_code_opens_nothing_any_more_and_other_codes_still_do(DatabaseKind kind)
    {
        await using var till = await OpenAsync(kind);
        var (window, door) = (Create("Window"), Create("Door"));
        var (old, other) = (await till.SendAsync(new SaveSpot(window)), await till.SendAsync(new SaveSpot(door)));
        var next = await till.SendAsync(new ReplaceCode(window.SpotId));
        Assert.Equal("selfordering.code-unknown", await RefusalAsync(till, old));
        Assert.Equal((window.SpotId, door.SpotId), ((await FindAsync(till, next)).SpotId, (await FindAsync(till, other)).SpotId));

        await till.SendAsync(new SaveSpot(window with { IsActive = false }));
        Assert.Equal("selfordering.code-unknown", await RefusalAsync(till, next));
        Assert.Equal("selfordering.spot-unknown", await till.RefusalAsync(new ReplaceCode(Guid.NewGuid())));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Codes_are_drawn_for_all_spots_in_use_or_for_one(DatabaseKind kind)
    {
        await using var till = await OpenAsync(kind);
        var (window, door) = (Create("Window"), Create("Door"));
        var code = await till.SendAsync(new SaveSpot(window));
        await till.SendAsync(new SaveSpot(door));
        await till.SendAsync(new SaveSpot(Create("Closed") with { IsActive = false }));
        var all = await till.Site.AskAsync(new DrawCodes(Page, null));
        Assert.Equal(["Door", "Window"], all.Select(c => c.Name));
        var drawn = Assert.Single(await till.Site.AskAsync(new DrawCodes(Page, window.SpotId)));
        Assert.Equal((window.SpotId, $"{Page}#{code}"), (drawn.SpotId, drawn.Link));

        // A square with a light border of four, and in three of its corners the large marks that every phone looks for.
        Assert.All(drawn.Rows, r => Assert.Equal(drawn.Rows.Count, r.Length));
        var border = new string('0', drawn.Rows.Count);
        Assert.Equal([border, border, border, border], drawn.Rows.Take(4));
        Assert.StartsWith("00001111111", drawn.Rows[4], StringComparison.Ordinal);
        Assert.EndsWith("11111110000", drawn.Rows[4], StringComparison.Ordinal);
        Assert.StartsWith("00001111111", drawn.Rows[^5], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Codes_only_lead_to_an_encrypted_page()
    {
        await using var till = await OpenAsync(DatabaseKind.Sqlite);
        await till.SendAsync(new SaveSpot(Create("Window")));
        foreach (var address in new[] { "", "guest", "http://example.com/o", "javascript:alert(1)", $"{Page}#x", $"{Page}?{new string('x', 200)}" })
            Assert.Equal("selfordering.address-invalid", await AskRefusalAsync(new DrawCodes(address, null)));
        Assert.Single(await till.Site.AskAsync(new DrawCodes("http://127.0.0.1:5000/o", null)));
        Assert.Equal("selfordering.spot-unknown", await AskRefusalAsync(new DrawCodes(Page, Guid.NewGuid())));
        till.Site.Role = StaffRole.Operator;
        Assert.Equal("permission.missing", await AskRefusalAsync(new DrawCodes(Page, null)));

        async Task<string> AskRefusalAsync(DrawCodes query) => (await Assert.ThrowsAsync<CommandRefusedException>(() => till.Site.AskAsync(query))).Code;
    }

    [Fact]
    public async Task A_changed_code_opens_nothing_wherever_it_was_changed()
    {
        await using var till = await OpenAsync(DatabaseKind.Sqlite);
        var (window, door) = (Create("Window"), Create("Door"));
        var code = await till.SendAsync(new SaveSpot(window));
        await till.SendAsync(new SaveSpot(door));
        var bytes = Base64Url.DecodeFromChars(code);
        Assert.Equal(64, bytes.Length);
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] ^= 1;
            Assert.Equal("selfordering.code-unknown", await RefusalAsync(till, Base64Url.EncodeToString(bytes)));
            bytes[i] ^= 1;
        }

        // The signature of one table under the address of another.
        door.SpotId.TryWriteBytes(bytes.AsSpan(32), bigEndian: true, out _);
        Assert.Equal("selfordering.code-unknown", await RefusalAsync(till, Base64Url.EncodeToString(bytes)));
        foreach (var wrong in new[] { "", " ", code[..85], code + "A", code[..85] + "=", new string('A', 86), new string('ا', 86), code[..80] + "'; DR" })
            Assert.Equal("selfordering.code-unknown", await RefusalAsync(till, wrong));
    }

    [Fact]
    public async Task A_code_of_another_site_opens_nothing_here_and_its_spot_cannot_be_taken_over()
    {
        await using var till = await OpenAsync(DatabaseKind.Sqlite);
        await using var other = await OpenAsync(DatabaseKind.Sqlite);
        var spot = Create("Window");
        var foreign = await other.SendAsync(new SaveSpot(spot));
        Assert.Equal("selfordering.code-unknown", await RefusalAsync(till, foreign));
        await till.SendAsync(new SaveSpot(spot));
        Assert.Equal("selfordering.code-unknown", await RefusalAsync(till, foreign));

        await till.SendAsync(new SaveSpot(spot));
        await till.Site.Raw.TamperAsync("selfordering_spots", $"UPDATE selfordering_spots SET site_id = '{Guid.NewGuid().ToString().ToUpperInvariant()}'");
        Assert.Equal("selfordering.spot-elsewhere", await till.RefusalAsync(new SaveSpot(spot)));
        Assert.Empty(await till.Site.AskAsync(new ListSpots()));
    }

    [Fact]
    public async Task Only_managers_print_and_replace_codes_and_a_spot_needs_a_name_and_a_channel()
    {
        await using var till = await OpenAsync(DatabaseKind.Sqlite);
        var spot = Create("Window");
        Assert.Equal("selfordering.name-invalid", await till.RefusalAsync(new SaveSpot(spot with { Name = "  " })));
        Assert.Equal("selfordering.name-invalid", await till.RefusalAsync(new SaveSpot(spot with { Name = new string('a', 61) })));
        Assert.Equal("selfordering.channel-missing", await till.RefusalAsync(new SaveSpot(spot with { Channel = "" })));
        await till.SendAsync(new SaveSpot(spot));

        till.Site.Role = StaffRole.Operator;
        Assert.Equal("permission.missing", await till.RefusalAsync(new SaveSpot(spot)));
        Assert.Equal("permission.missing", await till.RefusalAsync(new ReplaceCode(spot.SpotId)));
        Assert.Equal("permission.missing", (await Assert.ThrowsAsync<Contracts.Commands.CommandRefusedException>(() => till.Site.AskAsync(new ListSpots()))).Code);
    }

    /// <summary>A clothing shop with fitting rooms, because the module must not need a restaurant.</summary>
    private async Task<Till> OpenAsync(DatabaseKind kind)
    {
        var till = await Till.OpenAsync(await TestSite.CreateAsync(kind, server, [new ClothingModule(), new SelfOrderingModule()]), ClothingModule.ModuleName, SelfOrderingModule.ModuleName);
        till.Site.Role = StaffRole.Manager;
        return till;
    }

    private static Spot Create(string name) => new(Guid.NewGuid(), name, "room", Place, true);

    private static async Task<string> RefusalAsync(Till till, string code) =>
        (await Assert.ThrowsAsync<Contracts.Commands.CommandRefusedException>(() => FindAsync(till, code))).Code;

    private static Task<Spot> FindAsync(Till till, string code) =>
        new PublicQueries(till.Site.Database, till.Site.Time, till.Site.Modules).AskAsync(new OpenSpot(code), till.Site.Business, till.Site.Site, TestContext.Current.CancellationToken);
}
