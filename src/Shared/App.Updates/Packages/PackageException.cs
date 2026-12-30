namespace App.Updates.Packages;

/// <summary>A package is not installed. The message says why.</summary>
public sealed class PackageException : IOException
{
    /// <summary>Creates the exception.</summary>
    public PackageException()
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">Why.</param>
    public PackageException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">Why.</param>
    /// <param name="cause">What went wrong underneath.</param>
    public PackageException(string message, Exception cause)
        : base(message, cause)
    {
    }

    internal static PackageException Damaged() => new("The update is damaged.");
}
