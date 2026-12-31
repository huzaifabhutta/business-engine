using Engine.Contracts.Commands;
using Engine.Core.Licences;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Online;

/// <summary>Carries out <see cref="ChangeLicence"/>. The owner reads in the activity log what support changed.</summary>
public sealed class ChangeLicenceHandler(TimeProvider time) : OpenCommandHandler<ChangeLicence, LicenceTerms>
{
    /// <inheritdoc/>
    protected override async Task<LicenceTerms> HandleAsync(ChangeLicence command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false) is null)
            throw new RefusedException("settings.missing", "This site does not exist, or has sent nothing yet.");
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

        // A wrong year is the likeliest mistake, and would give the program away for years.
        if (command.PaidUntil is { } day && (day < today.AddYears(-1) || day > today.AddYears(2)))
            throw new RefusedException("licence.date-invalid", "The last paid day must be within the last year or the next two.");

        var before = await transaction.Online.FindLicenceTermsAsync(cancel).ConfigureAwait(false) ?? new LicenceTerms(null, false);
        var after = new LicenceTerms(command.PaidUntil ?? before.PaidUntil, command.IsStopped ?? before.IsStopped);
        await transaction.Online.SaveLicenceTermsAsync(after, cancel).ConfigureAwait(false);

        // Also when it was so before: support has done it, and the owner can see that.
        if (command.PaidUntil is not null)
            await transaction.Audit.AddAsync(context, "licence.paid", null, new { after.PaidUntil, Before = before.PaidUntil }, cancel).ConfigureAwait(false);
        if (command.IsStopped is not null)
            await transaction.Audit.AddAsync(context, after.IsStopped ? "licence.stopped" : "licence.continued", null, new { }, cancel).ConfigureAwait(false);
        return after;
    }
}
