namespace Engine.Contracts.Orders;

/// <summary>What a module wants the staff to know about a place. It appears among the calls of customers until somebody takes care of it.</summary>
/// <param name="Topic">What for, as a fixed word of the module.</param>
/// <param name="Place">Where, as the staff call it.</param>
/// <param name="Attributes">Named values that only the modules understand, such as where the place is.</param>
public sealed record StaffNotice(string Topic, string Place, IReadOnlyDictionary<string, string>? Attributes);
