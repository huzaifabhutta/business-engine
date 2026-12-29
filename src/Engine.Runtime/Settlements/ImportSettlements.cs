using Engine.Contracts.Commands;
using Engine.Contracts.Sales;
using Engine.Core.Settlements;

namespace Engine.Runtime.Settlements;

/// <summary>Adds the lines of a statement file that are not here yet.</summary>
/// <param name="Method">Card, Raast or wallet.</param>
/// <param name="Text">The whole file.</param>
/// <param name="Layout">Where to find what, after a person has checked it.</param>
public sealed record ImportSettlements(PaymentMethod Method, string Text, StatementLayout Layout) : ICommand<ImportResult>;
