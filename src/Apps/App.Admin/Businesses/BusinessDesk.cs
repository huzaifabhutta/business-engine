using App.Admin.Team;
using App.Cloud;
using App.Cloud.Online;
using App.Shipped;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Taxes;
using Engine.Runtime;
using Engine.Runtime.Commands;
using Engine.Runtime.Online;
using Engine.Runtime.Settings;
using Engine.Storage;
using Engine.Storage.Sync;
using Engine.Storage.Team;

namespace App.Admin.Businesses;

/// <summary>
/// Adds businesses and looks after their licences. What changes a business goes through the engine, so its owner finds it in the activity log. What we
/// agreed with the owner stays with our team.
/// </summary>
internal sealed class BusinessDesk(
    PostgresDatabase ours, PostgresDatabase theirs, CommandEngine engine, TeamStore store, TeamDesk team, CloudRecoveryKeys recoveryKeys, IReadOnlyList<Kind> kinds,
    Uri? online, IIdSource ids, TimeProvider time)
{
    private const int LongestText = 200;
    private const int DaysBeforeDue = 7;
    private static readonly string[] Ways = ["Bank", "Cash", "Wallet", "Cheque"];

    private DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    /// <summary>All businesses. Those that need us come first.</summary>
    public async Task<IReadOnlyList<BusinessRow>> ListAsync(bool withPayments, CancellationToken cancel)
    {
        var sites = await new SiteList(ours).ReadAsync(cancel).ConfigureAwait(false);
        var (contacts, payers) = await store.ReadAsync(async t => (await t.ReadContactsAsync().ConfigureAwait(false), await t.ReadPayersAsync().ConfigureAwait(false)), cancel).ConfigureAwait(false);
        return
        [
            .. sites.Where(s => s.Settings is not null).GroupBy(s => s.BusinessId).Select(g => Summarise([.. g.OrderBy(s => s.Settings!.SiteName, StringComparer.Ordinal)], contacts.GetValueOrDefault(g.Key), payers.Contains(g.Key), withPayments))
                .OrderByDescending(b => b.Needs.Count > 0).ThenBy(b => b.Name, StringComparer.OrdinalIgnoreCase),
        ];
    }

    /// <summary>The names of all businesses and branches by their IDs.</summary>
    public async Task<IReadOnlyDictionary<Guid, string>> ReadNamesAsync(CancellationToken cancel)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var (business, site, settings) in await new SiteList(ours).ReadSettingsAsync(cancel).ConfigureAwait(false)) (names[business], names[site]) = (settings.BusinessName, settings.SiteName);
        return names;
    }

    public async Task<BusinessAnswer> ReadAsync(Guid businessId, bool withPayments, CancellationToken cancel)
    {
        var sites = (await new SiteList(ours).ReadAsync(businessId, cancel).ConfigureAwait(false)).Where(s => s.Settings is not null).OrderBy(s => s.Settings!.SiteName, StringComparer.Ordinal).ToArray();
        if (sites.Length == 0) throw Unknown();
        var (contact, payments, members) = await store.ReadAsync(
            async t => ((await t.ReadContactsAsync().ConfigureAwait(false)).GetValueOrDefault(businessId), await t.ReadPaymentsAsync(businessId).ConfigureAwait(false), await t.ReadMembersAsync().ConfigureAwait(false)),
            cancel).ConfigureAwait(false);
        var names = members.ToDictionary(m => m.MemberId, m => m.Name);
        return new BusinessAnswer(
            Summarise(sites, contact, payments.Count > 0, withPayments), [.. sites.Select(Describe)],
            withPayments ? [.. payments.Select(p => new PaymentAnswer(p.AmountPaisa / 100m, p.Way, p.PaidOn, p.PaidUntil, p.Note, names[p.MemberId]))] : [],
            await new SiteList(ours).HasOwnerJoinedAsync(businessId, cancel).ConfigureAwait(false));
    }

    /// <summary>Adds a business with its first branch.</summary>
    /// <returns>The licence key of the branch.</returns>
    public async Task<KeyAnswer> AddAsync(NewBusiness asked, TeamMember by, CancellationToken cancel)
    {
        var (business, site, owner) = (ids.Create(), ids.Create(), ids.Create());
        var contact = Check(asked.OwnerName, asked.Phone);
        await engine.ExecuteAsync(new RegisterBusiness(asked.ToSettings(owner, kinds)), Context(business, site, owner), cancel).ConfigureAwait(false);
        await store.ChangeAsync(
            async t =>
            {
                await t.SaveContactAsync(business, contact, time.GetUtcNow()).ConfigureAwait(false);
                await NoteAsync(t, by, "business.added", business, site, new { Name = asked.BusinessName.Trim() }).ConfigureAwait(false);
                return true;
            },
            cancel).ConfigureAwait(false);
        return await GiveKeyAsync(new NewKey(business, site, false), by, cancel).ConfigureAwait(false);
    }

    /// <summary>Adds a branch. Its licence is paid as long as those of the others.</summary>
    /// <returns>Its licence key.</returns>
    public async Task<KeyAnswer> AddBranchAsync(NewBranch asked, TeamMember by, CancellationToken cancel)
    {
        var first = (await ReadSettingsAsync(asked.BusinessId, cancel).ConfigureAwait(false))[0].Settings;
        var owner = first.Staff.First(s => first.IsOwner(s.UserId));
        var settings = new SiteSettings
        {
            BusinessName = first.BusinessName,
            SiteName = asked.SiteName.Trim(),
            SiteCode = asked.SiteCode.Trim().ToUpperInvariant(),
            Address = asked.Address.Trim(),
            TimeZone = first.TimeZone,
            Language = first.Language,
            Authority = NewBusiness.FindArea(asked.Area),
            Mode = OperatingMode.Test,
            TaxRules = [],
            Modules = first.Modules,
            Staff = [new StaffMember(owner.UserId, owner.Name, StaffRole.Owner)],
        };
        var site = ids.Create();
        var key = await engine.ExecuteAsync(new AddSite(settings), Context(asked.BusinessId, site), cancel).ConfigureAwait(false);
        var payments = await store.ChangeAsync(
            async t =>
            {
                await NoteAsync(t, by, "branch.added", asked.BusinessId, site, new { Name = settings.SiteName }).ConfigureAwait(false);
                return await t.ReadPaymentsAsync(asked.BusinessId).ConfigureAwait(false);
            },
            cancel).ConfigureAwait(false);
        if (payments is [var newest, ..]) await engine.ExecuteAsync(new ChangeLicence(newest.PaidUntil, null), Context(asked.BusinessId, site), cancel).ConfigureAwait(false);
        return new KeyAnswer(asked.BusinessId, site, key.Code.Reveal(), key.EndsAt);
    }

    /// <summary>Makes a licence key. It is noted before anybody sees it.</summary>
    public async Task<KeyAnswer> GiveKeyAsync(NewKey asked, TeamMember by, CancellationToken cancel)
    {
        var key = await engine.ExecuteAsync(new GiveConnectionCode(asked.IsReplacement), Context(asked.BusinessId, asked.SiteId), cancel).ConfigureAwait(false);
        await NoteAsync(by, asked.IsReplacement ? "computer.replacing" : "key.created", asked.BusinessId, asked.SiteId, new { key.EndsAt }, cancel).ConfigureAwait(false);
        return new KeyAnswer(asked.BusinessId, asked.SiteId, key.Code.Reveal(), key.EndsAt);
    }

    /// <summary>Shows what opens the backups of a branch. It is noted before anybody sees it.</summary>
    public async Task<IReadOnlyList<RecoveryKeyAnswer>> ShowRecoveryKeysAsync(OneSite asked, TeamMember by, CancellationToken cancel)
    {
        var keys = await recoveryKeys.ReadAsync(asked.BusinessId, asked.SiteId, cancel).ConfigureAwait(false);
        if (keys.Count == 0) throw new CommandRefusedException("backup.no-key", "This branch has not sent its recovery key yet.");
        await NoteAsync(by, "recovery-key.shown", asked.BusinessId, asked.SiteId, new { }, cancel).ConfigureAwait(false);
        return [.. keys.Select(k => new RecoveryKeyAnswer(k.Key.Reveal(), k.Since))];
    }

    public Task ChangeContactAsync(ChangeContact asked, TeamMember by, CancellationToken cancel)
    {
        var contact = Check(asked.OwnerName, asked.Phone);
        return store.ChangeAsync(
            async t =>
            {
                await t.SaveContactAsync(asked.BusinessId, contact, time.GetUtcNow()).ConfigureAwait(false);
                await NoteAsync(t, by, "contact.changed", asked.BusinessId, null, new { }).ConfigureAwait(false);
                return true;
            },
            cancel);
    }

    /// <summary>Records a payment, and moves the paid day of all branches. The same payment sent again counts once.</summary>
    public async Task RecordPaymentAsync(NewPayment asked, TeamMember by, CancellationToken cancel)
    {
        if (asked.PaymentId == Guid.Empty || asked.Amount == 0 || !Ways.Contains(asked.Way) || asked.Note?.Length > LongestText)
            throw new CommandRefusedException("request.invalid", "The payment must have an amount and a way of paying.");
        if (asked.PaidOn > Today.AddDays(1)) throw new CommandRefusedException("payment.in-future", "A payment cannot be in the future.");

        // The engine checks the same later. Here nothing was recorded yet.
        if (asked.PaidUntil < Today.AddYears(-1) || asked.PaidUntil > Today.AddYears(2))
            throw new CommandRefusedException("licence.date-invalid", "The last paid day must be within the last year or the next two.");
        var sites = await ReadSettingsAsync(asked.BusinessId, cancel).ConfigureAwait(false);
        var payment = new LicencePayment(
            asked.PaymentId, asked.BusinessId, decimal.ToInt64(new Money(asked.Amount).Amount * 100), asked.Way, asked.PaidOn, asked.PaidUntil, asked.Note?.Trim() ?? string.Empty, by.MemberId,
            time.GetUtcNow());
        var newest = await store.ChangeAsync(
            async t =>
            {
                if (await t.AddPaymentAsync(payment).ConfigureAwait(false))
                    await NoteAsync(t, by, "payment.recorded", asked.BusinessId, null, new { asked.Amount, asked.PaidUntil }).ConfigureAwait(false);
                return (await t.ReadPaymentsAsync(asked.BusinessId).ConfigureAwait(false))[0];
            },
            cancel).ConfigureAwait(false);

        // If this stops halfway, sending the same payment again completes it.
        foreach (var site in sites)
            await engine.ExecuteAsync(new ChangeLicence(newest.PaidUntil, null), Context(asked.BusinessId, site.SiteId), cancel).ConfigureAwait(false);
    }

    public async Task StopLicenceAsync(LicenceStop asked, TeamMember by, CancellationToken cancel)
    {
        await engine.ExecuteAsync(new ChangeLicence(null, asked.IsStopped), Context(asked.BusinessId, asked.SiteId), cancel).ConfigureAwait(false);
        await NoteAsync(by, asked.IsStopped ? "licence.stopped" : "licence.continued", asked.BusinessId, asked.SiteId, new { }, cancel).ConfigureAwait(false);
    }

    /// <summary>Lets the owner join over the internet, or again after they lost their phone.</summary>
    public async Task<LinkAnswer> InviteOwnerAsync(Guid businessId, TeamMember by, CancellationToken cancel)
    {
        var (site, settings) = (await ReadSettingsAsync(businessId, cancel).ConfigureAwait(false))[0];
        var owner = settings.Staff.First(s => settings.IsOwner(s.UserId)).UserId;
        var link = InvitationLink.Create(businessId, site, await engine.ExecuteAsync(new InviteFirstOwner(owner), Context(businessId, site), cancel).ConfigureAwait(false));
        await NoteAsync(by, "owner.invited", businessId, null, new { link.EndsAt }, cancel).ConfigureAwait(false);
        return new LinkAnswer(online is null ? link.Link : $"{online.GetLeftPart(UriPartial.Authority)}{link.Link}", link.EndsAt);
    }

    private static CommandRefusedException Unknown() => new("settings.missing", "This business does not exist.");

    private static BusinessContact Check(string owner, string phone)
    {
        if (phone.Count(char.IsAsciiDigit) is < 7 or > 15 || phone.Any(c => !char.IsAsciiDigit(c) && c is not ('+' or '-' or ' '))) throw new CommandRefusedException("phone.invalid", "The phone number must have 7 to 15 digits.");
        return owner.Trim() is { Length: > 0 and <= 60 } name ? new BusinessContact(name, phone.Trim()) : throw new CommandRefusedException("settings.name-invalid", "Each name must have 1 to 60 characters.");
    }

    private static BranchAnswer Describe(SiteOverview s) => new(
        s.SiteId, s.Settings!.SiteName, s.Settings.Address, s.IsConnected, s.HasRecords, s.CodeEndsAt, s.Computer?.ProgramVersion, s.LastSyncAt, s.Licence?.Terms.IsStopped == true,
        s.Computer?.ErrorCount ?? 0, s.WaitingInvoices, s.HasRecoveryKey);

    private BusinessRow Summarise(SiteOverview[] sites, BusinessContact? contact, bool hasPaid, bool withPayments)
    {
        var paid = sites.Select(s => s.Licence?.Terms.PaidUntil).Min();
        return new BusinessRow(sites[0].BusinessId, sites[0].Settings!.BusinessName, contact?.OwnerName, contact?.Phone,
            [.. sites.Select(s => new SiteRow(s.SiteId, s.Settings!.SiteName, s.IsConnected, s.Computer?.ProgramVersion))], paid, !hasPaid, sites.Where(s => s.IsConnected).Select(s => s.LastSyncAt).Min(), [.. FindNeeds(sites, withPayments ? paid : null)]);
    }

    private IEnumerable<Need> FindNeeds(SiteOverview[] sites, DateOnly? paid)
    {
        if (paid < Today) yield return new Need("payment.late", null, Today.DayNumber - paid.Value.DayNumber);
        foreach (var site in sites)
        {
            var name = sites.Length > 1 ? site.Settings!.SiteName : null;
            foreach (var warning in site.Warnings) yield return new Need(warning, name, 0);
            if (site.Differences > 0) yield return new Need("records.different", name, site.Differences);
            if (site.UndecidedInvoices > 0) yield return new Need("invoices.undecided", name, site.UndecidedInvoices);
            if (site.Computer?.ErrorCount > 0) yield return new Need("program.errors", name, site.Computer.ErrorCount);
        }

        if (paid >= Today && paid <= Today.AddDays(DaysBeforeDue)) yield return new Need("payment.due", null, paid.Value.DayNumber - Today.DayNumber);
    }

    private async Task<IReadOnlyList<(Guid SiteId, SiteSettings Settings)>> ReadSettingsAsync(Guid businessId, CancellationToken cancel)
    {
        var transaction = await theirs.BeginReadAsync(businessId, Guid.Empty, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var sites = await transaction.Settings.ReadAllSitesAsync(cancel).ConfigureAwait(false);
            return sites.Count == 0 ? throw Unknown() : [.. sites.Select(s => (s.SiteId, s.Settings)).OrderBy(s => s.SiteId)];
        }
    }

    /// <summary>Nobody of the business sends this, so the entry in its log has no person.</summary>
    private CommandContext Context(Guid business, Guid site, Guid user = default) => new(ids.Create(), business, site, CloudNode.NodeId, user, time.GetUtcNow());

    private Task NoteAsync(TeamRecordsAccess t, TeamMember by, string action, Guid business, Guid? site, object details) => team.NoteAsync(t, by.MemberId, by.Name, action, business, site, details);

    private Task<bool> NoteAsync(TeamMember by, string action, Guid business, Guid? site, object details, CancellationToken cancel) => store.ChangeAsync(
        async t =>
        {
            await NoteAsync(t, by, action, business, site, details).ConfigureAwait(false);
            return true;
        },
        cancel);
}
