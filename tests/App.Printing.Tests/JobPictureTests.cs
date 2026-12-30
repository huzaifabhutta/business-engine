using App.Printing.Layout;
using Engine.Contracts.Jobs;

namespace App.Printing.Tests;

public sealed class JobPictureTests
{
    private static readonly JobInfo Example = new(
        Guid.Empty,
        new QueueJob("Tandoor", "CANCELLED · منسوخ: Table 12", [new(2, "چکن کڑاہی (فل)", "بغیر مرچ"), new(1.5m, "Seekh kabab with a very long name indeed", null), new(null, "Hurry", null)]),
        JobState.Waiting, new DateTimeOffset(2026, 12, 29, 15, 5, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("58mm")]
    [InlineData("80mm")]
    [InlineData("A4")]
    public void The_paper_says_where_for_whom_what_and_how(string paper)
    {
        var all = string.Join(' ', Draw(Example, paper).Select(t => t.Text));
        foreach (var text in new[] { "Tandoor", "منسوخ:", "Table 12", "29-12 20:05", "2 ×", "چکن کڑاہی (فل)", "بغیر مرچ", "1.5 ×", "Seekh", "indeed", "Hurry" })
            Assert.Contains(text, all, StringComparison.Ordinal);
        Assert.DoesNotContain(JobPicture.Reprint, all, StringComparison.Ordinal);
        foreach (var mark in JobPicture.Test) Assert.DoesNotContain(mark, all, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("58mm")]
    [InlineData("80mm")]
    public void A_test_says_before_anything_else_and_in_both_languages_that_nobody_should_make_it(string paper)
    {
        var all = string.Join(' ', Draw(Example with { State = JobState.Printed }, paper, isTest: true).Select(t => t.Text));
        Assert.StartsWith(string.Join(' ', JobPicture.Test), all, StringComparison.Ordinal);
        Assert.Contains("Table 12", all, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(JobState.MayHavePrinted)]
    [InlineData(JobState.Printed)]
    public void A_job_that_may_be_there_twice_says_so_first(JobState state) =>
        Assert.Equal(JobPicture.Reprint, Draw(Example with { State = state }, "58mm")[0].Text);

    [Fact]
    public void Each_line_is_read_in_its_own_direction()
    {
        var texts = Draw(Example, "80mm");
        Assert.True(texts.Single(t => t.Text == "چکن کڑاہی (فل)").IsRightToLeft);
        Assert.False(texts.Single(t => t.Text == "Hurry").IsRightToLeft);
        Assert.All(texts.Where(t => t.Text.EndsWith('×')), t => Assert.False(t.IsRightToLeft));
    }

    [Fact]
    public void What_to_do_is_larger_than_the_rest()
    {
        var texts = Draw(Example, "80mm");
        Assert.True(Height("Hurry") > 1.4 * Height("Tandoor"));

        float Height(string text) => texts.Where(t => t.Text == text).Select(t => t.Bottom - t.Top).Single();
    }

    private static IReadOnlyList<PlacedText> Draw(JobInfo job, string paper, bool isTest = false)
    {
        JobPicture.Draw(job, PaperSize.All.Single(p => p.Name == paper), SampleReceipts.Lahore, isTest, out var texts);
        return texts;
    }
}
