using Engine.Runtime.Security;

namespace Engine.Runtime.Storage;

/// <summary>PINs, locks and who is signed in.</summary>
public interface IStaffStore
{
    /// <summary>Saves the hash of someone's PIN.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="pinHash">Never the PIN itself.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SavePinAsync(Guid userId, string pinHash, CancellationToken cancel);

    /// <summary>Finds the hash of someone's PIN.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The hash, or null if they have no PIN yet.</returns>
    Task<string?> FindPinAsync(Guid userId, CancellationToken cancel);

    /// <summary>Saves how often a device or person failed.</summary>
    /// <param name="signInLock">The count.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SaveLockAsync(SignInLock signInLock, CancellationToken cancel);

    /// <summary>Reads how often a device or person failed.</summary>
    /// <param name="subjectId">The device or person.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The count, which is zero at first.</returns>
    Task<SignInLock> FindLockAsync(Guid subjectId, CancellationToken cancel);

    /// <summary>Remembers that someone is signed in.</summary>
    /// <param name="session">Who, where and until when.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddSessionAsync(SignInSession session, CancellationToken cancel);

    /// <summary>Finds out who is signed in with a code.</summary>
    /// <param name="codeHash">The hash of the code.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The session, or null when it was ended or never existed.</returns>
    Task<SignInSession?> FindSessionAsync(string codeHash, CancellationToken cancel);

    /// <summary>Ends the sessions of a person.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="deviceId">Only on this device, or everywhere when null.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when nobody is signed in with those codes any more.</returns>
    Task EndSessionsAsync(Guid userId, Guid? deviceId, CancellationToken cancel);
}
