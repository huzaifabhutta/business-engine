namespace Engine.Runtime.Items.Presentation;

/// <summary>What customers see of an item besides its name.</summary>
/// <param name="ItemId">The item.</param>
/// <param name="Text">A few words, or null.</param>
/// <param name="PictureKey">The picture is found with it, or null if there is none.</param>
public sealed record ItemDescription(Guid ItemId, string? Text, string? PictureKey);
