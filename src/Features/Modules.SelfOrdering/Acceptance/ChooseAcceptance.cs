using Engine.Contracts.Commands;

namespace Modules.SelfOrdering.Acceptance;

/// <summary>Chooses what happens with the orders of guests whom the staff accepted already. Returns whether the staff see each order.</summary>
/// <param name="StaffSeeEachOrder">True if every order waits for the staff, and not only the first one.</param>
public sealed record ChooseAcceptance(bool StaffSeeEachOrder) : ICommand<bool>
{
    /// <summary>An order for more rupees waits, before tax. Null for no limit.</summary>
    public decimal? MostAmount { get; init; }

    /// <summary>An order with more pieces waits. Null for no limit.</summary>
    public decimal? MostQuantity { get; init; }
}
