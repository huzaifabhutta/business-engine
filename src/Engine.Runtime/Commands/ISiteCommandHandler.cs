using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Commands;

/// <summary>Carries out a command of someone who works at the site, after the engine checked their permission.</summary>
public interface ISiteCommandHandler : ICommandHandler
{
    /// <summary>What the sender must be allowed to do.</summary>
    string Permission { get; }

    /// <summary>Carries out a command inside a transaction.</summary>
    /// <param name="command">The command.</param>
    /// <param name="moment">The checked device and person, the time and the settings.</param>
    /// <param name="transaction">Everything it saves goes through this.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The result.</returns>
    Task<object> HandleAsync(object command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel);
}
