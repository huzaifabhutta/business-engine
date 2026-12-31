using Engine.Contracts.Queries;

namespace Engine.Runtime.Online;

/// <summary>How a day goes at every site where the person is an owner, each compared with the same weekday before.</summary>
/// <param name="Date">The business day, or null for today.</param>
public sealed record CompareSites(DateOnly? Date) : IQuery<IReadOnlyList<SiteDay>>;
