using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="CreateConnectionCode"/>.</summary>
public sealed class CreateConnectionCodeHandler(ISecretSource secrets) : CommandHandler<CreateConnectionCode, ConnectionCode>
{
    private static readonly TimeSpan Duration = TimeSpan.FromDays(7);

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <summary>Nobody has to type the dashes or capital letters.</summary>
    /// <param name="code">What was typed.</param>
    /// <returns>The hash that is stored.</returns>
    public static string Hash(SecretText code) => AllowSupportHandler.Hash(code);

    /// <inheritdoc/>
    protected override async Task<ConnectionCode> HandleAsync(
        CreateConnectionCode command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (await transaction.Online.HasRecordsAsync(cancel).ConfigureAwait(false)) throw InUse();

        // 80 bits, so that nobody finds one by trying, however many are open.
        var letters = SecondStep.CreateSecret(secrets).Reveal()[..16];
        var code = new SecretText(string.Join('-', letters.Chunk(4).Select(part => new string(part))));
        var kept = new KeptConnectionCode(moment.Operator.UserId, Hash(code), moment.Time + Duration, null);
        await transaction.Online.SaveConnectionCodeAsync(kept, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "connection.code-created", null, new { kept.EndsAt }, cancel).ConfigureAwait(false);
        return new ConnectionCode(code, kept.EndsAt);
    }

    /// <summary>Another computer would have none of the records, so support has to replace the old one.</summary>
    /// <returns>The refusal.</returns>
    internal static RefusedException InUse() => new("connection.in-use", "The computer of this site already sends records. Contact support to replace it.");
}
