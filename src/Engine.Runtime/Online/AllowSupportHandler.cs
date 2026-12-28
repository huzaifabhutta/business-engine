using Engine.Contracts.Security;
using Engine.Runtime.Commands;
using Engine.Runtime.Security;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="AllowSupport"/>.</summary>
public sealed class AllowSupportHandler(ISecretSource secrets, IIdSource ids) : CommandHandler<AllowSupport, SupportCode>
{
    private static readonly TimeSpan Duration = TimeSpan.FromHours(24);

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool HasEvent => false;

    /// <summary>The code as it is stored and compared, however it was typed.</summary>
    /// <param name="code">What someone typed.</param>
    /// <returns>Its hash.</returns>
    internal static string Hash(SecretText code) => LongSecret.Hash(new SecretText(string.Concat(code.Reveal().ToUpperInvariant().Where(char.IsAsciiLetterOrDigit))));

    /// <inheritdoc/>
    protected override async Task<SupportCode> HandleAsync(
        AllowSupport command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        // 60 bits are short enough to read out, and support needs a key of its own as well.
        var letters = SecondStep.CreateSecret(secrets).Reveal()[..12];
        var code = new SecretText($"{letters[..4]}-{letters[4..8]}-{letters[8..]}");
        var permission = new SupportConsent(ids.Create(), moment.Operator.UserId, Hash(code), moment.Time, moment.Time + Duration);
        await transaction.Online.EndPermissionsAsync(cancel).ConfigureAwait(false);
        await transaction.Online.AddPermissionAsync(permission, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "support.allowed", permission.PermissionId, new { permission.EndsAt }, cancel).ConfigureAwait(false);
        return new SupportCode(code, permission.EndsAt);
    }
}
