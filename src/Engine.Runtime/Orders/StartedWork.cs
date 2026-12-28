using Engine.Contracts.Orders;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Runtime.Reports;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Orders;

/// <summary>Protects work that was started. Taking it off a bill is a way to steal, so someone has to answer for it.</summary>
internal static class StartedWork
{
    /// <summary>Refuses a change that takes started work off without a reason and permission, and otherwise notes it for the owner.</summary>
    public static async Task CheckAsync(
        OrderDraft before, OrderDraft after, string? reason, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var started = await moment.Modules.FindStartedAsync(before.OrderId, moment, transaction, cancel).ConfigureAwait(false);
        var missing = before.Lines.Select(l => (Line: l, Quantity: Missing(l, after, started.GetValueOrDefault(l.LineId)))).Where(m => m.Quantity > 0).ToArray();
        if (missing.Length == 0) return;

        moment.Require(EnginePermissions.CancelStarted);
        if (string.IsNullOrWhiteSpace(reason)) throw new RefusedException("order.reason-missing", "Please give a reason.");
        await ExceptionRecorder.AddAsync(
            ExceptionKind.Cancellation, Money.Sum(missing.Select(m => Money.Round(m.Quantity * m.Line.UnitPrice))), before.OrderId, reason, moment, transaction, cancel).ConfigureAwait(false);
    }

    /// <summary>How much of the started quantity is no longer there. Another item or price under the same ID is not the same work.</summary>
    private static decimal Missing(SaleLine line, OrderDraft after, decimal started)
    {
        var left = after.Lines.FirstOrDefault(l => l.LineId == line.LineId
            && (l.ItemId, l.VariantId, l.UnitPrice) == (line.ItemId, line.VariantId, line.UnitPrice))?.Quantity ?? 0;
        return Math.Max(0, Math.Min(started, line.Quantity) - left);
    }
}
