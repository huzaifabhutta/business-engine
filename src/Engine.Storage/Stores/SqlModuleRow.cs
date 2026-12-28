using System.Data.Common;
using Engine.Contracts.Modules;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlModuleRow(DbDataReader reader) : IModuleRow
{
    public Guid Id(string column) => reader.GetGuid(reader.GetOrdinal(column));

    public string Text(string column) => reader.GetString(reader.GetOrdinal(column));

    public string? TextOrNull(string column) => reader.GetStringOrNull(reader.GetOrdinal(column));

    public long Number(string column) => reader.GetInt64(reader.GetOrdinal(column));
}
