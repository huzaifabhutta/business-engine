namespace Engine.Runtime.Settlements;

/// <summary>What an import did.</summary>
/// <param name="Added">How many lines were new.</param>
/// <param name="Known">How many were here before.</param>
/// <param name="LeftOut">How many could not be read.</param>
public sealed record ImportResult(int Added, int Known, int LeftOut);
