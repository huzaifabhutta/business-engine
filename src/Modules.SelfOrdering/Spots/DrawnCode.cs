namespace Modules.SelfOrdering.Spots;

/// <summary>A QR code, ready to be drawn.</summary>
/// <param name="SpotId">The spot.</param>
/// <param name="Name">What is written beside it.</param>
/// <param name="Link">What a phone reads in it.</param>
/// <param name="Rows">The squares of each row: 1 is dark, 0 is light. The light border around it belongs to it, because phones need it to find the code.</param>
public sealed record DrawnCode(Guid SpotId, string Name, string Link, IReadOnlyList<string> Rows);
