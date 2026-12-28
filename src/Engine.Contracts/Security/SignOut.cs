using Engine.Contracts.Commands;

namespace Engine.Contracts.Security;

/// <summary>Signs out the person who is named as the sender, on this device.</summary>
public sealed record SignOut : ICommand<bool>;
