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
        var needsPin = !IsManager(person);
        var reason = new TextPart(desk.Words[$"{words}-why"], givenReason);

        // Managers first, because they are in the building more often than the owner.
        var who = new ListPart(desk.Words["role.Manager"]) { Shape = ListShape.Tabs };
        var pin = new TextPart(desk.Words["sign-in.pin"]) { IsSecret = true, IsLeftToRight = true, Longest = 8 };
        if (needsPin) who.Fill(staff.Where(IsManager).OrderBy(m => m.Role == StaffRole.Owner).Select(m => new Row(m.Name) { Subject = m }));

        Part[] parts = needsPin ? [reason, who, pin] : [reason];
        var form = new DeskForm(desk.Words[words], parts);
        form.Say(new Fact(string.Empty, desk.Words[$"{words}-explain"]));
        form.Do = [new(desk.Words[$"{words}-go"], DeskKey.Enter, GoAsync, () => reason.Trimmed.Length > 0 && (!needsPin || pin.Text.Length > 0)) { IsMain = true, IsDanger = IsDanger }];
        foreach (var field in parts.OfType<TextPart>()) field.Typed = form.Update;
        desk.Open(form);

        async Task GoAsync()
        {
            try
            {
                if (needsPin && !await HelpAsync().ConfigureAwait(true)) return;
                if (!needsPin) await work(null, reason.Trimmed).ConfigureAwait(true);
            }
            catch (Exception problem) when (problem is not NoConnectionException && !(problem is SiteRefusedException refusal && Needs(refusal)))
            {
                desk.Close(form);
                throw;
            }

            desk.Close(form);
        }

        async Task<bool> HelpAsync()
        {
            var secret = new SecretText(pin.Text);
            pin.Text = string.Empty;
            var result = await desk.Client.WithHelpOfAsync((StaffInfo)who.Chosen!.Subject!, secret, helper => work(helper, reason.Trimmed), desk.Session).ConfigureAwait(true);
            if (result.Status == SignInStatus.SignedIn) return true;
            form.Activate(pin);
            desk.Say(desk.Words[result.Status == SignInStatus.Locked ? "approval-locked" : "sign-in.wrong"], isBad: true);
            return false;
        }
    }
}
