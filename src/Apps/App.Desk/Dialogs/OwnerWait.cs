using App.Desk.Connection;
using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Approvals;

namespace App.Desk.Dialogs;

/// <summary>
/// Puts a question to the owners, who can answer over the internet, and waits. Until then, somebody here can still allow it with a PIN in the same form.
/// </summary>
/// <param name="desk">The app.</param>
/// <param name="form">Where it is asked.</param>
/// <param name="request">What an owner is asked.</param>
/// <param name="reason">Where the reason is typed.</param>
/// <param name="here">What somebody here can do.</param>
internal sealed class OwnerWait(Desk desk, DeskForm form, OwnerRequest request, TextPart reason, DeskAction here)
{
    private Guid? _waiting;

    /// <summary>Shows that an owner can be asked.</summary>
    public void Offer(string? text = null)
    {
        form.Do = [here, new(desk.Words["owners.ask"], DeskKey.F6, AskAsync, () => reason.Trimmed.Length > 0)];
        if (text is not null) form.Say(new Fact(string.Empty, text));
        form.Update();
    }

    private async Task AskAsync()
    {
        var question = await desk.Client.SendAsync(new AskOwners(desk.Client.CreateId(), request.SubjectId, request.Amount, reason.Trimmed, request.Place), desk.Session).ConfigureAwait(true);
        _waiting = question.QuestionId;
        form.Do = [here, new(desk.Words["owners.withdraw"], DeskKey.F6, WithdrawAsync)];
        var until = DeskWords.Time(TimeZoneInfo.ConvertTime(question.EndsAt, desk.Time.LocalTimeZone).DateTime);
        form.Say(new Fact(string.Empty, desk.Words["owners.waiting", ("time", until)]));
        form.Update();
        desk.Follow(WaitAsync(question.QuestionId));
    }

    private async Task WithdrawAsync()
    {
        if (_waiting is not { } id) return;
        _waiting = null;
        await desk.Client.SendAsync(new WithdrawQuestion(id), desk.Session).ConfigureAwait(true);
        Offer(desk.Words["discount.approval-explain"]);
    }

    /// <summary>Looks every moment, because the customer waits too.</summary>
    private async Task WaitAsync(Guid id)
    {
        while (_waiting == id)
        {
            await Task.Delay(desk.Times.Look, desk.Session).ConfigureAwait(true);
            if (_waiting != id) return;
            try
            {
                if (!desk.IsOpen(form))
                {
                    // Whoever closed it does not wait any more. If somebody here allowed it, it is over already.
                    _waiting = null;
                    await desk.Client.SendAsync(new WithdrawQuestion(id), desk.Session).ConfigureAwait(true);
                    return;
                }

                var question = await desk.Client.AskAsync(new ReadOwnerQuestion(id), desk.Session).ConfigureAwait(true);
                if (question.State != OwnerQuestionState.Waiting && _waiting == id) await EndAsync(question).ConfigureAwait(true);
            }
            catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException)
            {
                // It looks again.
            }
        }
    }

    private async Task EndAsync(OwnerQuestion question)
    {
        _waiting = null;
        var name = question.AnsweredBy ?? string.Empty;
        if (question.State == OwnerQuestionState.Approved && desk.IsOpen(form))
        {
            desk.Close(form);
            await request.WhenApproved().ConfigureAwait(true);
            desk.Say(desk.Words["owners.approved", ("name", name)]);
            return;
        }

        var text = question.State switch
        {
            OwnerQuestionState.Declined => desk.Words["owners.declined", ("name", name)],
            OwnerQuestionState.NobodyThere => desk.Words["owners.nobody"],
            _ => desk.Words["owners.ended"],
        };
        Offer(text);
        desk.Say(text, isBad: true);
    }
}
