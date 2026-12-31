using App.Desk.Connection;
using App.Desk.Parts;
using Engine.Contracts.Security;

namespace App.Desk.Dialogs;

/// <summary>
/// Somebody with more rights types their PIN at the computer of the person who asks. They are signed in for this one change and never see
/// another page.
/// </summary>
internal sealed class Helper
{
    private readonly Desk _desk;
    private readonly ListPart _who;
    private readonly TextPart _pin;

    /// <summary>Prepares the fields.</summary>
    /// <param name="desk">The app.</param>
    /// <param name="staff">Who works here.</param>
    /// <param name="person">Who asks, or null if nobody is signed in.</param>
    /// <param name="may">Whether somebody may do it.</param>
    public Helper(Desk desk, IEnumerable<StaffInfo> staff, StaffInfo? person, Func<StaffInfo, bool> may)
    {
        _desk = desk;
        IsNeeded = person is null || !may(person);
        _who = new ListPart(desk.Words["column.Approver"]) { Shape = ListShape.Tabs };
        _pin = new TextPart(desk.Words["sign-in.pin"]) { IsSecret = true, IsLeftToRight = true, Longest = 8 };

        // Managers first, and owners last, because they are not always in the building.
        _who.Fill(staff.Where(may).OrderBy(s => s.Role != StaffRole.Manager).ThenBy(s => s.Role).Select(s => new Row(s.Name) { Subject = s }));
        Parts = IsNeeded ? [_who, _pin] : [];
    }

    /// <summary>Whether the person cannot do it alone.</summary>
    public bool IsNeeded { get; }

    /// <summary>The fields to show, or none.</summary>
    public IReadOnlyList<Part> Parts { get; }

    /// <summary>Whether everything was typed.</summary>
    public bool IsReady => !IsNeeded || (_pin.Text.Length > 0 && _who.Chosen is not null);

    /// <summary>Does the change.</summary>
    /// <param name="form">Where the fields are.</param>
    /// <param name="work">Sends the change with the rights of the helper, or null for the person themselves.</param>
    /// <returns>False if the PIN was wrong. Then it was said already, and nothing happened.</returns>
    public async Task<bool> DoAsync(DeskForm form, Func<DeskPerson?, Task> work)
    {
        if (!IsNeeded)
        {
            await work(null).ConfigureAwait(true);
            return true;
        }

        var secret = new SecretText(_pin.Text);
        _pin.Text = string.Empty;
        var result = await _desk.Client.WithHelpOfAsync((StaffInfo)_who.Chosen!.Subject!, secret, work, _desk.Session).ConfigureAwait(true);
        if (result.Status == SignInStatus.SignedIn) return true;
        form.Activate(_pin);
        _desk.Say(_desk.Words[result.Status == SignInStatus.Locked ? "approval-locked" : "sign-in.wrong"], isBad: true);
        return false;
    }
}
