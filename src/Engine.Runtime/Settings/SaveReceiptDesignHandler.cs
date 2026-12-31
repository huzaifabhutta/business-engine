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
    protected override Task<int> HandleAsync(SaveReceiptDesign command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        SettingsChange.ApplyAsync(
            moment.Settings with { Receipt = ReceiptDesignRules.Read(new ReceiptDesign(command.Logo, command.ClosingLine)) },
            "settings.receipt-saved", null, moment, transaction, cancel);
}
