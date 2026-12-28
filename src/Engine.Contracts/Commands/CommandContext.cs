namespace Engine.Contracts.Commands;

/// <summary>Who sent a command, from where and when.</summary>
/// <param name="CommandId">Chosen by the sender. Sending the same ID again never repeats the change.</param>
/// <param name="BusinessId">The business the command is for.</param>
/// <param name="SiteId">The site where it happens.</param>
/// <param name="DeviceId">The approved device that sent it.</param>
/// <param name="UserId">The person who is signed in.</param>
/// <param name="OccurredAt">The time on the device.</param>
public sealed record CommandContext(
    Guid CommandId, Guid BusinessId, Guid SiteId, Guid DeviceId, Guid UserId, DateTimeOffset OccurredAt);
