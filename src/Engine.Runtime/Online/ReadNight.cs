using Engine.Contracts.Queries;

namespace Engine.Runtime.Online;

/// <summary>What an owner wants to know each night, for every site of the business.</summary>
/// <param name="Date">The business day, or null for the last one with a sale.</param>
public sealed record ReadNight(DateOnly? Date) : IQuery<NightReport>;
