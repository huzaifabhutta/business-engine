using Engine.Contracts.Approvals;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Sales;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Approvals;

/// <summary>Carries out <see cref="AskOwners"/>.</summary>
public sealed class AskOwnersHandler : CommandHandler<AskOwners, OwnerQuestion>
{
    /// <summary>How long the staff wait for an owner. A customer waits as long.</summary>
    public static readonly TimeSpan Longest = TimeSpan.FromMinutes(10);

    private const int LongestText = 200;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    public override string OtherPermission => EnginePermissions.Collect;

    /// <inheritdoc/>
    protected override async Task<OwnerQuestion> HandleAsync(AskOwners command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        ApproveDiscountHandler.Check(command.Amount, command.Reason);
        if (command.Reason.Length > LongestText || command.Place?.Length > LongestText) throw new RefusedException("request.invalid", "The text is too long.");
        var order = await transaction.Orders.FindAsync(command.SubjectId, cancel).ConfigureAwait(false);
        if (order is { IsOpen: false }) throw new RefusedException("order.finished", "This order is finished.");
        if (order is { Invoice: not null }) throw new RefusedException("order.invoiced", "The invoice of this order is printed already.");

        // Otherwise the staff would wait for somebody who does not know of it.
        if (!(await transaction.SyncState.ReadAsync(cancel).ConfigureAwait(false)).IsConnected)
            throw new RefusedException("owners.not-connected", "The site has no connection to the internet.");

        foreach (var known in (await transaction.Questions.ReadWaitingAsync(cancel).ConfigureAwait(false)).Where(q => q.Content.SubjectId == command.SubjectId))
        {
            if (known.Content.Amount == command.Amount && await known.IsOpenAsync(moment.Time, transaction, cancel).ConfigureAwait(false))
                return await NoteAsync(known.Content, moment, transaction, cancel).ConfigureAwait(false);
            await OwnerQuestions.CloseAsync(known, OwnerQuestionState.Ended, null, moment, transaction, cancel).ConfigureAwait(false);
        }

        var question = new OwnerQuestion(
            command.QuestionId, command.SubjectId, command.Amount, command.Reason.Trim(), command.Place, moment.Operator.Name, moment.Time, moment.Time + Longest,
            OwnerQuestionState.Waiting)
        {
            Total = order?.Content.Lines.Sum(l => decimal.Round(l.Quantity * l.UnitPrice, 2, MidpointRounding.AwayFromZero)),
        };
        await transaction.Questions.SaveAsync(new KeptQuestion(question, moment.Operator.UserId, order?.Content.Lines), cancel).ConfigureAwait(false);
        return await NoteAsync(question, moment, transaction, cancel).ConfigureAwait(false);
    }

    private static async Task<OwnerQuestion> NoteAsync(OwnerQuestion question, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        await transaction.Events.AddAsync("owners.asked", moment, question, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "owners.asked", question.SubjectId, new { question.Amount, question.Reason }, cancel).ConfigureAwait(false);
        return question;
    }
}
