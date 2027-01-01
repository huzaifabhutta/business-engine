namespace Engine.Storage.Sql;

/// <summary>
/// The program signs in as a member of the role below, which owns nothing. PostgreSQL itself then limits what it may
/// do, and shows it the rows of one business only.
/// </summary>
internal sealed class PostgresDialect : SqlDialect
{
    public const string Role = "engine_app";
    public const string BusinessSetting = "engine.business_id";

    /// <summary>The value that is looked for in all businesses.</summary>
    public const string SoughtSetting = "engine.sought";

    public override string IdType => "uuid";

    public override string Prepare =>
        $"""
        DO $$ BEGIN
          IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = '{Role}') THEN CREATE ROLE {Role} NOLOGIN; END IF;
        END $$;
        """;

    public override string Protect(string table) => Separate(table, "SELECT, INSERT");

    public override string Open(string table) => Separate(table, "SELECT, INSERT, UPDATE, DELETE");

    public override string Keep(string table) => $"REVOKE DELETE ON {table} FROM {Role};\n";

    public override string Dated(string table) =>
        $"""
        CREATE OR REPLACE FUNCTION refuse_closed_day() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN
          IF {DayIsClosed} THEN RAISE EXCEPTION 'this business day is closed'; END IF;
          RETURN NEW;
        END $$;
        CREATE TRIGGER {table}_refuse_closed_day BEFORE INSERT ON {table} FOR EACH ROW EXECUTE FUNCTION refuse_closed_day();

        """;

    public override string Sought(string table, string column) =>
        $"""
        CREATE POLICY {table}_sought ON {table} FOR SELECT USING ({column} = NULLIF(current_setting('{SoughtSetting}', true), ''));

        """;

    public override string List(string table) =>
        $"""
        CREATE POLICY {table}_listed ON {table} FOR SELECT TO CURRENT_USER USING (true);

        """;

    public override string Ours(string table) => $"REVOKE ALL ON {table} FROM PUBLIC, {Role};\n";

    public override string Lasting(string table) =>
        $"""
        CREATE OR REPLACE FUNCTION refuse_change() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN
          RAISE EXCEPTION '% is protected: rows can only be added', TG_TABLE_NAME;
        END $$;
        CREATE TRIGGER {table}_refuse_change BEFORE UPDATE OR DELETE OR TRUNCATE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION refuse_change();

        """;

    private static string Separate(string table, string rights) =>
        $"""
        GRANT {rights} ON {table} TO {Role};
        ALTER TABLE {table} ENABLE ROW LEVEL SECURITY;
        ALTER TABLE {table} FORCE ROW LEVEL SECURITY;
        CREATE POLICY {table}_one_business ON {table}
          USING (business_id = NULLIF(current_setting('{BusinessSetting}', true), '')::uuid);

        """;
}
