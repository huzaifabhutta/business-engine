using App.Desk.Parts;

namespace Screens.Restaurant;

/// <summary>The orders that have no table.</summary>
internal sealed class OthersScreen(RestaurantWork work) : DeskScreen
{
    private readonly OtherOrders _orders = new(work);

    public override string Title => work.Desk.Words["others"];

    public override IReadOnlyList<Part> Parts => [_orders.List];

    public override IReadOnlyList<DeskAction> Actions => _orders.Actions;

    internal override Task UpdateAsync(string? type)
    {
        _orders.Render();
        return Task.CompletedTask;
    }
}
