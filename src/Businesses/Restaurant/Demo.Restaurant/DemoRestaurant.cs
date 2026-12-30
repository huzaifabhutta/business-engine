using App.DemoKit;
using Engine.Contracts.Commands;
using Engine.Contracts.Customers;
using Engine.Contracts.Items;
using Engine.Contracts.Queries;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Core.Taxes;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;
using Modules.Restaurant.Costs;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Tables;

namespace Demo.Restaurant;

/// <summary>An invented restaurant: its staff, tables and menu. Everything is entered with the same commands that the screens send.</summary>
internal sealed class DemoRestaurant(DemoClock clock)
{
    private static readonly string[] Callers = ["Bilal Ahmed", "Sadia Khan", "Usman Tariq", "Nida Iqbal", "Farhan Ali", "Zara Malik"];
    private readonly Guid _counter = Guid.NewGuid();

    /// <summary>The program that runs now. It is another one after a restart.</summary>
    public DemoProgram Program { get; set; } = null!;

    public Guid Business { get; } = Guid.NewGuid();

    public Guid Site { get; } = Guid.NewGuid();

    public Guid Counter => _counter;

    public StaffMember Owner { get; } = new(Guid.NewGuid(), "Ayesha", StaffRole.Owner);

    public StaffMember Manager { get; } = new(Guid.NewGuid(), "Hamza", StaffRole.Manager);

    public StaffMember Cashier { get; } = new(Guid.NewGuid(), "Sana", StaffRole.Operator);

    /// <summary>At the counter for lunch. This one gives out the same receipt again far more often than the other.</summary>
    public StaffMember SecondCashier { get; } = new(Guid.NewGuid(), "Nadia", StaffRole.Operator);

    /// <summary>The waiter whose orders are cancelled far more often than those of the others.</summary>
    public StaffMember CarelessWaiter { get; } = new(Guid.NewGuid(), "Adeel", StaffRole.Operator);

    public IReadOnlyList<StaffMember> Waiters => field ??= [new(Guid.NewGuid(), "Imran", StaffRole.Operator), CarelessWaiter, new(Guid.NewGuid(), "Kiran", StaffRole.Operator)];

    public IReadOnlyList<Table> Tables { get; private set; } = [];

    public IReadOnlyList<Place> Places { get; private set; } = [];

    /// <summary>Everything that can be ordered, once for each time that its part of the menu is likely to be chosen.</summary>
    public IReadOnlyList<DemoChoice[]> Menu { get; private set; } = [];

    public IReadOnlyList<(Guid Id, string Name, string Phone)> Contacts { get; } =
        [.. Callers.Select((name, i) => (Guid.NewGuid(), name, $"0300 000000{i + 1}"))];

    public SiteSettings Settings => new()
    {
        BusinessName = "Lahori Dastarkhwan",
        SiteName = "Demonstration",
        SiteCode = "DEMO",
        Address = "An invented restaurant",
        TimeZone = "Asia/Karachi",
        Language = "en",
        Modules = ["restaurant"],
        Authority = new TaxAuthority("DEMO", DiscountBasis.TaxAfterDiscount),
        Mode = OperatingMode.Test,
        TaxRules =
        [
            new("DEMO", "standard", PaymentKind.Cash, new TaxRate(16), new DateOnly(2020, 1, 1), null),
            new("DEMO", "standard", PaymentKind.Digital, new TaxRate(8), new DateOnly(2020, 1, 1), null),
        ],
        Staff = [Owner, Manager, Cashier, SecondCashier, .. Waiters],
    };

    public Task<TResult> SendAsync<TResult>(ICommand<TResult> command, StaffMember person, CancellationToken cancel) =>
        Program.Engine.ExecuteAsync(command, new CommandContext(Guid.NewGuid(), Business, Site, _counter, person.UserId, clock.Now), cancel);

    public Task<TResult> AskAsync<TResult>(IQuery<TResult> query, CancellationToken cancel) =>
        Program.Queries.AskAsync(query, new QueryContext(Business, Site, _counter, Owner.UserId), cancel);

