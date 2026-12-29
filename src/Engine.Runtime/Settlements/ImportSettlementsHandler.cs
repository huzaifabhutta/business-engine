using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Core.Settlements;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>Carries out <see cref="ImportSettlements"/>.</summary>
public sealed class ImportSettlementsHandler : CommandHandler<ImportSettlements, ImportResult>
{
    /// <summary>The most lines of one file. Larger ones have to be split.</summary>
    internal const int MostLines = 20_000;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageSettlements;

    /// <inheritdoc/>
    protected override async Task<ImportResult> HandleAsync(
        ImportSettlements command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        SettledMethods.Require(command.Method);
        var statement = StatementReader.Read(command.Text, command.Layout, moment.CalendarDate);
        if (statement.Lines.Count > MostLines) throw new RefusedException("statement.too-long", $"A file can have at most {MostLines} lines. Please split it.");
        if (statement.Lines.Count == 0) throw new RefusedException("statement.empty", "No line of this file could be read. Please check the columns.");

        await transaction.Settlements.LockAsync(cancel).ConfigureAwait(false);
        var added = await ReceivedLines.FindNewAsync(command.Method, statement.Lines, transaction, cancel).ConfigureAwait(false);
        await transaction.Settlements.AddAsync(command.Method, added, moment.Stamp, moment.Operator.Name, cancel).ConfigureAwait(false);

        var result = new ImportResult(added.Count, statement.Lines.Count - added.Count, statement.Problems.Count);
        var details = new { command.Method, result.Added, result.Known, result.LeftOut, From = statement.Lines.Min(l => l.Date), To = statement.Lines.Max(l => l.Date) };
        await transaction.Events.AddAsync("settlement.imported", moment, details, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "settlement.imported", moment.Context.BusinessId, details, cancel).ConfigureAwait(false);
        return result;
    }
}
