using System.Collections;
using System.Globalization;
using System.Security.Cryptography;
using Engine.Contracts.Commands;
using Engine.Contracts.Reports;

namespace App.Web.Answers;

/// <summary>
/// Hands out long lists in parts. The whole list is kept for a short time, so all parts show the same moment.
/// Asking again for each part could count a sale twice, or not at all.
/// </summary>
/// <param name="time">The clock.</param>
internal sealed class AnswerPages(TimeProvider time)
{
    public const int Size = 200;
    private const int MostKept = 50;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);
    private readonly Dictionary<string, Kept> _kept = [];
    private readonly Lock _lock = new();

    /// <summary>Returns the result, or its first part if it is a long list.</summary>
    public Answer Start(object result, CommandContext context)
    {
        object[] all = result switch
        {
            ReportTable table => [.. table.Rows],
            IEnumerable list and not (string or IDictionary) => [.. list.Cast<object>()],
            _ => [],
        };
        if (all.Length <= Size) return new Answer(result, null);

        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var kept = new Kept(all, (result as ReportTable)?.Columns, context.SiteId, context.DeviceId, context.UserId, time.GetUtcNow() + Lifetime);
        lock (_lock)
        {
            RemoveOld();
            _kept[id] = kept;
        }

        return Cut(id, kept, 0);
    }

    /// <summary>Returns the next part.</summary>
    /// <param name="next">What came with the part before.</param>
    /// <param name="context">Only the person who asked, on the same device, gets the rest.</param>
    public Answer Continue(string next, CommandContext context)
    {
        var parts = next.Split('-');
        Kept? kept;
        lock (_lock)
        {
            RemoveOld();
            kept = _kept.GetValueOrDefault(parts[0]);
        }

        return kept is not null && (kept.SiteId, kept.DeviceId, kept.UserId) == (context.SiteId, context.DeviceId, context.UserId)
            && parts.Length == 2 && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var from) && from < kept.All.Length
                ? Cut(parts[0], kept, from)
                : throw new CommandRefusedException("page.expired", "This list is no longer kept. Please ask for it again.");
    }

    private static Answer Cut(string id, Kept kept, int from)
    {
        var to = Math.Min(from + Size, kept.All.Length);
        return new Answer(kept.Build(from, to), to < kept.All.Length ? string.Create(CultureInfo.InvariantCulture, $"{id}-{to}") : null);
    }

    private void RemoveOld()
    {
        var now = time.GetUtcNow();
        foreach (var (id, _) in _kept.Where(k => k.Value.Until <= now).ToArray()) _kept.Remove(id);
        while (_kept.Count >= MostKept) _kept.Remove(_kept.MinBy(k => k.Value.Until).Key);
    }

    /// <param name="All">Every entry or row.</param>
    /// <param name="Columns">The columns, if it is a report.</param>
    /// <param name="SiteId">Where it was asked.</param>
    /// <param name="DeviceId">On which device.</param>
    /// <param name="UserId">By whom.</param>
    /// <param name="Until">When it is forgotten.</param>
    private sealed record Kept(
        object[] All, IReadOnlyList<ReportColumn>? Columns, Guid SiteId, Guid DeviceId, Guid UserId, DateTimeOffset Until)
    {
        public object Build(int from, int to) =>
            Columns is null ? All[from..to] : new ReportTable(Columns, [.. All[from..to].Cast<IReadOnlyList<object?>>()]);
    }
}
