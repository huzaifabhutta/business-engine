using System.Text.Json;
using App.Cloud.Tests.Online;
using Engine.Contracts.Approvals;
using Engine.Contracts.Orders;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Approvals;
using Engine.Runtime.Requests;
using Engine.Runtime.Settings;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sales;

namespace App.Cloud.Tests.Approvals;

/// <summary>A discount above the limit, put to an owner who is somewhere else. The records and the answer travel only when a test says so.</summary>
public sealed class OwnerQuestionTests(PostgresServer server) : IAsyncLifetime
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    private OnlineCloud _cloud = null!;
    private OnlineBrowser _owner = null!;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private Till Till => _cloud.Pair.Till;

    public async ValueTask InitializeAsync()
    {
        _cloud = await OnlineCloud.StartAsync(server);
        _owner = await _cloud.JoinAsync();
        Till.Site.Role = StaffRole.Operator;
    }

    public async ValueTask DisposeAsync()
    {
        _owner.Dispose();
        await _cloud.DisposeAsync();
    }

    [Fact]
    public async Task What_an_owner_allows_counts_once_for_this_order_and_this_amount_and_the_report_names_both()
    {
        var order = await OrderAsync();
        var asked = await AskAsync(order, 500);
        Assert.Equal((OwnerQuestionState.Waiting, Till.Site.Time.Now + TimeSpan.FromMinutes(10), 1_800m), (asked.State, asked.EndsAt, asked.Total));

        // The same again is the same question, for example after the page was closed.
        Assert.Equal(asked.QuestionId, (await Till.SendAsync(new AskOwners(Guid.NewGuid(), order.OrderId, 500, "Again", "Table 9"))).QuestionId);
        await _cloud.Pair.SendAllAsync();

        var seen = Assert.Single(await ListAsync());
        Assert.Equal("Main site", seen.GetProperty("siteName").GetString());
        var question = seen.GetProperty("question");
        Assert.Equal(
            (asked.QuestionId, "500", "Waited too long", "Table 9", "Sana"),
            (question.GetProperty("questionId").GetGuid(), question.GetProperty("amount").GetString()!.Split('.')[0], Text("reason"), Text("place"), Text("askedBy")));
        await AnswerAsync(asked, isApproved: true);
        Assert.Empty(await ListAsync());
        Assert.Equal("owners.question-ended", await _owner.RefusalAsync("commands/AnswerOwnerQuestion", new { questionId = asked.QuestionId, isApproved = false }));

        // An answer can come twice, for example when the connection broke.
        Assert.True(await IsNewsAsync());
        for (var i = 0; i < 2; i++) await ReceiveAsync();
        Assert.False(await IsNewsAsync());
        var after = await ReadAsync(asked);
        Assert.Equal((OwnerQuestionState.Approved, "Ayesha"), (after.State, after.AnsweredBy));
        Assert.Equal(1, await CountApprovalsAsync());

        var sale = Sale(order, Till.Pay(PaymentMethod.Cash, 1_508)) with { BillDiscount = 501 };
        Assert.Equal("permission.missing", await Till.RefusalAsync(new CompleteSale(sale)));
        await Till.SendAsync(new CompleteSale(sale with { BillDiscount = 500 }));
        Till.Site.Role = StaffRole.Manager;
        var report = await Till.Site.AskAsync(new RunReport("Exceptions", [Till.Site.Site], Today, Today));
        Assert.Equal("Sana|Discount|1|500|Ayesha", string.Join('|', Assert.Single(report.Rows)));

        // The cloud then has the whole story, and nothing waits any more.
        await _cloud.Pair.SendAllAsync();
        Assert.Empty(await AnswersAsync());
        await _cloud.Pair.CheckSameAsync("owner_questions");

        string? Text(string name) => question.GetProperty(name).GetString();
    }

    [Fact]
    public async Task What_an_owner_declines_does_not_count_and_can_be_asked_again()
    {
        var order = await OrderAsync();
        var first = await AskAsync(order, 500);
        await _cloud.Pair.SendAllAsync();
        await AnswerAsync(first, isApproved: false);
        await ReceiveAsync();
        Assert.Equal(OwnerQuestionState.Declined, (await ReadAsync(first)).State);
        Assert.Equal(0, await CountApprovalsAsync());
        Assert.NotEqual(first.QuestionId, (await AskAsync(order, 500)).QuestionId);
    }

    /// <summary>Whatever happened at the site while the owner looked at the phone. The answer is on its way already.</summary>
    [Theory]
    [InlineData("ten minutes are over")]
    [InlineData("a manager was quicker")]
    [InlineData("something was added")]
    [InlineData("the order was paid")]
    [InlineData("the invoice was printed")]
    [InlineData("the staff withdrew it")]
    [InlineData("the staff asked for more")]
    [InlineData("the owner left the business")]
    public async Task An_answer_that_comes_too_late_changes_nothing(string because)
    {
        var order = await OrderAsync();
        var asked = await AskAsync(order, 500);
        await _cloud.Pair.SendAllAsync();
        await AnswerAsync(asked, isApproved: true);
        var expected = 0;
        switch (because)
        {
            case "ten minutes are over":
                Till.Site.Time.Now += AskOwnersHandler.Longest;
                break;
            case "a manager was quicker":
                Till.Site.Role = StaffRole.Manager;
                await Till.SendAsync(new ApproveDiscount(order.OrderId, 500, "Regular guest"));
                expected = 1;
                break;
            case "something was added":
                await Till.SendAsync(new ChangeOrder(order with { Lines = [.. order.Lines, Till.Line(Till.Small, 1)] }, 1));
                break;
            case "the order was paid":
                await Till.SendAsync(new CompleteSale(Sale(order, Till.Pay(PaymentMethod.Cash, 2_088))));
                break;
            case "the invoice was printed":
                await Till.SendAsync(new IssueInvoice(Sale(order, Till.Pay(PaymentMethod.Cash, 2_088))));
                break;
            case "the staff withdrew it":
                Assert.True(await Till.SendAsync(new WithdrawQuestion(asked.QuestionId)));
                Assert.False(await Till.SendAsync(new WithdrawQuestion(asked.QuestionId)));
                break;
            case "the staff asked for more":
                await AskAsync(order, 900);
                break;
            default:
                Till.Site.Role = StaffRole.Manager;
                await using (var transaction = await Till.Site.Database.BeginAsync(Till.Site.Business, Till.Site.Site, Cancel))
                {
                    var settings = (await transaction.Settings.FindLatestAsync(Cancel))!;
                    await transaction.Settings.AddAsync(settings with { Staff = [.. settings.Staff.Where(s => s.Role != StaffRole.Owner)] }, Cancel);
                    await transaction.CommitAsync();
                }

                break;
        }

        for (var i = 0; i < 2; i++) await ReceiveAsync();
        Assert.False(await IsNewsAsync());
        Assert.Equal(OwnerQuestionState.Ended, (await ReadAsync(asked)).State);
        Assert.Equal(expected, await CountApprovalsAsync());
        await _cloud.Pair.SendAllAsync();
        Assert.Empty(await AnswersAsync());
    }

    /// <summary>The owner sees at once that nobody waits any more, and an answer is refused.</summary>
    [Theory]
    [InlineData("ten minutes are over")]
    [InlineData("something was added")]
    [InlineData("the order was paid")]
    public async Task A_question_leaves_the_phone_of_the_owner_when_it_is_over(string because)
    {
        var order = await OrderAsync();
        var asked = await AskAsync(order, 500);
        await _cloud.Pair.SendAllAsync();
        Assert.Single(await ListAsync());
        if (because == "ten minutes are over") Till.Site.Time.Now += AskOwnersHandler.Longest;
        else if (because == "the order was paid") await Till.SendAsync(new CompleteSale(Sale(order, Till.Pay(PaymentMethod.Cash, 2_088))));
        else await Till.SendAsync(new ChangeOrder(order with { Lines = [.. order.Lines, Till.Line(Till.Small, 1)] }, 1));
        await _cloud.Pair.SendAllAsync();
        Assert.Empty(await ListAsync());
        Assert.Equal("owners.question-ended", await _owner.RefusalAsync("commands/AnswerOwnerQuestion", new { questionId = asked.QuestionId, isApproved = true }));
    }

    [Fact]
    public async Task Without_internet_nobody_is_asked_and_a_manager_allows_it_here()
    {
        var order = await OrderAsync();
        await _cloud.Pair.Outbox.NoteProblemAsync("sync.no-connection", Cancel);
        Assert.Equal("owners.not-connected", await Till.RefusalAsync(new AskOwners(Guid.NewGuid(), order.OrderId, 500, "Waited too long")));
        Till.Site.Role = StaffRole.Manager;
        await Till.SendAsync(new ApproveDiscount(order.OrderId, 500, "Waited too long"));
        Till.Site.Role = StaffRole.Operator;
        await Till.SendAsync(new CompleteSale(Sale(order, Till.Pay(PaymentMethod.Cash, 1_508)) with { BillDiscount = 500 }));
    }

    [Fact]
    public async Task The_staff_hear_at_once_that_no_owner_can_sign_in_over_the_internet()
    {
        await _cloud.Pair.Cloud.TamperAsync("online_accounts", "DELETE FROM online_accounts");
        var asked = await AskAsync(await OrderAsync(), 500);
        await _cloud.Pair.SendAllAsync();
        await ReceiveAsync();
        Assert.Equal(OwnerQuestionState.NobodyThere, (await ReadAsync(asked)).State);
    }

    [Fact]
    public async Task A_sale_without_an_order_can_be_asked_about_too_until_it_is_paid()
    {
        var sale = Till.Example(Till.Pay(PaymentMethod.Cash, 1_740)) with { BillDiscount = 500 };
        Assert.Equal("permission.missing", await Till.RefusalAsync(new CompleteSale(sale)));
        var asked = await Till.SendAsync(new AskOwners(Guid.NewGuid(), sale.SaleId, 500, "Regular guest"));
        Assert.Null(asked.Total);
        await _cloud.Pair.SendAllAsync();
        Assert.Single(await ListAsync());
        await AnswerAsync(asked, isApproved: true);
        await ReceiveAsync();
        await Till.SendAsync(new CompleteSale(sale));
        Assert.Equal(1, await CountApprovalsAsync());
    }

    [Fact]
    public async Task Only_an_owner_of_the_branch_sees_and_answers_a_question_and_support_answers_nothing()
    {
        var asked = await AskAsync(await OrderAsync(), 500);
        await _cloud.Pair.SendAllAsync();
        var second = await _cloud.AddSiteAsync(_owner.Business, "Second");

        // From the page of another branch, it is still seen. But the answer has to go to the right one.
        (var first, _owner.Site) = (_owner.Site, second);
        Assert.Single(await ListAsync());
        Assert.Equal("owners.question-ended", await _owner.RefusalAsync("commands/AnswerOwnerQuestion", new { questionId = asked.QuestionId, isApproved = true }));

        await using (var transaction = await _cloud.Pair.CloudDatabase.BeginAsync(_owner.Business, first, Cancel))
        {
            var settings = (await transaction.Settings.FindLatestAsync(Cancel))!;
            await transaction.Settings.AddAsync(
                settings with { Staff = [new StaffMember(_owner.User, "Ayesha", StaffRole.Manager), new StaffMember(Guid.NewGuid(), "Bilal", StaffRole.Owner)] }, Cancel);
            await transaction.CommitAsync();
        }

        Assert.Empty(await ListAsync());
        _owner.Site = first;
        Assert.Equal("online.owners-only", await _owner.RefusalAsync("commands/AnswerOwnerQuestion", new { questionId = asked.QuestionId, isApproved = true }));
    }

    [Theory]
    [InlineData(0, "Late", "discount.amount-invalid")]
    [InlineData(10, " ", "discount.reason-missing")]
    public async Task A_question_needs_an_amount_and_a_reason(int amount, string reason, string refusal) =>
        Assert.Equal(refusal, await Till.RefusalAsync(new AskOwners(Guid.NewGuid(), Guid.NewGuid(), amount, reason)));

    private static SaleDraft Sale(OrderDraft order, params Payment[] payments) => new(Guid.NewGuid(), order.OrderId, order.Lines, 0, payments);

    private async Task<OrderDraft> OrderAsync()
    {
        var order = new OrderDraft(Guid.NewGuid(), "counter", [Till.Line(Till.Large, 1)], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), []);
        await Till.SendAsync(new PlaceOrder(order));
        return order;
    }

    private Task<OwnerQuestion> AskAsync(OrderDraft order, decimal amount) =>
        Till.SendAsync(new AskOwners(Guid.NewGuid(), order.OrderId, amount, " Waited too long ", "Table 9"));

    private Task<OwnerQuestion> ReadAsync(OwnerQuestion question) => Till.Site.AskAsync(new ReadOwnerQuestion(question.QuestionId));

    private async Task<JsonElement[]> ListAsync() => [.. (await _owner.AskAsync("ListOwnerQuestions")).EnumerateArray()];

    private Task<JsonElement> AnswerAsync(OwnerQuestion question, bool isApproved) => _owner.DoAsync("AnswerOwnerQuestion", new { questionId = question.QuestionId, isApproved });

    /// <summary>What the cloud has for the site.</summary>
    private Task<IReadOnlyList<OwnerAnswer>> AnswersAsync() =>
        new RequestReader(_cloud.Pair.CloudDatabase, Till.Site.Time).ReadOwnerAnswersAsync(Till.Site.Business, Till.Site.Site, Cancel);

    private async Task ReceiveAsync() => await Till.SendAsync(new ReceiveRequests([]) { OwnerAnswers = await AnswersAsync() });

    private async Task<bool> IsNewsAsync() =>
        await new WaitingRequests(Till.Site.Database, Till.Site.Business, Till.Site.Site).IsNewsAsync(RequestList.Create([], [], await AnswersAsync()), Cancel);

    private Task<int> CountApprovalsAsync() => Till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM discount_approvals");
}
