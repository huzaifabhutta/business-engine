using Engine.Contracts.Modules;
using Engine.Contracts.Sales;

namespace Modules.Restaurant.Orders;

/// <summary>Checks a sale at the counter that never was an order. The lines of an order were checked when they were added.</summary>
internal sealed class DishSaleCheck : ISaleCheck
{
    public async ValueTask<string?> CheckAsync(SaleDraft sale, ModuleContext context, CancellationToken cancel)
    {
        if (sale.OrderId is not null) return null;
        foreach (var line in sale.Lines)
        {
            if (await LineCheck.CheckAsync(line, context.Tables, cancel).ConfigureAwait(false) is { } reason) return reason;
        }

        return null;
    }
}
