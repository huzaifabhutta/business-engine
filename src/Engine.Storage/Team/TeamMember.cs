namespace Engine.Storage.Team;

/// <summary>Somebody of our own team, who sells or supports the program.</summary>
/// <param name="MemberId">The ID.</param>
/// <param name="Name">What they are called.</param>
/// <param name="SignInName">What they type to sign in, in small letters.</param>
/// <param name="Role">What they may do.</param>
/// <param name="SealedSecret">The secret of their authenticator app, encrypted.</param>
public sealed record TeamMember(Guid MemberId, string Name, string SignInName, TeamRole Role, string SealedSecret)
{
    /// <summary>The hash of the password, or null before they joined.</summary>
    public string? PasswordHash { get; init; }

    /// <summary>The last code of the authenticator app that was used. It never works again.</summary>
    public long LastStep { get; init; }

    /// <summary>The hash of the code in the link that lets them join, or null when it was used.</summary>
    public string? InvitationHash { get; init; }

    /// <summary>Until when the link works.</summary>
    public DateTimeOffset? InvitationEndsAt { get; init; }

    /// <summary>How often the password was wrong since the last sign-in.</summary>
    public int WrongCount { get; init; }

    /// <summary>Until when nobody can sign in with this name, after too many wrong passwords.</summary>
    public DateTimeOffset? LockedUntil { get; init; }

    /// <summary>Whether they left the team. What they did stays in the list.</summary>
    public bool IsRemoved { get; init; }
}
