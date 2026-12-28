using App.Web.Identity;
using App.Web.Operations;
using Engine.Contracts.Commands;

namespace App.Web;

/// <summary>What is different when owners reach the API over the internet.</summary>
/// <param name="Identifier">Checks who they are.</param>
/// <param name="CreateDoors">Makes what exists only there, such as signing in with a password.</param>
public sealed record OnlineAccess(IIdentifier Identifier, Func<IEngine, IReadOnlyList<Operation>> CreateDoors);
