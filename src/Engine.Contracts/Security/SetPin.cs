using Engine.Contracts.Commands;

namespace Engine.Contracts.Security;

/// <summary>Gives someone a new PIN, and signs them out everywhere. Everyone can change their own, and an owner can change all.</summary>
/// <param name="UserId">The person.</param>
/// <param name="Pin">4 to 8 digits.</param>
public sealed record SetPin(Guid UserId, SecretText Pin) : ICommand<bool>;
