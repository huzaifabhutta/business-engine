using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Security;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="VisitBusiness"/>.</summary>
public sealed class VisitBusinessHandler(ISecretSource secrets, TimeProvider time) : OpenCommandHandler<VisitBusiness, SignInResult>
{
    /// <inheritdoc/>
    protected override async Task<SignInResult> HandleAsync(
        VisitBusiness command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var (reason, now) = (command.Reason.Trim(), time.GetUtcNow());
        if (reason.Length is < 5 or > 200) throw new RefusedException("support.reason-missing", "Please write why, in 5 to 200 characters. The owner reads it.");
        var permission = await transaction.Online.FindPermissionAsync(now, cancel).ConfigureAwait(false);
        if (permission is null || permission.CodeHash != AllowSupportHandler.Hash(command.Code)) throw NotAllowed();

        var code = LongSecret.Create(secrets);
        var visit = new SupportVisit(command.Visitor, reason, now);
        await transaction.Online.AddVisitAsync(context.DeviceId, permission.PermissionId, LongSecret.Hash(code), visit, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            context with { UserId = Guid.Empty }, "support.visited", permission.PermissionId, new { command.Visitor, reason }, cancel).ConfigureAwait(false);
        return new SignInResult(SignInStatus.SignedIn, code, permission.EndsAt);
    }

    /// <summary>The same for a wrong code, an ended one and a wrong key.</summary>
    /// <returns>The refusal.</returns>
    internal static RefusedException NotAllowed() => new("support.not-allowed", "The owner has not allowed this, or the key is wrong.");
}
