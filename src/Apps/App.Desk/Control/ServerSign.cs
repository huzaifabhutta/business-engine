using App.Desk.Connection;
using App.Desk.Words;
using App.Site.Health;

namespace App.Desk.Control;

/// <summary>How the server is, for the sign beside the clock. It knows that also while the window is hidden and nobody is signed in.</summary>
public sealed class ServerSign : Observable
{
    private readonly DeskWords _words;
    private readonly ISiteControl _control;
    private IReadOnlyList<PartState> _parts = [];

    internal ServerSign(DeskWords words, ISiteControl control) => (_words, _control) = (words, control);

    /// <summary>The state in one glance.</summary>
    public SignLevel Level => _parts.Count == 0 ? SignLevel.Unknown
        : _parts[0].Code == "stopped" ? SignLevel.Stopped
        : _parts.Any(p => p.Level is PartLevel.Problem or PartLevel.Warning) ? SignLevel.Attention : SignLevel.Good;

    /// <summary>The state in words.</summary>
    public string Text => _parts.Count == 0 ? _words["desk.state.Changing"] : PartRows.Sum(_words, _parts).Value;

    /// <summary>Whether the server can be restarted from here.</summary>
    public bool MayRestart { get; private set; }

    /// <summary>Opens the window.</summary>
    public string OpenLabel => _words["desk.open"];

    /// <summary>Shows how another device connects.</summary>
    public string CodeLabel => _words["desk.show-code"];

    /// <summary>Asks whether to restart the server.</summary>
    public string RestartLabel => _words["desk.control.restart"];

    /// <summary>Looks again.</summary>
    internal async Task ReadAsync(DeskClient client, CancellationToken cancel)
    {
        var state = await _control.ReadAsync(cancel).ConfigureAwait(true);
        IReadOnlyList<PartState> parts = state == SiteState.Stopped ? PartRows.Stopped : [];
        if (state is SiteState.Running or SiteState.RunningElsewhere)
        {
            try
            {
                parts = await client.ReadPartsAsync(cancel).ConfigureAwait(true);
            }
            catch (Exception problem) when (problem is NoConnectionException or SiteRefusedException)
            {
                parts = PartRows.Silent;
            }
        }

        (_parts, MayRestart) = (parts, state == SiteState.Running);
        Changed();
    }
}
