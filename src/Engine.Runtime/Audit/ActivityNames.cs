using Engine.Contracts.Activity;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Audit;

/// <summary>Finds the names of who did something, and of what it was done to. Nothing is looked up twice for one page.</summary>
/// <param name="moment">Who works at the site.</param>
/// <param name="transaction">Where the names are.</param>
internal sealed class ActivityNames(SiteMoment moment, IEngineTransaction transaction)
{
    private readonly Dictionary<Guid, string?> _persons = [];
    private readonly Dictionary<(string Kind, Guid Id), Found> _subjects = [];

    /// <summary>Describes an entry of the log.</summary>
    public async Task<ActivityInfo> DescribeAsync(AuditEntry entry, CancellationToken cancel)
    {
        var subject = await FindSubjectAsync(entry, cancel).ConfigureAwait(false);
        return new ActivityInfo(
            entry.At, entry.UserId, await FindPersonAsync(entry.UserId, cancel).ConfigureAwait(false), entry.Action,
            subject.Name ?? ActivityReader.FindText(entry.DetailsJson, "name"), ActivityReader.Read(entry.DetailsJson))
        { OrderAttributes = subject.OrderAttributes };
    }

    private async Task<string?> FindPersonAsync(Guid id, CancellationToken cancel)
    {
        if (_persons.TryGetValue(id, out var known)) return known;

        // On a display, nobody is signed in, and the display itself did it.
        return _persons[id] = id == Guid.Empty ? null
            : NameOfStaff(id) ?? (await transaction.Devices.FindAsync(id, cancel).ConfigureAwait(false))?.Name;
    }

    private string? NameOfStaff(Guid id) =>
        moment.Settings.Staff.FirstOrDefault(s => s.UserId == id)?.Name ?? moment.Settings.FormerStaff.FirstOrDefault(s => s.UserId == id)?.Name;

    private async Task<Found> FindSubjectAsync(AuditEntry entry, CancellationToken cancel)
    {
        var kind = entry.Action.Split('.')[0];
        var item = Guid.TryParse(ActivityReader.FindText(entry.DetailsJson, "itemId"), out var id) ? id : (Guid?)null;
        if (item is not null) kind = "item";
        if ((item ?? entry.SubjectId) is not { } subject) return Found.Nothing;
        if (_subjects.TryGetValue((kind, subject), out var known)) return known;
        return _subjects[(kind, subject)] = kind switch
        {
            "staff" => new Found(NameOfStaff(subject), null),
            "item" or "stock" => new Found((await transaction.Items.FindAsync(subject, cancel).ConfigureAwait(false))?.Name, null),
            "customer" or "contact" => new Found((await transaction.Customers.FindAsync(subject, cancel).ConfigureAwait(false))?.Name, null),
            "order" or "request" or "sale" or "invoice" or "discount" or "price" or "receipt" or "tax" => await FindSaleAsync(subject, cancel).ConfigureAwait(false),
            _ => Found.Nothing,
        };
    }

    private async Task<Found> FindSaleAsync(Guid id, CancellationToken cancel)
    {
        var document = await transaction.Documents.FindAsync(id, cancel).ConfigureAwait(false);
        var order = (document is null ? id : document.OrderId) is { } orderId ? await transaction.Orders.FindAsync(orderId, cancel).ConfigureAwait(false) : null;
        return new Found(document?.InvoiceNumber, order?.Content.Attributes);
    }

    private sealed record Found(string? Name, IReadOnlyDictionary<string, string>? OrderAttributes)
    {
        public static Found Nothing { get; } = new(null, null);
    }
}
