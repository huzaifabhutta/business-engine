using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Json;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Commands;

/// <summary>Carries out commands: one at a time for each site, each in one transaction, and never the same one twice.</summary>
/// <param name="database">Where records are kept.</param>
/// <param name="handlers">One for each type of command.</param>
public sealed class CommandEngine(IEngineDatabase database, IEnumerable<ICommandHandler> handlers) : IEngine
{
    private readonly Dictionary<Type, ICommandHandler> _handlers = handlers.ToDictionary(h => h.CommandType);
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _turns = new();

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
        var fingerprint = Fingerprint(type, JsonSerializer.Serialize(command, handler.CommandType, EngineJson.Options));

        var transaction = await database.BeginAsync(context.BusinessId, context.SiteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            if (await transaction.Commands.FindAsync(context.CommandId, cancel).ConfigureAwait(false) is { } first)
            {
                return first.Fingerprint == fingerprint
                    ? JsonSerializer.Deserialize<TResult>(first.ResultJson, EngineJson.Options)!
                    : throw new RefusedException("command.id-reused", "This command ID was already used for something else.");
            }

            var result = (TResult)await handler.HandleAsync(command, context, transaction, cancel).ConfigureAwait(false);
            if (transaction.Audit.AddedCount == 0) throw new InvalidOperationException($"{handler.GetType().Name} wrote no audit entry.");
            var record = new CommandRecord(context, type, fingerprint, JsonSerializer.Serialize(result, EngineJson.Options));
            await transaction.Commands.AddAsync(record, cancel).ConfigureAwait(false);
            await transaction.CommitAsync().ConfigureAwait(false);
            return result;
        }
    }

    private static string Fingerprint(string type, string json) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{type}\n{json}")));
}
