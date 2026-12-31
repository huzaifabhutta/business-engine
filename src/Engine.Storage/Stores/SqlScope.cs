using Engine.Runtime;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

/// <summary>What every store of one transaction needs.</summary>
internal sealed record SqlScope(SqlSession Session, Guid BusinessId, Guid SiteId, Guid NodeId, TimeProvider Time, IIdSource Ids)
{
    /// <summary>The tables with settings, at a site.</summary>
    public IReadOnlyList<string> SettingsTables { get; init; } = [];

    /// <summary>The columns that every new entry starts with.</summary>
    public (string Name, object? Value)[] NewEntry(EntryStamp stamp, Guid? entryId = null) =>
    [
        ("entry", entryId ?? Ids.Create()), ("business", BusinessId), ("site", SiteId), ("at", SqlText.From(stamp.At)),
        ("date", SqlText.From(stamp.BusinessDate)), ("user", stamp.UserId),
    ];
}
