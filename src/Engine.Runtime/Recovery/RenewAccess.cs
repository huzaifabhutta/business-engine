using Engine.Contracts.Commands;
using Engine.Contracts.Security;

namespace Engine.Runtime.Recovery;

/// <summary>
/// Lets an owner in again at a counter, because PINs and the keys of browsers never leave a computer. Only the program itself sends it, for someone
/// who sits at the computer with the records.
/// </summary>
/// <param name="StationCode">The counter, or null for the first one.</param>
/// <param name="DeviceKey">The new key of its browser. The old one stops working.</param>
/// <param name="OwnerPin">The new PIN of the owner, or null if the one in the records was checked just now and stays.</param>
public sealed record RenewAccess(string? StationCode, SecretText DeviceKey, SecretText? OwnerPin) : ICommand<RenewedAccess>;

/// <summary>Who can sign in where now.</summary>
/// <param name="DeviceId">The counter.</param>
/// <param name="StationCode">Its code.</param>
/// <param name="OwnerName">The owner with the new PIN.</param>
public sealed record RenewedAccess(Guid DeviceId, string StationCode, string OwnerName);
