using Engine.Contracts.Commands;

namespace Modules.Clothing.Sample;

public sealed record SaveVariant(Guid VariantId, Guid ItemId, string Size, string Colour, decimal Price) : ICommand<Guid>;
