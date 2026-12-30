using App.Desk.Connection;
using App.Desk.Parts;
using Engine.Contracts.Security;

namespace App.Desk.Dialogs;

/// <summary>
/// Some changes need a reason and a manager, who types their PIN at the computer of the person that asks. The manager is signed in for
/// this one change and never sees another page.
/// </summary>
/// <param name="desk">The app.</param>
/// <param name="staff">Who works here.</param>
/// <param name="person">Who asks.</param>
internal sealed class ApprovalForm(Desk desk, IReadOnlyList<StaffInfo> staff, StaffInfo person)
{
    /// <summary>Whether something is taken away.</summary>
    public bool IsDanger { get; init; } = true;

    public static bool IsManager(StaffInfo someone) => someone.Role is StaffRole.Manager or StaffRole.Owner;

    public static bool Needs(SiteRefusedException refusal) => refusal.Code is "permission.missing" or "order.reason-missing" or "return.reason-missing";

    /// <summary>Asks for it and does the change.</summary>
    /// <param name="words">The beginning of the names of the words.</param>
    /// <param name="work">Sends the change with the rights of the manager, or null for the person themselves, and with the reason. It may run again.</param>
    /// <param name="givenReason">What was already typed.</param>
    public void Ask(string words, Func<DeskPerson?, string, Task> work, string givenReason = "")
    {
        var helper = new Helper(desk, staff, person, StaffRole.Manager);
        var reason = new TextPart(desk.Words[$"{words}-why"], givenReason);
        var form = new DeskForm(desk.Words[words], [reason, .. helper.Parts]);
        form.Say(new Fact(string.Empty, desk.Words[$"{words}-explain"]));
        form.Do = [new(desk.Words[$"{words}-go"], DeskKey.Enter, GoAsync, () => reason.Trimmed.Length > 0 && helper.IsReady) { IsMain = true, IsDanger = IsDanger }];
        foreach (var field in form.Parts.OfType<TextPart>()) field.Typed = form.Update;
        desk.Open(form);

        async Task GoAsync()
        {
            try
            {
                if (!await helper.DoAsync(form, person => work(person, reason.Trimmed)).ConfigureAwait(true)) return;
            }
            catch (Exception problem) when (problem is not NoConnectionException && !(problem is SiteRefusedException refusal && Needs(refusal)))
            {
                desk.Close(form);
                throw;
            }

            desk.Close(form);
        }
    }
}
