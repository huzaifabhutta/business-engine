namespace Engine.Storage.Sql;

/// <summary>The few places where SQLite and PostgreSQL need different words.</summary>
internal abstract class SqlDialect
{
    /// <summary>True when the day of a new row was closed.</summary>
    protected const string DayIsClosed =
        """
        EXISTS (SELECT 1 FROM day_closings c
          WHERE c.business_id = NEW.business_id AND c.site_id = NEW.site_id AND c.business_date >= NEW.business_date)
        """;

    /// <summary>The column type for IDs.</summary>
    public abstract string IdType { get; }

    /// <summary>Statements that make a table accept new rows only.</summary>
    public abstract string Protect(string table);

    /// <summary>Statements for a table whose rows may change.</summary>
    public abstract string Open(string table);

    /// <summary>Statements for a table that was open before, and whose rows may still change but not disappear.</summary>
    public abstract string Keep(string table);

    /// <summary>Statements that make a table refuse rows of a business day that is closed.</summary>
    public abstract string Dated(string table);

    /// <summary>Lets one row be found by a value that nobody else has, before its business is known. A site has one business and needs nothing.</summary>
    public virtual string Sought(string table, string column) => string.Empty;

    /// <summary>Lets the user that owns the tables read the rows of all businesses in one table. A site has one business and needs nothing.</summary>
    public virtual string List(string table) => string.Empty;

    /// <summary>Statements for a table of our own team. The program that customers reach gets no rights on it at all.</summary>
    public virtual string Ours(string table) => throw new NotSupportedException($"{table} exists only in the online database.");

    /// <summary>Statements that make a table of our own team accept new rows only.</summary>
    public virtual string Lasting(string table) => throw new NotSupportedException($"{table} exists only in the online database.");

    /// <summary>Statements to run before the first structure change.</summary>
    public virtual string Prepare => string.Empty;
}
