namespace Engine.Contracts.Cash;

/// <summary>Someone, or a drawer, with cash of the business.</summary>
/// <param name="HolderId">The device of a drawer, or a person.</param>
/// <param name="Name">The name to show.</param>
/// <param name="HasOpeningFloat">Whether the change for the day was entered.</param>
public sealed record CashHolder(Guid HolderId, string Name, bool HasOpeningFloat);
