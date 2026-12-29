using System.Text;
using System.Text.RegularExpressions;
using App.Screens.Tests;
using Engine.Contracts.Sales;
using Microsoft.Playwright;

namespace App.Cloud.Tests.Online;

public sealed partial class OwnerPagesTests
{
    private const string BankFile =
        """
        Account statement,,,
        Date,Description,Credit,RRN
        29/12/2026,POS,"2,052.00",A-1
        29/12/2026,POS,"2,052.00",
        30/12/2026,Cashback,99.00,Z-9
        31/13/2026,POS,5.00,
        """;

    [Fact]
    public async Task An_owner_imports_a_file_decides_undoes_and_changes_the_fee()
    {
        await using var cloud = await OpenWithCardSalesAsync("A-1", null, null);
        await using var phone = await JoinAsync(cloud);
        await phone.GoToAsync("Money");
        await CountsAsync(phone, "Not arrived", "3");
        await Assertions.Expect(phone.Page.Locator(".money-list .row")).ToHaveCountAsync(3);
        await CheckAsync(phone, "owner-12-money");

        // Nothing is saved before the owner has seen what is in the file.
        await ChooseFileAsync(phone, BankFile);
        await Assertions.Expect(phone.Page.GetByLabel("Column with the amount")).ToHaveValueAsync("2");
        await phone.SeesAsync("Line 6: the date is not clear");
        await CheckAsync(phone, "owner-13-import");
        await phone.Page.GetByLabel("Column with the date").SelectOptionAsync("Description");
        await Assertions.Expect(phone.Page.Locator("dialog .main")).ToBeDisabledAsync();
        await phone.Page.GetByLabel("Column with the date").SelectOptionAsync("Date");
        Assert.Equal(0, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM settlements"));
        await phone.PressAsync("Bring in 3 lines");
        await phone.SeesAsync("3 new");
        await CountsAsync(phone, "Arrived", "1");
        await CountsAsync(phone, "To decide", "2");

        await ChooseFileAsync(phone, BankFile);
        await phone.SeesAsync("3 of them are here already");
        await Assertions.Expect(phone.Page.Locator("dialog .main")).ToBeDisabledAsync();
        await phone.Page.Keyboard.PressAsync("Escape");

        await Tile(phone, "To decide").ClickAsync();
        await phone.PressAsync("2 bills are possible");
        await Assertions.Expect(phone.Page.Locator("dialog .choice")).ToHaveCountAsync(2);
        await CheckAsync(phone, "owner-14-decide");
        await phone.Page.Locator("dialog .choice").First.ClickAsync();
        await CountsAsync(phone, "Arrived", "2");

        await phone.PressAsync("Z-9");
        await phone.FillAsync("What is it?", "Cashback of the bank");
        await phone.PressAsync("Belongs to no bill");
        await CountsAsync(phone, "Set aside", "1");

        await Tile(phone, "Arrived").ClickAsync();
        await phone.Page.Locator(".money-list .row", new() { HasNotText = "A-1" }).ClickAsync();
        await phone.SeesAsync("Decided by Ayesha");
        await CheckAsync(phone, "owner-15-matched");
        await phone.PressAsync("They do not belong together");
        await phone.SeesAsync("Only one other bill is possible");
        await CountsAsync(phone, "Arrived", "2");
        await phone.Page.Locator(".money-list .row", new() { HasNotText = "A-1" }).ClickAsync();
        await phone.SeesAsync("No other bill was possible");
        await phone.PressAsync("They do not belong together");
        await CountsAsync(phone, "Arrived", "1");
        await CountsAsync(phone, "To decide", "1");
        await Tile(phone, "Set aside").ClickAsync();
        await phone.PressAsync("Cashback of the bank");
        await phone.PressAsync("Bring it back");
        await CountsAsync(phone, "To decide", "2");
        Assert.Equal(5, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM settlement_decisions"));

        await phone.PressAsync("Fees and days");
        await phone.FillAsync("Counts for sales from", "2026-12-01");
        await phone.FillAsync("Fee in percent", "1.5");
        await phone.FillAsync("Days until the money comes", "2");
        await CheckAsync(phone, "owner-16-fees");
        await phone.PressExactlyAsync("Save");
        await phone.SeesAsync("1.5%");

        // With this fee, a smaller amount is right too. It is typed in, for an owner without a file.
        await phone.PressAsync("Enter by hand");
        await phone.FillAsync("Amount", "5000000000000000");
        await phone.PressExactlyAsync("Save");
        await phone.SeesAsync("Please enter the amount in digits");
        await phone.FillAsync("Amount", "2,021.22");
        await phone.FillAsync("Date", "2026-12-30");
        await phone.FillAsync("Number in the statement", "H-1");
        await phone.PressExactlyAsync("Save");
        await Assertions.Expect(phone.Page.Locator("dialog")).ToHaveCountAsync(0);
        Assert.Equal(202_122, await cloud.Pair.Cloud.ReadAsync<long>("SELECT amount_paisa FROM settlements WHERE reference = 'H-1'"));

        await phone.GoToAsync("Day");
        await phone.SeesAsync("Card: money of 2 bills from the last 30 days has not arrived: Rs 4,104");
        await CheckAsync(phone, "owner-17-day-with-missing-money");
        await phone.Page.Locator(".missing-money a").ClickAsync();
        await Assertions.Expect(Tile(phone, "Not arrived")).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(phone.Page).ToHaveURLAsync(new Regex("#/money/Card/2026-11-29/2026-12-28/Missing$"));
    }

    [Fact]
    public async Task A_file_that_is_no_statement_is_explained_and_an_old_character_set_is_read()
    {
        await using var cloud = await OpenWithCardSalesAsync("A-1");
        await using var phone = await JoinAsync(cloud, isUrdu: true);
        await phone.GoToAsync("رقم");
        await CheckAsync(phone, "owner-urdu-money");

        await phone.PressAsync("فائل سے");
        var place = phone.Page.Locator("dialog input[type=file]");
        await place.SetInputFilesAsync(new FilePayload { Name = "bank.xlsx", MimeType = "application/zip", Buffer = [(byte)'P', (byte)'K', 3, 4, 0, 0] });
        await phone.SeesAsync("Excel");
        await place.SetInputFilesAsync(new FilePayload { Name = "photo.csv", MimeType = "text/csv", Buffer = Encoding.UTF8.GetBytes("nothing") });
        await phone.SeesAsync("اس فائل میں کالم نہیں ملے");

        // Many spreadsheets save this way.
        await place.SetInputFilesAsync(new FilePayload { Name = "bank.csv", MimeType = "text/csv", Buffer = [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(BankFile.Replace(",Description", ",تفصیل", StringComparison.Ordinal))] });
        await phone.SeesAsync("A-1");
        await Assertions.Expect(phone.Page.Locator("dialog select").First).ToContainTextAsync("تفصیل");
        await CheckAsync(phone, "owner-urdu-import");
        await phone.Page.Locator("dialog .main").ClickAsync();
        await phone.SeesAsync("3 نئی");
        await phone.Page.Locator(".money-list .row").First.ClickAsync();
        await CheckAsync(phone, "owner-urdu-decide");
    }

    private static ILocator Tile(Tablet phone, string words) => phone.Page.Locator(".tile", new() { Has = phone.Page.GetByText(words, new() { Exact = true }) });

    private static Task CountsAsync(Tablet phone, string words, string count) => Assertions.Expect(Tile(phone, words).Locator("strong")).ToHaveTextAsync(count);

    private static async Task ChooseFileAsync(Tablet phone, string text)
    {
        await phone.PressAsync("From a file");
        await phone.Page.Locator("dialog input[type=file]").SetInputFilesAsync(new FilePayload { Name = "bank.csv", MimeType = "text/csv", Buffer = Encoding.UTF8.GetBytes(text) });
        await phone.SeesAsync("Column with the date");
    }

    /// <summary>One sale for each number, all with the same amount, five days ago.</summary>
    private async Task<OnlineCloud> OpenWithCardSalesAsync(params string?[] references)
    {
        var cloud = await OnlineCloud.StartAsync(server);
        var till = cloud.Pair.Till;
        foreach (var reference in references) await till.SendAsync(new CompleteSale(till.Example(new Payment(PaymentMethod.Card, 2_052, reference))));
        await cloud.Pair.SendAllAsync();
        cloud.Time.Now += TimeSpan.FromDays(5);
        return cloud;
    }
}
