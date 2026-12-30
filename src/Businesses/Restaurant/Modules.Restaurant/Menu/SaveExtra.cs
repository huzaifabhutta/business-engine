using Engine.Contracts.Commands;

namespace Modules.Restaurant.Menu;

/// <summary>Adds an extra, or changes the one with the same ID. Returns that ID.</summary>
/// <param name="Extra">The extra.</param>
public sealed record SaveExtra(Extra Extra) : ICommand<Guid>;
