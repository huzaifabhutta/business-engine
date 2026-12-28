namespace Engine.Contracts.Customers;

/// <summary>A contact as screens see it.</summary>
/// <param name="ContactId">Their ID.</param>
/// <param name="Name">Their name.</param>
/// <param name="Phone">Their phone number, if known.</param>
public sealed record ContactInfo(Guid ContactId, string Name, string? Phone);
