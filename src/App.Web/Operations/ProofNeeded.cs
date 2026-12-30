namespace App.Web.Operations;

/// <summary>What a request must prove before the engine sees it.</summary>
public enum ProofNeeded
{
    /// <summary>The key of an approved device, and the code of a person who is signed in on it. A display needs no person. Everything needs this unless it is named elsewhere.</summary>
    Person,

    /// <summary>The key of an approved device. The PIN proves who the person is.</summary>
    Device,

    /// <summary>It must come from the computer that the engine runs on.</summary>
    ThisComputer,

    /// <summary>Nothing, so the number of requests is limited.</summary>
    Nothing,

    /// <summary>The key of the device. Nobody is signed in, and nobody is named.</summary>
    DeviceAlone,
}
