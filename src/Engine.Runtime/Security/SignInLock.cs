namespace Engine.Runtime.Security;

/// <summary>How often a device or a person failed to sign in.</summary>
/// <param name="SubjectId">The device or person.</param>
/// <param name="Failures">Wrong PINs since the last right one or the last lock.</param>
/// <param name="LockedUntil">When it can be tried again.</param>
public sealed record SignInLock(Guid SubjectId, int Failures, DateTimeOffset? LockedUntil)
{
    private const int Limit = 5;
    private static readonly TimeSpan Duration = TimeSpan.FromMinutes(5);

    /// <summary>Counts one more wrong PIN.</summary>
    /// <param name="now">The time.</param>
    /// <returns>The new count, which locks at the limit.</returns>
    public SignInLock Fail(DateTimeOffset now) =>
        Failures + 1 >= Limit ? this with { Failures = 0, LockedUntil = now + Duration } : this with { Failures = Failures + 1 };
}
