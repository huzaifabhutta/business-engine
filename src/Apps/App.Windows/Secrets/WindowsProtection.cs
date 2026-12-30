using System.IO;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using App.Site.Secrets;
using Engine.Contracts.Security;

namespace App.Windows.Secrets;

/// <summary>
/// Encrypts with the protection that is part of Windows. The key belongs to the computer and not to a person, because the program
/// can run as a service, and because a new Windows password must not cost the shop its keys.
/// </summary>
public sealed class WindowsProtection : ISecretProtection
{
    /// <summary>Another program that asks Windows by accident does not get our secrets.</summary>
    private static readonly byte[] Purpose = Encoding.UTF8.GetBytes("BusinessEngine.Secrets.1");

    /// <inheritdoc/>
    public string Protect(SecretText secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(secret.Reveal()), Purpose, DataProtectionScope.LocalMachine));
    }

    /// <inheritdoc/>
    public SecretText Unprotect(string stored) =>
        new(Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(stored), Purpose, DataProtectionScope.LocalMachine)));

    /// <inheritdoc/>
    public void CloseFolder(string folder)
    {
        var place = new DirectoryInfo(folder);

        // Never a whole disk.
        if (place.Parent is null || place.GetAccessControl().AreAccessRulesProtected) return;

        // Without this, everyone who uses the computer could copy the records.
        var rights = new DirectorySecurity();
        rights.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        using var person = WindowsIdentity.GetCurrent();
        foreach (var who in new[] { person.User!, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null) })
            rights.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        place.SetAccessControl(rights);
    }
}
