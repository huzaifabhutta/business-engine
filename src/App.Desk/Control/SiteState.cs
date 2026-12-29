namespace App.Desk.Control;

/// <summary>What the system of this computer does.</summary>
public enum SiteState
{
    /// <summary>It does not run, so nobody can work.</summary>
    Stopped,

    /// <summary>It starts or stops just now.</summary>
    Changing,

    /// <summary>It runs, and this app can stop it.</summary>
    Running,

    /// <summary>It runs, but somebody started it in another way, for example by typing a command.</summary>
    RunningElsewhere,
}
