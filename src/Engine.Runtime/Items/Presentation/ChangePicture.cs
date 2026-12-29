using Engine.Contracts.Commands;

namespace Engine.Runtime.Items.Presentation;

/// <summary>Gives an item another picture, or none.</summary>
/// <param name="ItemId">The item.</param>
/// <param name="Jpeg">A small JPEG as Base64, or null to remove the picture.</param>
public sealed record ChangePicture(Guid ItemId, string? Jpeg) : ICommand<ItemDescription>;
