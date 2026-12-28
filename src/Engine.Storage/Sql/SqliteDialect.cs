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

    public override string Keep(string table) =>
        $"""
        CREATE TRIGGER {table}_refuse_delete BEFORE DELETE ON {table}
        BEGIN SELECT RAISE(ABORT, '{table} is protected: rows cannot be deleted'); END;

        """;

    public override string Dated(string table) =>
        $"""
        CREATE TRIGGER {table}_refuse_closed_day BEFORE INSERT ON {table} WHEN {DayIsClosed}
        BEGIN SELECT RAISE(ABORT, 'this business day is closed'); END;

        """;
}
