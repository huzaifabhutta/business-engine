using Engine.Contracts.Tax;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Checks the connection to the tax authority, and saves a new version of it.</summary>
internal static class TaxConnectionChange
{
    /// <summary>Checks and saves it.</summary>
    /// <param name="submission">The numbers, codes and mode.</param>
    /// <param name="action">For the audit.</param>
    /// <param name="connectors">The tax authorities that the program can send to.</param>
    /// <param name="moment">The site and the person.</param>
    /// <param name="transaction">Where it is saved.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The version.</returns>
    public static async Task<int> ApplyAsync(
        TaxSubmission submission, string action, IReadOnlyList<ITaxConnector> connectors, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        submission = await CheckAsync(submission, connectors, moment, transaction, cancel).ConfigureAwait(false);
        var version = await transaction.Tax.AddConnectionAsync(submission, moment.Operator.UserId, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("settings.applied", moment, new { taxConnection = version }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, action, null, new { version, submission.Mode, submission.Registrations, submission.Classifications }, cancel).ConfigureAwait(false);
        return version;
    }

    /// <summary>Refuses numbers and codes that the authority cannot have given, or that were used in the other mode.</summary>
    /// <param name="submission">The numbers, codes and mode.</param>
    /// <param name="connectors">The tax authorities that the program can send to.</param>
    /// <param name="moment">The site and the person.</param>
    /// <param name="transaction">Where the numbers were used.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The same without empty numbers and spaces.</returns>
    public static async Task<TaxSubmission> CheckAsync(
        TaxSubmission submission, IReadOnlyList<ITaxConnector> connectors, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var connector = connectors.FirstOrDefault(c => c.Authority == moment.Settings.Authority.Code)
            ?? throw new RefusedException("tax.connector-missing", $"This program cannot send invoices to {moment.Settings.Authority.Code}.");
        submission = submission with { Registrations = Clean(submission.Registrations), Classifications = Clean(submission.Classifications) };
        submission.Check(submission.Mode);
        if (submission.Registrations.Values.FirstOrDefault(r => !connector.IsRegistration(r)) is { } wrong)
            throw new RefusedException("tax.registration-invalid", $"'{wrong}' is no number of {connector.Authority}.");
        if (submission.Classifications.Values.FirstOrDefault(c => !connector.IsClassification(c)) is { } unknown)
            throw new RefusedException("tax.classification-invalid", $"'{unknown}' is no code of {connector.Authority}.");
        if (submission.Registrations.Values.Distinct(StringComparer.Ordinal).Count() != submission.Registrations.Count)
            throw new RefusedException("tax.registration-repeated", "Two stations have the same number of the tax authority.");
        if (submission.Tested.Count == 0) submission = submission with { Tested = (moment.Settings.Submission ?? moment.Settings.Prepared)?.Tested ?? [] };
        var used = await transaction.Tax.FindUsedInOtherModeAsync(submission.Registrations.Values, submission.Mode == OperatingMode.Test, cancel).ConfigureAwait(false);
        if (submission.Mode == OperatingMode.Live) used ??= submission.Registrations.Values.FirstOrDefault(submission.Tested.Contains);
        if (used is not null)
            throw new RefusedException("settings.tax-registration-used", $"The number {used} was already used {(submission.Mode == OperatingMode.Test ? "for real sales" : "for testing")}.");
        return submission;
    }

    /// <summary>What was left empty is not known yet.</summary>
    private static Dictionary<string, string> Clean(IReadOnlyDictionary<string, string> numbers) =>
        numbers.Where(n => !string.IsNullOrWhiteSpace(n.Value)).ToDictionary(n => n.Key, n => n.Value.Trim(), StringComparer.Ordinal);
}
