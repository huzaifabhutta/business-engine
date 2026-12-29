using System.Security.Cryptography;
using Engine.Contracts.Security;

namespace App.Site.Secrets;

/// <summary>
/// The files of the data folder that hold a secret, such as the key for the cloud or one of a tax authority. On Windows they are always
/// encrypted. Elsewhere, only the person who runs the program can open them.
/// </summary>
/// <param name="protection">Encrypts them, or null if nothing on this computer can.</param>
/// <param name="mustProtect">Whether a readable file is never acceptable here.</param>
internal sealed class SecretFiles(ISecretProtection? protection, bool mustProtect)
{
    /// <summary>What an encrypted file begins with. No key does.</summary>
    private const string Mark = "protected:";

    /// <summary>Keeps a secret.</summary>
    public void Save(string file, SecretText secret)
    {
        SafeFile.Write(file, Seal(file, secret));
        CloseToOthers(file);
    }

    /// <summary>Reads a secret. A person may have put it there as it is, and then it is encrypted now.</summary>
    /// <exception cref="IOException">It cannot be read here.</exception>
    public SecretText Read(string file)
    {
        CloseToOthers(file);
        var text = File.ReadAllText(file).Trim();
        if (!text.StartsWith(Mark, StringComparison.Ordinal))
        {
            var secret = new SecretText(text);
            if (protection is not null || mustProtect) Save(file, secret);
            return secret;
        }

        try
        {
            return (protection ?? throw NoProtection(file)).Unprotect(text[Mark.Length..]);
        }
        catch (Exception problem) when (problem is CryptographicException or FormatException)
        {
            throw new IOException($"The file {file} was made on another computer, or it is damaged. Please ask support for a new key.", problem);
        }
    }

    private string Seal(string file, SecretText secret) =>
        protection is not null ? Mark + protection.Protect(secret) : mustProtect ? throw NoProtection(file) : secret.Reveal();

    private static IOException NoProtection(string file) =>
        new($"The file {file} holds a secret, and this program cannot encrypt it. On Windows, please use the Windows app.");

    /// <summary>Nobody else on this computer needs to read it. On Windows, the encryption and the rights of the folder do that.</summary>
    private static void CloseToOthers(string file)
    {
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }
}
