using Engine.Contracts.Modules;

namespace Engine.Contracts.Catalog;

/// <summary>Lets a module say what customers can choose from. Without one, a business offers all its items as they are.</summary>
public interface ICatalogSource
{
    /// <summary>Reads what is offered now.</summary>
    /// <param name="context">Where, when, and the module's own tables. Nobody is signed in.</param>
    /// <param name="cancel">Set when the time limit for modules has passed.</param>
    /// <returns>The offers.</returns>
    ValueTask<CatalogOffers> ReadAsync(ModuleContext context, CancellationToken cancel);
}
