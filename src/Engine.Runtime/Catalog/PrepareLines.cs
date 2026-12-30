using Engine.Contracts.Queries;
using Engine.Contracts.Sales;

namespace Engine.Runtime.Catalog;

/// <summary>Makes the lines of a sale from what was chosen, with the names, attributes and prices of now. Nothing is saved.</summary>
/// <param name="Choices">What was chosen. Another price now is a reason to refuse.</param>
public sealed record PrepareLines(IReadOnlyList<LineChoice> Choices) : IQuery<IReadOnlyList<SaleLine>>;
