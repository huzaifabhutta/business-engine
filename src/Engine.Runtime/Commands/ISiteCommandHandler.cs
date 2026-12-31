using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Commands;

/// <summary>Carries out a command of someone who works at the site, after the engine checked their permission.</summary>
public interface ISiteCommandHandler : ICommandHandler
{
    /// <summary>What the sender must be allowed to do.</summary>
    string Permission { get; }

    /// <summary>Another permission that is enough as well, or null.</summary>
    string? OtherPermission { get; }

    /// <summary>
    /// Whether it writes an event, from which screens and the cloud learn about the change. Only what concerns nobody else has none,
    /// such as signing in. It is still in the audit log.
    /// </summary>
    bool HasEvent { get; }

    /// <summary>Whether it only changes settings. While the cloud manages these, it is sent there and not at the site.</summary>
    bool ChangesSettings { get; }

    /// <summary>Carries out a command inside a transaction.</summary>
    /// <param name="command">The command.</param>
    /// <param name="moment">The checked device and person, the time and the settings.</param>
    /// <param name="transaction">Everything it saves goes through this.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The result.</returns>
    Task<object> HandleAsync(object command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel);
}
