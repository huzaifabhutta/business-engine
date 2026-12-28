using Engine.Contracts.Modules;

namespace Engine.Contracts.Sales;

/// <summary>Lets a module refuse a sale before it is completed.</summary>
public interface ISaleCheck
{
    /// <summary>Returns null to allow the sale, or a reason the operator can read.</summary>
    /// <param name="sale">The sale to check.</param>
    /// <param name="context">Who, where, when, and the module's own tables.</param>
    /// <param name="cancel">Set when the time limit for modules has passed.</param>
    /// <returns>Null, or the reason for refusing.</returns>
    ValueTask<string?> CheckAsync(SaleDraft sale, ModuleContext context, CancellationToken cancel);
}
