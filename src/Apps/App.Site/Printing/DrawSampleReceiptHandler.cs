using App.Printing;
using Engine.Contracts.Receipts;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Queries;
using Engine.Runtime.Receipts;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace App.Site.Printing;

/// <summary>Answers <see cref="DrawSampleReceipt"/>.</summary>
internal sealed class DrawSampleReceiptHandler : QueryHandler<DrawSampleReceipt, string>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ChangeSettings;

    /// <inheritdoc/>
    protected override Task<string> HandleAsync(DrawSampleReceipt query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var design = ReceiptDesignRules.Read(new ReceiptDesign(query.Logo, query.ClosingLine));
        var logo = Logo.TryRead(design.Logo);
        if (design.Logo is not null && logo is null) throw new RefusedException("settings.logo-unreadable", "This picture cannot be read.");
        var zone = moment.Settings.ToBusinessDay().TimeZone;
        var look = new ReceiptLook(PaperSize.Wide, zone, moment.Modules.Labels.ForScreens(moment.Settings.Language), logo);
        return Task.FromResult(Convert.ToBase64String(ReceiptPicture.Draw(SampleReceipt.Create(design.ClosingLine, moment), look)[0].ToPng()));
    }
}
