using Engine.Contracts.Commands;

namespace App.Web.Changes;

/// <summary>Tells waiting screens about each command that was carried out, also when it came from this program itself.</summary>
/// <param name="engine">Carries out the commands.</param>
/// <param name="signal">Wakes up the screens.</param>
/// <param name="carriedOut">Hears of each command before the screens do, or null. It must not fail.</param>
internal sealed class AnnouncingEngine(IEngine engine, ChangeSignal signal, Action<CommandContext, object, object?>? carriedOut) : IEngine
{
    public async Task<TResult> ExecuteAsync<TResult>(ICommand<TResult> command, CommandContext context, CancellationToken cancel = default)
    {
        var result = await engine.ExecuteAsync(command, context, cancel).ConfigureAwait(false);
        carriedOut?.Invoke(context, command, result);
        signal.Announce(context.SiteId);
        return result;
    }
}