    public async Task SetUpAsync(CancellationToken cancel)
    {
        var key = new SecretText(Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
        await SendAsync(new SetUpSite(Settings, new SecretText(DemoSite.Pin), "Counter", key, "1"), Owner, cancel).ConfigureAwait(false);
        foreach (var person in Settings.Staff.Skip(1)) await SendAsync(new SetPin(person.UserId, new SecretText(DemoSite.Pin)), Owner, cancel).ConfigureAwait(false);
        foreach (var (id, name, phone) in Contacts) await SendAsync(new SaveContact(id, name, phone), Owner, cancel).ConfigureAwait(false);
        await AddTablesAsync(cancel).ConfigureAwait(false);
        await AddMenuAsync(cancel).ConfigureAwait(false);
    }

    private async Task AddTablesAsync(CancellationToken cancel)
    {
        var tables = new List<Table>();
        foreach (var (name, seats, places, parts) in DemoRooms.All)
        {
            var area = new Area(Guid.NewGuid(), name, tables.Count, true);
            await SendAsync(new SaveArea(area), Owner, cancel).ConfigureAwait(false);
            Table[] here = [.. places.Select((place, i) => new Table(Guid.NewGuid(), area.AreaId, $"{tables.Count + i + 1}", seats, true) { Place = place })];
            await SendAsync(
                new ArrangeArea(area.AreaId, here, [.. parts.Select(p => new RoomPart(Guid.NewGuid(), area.AreaId, p.Kind, p.X, p.Y, p.Width, p.Height))], []), Owner, cancel).ConfigureAwait(false);
            tables.AddRange(here);
        }

        Tables = tables;
    }

    private async Task AddMenuAsync(CancellationToken cancel)
    {
        var groups = new Dictionary<string, Guid>();
        var menu = new List<DemoChoice[]>();
        foreach (var (name, weight, dishes) in DemoMenu.Groups)
        {
            groups[name] = await SendAsync(new SaveMenuGroup(new MenuGroup(Guid.NewGuid(), name, groups.Count + 1, true)
            {
                SecondName = DemoNames.Groups[name].Name,
                Color = DemoNames.Groups[name].Color,
            }), Owner, cancel).ConfigureAwait(false);
            var place = DemoMenu.Places.Single(p => p.Groups.Contains(name)).Name;
            var choices = new List<DemoChoice>();
            foreach (var dish in dishes)
            {
                var code = $"{groups.Count}{Array.IndexOf(dishes, dish) + 1:00}";
                var item = new Item(
                    Guid.NewGuid(), code, dish.Name, "piece", "standard", new Money(dish.Sizes[0].Price), PriceBasis.ExcludesTax, false, true,
                    new Dictionary<string, string> { [ItemAttributes.SecondName] = DemoNames.Dishes[dish.Name] });
                DishSize[] sizes = [.. dish.Sizes.Select(s => new DishSize(Guid.NewGuid(), s.Name, s.Price))];
                await SendAsync(new SaveItem(item), Owner, cancel).ConfigureAwait(false);
                await SendAsync(new SaveDish(new Dish(item.ItemId, groups[name], choices.Count + 1, true, sizes)), Owner, cancel).ConfigureAwait(false);
                await SendAsync(new SaveCosts(item.ItemId, [.. sizes.Select(s => new SizeCost(s.SizeId, s.Price * dish.CostPercent / 100))]), Owner, cancel).ConfigureAwait(false);
                choices.AddRange(sizes.Select(size => new DemoChoice(dish, place, quantity => new SaleLine(
                    Guid.NewGuid(), item.ItemId, size.SizeId, null, size.Name is null ? dish.Name : $"{dish.Name}, {size.Name}", quantity, size.Price, 0,
                    "standard"))));
            }

            menu.AddRange(Enumerable.Repeat(choices.ToArray(), weight));
        }

        foreach (var (name, price, group) in DemoMenu.Extras)
            await SendAsync(new SaveExtra(new Extra(Guid.NewGuid(), name, price, true, [groups[group]])), Owner, cancel).ConfigureAwait(false);
        Places = [.. DemoMenu.Places.Select((p, i) => new Place(Guid.NewGuid(), p.Name, i + 1, true, false, true, [.. p.Groups.Select(g => groups[g])]))];
        foreach (var place in Places) await SendAsync(new SavePlace(place), Owner, cancel).ConfigureAwait(false);
        Menu = menu;
    }
}
