namespace Engine.Contracts.Orders;

/// <summary>What leaves one line of an order.</summary>
/// <param name="LineId">The line.</param>
/// <param name="Quantity">How much leaves. At most the quantity of the line.</param>
/// <param name="NewLineId">The ID of the part that leaves. A line that leaves completely keeps its own ID.</param>
public sealed record SplitLine(Guid LineId, decimal Quantity, Guid NewLineId);
