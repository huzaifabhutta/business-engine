using App.Desk.Control;

namespace App.Desk.Tests;

/// <summary>Stands for the service of Windows. Without a state, it is not installed.</summary>
internal sealed class FakeService : ISiteService
{
    public SiteState? State { get; set; }

    /// <summary>What Windows says instead of doing it.</summary>
    public string? Refusal { get; set; }

    /// <summary>Runs when it is switched on or off, for example to start a real site.</summary>
    public Action<bool> Switched { get; init; } = _ => { };

    /// <summary>Runs before the state is told, for example to take a long time.</summary>
    public Action Reading { get; set; } = () => { };

    public SiteState? Read()
    {
        Reading();
        return State;
    }

    public void TurnOn() => Switch(SiteState.Running);

    public void TurnOff() => Switch(SiteState.Stopped);

    private void Switch(SiteState state)
    {
        if (State is null) return;
        if (Refusal is { } refusal) throw new IOException(refusal);
        Switched(state == SiteState.Running);
        State = state;
    }
}
