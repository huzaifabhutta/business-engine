using Engine.Contracts.Queries;

namespace Engine.Contracts.Orders;

/// <summary>Orders from the internet that wait for an answer of the staff, or for the cloud to confirm it. The oldest comes first.</summary>
public sealed record ListRequests : IQuery<IReadOnlyList<RequestInfo>>;
