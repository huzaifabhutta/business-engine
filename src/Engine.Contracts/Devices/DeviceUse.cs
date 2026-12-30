namespace Engine.Contracts.Devices;

/// <summary>What a device is for.</summary>
public enum DeviceUse
{
    /// <summary>People sign in on it.</summary>
    Staff,

    /// <summary>It hangs where work is prepared and shows what to do. Nobody signs in, and it can do nothing else.</summary>
    Display,
}
