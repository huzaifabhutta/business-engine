using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Refusals;
using Engine.Core.Settlements;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>Carries out <see cref="EnterSettlement"/>. Returns how many equal ones there are now.</summary>
public sealed class EnterSettlementHandler : CommandHandler<EnterSettlement, int>
{
    private const int LongestAge = 2;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageSettlements;

    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(
        EnterSettlement command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        SettledMethods.Require(command.Method);
        if (command.Date > moment.CalendarDate || command.Date < moment.CalendarDate.AddYears(-LongestAge))
            throw new RefusedException("settlement.date-invalid", "The date is in the future or more than 2 years ago.");
        var reference = command.Reference?.Trim();
        if (reference?.Length > StatementReader.LongestReference || reference?.Any(char.IsControl) == true)
            throw new RefusedException("settlement.reference-invalid", $"A reference has at most {StatementReader.LongestReference} characters.");
        var line = new StatementLine(command.Date, new Money(command.Amount), string.IsNullOrEmpty(reference) ? null : reference);
        if (line.Amount == Money.Zero) throw new RefusedException("settlement.amount-missing", "Please enter an amount.");

        await transaction.Settlements.LockAsync(cancel).ConfigureAwait(false);
        var received = await transaction.Settlements.ReadReceivedAsync(command.Method, line.Date, line.Date, cancel).ConfigureAwait(false);
        var key = SettlementMatcher.Normalise(line.Reference);
        var equal = received.Count(r => r.Amount == line.Amount && SettlementMatcher.Normalise(r.Reference) == key);

        // Without a reference, the same amount can arrive twice on one day. With one, it was entered twice.
        if (equal > 0 && key is not null) throw new RefusedException("settlement.known", "This money was already entered.");

        await transaction.Settlements.AddAsync(command.Method, [new NewSettlement(line, equal + 1)], moment.Stamp, moment.Operator.Name, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("settlement.entered", moment, command, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "settlement.entered", moment.Context.BusinessId, command, cancel).ConfigureAwait(false);
        return equal + 1;
    }
}
