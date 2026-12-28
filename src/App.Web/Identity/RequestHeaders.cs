namespace App.Web.Identity;

/// <summary>The names of the headers that say who sends a request.</summary>
public static class RequestHeaders
{
    /// <summary>The business.</summary>
    public const string BusinessId = "X-Business-Id";

    /// <summary>The site.</summary>
    public const string SiteId = "X-Site-Id";

    /// <summary>The device.</summary>
    public const string DeviceId = "X-Device-Id";

    /// <summary>The secret key of the device.</summary>
    public const string DeviceKey = "X-Device-Key";

    /// <summary>The code that the device got when the person signed in.</summary>
    public const string SignInCode = "X-Sign-In-Code";

    /// <summary>The person, only while signing in or setting up the site.</summary>
    public const string UserId = "X-User-Id";

    /// <summary>A new ID for each command. Send the same one again if no answer came.</summary>
    public const string CommandId = "X-Command-Id";
}
