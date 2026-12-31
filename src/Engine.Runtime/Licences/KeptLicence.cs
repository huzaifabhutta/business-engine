namespace Engine.Runtime.Licences;

/// <summary>The licence that a computer has.</summary>
/// <param name="Text">As the online service signed it.</param>
/// <param name="SeenAt">The latest time that this computer has seen since it got the licence.</param>
public sealed record KeptLicence(string Text, DateTimeOffset SeenAt);
