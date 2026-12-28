using Engine.Contracts.Modules;

namespace Modules.Restaurant.Kitchen;

/// <summary>Remembers what was sent, so that nothing is made twice.</summary>
internal static class SentStore
{
    public const string Structure =
        """
        CREATE TABLE restaurant_sent (
          business_id {id} NOT NULL,
          site_id {id} NOT NULL,
          line_id {id} NOT NULL,
          order_id {id} NOT NULL,
          place_id {id} NOT NULL,
          item_id {id} NOT NULL,
          quantity_thousandths BIGINT NOT NULL,
          name TEXT NOT NULL,
          note TEXT NULL,
          guests TEXT NOT NULL,
          PRIMARY KEY (business_id, site_id, line_id)
        );
        CREATE INDEX restaurant_sent_of_order ON restaurant_sent (business_id, site_id, order_id);
        --@ open restaurant_sent
        """;

    public static Task<IReadOnlyList<SentDish>> ReadAsync(Guid orderId, IModuleTables tables, CancellationToken cancel) => tables.QueryAsync(
        "SELECT * FROM restaurant_sent WHERE business_id = @business AND site_id = @site AND order_id = @order ORDER BY name, line_id",
        r => new SentDish(
            r.Id("line_id"), r.Id("order_id"), r.Id("place_id"), r.Id("item_id"), r.Number("quantity_thousandths") / 1000m, r.Text("name"),
            r.TextOrNull("note"), r.Text("guests")),
        cancel, ("order", orderId));

    public static Task SaveAsync(SentDish dish, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        """
        INSERT INTO restaurant_sent (business_id, site_id, line_id, order_id, place_id, item_id, quantity_thousandths, name, note, guests)
        VALUES (@business, @site, @line, @order, @place, @item, @quantity, @name, @note, @guests)
        ON CONFLICT (business_id, site_id, line_id) DO UPDATE SET order_id = excluded.order_id, place_id = excluded.place_id,
          item_id = excluded.item_id, quantity_thousandths = excluded.quantity_thousandths, name = excluded.name, note = excluded.note,
          guests = excluded.guests
        """,
        cancel, ("line", dish.LineId), ("order", dish.OrderId), ("place", dish.PlaceId), ("item", dish.ItemId),
        ("quantity", (long)(dish.Quantity * 1000)), ("name", dish.Name), ("note", dish.Note), ("guests", dish.GuestsText));

    public static Task RemoveAsync(Guid lineId, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        "DELETE FROM restaurant_sent WHERE business_id = @business AND site_id = @site AND line_id = @line", cancel, ("line", lineId));

    public static Task MoveAsync(Guid fromOrder, Guid toOrder, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        "UPDATE restaurant_sent SET order_id = @to WHERE business_id = @business AND site_id = @site AND order_id = @from",
        cancel, ("from", fromOrder), ("to", toOrder));
}
