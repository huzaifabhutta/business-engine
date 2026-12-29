using System.Diagnostics;
using Engine.Contracts.Tax;

namespace App.Site.Tests.Taxes;

public sealed class TaxTroubleTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_program_that_stops_while_it_waits_for_an_answer_stops_soon_and_does_not_send_again()
    {
        await using var service = await PunjabSimulator.StartAsync();
        service.Next = PunjabSimulator.Behaviour.Hang;
        await using var node = await TestNode.OpenAsync(service.Address);
        var sale = await TaxSendingTests.SellAsync(node);
        for (var i = 0; service.Received.Length == 0; i++)
        {
            Assert.True(i < 500, "Nothing was sent.");
            await Task.Delay(20, Cancel);
        }

        var started = Stopwatch.GetTimestamp();
        await node.RestartAsync();
        Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(10), $"{Stopwatch.GetElapsedTime(started)}");

        service.Next = PunjabSimulator.Behaviour.Accept;
        await TaxSendingTests.WaitAsync(node, sale, TaxStatus.Uncertain);
        await TaxSendingTests.WaitAsync(node, await TaxSendingTests.SellAsync(node), TaxStatus.Issued);
        Assert.Equal(["LHR-1-000001", "LHR-1-000002"], service.Received.Select(TaxSendingTests.NumberOf));
    }

    [Theory]
    [InlineData(PunjabSimulator.Behaviour.Refuse, TaxStatus.Rejected, "Wrong POSID (401)")]
    [InlineData(PunjabSimulator.Behaviour.Hang, TaxStatus.Uncertain, TaxReasons.NoAnswer)]
    [InlineData(PunjabSimulator.Behaviour.HangUp, TaxStatus.Uncertain, TaxReasons.NoAnswer)]
    [InlineData(PunjabSimulator.Behaviour.Babble, TaxStatus.Uncertain, TaxReasons.AnswerUnclear)]
    public async Task Every_way_to_fail_ends_in_the_right_status_and_no_second_request(PunjabSimulator.Behaviour behaviour, TaxStatus status, string message)
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await TestNode.OpenAsync(service.Address);
        node.TaxTimes = node.TaxTimes with { Answer = TimeSpan.FromMilliseconds(300) };
        await node.RestartAsync();
        service.Next = behaviour;

        Assert.Equal(new TaxResult(status, null, null, message), await TaxSendingTests.WaitAsync(node, await TaxSendingTests.SellAsync(node), status));
        await Task.Delay(500, Cancel);
        Assert.Single(service.Received);
    }
}
