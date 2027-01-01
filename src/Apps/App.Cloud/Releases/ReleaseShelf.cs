using System.Security.Cryptography;
using System.Text.Json;
using App.Updates;
using App.Updates.Packages;

namespace App.Cloud.Releases;

/// <summary>
/// The folder with the versions of the site program. A version is first offered to a few sites, and later to all.
/// The cloud cannot sign, so whoever breaks into it still cannot install anything at a customer.
/// </summary>
/// <param name="folder">The folder.</param>
public sealed class ReleaseShelf(string folder)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private string ListFile => Path.Combine(folder, "offers.json");

    /// <summary>Puts a package on the shelf. Nobody gets it before it is offered.</summary>
    /// <param name="file">The file with the program. What was signed is beside it.</param>
    /// <returns>What the package says about itself.</returns>
    /// <exception cref="IOException">It is damaged, or another one with the same version is there.</exception>
    public PackageInfo Add(string file)
    {
        var text = File.ReadAllText(Path.ChangeExtension(file, ".json"));
        var info = SignedPackage.Parse(text).ReadUnchecked();
        using (var stream = File.OpenRead(file))
        {
            if (Convert.ToHexString(SHA256.HashData(stream)) != info.Sha256) throw new PackageException($"{file} is not the file that was signed.");
        }

        Directory.CreateDirectory(folder);
        var signed = SignedFile(info.Program, info.Version, info.Kind);
        if (File.Exists(signed) && File.ReadAllText(signed) != text) throw new IOException($"Another package of version {info.Version} is there already. A changed program needs a new version.");
        File.Copy(file, Path.Combine(folder, info.FileName()), overwrite: true);
        File.WriteAllText(signed, text);
        return info;
    }

    /// <summary>Offers a version.</summary>
    /// <param name="release">The version, with the name of its program in front if it is not the first one.</param>
    /// <param name="site">The site that may get it, or null for all sites.</param>
    /// <exception cref="IOException">The version is not on the shelf.</exception>
    public void Offer(string release, Guid? site)
    {
        if (!Directory.Exists(folder) || Directory.GetFiles(folder, $"{NameOf(release)}-*.json").Length == 0) throw new IOException($"{release} is not here. Add it with --release first.");
        Change(offers =>
        {
            var before = offers.GetValueOrDefault(release) ?? new Offer(false, []);
            offers[release] = site is { } one ? before with { Sites = [.. before.Sites.Append(one).Distinct()] } : before with { ToEveryone = true };
        });
    }

    /// <summary>Takes a version back. Sites that did not install it yet will not. Those that use it already go on with it.</summary>
    /// <param name="release">The version, with the name of its program in front if it is not the first one.</param>
    /// <returns>False if it was not offered.</returns>
    public bool Withdraw(string release)
    {
        var wasOffered = false;
        Change(offers => wasOffered = offers.Remove(release));
        return wasOffered;
    }

    /// <summary>What lies on the shelf, and who may get it.</summary>
    /// <returns>Each version once, although it can have a package for each kind of computer.</returns>
    internal IReadOnlyList<(PackageInfo Info, Offer Offer)> List()
    {
        if (!Directory.Exists(folder)) return [];
        var offers = Read().Offers;
        return
        [
            .. Directory.GetFiles(folder, "*.json").Where(f => f != ListFile).Select(f => SignedPackage.Parse(File.ReadAllText(f)).ReadUnchecked())
                .GroupBy(i => (i.Program, i.Version)).Select(g => (g.First(), offers.FirstOrDefault(o => NameOf(o.Key) == $"{g.Key.Program}-{g.Key.Version}").Value ?? new Offer(false, [])))
                .OrderByDescending(r => Version.Parse(r.Item1.Version)).ThenBy(r => r.Item1.Program, StringComparer.Ordinal),
        ];
    }

    /// <summary>Finds the newest version that a site may get.</summary>
    /// <param name="site">The site.</param>
    /// <param name="program">The name of the program that asks (<see cref="ThisProgram.Name"/>).</param>
    /// <param name="kind">The kind of its computer.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The text that was signed, or null if there is none.</returns>
    internal async Task<string?> FindAsync(Guid site, string program, string kind, CancellationToken cancel)
    {
        if (kind is not ("x64" or "arm64")) return null;
        var newest = Read().Offers.Where(o => o.Value.Includes(site)).Select(o => o.Key).Where(r => NameOf(r).StartsWith($"{program}-", StringComparison.Ordinal))
            .Select(r => NameOf(r)[(program.Length + 1)..]).Where(v => File.Exists(SignedFile(program, v, kind))).MaxBy(Version.Parse);
        return newest is null ? null : await File.ReadAllTextAsync(SignedFile(program, newest, kind), cancel).ConfigureAwait(false);
    }

    /// <summary>The file with the program that a site may get now.</summary>
    /// <param name="site">The site.</param>
    /// <param name="program">The name of the program that asks (<see cref="ThisProgram.Name"/>).</param>
    /// <param name="kind">The kind of its computer.</param>
    /// <param name="version">The version that it asks for.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The file, or null if this version is not the one that is offered.</returns>
    internal async Task<string?> FindFileAsync(Guid site, string program, string kind, string version, CancellationToken cancel) =>
        await FindAsync(site, program, kind, cancel).ConfigureAwait(false) is { } signed && SignedPackage.Parse(signed).ReadUnchecked() is var info && info.Version == version ? Path.Combine(folder, info.FileName()) : null;

    /// <summary>"1.2.0" is that version of the first program. The others are named in front, such as "Other-1.2.0".</summary>
    private static string NameOf(string release) => release.Contains('-', StringComparison.Ordinal) ? release : $"{ThisProgram.First}-{release}";

    private string SignedFile(string program, string version, string kind) => Path.Combine(folder, $"{program}-{version}-{kind}.json");

    private ReleaseList Read() => File.Exists(ListFile) ? JsonSerializer.Deserialize<ReleaseList>(File.ReadAllText(ListFile), Json)! : ReleaseList.Empty;

    private void Change(Action<Dictionary<string, Offer>> change)
    {
        var offers = new Dictionary<string, Offer>(Read().Offers);
        change(offers);
        Directory.CreateDirectory(folder);
        File.WriteAllText($"{ListFile}.new", JsonSerializer.Serialize(new ReleaseList(offers), Json));
        File.Move($"{ListFile}.new", ListFile, overwrite: true);
    }
}
