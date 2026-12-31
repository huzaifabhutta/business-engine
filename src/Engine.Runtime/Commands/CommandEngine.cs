using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Json;
using Engine.Runtime.Modules;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Commands;

/// <summary>Carries out commands: one at a time for each site, each in one transaction, and never the same one twice.</summary>
/// <param name="database">Where records are kept.</param>
/// <param name="time">The clock.</param>
/// <param name="modules">The modules of the program, with their commands.</param>
/// <param name="handlers">One for each type of command.</param>
/// <param name="isOnline">True in the cloud, where owners come over the internet and there are no devices of a site.</param>
public sealed partial class CommandEngine(IEngineDatabase database, TimeProvider time, ModuleHost modules, IEnumerable<ICommandHandler> handlers, bool isOnline = false) : IEngine
{
    private readonly Dictionary<Type, ICommandHandler> _handlers = handlers.Concat(modules.Commands).ToDictionary(h => h.CommandType);
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _turns = new();

    /// <summary>One for each command that can be sent.</summary>
    public IReadOnlyCollection<ICommandHandler> Handlers => _handlers.Values;

    /// <inheritdoc/>
    public async Task<TResult> ExecuteAsync<TResult>(ICommand<TResult> command, CommandContext context, CancellationToken cancel = default)
    {
        var type = command.GetType();
        if (!_handlers.TryGetValue(type, out var handler)) throw new InvalidOperationException($"Nothing carries out {type.Name}.");

        var turn = _turns.GetOrAdd(context.SiteId, _ => new SemaphoreSlim(1, 1));
        await turn.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            return await ExecuteInTransactionAsync(command, handler, context, cancel).ConfigureAwait(false);
        }
        catch (RefusedException refusal)
        {
            throw new CommandRefusedException(refusal.Code, refusal.Message, refusal);
        }
        finally
        {
            turn.Release();
        }
    }

    private async Task<TResult> ExecuteInTransactionAsync<TResult>(
        ICommand<TResult> command, ICommandHandler handler, CommandContext context, CancellationToken cancel)
    {
        var type = handler.CommandType.FullName!;
        var json = JsonSerializer.Serialize(command, handler.CommandType, EngineJson.Options);
        if (ZeroCharacter().IsMatch(json)) throw new RefusedException("command.invalid-text", "The text has a character that cannot be saved.");
        var fingerprint = Fingerprint(type, json);

        var transaction = await database.BeginAsync(context.BusinessId, context.SiteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var moment = handler switch
            {
                ISiteCommandHandler site => await CheckAccessAsync(site, context, transaction, cancel).ConfigureAwait(false),
                IProgramCommandHandler => await SiteMoment.ReadForProgramAsync(time, modules, isOnline, context, transaction, cancel).ConfigureAwait(false),
                _ => null,
            };
            if (await transaction.Commands.FindAsync(context.CommandId, cancel).ConfigureAwait(false) is { } first)
            {
                return first.Fingerprint == fingerprint
                    ? JsonSerializer.Deserialize<TResult>(first.ResultJson, EngineJson.Options)!
                    : throw new RefusedException("command.id-reused", "This command ID was already used for something else.");
            }

            var result = (TResult)await (handler switch
            {
                ISiteCommandHandler inside => inside.HandleAsync(command, moment!, transaction, cancel),
                IProgramCommandHandler own => own.HandleAsync(command, moment!, transaction, cancel),
                IOpenCommandHandler open => open.HandleAsync(command, context, transaction, cancel),
                _ => throw new InvalidOperationException($"{handler.GetType().Name} is neither for the site nor for the program nor open."),
            }).ConfigureAwait(false);
            if (moment is not null)
            {
                // Only to what the command did. What modules cause themselves would otherwise go round in circles.
                foreach (var added in transaction.Events.Added.ToArray())
                    await moment.Modules.ReactAsync(added, moment, transaction, cancel).ConfigureAwait(false);
            }

            if (handler is ISiteCommandHandler { HasEvent: true } && transaction.Events.Added.Count == 0)
                throw new InvalidOperationException($"{handler.GetType().Name} wrote no event.");
            if (transaction.Audit.AddedCount == 0) throw new InvalidOperationException($"{handler.GetType().Name} wrote no audit entry.");
            var record = new CommandRecord(context, type, fingerprint, JsonSerializer.Serialize(result, EngineJson.Options));
            await transaction.Commands.AddAsync(record, cancel).ConfigureAwait(false);
            await transaction.CommitAsync().ConfigureAwait(false);
            return result;
        }
    }

    private async Task<SiteMoment> CheckAccessAsync(
        ISiteCommandHandler handler, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var moment = await SiteMoment.ReadAsync(time, modules, isOnline, context, transaction, cancel).ConfigureAwait(false);
        moment.Require(handler.Permission, handler.OtherPermission);
        return moment;
    }

    // PostgreSQL cannot store it, so the cloud could never take this record or any that follows.
    [GeneratedRegex(@"(?<!\\)(?:\\\\)*\\u0000")]
    private static partial Regex ZeroCharacter();

    private static string Fingerprint(string type, string json) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{type}\n{json}")));
}
