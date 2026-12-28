using Engine.Runtime.Online;
using Engine.Runtime.Security;

namespace Engine.Runtime.Storage;

/// <summary>What only the cloud keeps: who may sign in over the internet.</summary>
public interface IOnlineStore
{
    /// <summary>Finds the business of a sign-in name. This is the only question that is not about one business.</summary>
    /// <param name="signInName">The whole name.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Null when nobody has that name.</returns>
    Task<OnlineAddress?> FindAddressAsync(string signInName, CancellationToken cancel);

    /// <summary>Reads the account of a person.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Null when they have none.</returns>
    Task<OnlineAccount?> FindAccountAsync(Guid userId, CancellationToken cancel);

    /// <summary>Saves an account, or replaces the one that the person had.</summary>
    /// <param name="account">The account.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>When it is done.</returns>
    Task SaveAccountAsync(OnlineAccount account, CancellationToken cancel);

    /// <summary>Reads the open invitation of a person.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Null when there is none.</returns>
    Task<OnlineInvitation?> FindInvitationAsync(Guid userId, CancellationToken cancel);

    /// <summary>Saves an invitation. An earlier one of the same person stops working.</summary>
    /// <param name="invitation">The invitation.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>When it is done.</returns>
    Task SaveInvitationAsync(OnlineInvitation invitation, CancellationToken cancel);

    /// <summary>Removes the invitation of a person, because it was used.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>When it is done.</returns>
    Task RemoveInvitationAsync(Guid userId, CancellationToken cancel);

    /// <summary>Finds a sign-in that is not ended, at any site of the business.</summary>
    /// <param name="codeHash">The hash of its code.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Null when there is none.</returns>
    Task<SignInSession?> FindSessionAsync(string codeHash, CancellationToken cancel);

    /// <summary>Reads how far each site of the business is.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>One for each site that may send its records.</returns>
    Task<IReadOnlyList<SiteArrival>> ReadArrivalsAsync(CancellationToken cancel);
}
