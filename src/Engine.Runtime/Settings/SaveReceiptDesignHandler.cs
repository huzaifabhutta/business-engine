using Engine.Contracts.Receipts;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Runtime.Commands;
using Engine.Runtime.Receipts;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

/// <summary>Carries out <see cref="SaveReceiptDesign"/>.</summary>
public sealed class SaveReceiptDesignHandler : CommandHandler<SaveReceiptDesign, int>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    public override bool ChangesSettings => true;

    /// <inheritdoc/>
    protected override Task<int> HandleAsync(SaveReceiptDesign command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var receipt = ReceiptDesignRules.Read(new ReceiptDesign(command.Logo, command.ClosingLine));
        return SettingsChange.ApplyAsync(
            moment.Settings with { Receipt = receipt }, "settings.receipt-saved", null, moment, transaction, cancel, new { before = Describe(moment.Settings.Receipt), now = Describe(receipt) });
    }

    /// <summary>The picture itself would make the activity log large, and nobody could read it there.</summary>
    private static object Describe(ReceiptDesign? design) => new { hasLogo = design?.Logo is not null, design?.ClosingLine };
}
