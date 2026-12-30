using Engine.Contracts.Queries;

namespace Engine.Contracts.Security;

/// <summary>Lists the names of everyone who works at the site or did before, so that old bills and reports still show who made them.</summary>
public sealed record ListStaffNames : IQuery<IReadOnlyList<StaffName>>;
