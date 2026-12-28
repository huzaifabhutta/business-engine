using Engine.Contracts.Commands;

namespace App.Web.Changes;

/// <summary>Tells waiting screens about each command that was carried out, also when it came from this program itself.</summary>
/// <param name="engine">Carries out the commands.</param>
/// <param name="signal">Wakes up the screens.</param>
internal sealed class AnnouncingEngine(IEngine engine, ChangeSignal signal) : IEngine
{
    public async Task<TResult> ExecuteAsync<TResult>(ICommand<TResult> command, CommandContext context, CancellationToken cancel = default)
    {
        var result = await engine.ExecuteAsync(command, context, cancel).ConfigureAwait(false);
        signal.Announce(context.SiteId);
        return result;
    }
}
