using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Core.Taxes;
using Engine.Runtime.Settings;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Taxes;

/// <summary>A till whose invoices go to a tax authority that exists only in tests.</summary>
internal static class TaxedTill
{
    public static async Task<Till> OpenAsync(DatabaseKind kind, PostgresServer server)
    {
        var site = await TestSite.CreateAsync(kind, server);
        site.Submission = Sample.Submission;
        return await Till.OpenAsync(site);
    }

    public static async Task ConnectAsync(Till till)
    {
        var settings = (await till.ReadAsync(t => t.Settings.FindLatestAsync(CancellationToken.None)))!;
        await till.SendAsync(new ApplySettings(settings with { Submission = Sample.Submission }));
    }

    /// <summary>Settings for real sales, with confirmed rates.</summary>
    public static SiteSettings Live(Till till, TaxSubmission? submission)
    {
        var test = Sample.Settings(till.Site.Staff);
        var confirmed = new TaxConfirmation("Ayesha", new DateOnly(2026, 12, 1));
        return test with { Mode = OperatingMode.Live, TaxRules = [.. test.TaxRules.Select(r => r with { Confirmation = confirmed })], Submission = submission };
    }

    public static async Task<SaleDraft> SellAsync(Till till)
    {
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sale));
        return sale;
    }

    /// <summary>Gives back one of the small ones.</summary>
    public static async Task<Guid> ReturnAsync(Till till, SaleDraft sale)
    {
        ReturnLine[] lines = [new(sale.Lines[1].LineId, 1, false)];
        var price = await till.Site.AskAsync(new PriceReturn(sale.SaleId, lines));
        var draft = new ReturnDraft(Guid.NewGuid(), sale.SaleId, lines, [Till.Pay(PaymentMethod.Cash, price.Total)], "Burnt");
        await till.SendAsync(new ReturnGoods(draft));
        return draft.ReturnId;
    }

    public static async Task<TaxResult> ResultAsync(Till till, Guid documentId) =>
        (await till.ReadAsync(t => t.Documents.FindTaxResultAsync(documentId, CancellationToken.None)))!;

    /// <summary>Writes a result as if the authority had answered.</summary>
    public static async Task SetAsync(Till till, Guid documentId, TaxResult result)
    {
        await using var transaction = await till.Site.Database.BeginAsync(till.Site.Business, till.Site.Site, CancellationToken.None);
        await transaction.Documents.SetTaxResultAsync(documentId, result, CancellationToken.None);
        await transaction.CommitAsync();
    }

    /// <summary>An ID as the database writes it.</summary>
    public static string Text(Till till, Guid id) => till.Site.Raw.Kind == DatabaseKind.Sqlite ? $"{id}".ToUpperInvariant() : $"{id}";
}
