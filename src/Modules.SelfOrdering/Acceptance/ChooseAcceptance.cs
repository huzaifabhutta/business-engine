using Engine.Contracts.Commands;

namespace Modules.SelfOrdering.Acceptance;

/// <summary>Chooses what happens with the orders of guests whom the staff accepted already. Returns the choice.</summary>
/// <param name="StaffSeeEachOrder">True if every order waits for the staff, and not only the first one.</param>
public sealed record ChooseAcceptance(bool StaffSeeEachOrder) : ICommand<bool>;
