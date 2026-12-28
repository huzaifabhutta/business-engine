namespace Engine.Storage.Sql;

internal sealed class SqliteDialect : SqlDialect
{
    private static readonly string[] Changes = ["UPDATE", "DELETE"];

    public override string IdType => "TEXT";

    public override string Protect(string table) => string.Concat(Changes.Select(action =>
        $"""
        CREATE TRIGGER {table}_refuse_{action.ToLowerInvariant()} BEFORE {action} ON {table}
        BEGIN SELECT RAISE(ABORT, '{table} is protected: rows can only be added'); END;

        """));

    public override string Open(string table) => string.Empty;
}
