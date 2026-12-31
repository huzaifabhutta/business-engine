using Engine.Contracts.Queries;

namespace Engine.Contracts.Security;

/// <summary>Reads which permissions an owner can give or take away. Those of modules that are switched off are not there.</summary>
public sealed record ReadPermissions : IQuery<IReadOnlyList<PermissionInfo>>;
