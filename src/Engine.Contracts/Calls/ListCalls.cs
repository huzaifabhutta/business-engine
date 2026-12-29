using Engine.Contracts.Queries;

namespace Engine.Contracts.Calls;

/// <summary>Reads who is waiting for the staff, the longest wait first.</summary>
public sealed record ListCalls : IQuery<IReadOnlyList<CustomerCall>>;
