namespace Engine.Contracts.Devices;

/// <summary>Whether a device may be used.</summary>
public enum DeviceState
{
    /// <summary>It asked, and a manager has not answered yet.</summary>
    Waiting,

    /// <summary>It may be used.</summary>
    Approved,

    /// <summary>It may not be used, for example because it was lost.</summary>
    Blocked,
}
