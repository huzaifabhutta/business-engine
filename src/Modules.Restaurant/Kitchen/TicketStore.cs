using System.Globalization;
using System.Text.Json;
using Engine.Contracts.Modules;

namespace Modules.Restaurant.Kitchen;

/// <summary>The tickets that places see on their screens.</summary>
internal static class TicketStore
{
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

    private const int MostFinished = 20;

    public static async Task<IReadOnlyList<KitchenTicket>> ReadAsync(Guid placeId, IModuleTables tables, CancellationToken cancel)
    {
        var open = await tables.QueryAsync(
            "SELECT * FROM restaurant_tickets WHERE business_id = @business AND site_id = @site AND place_id = @place AND done_at IS NULL ORDER BY number",
            Read, cancel, ("place", placeId)).ConfigureAwait(false);
        var finished = await tables.QueryAsync(
            """
            SELECT * FROM restaurant_tickets WHERE business_id = @business AND site_id = @site AND place_id = @place AND done_at IS NOT NULL
            ORDER BY done_at DESC, number DESC LIMIT @most
            """,
            Read, cancel, ("place", placeId), ("most", MostFinished)).ConfigureAwait(false);
        return [.. open, .. finished];
    }

    /// <summary>Adds a ticket with the next number of the site. The engine lets only one change of a site through at a time.</summary>
    public static async Task AddAsync(KitchenTicket ticket, IModuleTables tables, CancellationToken cancel) => await tables.ExecuteAsync(
        """
        INSERT INTO restaurant_tickets
          (business_id, site_id, number, place_id, order_id, kind, channel, table_name, customer, waiter_id, lines_json, sent_at, done_at)
        SELECT @business, @site, COALESCE(MAX(number), 0) + 1, @place, @order, @kind, @channel, @table, @customer, @waiter, @lines, @at, NULL
        FROM restaurant_tickets WHERE business_id = @business AND site_id = @site
        """,
        cancel, ("place", ticket.PlaceId), ("order", ticket.OrderId), ("kind", ticket.Kind), ("channel", ticket.Guests.Channel),
        ("table", ticket.Guests.Table), ("customer", ticket.Guests.Customer), ("waiter", ticket.WaiterId?.ToString()),
        ("lines", JsonSerializer.Serialize(ticket.Lines)), ("at", ticket.SentAt)).ConfigureAwait(false);

    /// <summary>Lets the open tickets of an order follow the guests, to another table or into another order.</summary>
    public static Task MoveAsync(Guid fromOrder, Guid toOrder, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        "UPDATE restaurant_tickets SET order_id = @to WHERE business_id = @business AND site_id = @site AND order_id = @from AND done_at IS NULL",
        cancel, ("from", fromOrder), ("to", toOrder));

    public static Task SetGuestsAsync(Guid orderId, Guests guests, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        """
        UPDATE restaurant_tickets SET channel = @channel, table_name = @table, customer = @customer
        WHERE business_id = @business AND site_id = @site AND order_id = @order AND done_at IS NULL
        """,
        cancel, ("order", orderId), ("channel", guests.Channel), ("table", guests.Table), ("customer", guests.Customer));

    public static async Task<bool> SetDoneAsync(long number, DateTimeOffset? at, IModuleTables tables, CancellationToken cancel) =>
        await tables.ExecuteAsync(
            "UPDATE restaurant_tickets SET done_at = @at WHERE business_id = @business AND site_id = @site AND number = @number",
            cancel, ("number", number), ("at", at)).ConfigureAwait(false) == 1;

    private static KitchenTicket Read(IModuleRow row) => new(
        row.Number("number"), row.Id("place_id"), row.Id("order_id"), Enum.Parse<TicketKind>(row.Text("kind")),
        new Guests(row.Text("channel"), row.TextOrNull("table_name"), row.TextOrNull("customer")),
        row.TextOrNull("waiter_id") is { } waiter ? Guid.Parse(waiter) : null,
        JsonSerializer.Deserialize<List<TicketLine>>(row.Text("lines_json"))!, ToTime(row.Text("sent_at")),
        row.TextOrNull("done_at") is { } done ? ToTime(done) : null);

    private static DateTimeOffset ToTime(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
}
