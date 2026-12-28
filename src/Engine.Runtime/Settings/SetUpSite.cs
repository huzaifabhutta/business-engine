using Engine.Contracts.Commands;
using Engine.Contracts.Security;

namespace Engine.Runtime.Settings;

/// <summary>Starts a new site. The sender becomes its first owner to sign in, on its first station. Works only once.</summary>
/// <param name="Settings">The settings, with the sender as an owner.</param>
/// <param name="OwnerPin">The sender's PIN.</param>
/// <param name="DeviceName">The name of the sending device.</param>
/// <param name="DeviceKey">The key of the sending device.</param>
/// <param name="StationCode">The sending device's part of the invoice number.</param>
public sealed record SetUpSite(
    SiteSettings Settings, SecretText OwnerPin, string DeviceName, SecretText DeviceKey, string StationCode) : ICommand<int>;
