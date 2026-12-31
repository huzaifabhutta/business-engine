using System.Globalization;
using System.Text.Json;
using Engine.Contracts.Modules;
using Engine.Contracts.Reports;

namespace Modules.Restaurant.Kitchen;

/// <summary>The tickets that places see on their screens.</summary>
internal static class TicketStore
{
    /// <summary>
    /// In no order. If they were asked for in the order of their numbers, SQLite would read all tickets there ever were, and every screen of a
    /// kitchen would become slower each day.
    /// </summary>
    public const string OpenTickets =
        "SELECT * FROM restaurant_tickets WHERE business_id = @business AND site_id = @site AND place_id = @place AND done_at IS NULL";

    public const string FinishedTickets =
        """
        SELECT * FROM restaurant_tickets WHERE business_id = @business AND site_id = @site AND place_id = @place AND done_at IS NOT NULL
        ORDER BY done_at DESC, number DESC LIMIT @most
        """;

    public const string Structure =
        """
        CREATE TABLE restaurant_tickets (
          business_id {id} NOT NULL,
          site_id {id} NOT NULL,
          number BIGINT NOT NULL,
          place_id {id} NOT NULL,
          order_id {id} NOT NULL,
          kind TEXT NOT NULL,
          channel TEXT NOT NULL,
          table_name TEXT NULL,
          customer TEXT NULL,
          waiter_id TEXT NULL,
          lines_json TEXT NOT NULL,
          sent_at TEXT NOT NULL,
          done_at TEXT NULL,
          PRIMARY KEY (business_id, site_id, number)
        );
        CREATE INDEX restaurant_tickets_open ON restaurant_tickets (business_id, site_id, place_id) WHERE done_at IS NULL;
        CREATE INDEX restaurant_tickets_done ON restaurant_tickets (business_id, site_id, place_id, done_at);
        --@ open restaurant_tickets
        """;

    /// <summary>Added later. Tickets from before have no day, and no report counts them.</summary>
    public const string Dates =
        """
        ALTER TABLE restaurant_tickets ADD COLUMN business_date TEXT NOT NULL DEFAULT '';
        CREATE INDEX restaurant_tickets_by_date ON restaurant_tickets (business_id, site_id, business_date);
        """;

    /// <summary>
    /// Added later. Whatever was finished before that counts as served. The first index is for one order, the second one for everything that waits.
    /// </summary>
    public const string Serving =
        """
        ALTER TABLE restaurant_tickets ADD COLUMN served_at TEXT NULL;
        UPDATE restaurant_tickets SET served_at = done_at WHERE done_at IS NOT NULL;
        CREATE INDEX restaurant_tickets_of_order ON restaurant_tickets (business_id, site_id, order_id) WHERE served_at IS NULL;
        CREATE INDEX restaurant_tickets_unserved ON restaurant_tickets (business_id, site_id, done_at) WHERE served_at IS NULL;
        """;

    public const string UnservedTickets =
        "SELECT * FROM restaurant_tickets WHERE business_id = @business AND site_id = @site AND served_at IS NULL AND done_at >= @since";

    /// <summary>Not everybody marks what was brought. What was finished longer ago than this is no longer called ready on any screen.</summary>
    public static readonly TimeSpan ReadyTime = TimeSpan.FromMinutes(15);

    private const int MostFinished = 20;

    /// <summary>Not everybody says that something was served. After this time, nobody waits for it any more.</summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromHours(4);

    public static async Task<IReadOnlyList<KitchenTicket>> ReadAsync(Guid placeId, IModuleTables tables, CancellationToken cancel)
    {
        var open = await tables.QueryAsync(OpenTickets, Read, cancel, ("place", placeId)).ConfigureAwait(false);
        var finished = await tables.QueryAsync(
            FinishedTickets, Read, cancel, ("place", placeId), ("most", MostFinished)).ConfigureAwait(false);
        return [.. open.OrderBy(t => t.Number), .. finished];
    }

