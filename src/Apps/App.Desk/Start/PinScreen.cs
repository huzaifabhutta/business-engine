using System.Globalization;
using App.Desk.Parts;
using Engine.Contracts.Security;

namespace App.Desk.Start;

/// <summary>Someone types their PIN.</summary>
internal sealed class PinScreen(Desk desk, SiteInfo site, StaffInfo person, Func<Task> back) : DeskScreen
{
    private readonly TextPart _pin = new(desk.Words["sign-in.pin"]) { IsSecret = true, IsLeftToRight = true, Longest = 8 };
    private string? _problem;

    public override string Title => person.Name;

    public override IReadOnlyList<Fact> Facts => _problem is null ? [] : [new(string.Empty, _problem, FactKind.Warning)];

    public override IReadOnlyList<Part> Parts => [_pin];

    public override IReadOnlyList<DeskAction> Actions =>
    [
        new(desk.Words["sign-in.go"], DeskKey.Enter, SignInAsync) { IsMain = true },
        new(desk.Words["sign-in.back"], DeskKey.Escape, back),
    ];

    internal override Func<Task> Back => back;

    private async Task SignInAsync()
    {
        if (_pin.Text.Length == 0) return;
        var pin = new SecretText(_pin.Text);
        _pin.Text = string.Empty;
        var result = await desk.Client.SignInAsync(person, pin, desk.Session).ConfigureAwait(true);
        if (result.Status == SignInStatus.SignedIn)
        {
            await desk.WorkAsync(site, person).ConfigureAwait(true);
            return;
        }

        var until = result.Until is { } time ? TimeZoneInfo.ConvertTime(time, desk.Time.LocalTimeZone).ToString("h:mm tt", CultureInfo.InvariantCulture) : string.Empty;
        _problem = result.Status == SignInStatus.Locked ? desk.Words["sign-in.locked", ("time", until)] : desk.Words["sign-in.wrong"];
        Refresh();
    }
}
