namespace Engine.Storage.Sql;

/// <summary>The few places where SQLite and PostgreSQL need different words.</summary>
internal abstract class SqlDialect
{
    /// <summary>The column type for IDs.</summary>
    public abstract string IdType { get; }

    /// <summary>Statements that make a table accept new rows only.</summary>
    public abstract string Protect(string table);

    /// <summary>Statements for a table whose rows may change.</summary>
    public abstract string Open(string table);

    /// <summary>Statements to run before the first structure change.</summary>
    public virtual string Prepare => string.Empty;
}
