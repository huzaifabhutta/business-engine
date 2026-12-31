using Engine.Contracts.Queries;

namespace Engine.Runtime.Online;

/// <summary>What the staff of every site where the person is an owner wait for.</summary>
public sealed record ListOwnerQuestions : IQuery<IReadOnlyList<SiteQuestion>>;
