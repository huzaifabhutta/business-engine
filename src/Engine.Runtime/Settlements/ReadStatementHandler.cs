using Engine.Contracts.Security;
using Engine.Core.Settlements;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settlements;

/// <summary>Answers <see cref="ReadStatement"/>.</summary>
public sealed class ReadStatementHandler : QueryHandler<ReadStatement, StatementPreview>
{
    private const int ShownLines = 5;
    private const int ShownProblems = 20;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageSettlements;

    /// <inheritdoc/>
    protected override async Task<StatementPreview> HandleAsync(
        ReadStatement query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        SettledMethods.Require(query.Method);
        var guess = StatementReader.Guess(query.Text);
        var layout = query.Layout ?? guess.Layout;

        // Nothing can be read until a person has said where the date and the amount are.
        var statement = layout is { DateColumn: not null, AmountColumn: not null }
            ? StatementReader.Read(query.Text, layout, moment.CalendarDate)
            : new Statement([], [], 0);
        var added = await ReceivedLines.FindNewAsync(query.Method, statement.Lines, transaction, cancel).ConfigureAwait(false);
        return new StatementPreview(
            guess.Headings, layout, [.. statement.Lines.Take(ShownLines).Select(l => new PreviewLine(l.Date, l.Amount.Amount, l.Reference))],
            statement.Lines.Count, statement.Lines.Sum(l => l.Amount.Amount), statement.Lines.Count - added.Count, statement.WithoutAmount,
            statement.Problems.Count, [.. statement.Problems.Take(ShownProblems)]);
    }
}
