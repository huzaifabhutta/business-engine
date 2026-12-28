using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;

namespace Engine.Storage.Tests.Commands;

/// <summary>A small command to test with: takes a number, records an event, and can then fail.</summary>
internal sealed record TakeNumber(string Note, decimal Amount = 1.50m, string? Failure = null) : ICommand<TakenNumber>;

internal sealed record TakenNumber(long Number, string Note, decimal Amount);

internal sealed class TakeNumberHandler : OpenCommandHandler<TakeNumber, TakenNumber>
{
    private int _running;

    public int MostAtOnce { get; private set; }

    protected override async Task<TakenNumber> HandleAsync(
        TakeNumber command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        MostAtOnce = Math.Max(MostAtOnce, Interlocked.Increment(ref _running));
        try
        {
            var number = await transaction.Counters.NextAsync("sample", cancel);
            await transaction.Events.AddAsync(new NewEvent("sample.taken", 1, new DateOnly(2026, 12, 28), $"{{\"number\":{number}}}"), cancel);
            await transaction.Audit.AddAsync(context, "sample.taken", null, new { number, command.Note }, cancel);
            await Task.Yield();
            return command.Failure switch
            {
                null => new TakenNumber(number, command.Note, command.Amount),
                "refuse" => throw new RefusedException("sample.refused", "Refused on purpose."),
                _ => throw new InvalidOperationException("Failed on purpose."),
            };
        }
        finally
        {
            Interlocked.Decrement(ref _running);
        }
    }
}
