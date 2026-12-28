using Engine.Contracts.Queries;

namespace Engine.Runtime.Online;

/// <summary>Whether support may look at the business, and who did.</summary>
public sealed record ReadSupport : IQuery<SupportInfo>;
