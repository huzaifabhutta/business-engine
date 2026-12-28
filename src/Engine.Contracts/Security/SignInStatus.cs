namespace Engine.Contracts.Security;

/// <summary>Whether someone could sign in.</summary>
public enum SignInStatus
{
    /// <summary>They are signed in.</summary>
    SignedIn,

    /// <summary>The PIN was wrong, or they have none yet.</summary>
    WrongPin,

    /// <summary>There were too many wrong PINs. Even the right one has to wait.</summary>
    Locked,
}
