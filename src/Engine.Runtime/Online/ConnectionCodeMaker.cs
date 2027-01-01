using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Makes the codes that connect the computer of a site.</summary>
internal static class ConnectionCodeMaker
{
    private static readonly TimeSpan Duration = TimeSpan.FromDays(7);

    /// <summary>Nobody has to type the dashes or capital letters.</summary>
    /// <param name="code">What was typed.</param>
    /// <returns>The hash that is stored.</returns>
    public static string Hash(SecretText code) => AllowSupportHandler.Hash(code);

    /// <summary>Makes a code in the place of the one before.</summary>
    /// <param name="secrets">Gives chance.</param>
    /// <param name="ownerId">The owner who chooses a PIN at the computer.</param>
    /// <param name="isReplacement">Whether the computer takes the place of another one.</param>
    /// <param name="now">The time.</param>
    /// <param name="context">Who makes it.</param>
    /// <param name="transaction">Where it is saved.</param>
    /// <param name="cancel">Stops it.</param>
    /// <returns>The code. It is shown once.</returns>
    internal static async Task<ConnectionCode> CreateAsync(
        ISecretSource secrets, Guid ownerId, bool isReplacement, DateTimeOffset now, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        // 80 bits, so that nobody finds one by trying, however many are open.
        var letters = SecondStep.CreateSecret(secrets).Reveal()[..16];
        var code = new SecretText(string.Join('-', letters.Chunk(4).Select(part => new string(part))));
        var kept = new KeptConnectionCode(ownerId, Hash(code), now + Duration, null, isReplacement);
        await transaction.Online.SaveConnectionCodeAsync(kept, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(context, "connection.code-created", null, new { kept.EndsAt, kept.IsReplacement }, cancel).ConfigureAwait(false);
        return new ConnectionCode(code, kept.EndsAt);
    }

    /// <summary>Another computer would have none of the records, so support has to replace the old one.</summary>
    /// <returns>The refusal.</returns>
    internal static RefusedException InUse() => new("connection.in-use", "The computer of this site already sends records. Contact support to replace it.");
}
