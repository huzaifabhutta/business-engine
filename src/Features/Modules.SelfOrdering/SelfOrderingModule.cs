using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Modules.SelfOrdering.Acceptance;
using Modules.SelfOrdering.Spots;

namespace Modules.SelfOrdering;

/// <summary>Guests scan a code where they sit or stand, and order on their own phone. It works beside a module of any business type.</summary>
public sealed class SelfOrderingModule : IModule
{
    /// <summary>The name in the settings of a business.</summary>
    public const string ModuleName = "selfordering";

    /// <summary>Print codes and replace them.</summary>
    public const string ManageCodes = "selfordering.manage-codes";

    /// <inheritdoc/>
    public string Name => ModuleName;

    /// <inheritdoc/>
    public int Version => 1;

    /// <inheritdoc/>
    public EngineVersionRange Engine { get; } = new(1, 1);

    /// <inheritdoc/>
    public void Register(IModuleRegistry registry)
    {
        registry.AddStructureStep("spots", SpotStore.Structure);
        registry.AddStructureStep("acceptance", AcceptanceStore.Structure);
        registry.AddStructureStep("limits", AcceptanceStore.Limits);
        registry.AddSettings("selfordering_spots", "selfordering_acceptance");
        registry.AddPermission(ManageCodes, "Print and replace the codes that guests scan, and choose which orders the staff see first", StaffRole.Manager);
        registry.AddCommand(new SaveSpotHandler());
        registry.AddCommand(new ReplaceCodeHandler());
        registry.AddCommand(new ChooseAcceptanceHandler());
        registry.AddQuery(new ReadAcceptanceHandler());
        registry.AddRequestRule(new SpotRequestRule());
        registry.AddRequestLimit(new SpotRequestLimit());
        registry.AddQuery(new ListSpotsHandler());
        registry.AddQuery(new DrawCodesHandler());
        registry.AddPublicQuery(new OpenSpotHandler());
    }
}