    /// <summary>Reads what is being made in places with a screen, and what is finished and not served. A cancellation is nothing that is served.</summary>
    public static async Task<IReadOnlyList<KitchenTicket>> ReadUnservedAsync(DateTimeOffset now, IModuleTables tables, CancellationToken cancel)
    {
        var tickets = new List<KitchenTicket>();
        foreach (var place in (await PlaceStore.ReadAsync(tables, cancel).ConfigureAwait(false)).Where(p => p.IsActive && p.HasScreen))
            tickets.AddRange(await tables.QueryAsync(OpenTickets, Read, cancel, ("place", place.PlaceId)).ConfigureAwait(false));
        tickets.AddRange(await tables.QueryAsync(UnservedTickets, Read, cancel, ("since", now - LongestWait)).ConfigureAwait(false));
        return [.. tickets.Where(t => t.Kind != TicketKind.Cancelled).OrderBy(t => t.Number)];
    }

    /// <summary>Adds a ticket with the next number of the site. The engine lets only one change of a site through at a time.</summary>
    public static async Task AddAsync(KitchenTicket ticket, DateOnly businessDate, IModuleTables tables, CancellationToken cancel) => await tables.ExecuteAsync(
        """
        INSERT INTO restaurant_tickets
          (business_id, site_id, number, place_id, order_id, kind, channel, table_name, customer, waiter_id, lines_json, sent_at, done_at, business_date)
        SELECT @business, @site, COALESCE(MAX(number), 0) + 1, @place, @order, @kind, @channel, @table, @customer, @waiter, @lines, @at, NULL, @date
        FROM restaurant_tickets WHERE business_id = @business AND site_id = @site
        """,
        cancel, ("place", ticket.PlaceId), ("order", ticket.OrderId), ("kind", ticket.Kind), ("channel", ticket.Guests.Channel),
        ("table", ticket.Guests.Table), ("customer", ticket.Guests.Customer), ("waiter", ticket.WaiterId?.ToString()),
        ("lines", JsonSerializer.Serialize(ticket.Lines)), ("at", ticket.SentAt),
        ("date", businessDate)).ConfigureAwait(false);

    /// <summary>Reads the numbers of the tickets of a day that nobody marked as done.</summary>
    public static Task<IReadOnlyList<long>> ReadUnfinishedAsync(DateOnly businessDate, IModuleTables tables, CancellationToken cancel) => tables.QueryAsync(
        "SELECT number FROM restaurant_tickets WHERE business_id = @business AND site_id = @site AND done_at IS NULL AND business_date = @date ORDER BY number",
        r => r.Number("number"), cancel, ("date", businessDate));

    /// <summary>Lets the tickets of an order that are not served yet follow the guests, to another table or into another order.</summary>
    public static Task MoveAsync(Guid fromOrder, Guid toOrder, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        "UPDATE restaurant_tickets SET order_id = @to WHERE business_id = @business AND site_id = @site AND order_id = @from AND served_at IS NULL",
        cancel, ("from", fromOrder), ("to", toOrder));

    public static Task SetGuestsAsync(Guid orderId, Guests guests, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        """
        UPDATE restaurant_tickets SET channel = @channel, table_name = @table, customer = @customer
        WHERE business_id = @business AND site_id = @site AND order_id = @order AND served_at IS NULL
        """,
        cancel, ("order", orderId), ("channel", guests.Channel), ("table", guests.Table), ("customer", guests.Customer));

    /// <summary>What comes back is no longer served either.</summary>
    public static async Task<bool> SetDoneAsync(long number, DateTimeOffset? at, IModuleTables tables, CancellationToken cancel) =>
        await tables.ExecuteAsync(
            "UPDATE restaurant_tickets SET done_at = @at, served_at = NULL WHERE business_id = @business AND site_id = @site AND number = @number",
            cancel, ("number", number), ("at", at)).ConfigureAwait(false) == 1;

    /// <returns>False if there is no such ticket, or if it is not finished.</returns>
    public static async Task<bool> SetServedAsync(long number, DateTimeOffset? at, IModuleTables tables, CancellationToken cancel) =>
        await tables.ExecuteAsync(
            "UPDATE restaurant_tickets SET served_at = @at WHERE business_id = @business AND site_id = @site AND number = @number AND done_at IS NOT NULL",
            cancel, ("number", number), ("at", at)).ConfigureAwait(false) == 1;

    /// <summary>Ends the waiting for what was finished until a certain time. What is still being made stays with the kitchen.</summary>
    public static Task CloseAsync(Guid orderId, DateTimeOffset at, DateTimeOffset until, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        """
        UPDATE restaurant_tickets SET served_at = @at
        WHERE business_id = @business AND site_id = @site AND order_id = @order AND served_at IS NULL AND done_at <= @until
        """,
        cancel, ("order", orderId), ("at", at), ("until", until));

