using App.Admin.Team;
using App.Cloud.Releases;
using App.Updates;
using Engine.Contracts.Commands;
using Engine.Storage.Team;

namespace App.Admin.Updates;

/// <summary>Offers new versions, first to a few sites and then to all.</summary>
internal sealed class UpdateDesk(ReleaseShelf? shelf, TeamStore store, TeamDesk team)
{
    public IReadOnlyList<UpdateAnswer> List() =>
        shelf is null ? [] : [.. shelf.List().Select(r => new UpdateAnswer(NameOf(r.Info.Program, r.Info.Version), r.Info.Program, r.Info.Version, r.Offer.ToEveryone, r.Offer.Sites))];

    public Task OfferAsync(NewOffer asked, TeamMember by, CancellationToken cancel) => ChangeAsync(
        by, "update.offered", new { asked.Release, Sites = asked.ToEveryone ? null : (int?)asked.Sites.Count },
        s =>
        {
            if (asked.ToEveryone) s.Offer(asked.Release, null);
            else if (asked.Sites.Count == 0) throw new CommandRefusedException("request.invalid", "Select at least one branch.");
            else foreach (var site in asked.Sites) s.Offer(asked.Release, site);
        },
        asked.Release, cancel);

    public Task WithdrawAsync(OneRelease asked, TeamMember by, CancellationToken cancel) => ChangeAsync(by, "update.withdrawn", new { asked.Release }, s => s.Withdraw(asked.Release), asked.Release, cancel);

    private static string NameOf(string program, string version) => program == ThisProgram.First ? version : $"{program}-{version}";

    /// <summary>The changes wait for each other, because the list of offers is one file.</summary>
    private Task<bool> ChangeAsync(TeamMember by, string action, object details, Action<ReleaseShelf> change, string release, CancellationToken cancel) => store.ChangeAsync(
        async t =>
        {
            // Only a version that is there, so that nothing else can become part of the name of a file.
            if (shelf is null || List().All(u => u.Release != release)) throw new CommandRefusedException("update.unknown", "This version is not here.");
            await team.NoteAsync(t, by.MemberId, by.Name, action, null, null, details).ConfigureAwait(false);
            change(shelf);
            return true;
        },
        cancel);
}
