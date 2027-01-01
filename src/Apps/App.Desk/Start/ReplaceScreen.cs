using System.Globalization;
using App.Desk.Connection;
using App.Desk.Parts;
using App.Site.Registration;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Security;

namespace App.Desk.Start;

/// <summary>
/// This computer takes the place of another one. The owner chooses a new PIN, because none ever leaves a computer, and then all records come from the
/// online copy.
/// </summary>
/// <param name="desk">The app.</param>
/// <param name="state">How far it is.</param>
/// <param name="begin">Looks for the site again.</param>
internal sealed class ReplaceScreen(Desk desk, TakeoverState state, Action begin) : DeskScreen
{
    private readonly TextPart _pin = Secret(desk.Words["sign-in.pin"]);
    private readonly TextPart _repeated = Secret(desk.Words["desk.set-up.pin-again"]);
    private TakeoverState _state = state;
    private bool _isOpen = true;
    private SecretText? _chosen;

    /// <summary>The name of the branch, if it is known.</summary>
    public string? Branch { get; init; }

    /// <summary>
    /// Where Escape leads on a computer that gets its own records back. Null on a new one, which takes the place of another and has nothing to go back to.
    /// </summary>
    public Func<Task>? Leave { get; init; }

    public override string Title => desk.Words[!IsWaiting ? "desk.replace.running" : Leave is null ? "desk.replace.title" : "desk.replace.back"];

    public override IReadOnlyList<Fact> Facts => IsWaiting
        ?
        [
            .. Branch is null ? Array.Empty<Fact>() : [new Fact(string.Empty, Branch, FactKind.Figure)],
            new(string.Empty, desk.Words[Leave is null ? "desk.replace.explain" : "desk.replace.back-explain"]),
            new(string.Empty, desk.Words["desk.set-up.pin-explain"], FactKind.Hint),
            .. _state.Problem is null ? Array.Empty<Fact>() : [new Fact(string.Empty, desk.Words["desk.replace.stopped", ("reason", _state.Problem)], FactKind.Warning)],
        ]
        :
        [
            new(desk.Words["desk.replace.records"], _state.Records.ToString("N0", CultureInfo.InvariantCulture), FactKind.Figure),
            new(string.Empty, desk.Words[Leave is null ? "desk.replace.keep-on" : "desk.replace.back-on"]),
        ];

    public override IReadOnlyList<Part> Parts => IsWaiting ? [_pin, _repeated] : [];

    public override IReadOnlyList<DeskAction> Actions => IsWaiting
        ?
        [
            new(desk.Words["desk.replace.go"], DeskKey.Enter, StartAsync, () => _pin.Text.Length > 0) { IsMain = true },
            Leave is null ? new(desk.Words["language"], DeskKey.F12, desk.SwitchLanguageAsync) : new(desk.Words["sign-in.back"], DeskKey.Escape, Leave),
        ]
        : [];

    internal override Func<Task>? Back => IsWaiting ? Leave : null;

    private bool IsWaiting => _state.Step is TakeoverStep.WaitsForPin or TakeoverStep.None;

    internal override Task OpenAsync()
    {
        foreach (var field in new[] { _pin, _repeated }) field.Typed = Refresh;
        if (!IsWaiting) desk.Follow(WatchAsync(desk.Session));
        return Task.CompletedTask;
    }

    internal override void Close() => _isOpen = false;

    private static TextPart Secret(string label) => new(label) { Longest = 8, IsSecret = true, IsLeftToRight = true };

    private async Task StartAsync()
    {
        try
        {
            PinHasher.CheckPin(new SecretText(_pin.Text));
        }
        catch (RefusedException refusal)
        {
            desk.Say(desk.Words.Explain(refusal.Code, refusal.Message), isBad: true);
            return;
        }

        // Enter goes on from the first field to the second one.
        if (Active == _pin && _repeated.Text.Length == 0)
        {
            Activate(_repeated);
            return;
        }

        if (_repeated.Text != _pin.Text)
        {
            (_pin.Text, _repeated.Text) = (string.Empty, string.Empty);
            Activate(_pin);
            desk.Say(desk.Words["desk.set-up.pin-different"], isBad: true);
            return;
        }

        var pin = new SecretText(_pin.Text);
        Show(await desk.Client.FetchRecordsAsync(_state.BusinessId!.Value, _state.SiteId!.Value, pin, desk.Session).ConfigureAwait(true));
        _chosen = pin;
        (_pin.Text, _repeated.Text) = (string.Empty, string.Empty);
        desk.Follow(WatchAsync(desk.Session));
    }

    private void Show(TakeoverState now)
    {
        _state = now;
        Refresh();
    }

    /// <summary>Looks how far it is. When all records are here, the site starts again, and does not answer for a moment.</summary>
    private async Task WatchAsync(CancellationToken cancel)
    {
        while (_isOpen && !cancel.IsCancellationRequested)
        {
            await Task.Delay(desk.Times.Look, cancel).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
            try
            {
                var now = await desk.Client.FindTakeoverAsync(cancel).ConfigureAwait(true);
                if (!_isOpen) return;

                // Either the site started again with all records, or the key is no longer good. Then the next one is typed at the beginning.
                if (now.Step == TakeoverStep.None)
                {
                    if (now.Problem is not null) desk.Say(now.Problem, isBad: true);

                    // The backups of this computer have another recovery key than those of the one before it.
                    if (now.Problem is null && Leave is null && _chosen is { } pin) await RecoveryKeyPage.ShowAsync(desk, pin, begin).ConfigureAwait(true);
                    else begin();
                    return;
                }

                Show(now);
                if (IsWaiting) return;
            }
            catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException or OperationCanceledException)
            {
                // It looks again soon.
            }
        }
    }
}
