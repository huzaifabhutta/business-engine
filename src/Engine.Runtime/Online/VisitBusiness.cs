using Engine.Contracts.Commands;
using Engine.Contracts.Security;

namespace Engine.Runtime.Online;

/// <summary>Someone of support opens a business with the code of its owner. Who they are was checked before.</summary>
/// <param name="Code">What the owner read out.</param>
/// <param name="Visitor">The name of the member of support.</param>
/// <param name="Reason">Why. The owner reads it.</param>
public sealed record VisitBusiness(SecretText Code, string Visitor, string Reason) : ICommand<SignInResult>;
