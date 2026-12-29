namespace App.Desk.Control;

/// <summary>The part of Windows that runs the system also when nobody opened the app.</summary>
public interface ISiteService
{
    /// <summary>What it does now, or null if it is not installed on this computer.</summary>
    /// <returns>The state.</returns>
    SiteState? Read();

    /// <summary>Starts it and waits until it runs.</summary>
    /// <exception cref="IOException">Windows did not start it.</exception>
    void TurnOn();

    /// <summary>Stops it and waits until it has ended.</summary>
    /// <exception cref="IOException">Windows did not stop it.</exception>
    void TurnOff();
}
