using Engine.Contracts.Queries;

namespace Modules.Clothing.Sample;

public sealed record ListVariants(Guid ItemId) : IQuery<IReadOnlyList<Variant>>;
