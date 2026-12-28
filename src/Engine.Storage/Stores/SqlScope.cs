using Engine.Runtime;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

/// <summary>What every store of one transaction needs.</summary>
internal sealed record SqlScope(SqlSession Session, Guid BusinessId, Guid SiteId, Guid NodeId, TimeProvider Time, IIdSource Ids);
