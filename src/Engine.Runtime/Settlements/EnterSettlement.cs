using Engine.Contracts.Commands;
using Engine.Contracts.Sales;

namespace Engine.Runtime.Settlements;

/// <summary>Enters money received by hand, one line of a statement.</summary>
/// <param name="Method">Card, Raast or wallet.</param>
/// <param name="Date">The day it arrived.</param>
/// <param name="Amount">What arrived. Below zero when it was taken back.</param>
/// <param name="Reference">The number in the statement, if any.</param>
public sealed record EnterSettlement(PaymentMethod Method, DateOnly Date, decimal Amount, string? Reference) : ICommand<int>;
