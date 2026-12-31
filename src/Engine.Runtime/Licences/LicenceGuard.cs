using System.Security.Cryptography;
using System.Text.Json;
using Engine.Core.Licences;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Json;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Licences;

/// <summary>Knows at the computer of a site whether something new may begin there. A program without one asks for no licence.</summary>
/// <param name="publicKeys">Whose signature counts. There can be two while the online service changes its key.</param>
/// <param name="computerKey">The public half of the key that only this computer has.</param>
public sealed class LicenceGuard(IReadOnlyList<string> publicKeys, string computerKey)
{
    private static readonly TimeSpan NoteAfter = TimeSpan.FromMinutes(1);

    /// <summary>Checks who signed a licence, and that it is for this computer.</summary>
    /// <param name="text">The licence.</param>
    /// <param name="businessId">The business of the site.</param>
    /// <param name="siteId">The site.</param>
    /// <returns>What it allows. It may have ended.</returns>
    /// <exception cref="RefusedException">It was changed, or it is for something else.</exception>
    public Licence Check(string text, Guid businessId, Guid siteId)
    {
        var licence = Read(text) ?? throw new RefusedException("licence.changed", "This licence was not made by the online service, or it was changed.");
        if (licence.BusinessId != businessId || licence.SiteId != siteId) throw new RefusedException("licence.other-site", "This licence is for another site.");
        return licence.ComputerKey == computerKey
            ? licence
            : throw new RefusedException("licence.other-computer", "This licence is for another computer.");
    }

    /// <summary>Reads how it is with the licence of a site now.</summary>
    /// <param name="moment">The time and the settings.</param>
    /// <param name="transaction">Reads the licence.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Its state, until when it is valid, and what is wrong with it.</returns>
    public async Task<LicenceCondition> ReadAsync(SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(moment);
        return await ReadAsync((moment.Context.BusinessId, moment.Context.SiteId), moment.Settings.Mode, moment.Time, transaction, cancel).ConfigureAwait(false);
    }

    /// <summary>The same where nobody is signed in, for example for the state of the program.</summary>
    /// <param name="site">The business and the site.</param>
    /// <param name="mode">Whether it is testing.</param>
    /// <param name="now">The time.</param>
    /// <param name="transaction">Reads the licence.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>What is known about the licence.</returns>
    public async Task<LicenceCondition> ReadAsync(
        (Guid BusinessId, Guid SiteId) site, OperatingMode mode, DateTimeOffset now, IEngineTransaction transaction, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if (mode == OperatingMode.Test) return new LicenceCondition(LicenceState.NotNeeded, null, null);
        var (state, validUntil, problem) = Judge(await transaction.Licence.FindAsync(cancel).ConfigureAwait(false), site, now);
        return new LicenceCondition(state, validUntil, problem?.Code);
    }

    /// <summary>Lets something new begin, such as an order.</summary>
    /// <param name="moment">The time and the settings.</param>
    /// <param name="transaction">Reads the licence, and notes the time.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it may begin.</returns>
    /// <exception cref="RefusedException">It may not.</exception>
    public async Task RequireAsync(SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (moment.Settings.Mode == OperatingMode.Test) return;
        await RequireForRealAsync(moment, transaction, cancel).ConfigureAwait(false);
    }

    /// <summary>The same for a site that is still testing and wants to sell for real.</summary>
    /// <param name="moment">The time and the settings.</param>
    /// <param name="transaction">Reads the licence, and notes the time.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it may.</returns>
    /// <exception cref="RefusedException">It may not.</exception>
    public async Task RequireForRealAsync(SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var kept = await transaction.Licence.FindAsync(cancel).ConfigureAwait(false);
        if (Judge(kept, (moment.Context.BusinessId, moment.Context.SiteId), moment.Time).Problem is { } problem) throw problem;
        if (moment.Time > kept!.SeenAt + NoteAfter) await transaction.Licence.NoteTimeAsync(moment.Time, cancel).ConfigureAwait(false);
    }

    private (LicenceState State, DateTimeOffset? ValidUntil, RefusedException? Problem) Judge(
        KeptLicence? kept, (Guid BusinessId, Guid SiteId) site, DateTimeOffset now)
    {
        if (kept is null)
            return (LicenceState.Missing, null, new RefusedException("licence.missing", "This computer has no licence yet. Connect it to the internet, or ask support."));
        try
        {
            var licence = Check(kept.Text, site.BusinessId, site.SiteId);

            // Whoever sets the clock back wins nothing. Each renewal begins anew with the time when it was issued, because a clock that was once far ahead must not end every licence for good.
            var state = licence.StateAt(now > kept.SeenAt ? now : kept.SeenAt);
            return (state, licence.ValidUntil, state == LicenceState.Ended
                ? new RefusedException("licence.ended", "The licence of this computer has ended. Open orders can still be finished. Connect the computer to the internet to renew it.")
                : null);
        }
        catch (RefusedException refusal)
        {
            return (LicenceState.Missing, null, refusal);
        }
    }

    private Licence? Read(string text)
    {
        if (text.Split('.') is not [var content, var signature]) return null;
        try
        {
            var bytes = Convert.FromBase64String(content);
            var signed = Convert.FromBase64String(signature);

            // Base64 knows several spellings of the same bytes. Only the one that was signed counts.
            if (Convert.ToBase64String(bytes) != content || Convert.ToBase64String(signed) != signature) return null;
            return publicKeys.Any(key => IsSigned(key, bytes, signed)) ? JsonSerializer.Deserialize<Licence>(bytes, EngineJson.Options) : null;
        }
        catch (Exception problem) when (problem is FormatException or JsonException)
        {
            return null;
        }
    }

    private static bool IsSigned(string publicKey, byte[] content, byte[] signature)
    {
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
        return key.VerifyData(content, signature, HashAlgorithmName.SHA256);
    }
}
