using Microsoft.Data.Sqlite;

namespace App.Site;

/// <summary>A database file that is used for a short time, and then closed so that it can be moved.</summary>
internal class OpenedFile(string file) : IDisposable
{
    public string File { get; } = file;

    /// <summary>How to open it.</summary>
    public string Source => new SqliteConnectionStringBuilder { DataSource = File }.ConnectionString;

    public virtual void Dispose() => Close();

    /// <summary>Closes it, so that it can be moved.</summary>
    public void Close()
    {
        using var pool = new SqliteConnection(Source);
        SqliteConnection.ClearPool(pool);
    }
}
