using System.Security.Cryptography;
using App.Site.Secrets;
using Engine.Contracts.Security;

namespace App.Desk.Connection;

/// <summary>Remembers things in files, which are encrypted if this computer can do that.</summary>
public sealed class FileDeskStore : IDeskStore
{
    private readonly string _folder;
    private readonly SecretFiles _files;

    /// <param name="folder">Where the files are. It belongs to one person of this computer.</param>
    /// <param name="protection">Encrypts them, or null if nothing can.</param>
    public FileDeskStore(string folder, ISecretProtection? protection)
    {
        Directory.CreateDirectory(folder);
        protection?.CloseFolder(folder);
        (_folder, _files) = (folder, new SecretFiles(protection, OperatingSystem.IsWindows()));
    }

    /// <inheritdoc/>
    public string? Read(string name)
    {
        var file = FileOf(name);
        if (!File.Exists(file)) return null;
        try
        {
            return _files.Read(file).Reveal();
        }
        catch (IOException problem) when (problem.InnerException is CryptographicException or FormatException)
        {
            // Somebody copied it from another computer. This one has to be approved by itself.
            return null;
        }
    }

    /// <inheritdoc/>
    public void Write(string name, string text) => _files.Save(FileOf(name), new SecretText(text));

    private string FileOf(string name) => Path.Combine(_folder, $"{name}.txt");
}
