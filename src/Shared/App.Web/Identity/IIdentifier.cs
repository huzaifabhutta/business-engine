using App.Web.Operations;
using Engine.Contracts.Commands;
using Microsoft.AspNetCore.Http;

namespace App.Web.Identity;

/// <summary>Finds out who sends a request. Nothing that a request only claims reaches the engine.</summary>
public interface IIdentifier
{
    /// <summary>Checks the proofs of a request.</summary>
    /// <param name="http">The request.</param>
    /// <param name="proof">What is needed.</param>
    /// <param name="commandId">The ID of the command, or an empty one for a query.</param>
    /// <returns>Who sends it, and from where.</returns>
    Task<CommandContext> IdentifyAsync(HttpContext http, ProofNeeded proof, Guid commandId);
}
