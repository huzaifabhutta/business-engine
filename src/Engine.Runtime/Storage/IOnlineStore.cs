using Engine.Core.Licences;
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

    /// <summary>Finds the business of a code that an owner read out. Like a sign-in name, it is looked for in all businesses.</summary>
    /// <param name="codeHash">The hash of the code.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Null when nobody gave out this code.</returns>
    Task<OnlineAddress?> FindPermissionAddressAsync(string codeHash, CancellationToken cancel);

    /// <summary>Reads the permission that is valid now.</summary>
    /// <param name="now">The time.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Null when there is none.</returns>
    Task<SupportConsent?> FindPermissionAsync(DateTimeOffset now, CancellationToken cancel);

    /// <summary>Saves a new permission.</summary>
    /// <param name="permission">The permission.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>When it is done.</returns>
    Task AddPermissionAsync(SupportConsent permission, CancellationToken cancel);

    /// <summary>Ends all permissions of the business.</summary>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>When it is done.</returns>
    Task EndPermissionsAsync(CancellationToken cancel);

    /// <summary>Records a visit.</summary>
    /// <param name="visitId">Its ID.</param>
    /// <param name="permissionId">The permission that it stands on.</param>
    /// <param name="codeHash">The hash of the code that the visitor uses from now on.</param>
    /// <param name="visit">Who, why and when.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>When it is done.</returns>
    Task AddVisitAsync(Guid visitId, Guid permissionId, string codeHash, SupportVisit visit, CancellationToken cancel);

    /// <summary>Finds a visit whose permission is still valid.</summary>
    /// <param name="codeHash">The hash of the visitor's code.</param>
    /// <param name="now">The time.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Null when there is none.</returns>
    Task<OnlinePerson?> FindVisitorAsync(string codeHash, DateTimeOffset now, CancellationToken cancel);

    /// <summary>Reads the last visits.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Up to 50, the newest first.</returns>
    Task<IReadOnlyList<SupportVisit>> ReadVisitsAsync(CancellationToken cancel);

    /// <summary>What was agreed about the licence of the site.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Null when nothing was noted yet.</returns>
    Task<LicenceTerms?> FindLicenceTermsAsync(CancellationToken cancel);

    /// <summary>Notes what was agreed. The last licence that was given stays as it is.</summary>
    /// <param name="terms">What was agreed.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>When it is done.</returns>
    Task SaveLicenceTermsAsync(LicenceTerms terms, CancellationToken cancel);

    /// <summary>Finds the site that a code connects a computer to, in any business.</summary>
    /// <param name="codeHash">The hash of the code.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Null when no site has this code.</returns>
    Task<OnlineAddress?> FindConnectionAddressAsync(string codeHash, CancellationToken cancel);

    /// <summary>Reads the newest code for the computer of the site, also an old or a used one.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Null when nobody asked for one yet.</returns>
    Task<KeptConnectionCode?> FindConnectionCodeAsync(CancellationToken cancel);

    /// <summary>Saves the code in the place of the one before.</summary>
    /// <param name="code">The code.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>When it is done.</returns>
    Task SaveConnectionCodeAsync(KeptConnectionCode code, CancellationToken cancel);

    /// <summary>From now on, the records of the site come from the computer with this key.</summary>
    /// <param name="keyHash">The hash of its key.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>When it is done.</returns>
    Task ConnectSiteAsync(string keyHash, CancellationToken cancel);

    /// <summary>Refuses unless the cloud has all records of the site, so that another computer can go on from here.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>When it was checked.</returns>
    Task CheckReplaceableAsync(CancellationToken cancel);

    /// <summary>From now on, the computer with this key takes the place of the one before. That one is refused.</summary>
    /// <param name="keyHash">The hash of the new key.</param>
    /// <param name="cancel">Stops saving.</param>
    /// <returns>When it is done.</returns>
    Task ReplaceComputerAsync(string keyHash, CancellationToken cancel);

    /// <summary>Whether a computer is connected to the site.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>True also before it sent something.</returns>
    Task<bool> IsConnectedAsync(CancellationToken cancel);

    /// <summary>Whether a computer of the site ever sent records.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>False as long as the site is only testing.</returns>
    Task<bool> HasRecordsAsync(CancellationToken cancel);
}
