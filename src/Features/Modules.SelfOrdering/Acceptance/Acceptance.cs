namespace Modules.SelfOrdering.Acceptance;

/// <summary>Which orders of guests wait for the staff, although the staff accepted these guests already.</summary>
/// <param name="StaffSeeEachOrder">True if every order waits.</param>
/// <param name="MostAmount">An order for more rupees waits, before tax. Null if there is no such limit.</param>
/// <param name="MostQuantity">An order with more pieces waits. Null if there is no such limit.</param>
public sealed record Acceptance(bool StaffSeeEachOrder, decimal? MostAmount, decimal? MostQuantity);
