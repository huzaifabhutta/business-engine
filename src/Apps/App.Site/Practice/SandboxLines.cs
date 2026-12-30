namespace App.Site.Practice;

/// <summary>What the real server and the program of the sandbox say to each other, one line each.</summary>
internal static class SandboxLines
{
    /// <summary>The option that starts the program as the sandbox beside a real one. The port of the real one follows.</summary>
    public const string Beside = "--beside";

    /// <summary>The sandbox is ready. Its address follows.</summary>
    public const string Ready = "ready ";

    /// <summary>The sandbox is about to be turned off, so everyone in it should go.</summary>
    public const string Closing = "closing";

    /// <summary>Other devices may connect at these addresses of the computer. There may be none.</summary>
    public const string Networks = "networks ";

    /// <summary>The first addresses are open.</summary>
    public const string Opened = "opened";

    /// <summary>A manager allowed printing.</summary>
    public const string Print = "print";

    /// <summary>Nothing is printed.</summary>
    public const string PrintNothing = "print-nothing";
}
