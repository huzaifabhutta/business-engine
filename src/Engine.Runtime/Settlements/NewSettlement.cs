using Engine.Core.Settlements;

namespace Engine.Runtime.Settlements;

/// <summary>Money received that is not saved yet.</summary>
/// <param name="Line">What the statement says.</param>
/// <param name="Occurrence">Which one it is among those that look the same, counted from 1.</param>
public sealed record NewSettlement(StatementLine Line, int Occurrence);
