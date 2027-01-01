using System.Text.Json;
using App.Admin.Businesses;
using Engine.Storage.Team;

namespace App.Admin.Team;

/// <summary>What was done, with the names of the businesses.</summary>
internal sealed class ActionList(TeamStore store, BusinessDesk businesses)
{
    private const int Most = 200;

    public async Task<IReadOnlyList<ActionAnswer>> ReadAsync(CancellationToken cancel)
    {
        var actions = await store.ReadAsync(t => t.ReadActionsAsync(null, Most), cancel).ConfigureAwait(false);
        var names = await businesses.ReadNamesAsync(cancel).ConfigureAwait(false);
        return
        [
            .. actions.Select(a => new ActionAnswer(
                a.MemberName, a.Action, a.BusinessId is { } business ? names.GetValueOrDefault(business) : null, a.SiteId is { } site ? names.GetValueOrDefault(site) : null,
                JsonSerializer.Deserialize<JsonElement>(a.DetailsJson), a.DoneAt)),
        ];
    }
}
