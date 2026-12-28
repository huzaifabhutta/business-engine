using System.Security.Cryptography;
using System.Text;

namespace Engine.Storage.Sync;

/// <summary>One changed row.</summary>
/// <param name="Table">The table.</param>
/// <param name="IsRemoved">Whether the row was removed. Finished records never are.</param>
/// <param name="RowJson">The whole row as it was after the change, or before it was removed.</param>
public sealed record SyncEntry(string Table, bool IsRemoved, string RowJson)
{
    /// <summary>Shows whether two computers mean the same entry when they say its number.</summary>
    /// <param name="number">Its number.</param>
    /// <returns>A short text that is different for every other entry.</returns>
    public string CalculateFingerprint(long number) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{number}|{Table}|{(IsRemoved ? 1 : 0)}|{RowJson}")));
}