    /// <summary>Reads how long each finished ticket of a period took. Cancellations are no work, so they are left out.</summary>
    /// <returns>For each place its name and the minutes of its tickets, or null for one that nobody marked as done.</returns>
    public static async Task<ILookup<(Guid PlaceId, string Name), decimal?>> ReadMinutesAsync(ReportRequest request, IModuleTables tables, CancellationToken cancel)
    {
        var all = new List<(Guid PlaceId, string Name, decimal? Minutes)>();
        foreach (var site in request.SiteIds.Distinct())
        {
            all.AddRange(await tables.QueryAsync(
                """
                SELECT t.place_id, p.name, t.sent_at, t.done_at FROM restaurant_tickets t
                JOIN restaurant_places p ON p.business_id = t.business_id AND p.place_id = t.place_id
                WHERE t.business_id = @business AND t.site_id = @where AND t.kind = 'New' AND t.business_date >= @from AND t.business_date <= @to
                ORDER BY p.position, p.name, t.number
                """,
                r => (r.Id("place_id"), r.Text("name"), r.TextOrNull("done_at") is { } done ? MinutesBetween(ToTime(r.Text("sent_at")), ToTime(done)) : (decimal?)null),
                cancel, ("where", site), ("from", request.From), ("to", request.To)).ConfigureAwait(false));
        }

        return all.ToLookup(t => (t.PlaceId, t.Name), t => t.Minutes);
    }

    /// <summary>Counts for each waiter how many orders went to a kitchen, and how many of them had something cancelled afterwards.</summary>
    /// <returns>The waiters with the most orders first. Orders without a waiter, such as those of guests at their phones, are left out.</returns>
    public static async Task<IReadOnlyList<WaiterOrders>> CountByWaiterAsync(ReportRequest request, IModuleTables tables, CancellationToken cancel)
    {
        var all = new List<(string Waiter, TicketKind Kind, int Orders)>();
        foreach (var site in request.SiteIds.Distinct())
        {
            // However often guests change their minds about one order, it counts once.
            all.AddRange(await tables.QueryAsync(
                """
                SELECT waiter_id, kind, COUNT(DISTINCT order_id) AS order_count FROM restaurant_tickets
                WHERE business_id = @business AND site_id = @where AND waiter_id IS NOT NULL AND business_date >= @from AND business_date <= @to
                GROUP BY waiter_id, kind
                """,
                r => (r.Text("waiter_id"), Enum.Parse<TicketKind>(r.Text("kind")), (int)r.Number("order_count")),
                cancel, ("where", site), ("from", request.From), ("to", request.To)).ConfigureAwait(false));
        }

        return
        [
            .. all.GroupBy(o => Guid.Parse(o.Waiter)).Select(o => new WaiterOrders(o.Key, SumOf(o, TicketKind.New), SumOf(o, TicketKind.Cancelled)))
                .OrderByDescending(o => o.Sent).ThenBy(o => o.WaiterId),
        ];

        static int SumOf(IEnumerable<(string Waiter, TicketKind Kind, int Orders)> orders, TicketKind kind) => orders.Where(o => o.Kind == kind).Sum(o => o.Orders);
    }

    private static decimal MinutesBetween(DateTimeOffset sent, DateTimeOffset done) => (done - sent).Ticks / (decimal)TimeSpan.TicksPerMinute;

    private static KitchenTicket Read(IModuleRow row) => new(
        row.Number("number"), row.Id("place_id"), row.Id("order_id"), Enum.Parse<TicketKind>(row.Text("kind")),
        new Guests(row.Text("channel"), row.TextOrNull("table_name"), row.TextOrNull("customer")),
        row.TextOrNull("waiter_id") is { } waiter ? Guid.Parse(waiter) : null,
        JsonSerializer.Deserialize<List<TicketLine>>(row.Text("lines_json"))!, ToTime(row.Text("sent_at")),
        row.TextOrNull("done_at") is { } done ? ToTime(done) : null, row.TextOrNull("served_at") is { } served ? ToTime(served) : null);

    private static DateTimeOffset ToTime(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
}
