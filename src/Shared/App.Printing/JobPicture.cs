using System.Globalization;
using App.Printing.Layout;
using App.Printing.Text;
using Engine.Contracts.Jobs;

namespace App.Printing;

/// <summary>Draws a job in large letters, because it is read from a distance and in a hurry.</summary>
public static class JobPicture
{
    /// <summary>In both languages, because the paper does not know who reads it.</summary>
    internal const string Reprint = "REPRINT · دوبارہ";

    /// <summary>Nobody should work on a test, or give anything away for it.</summary>
    internal static readonly string[] Test = ["TEST · DO NOT MAKE", "آزمائشی · نہ بنائیں"];

    /// <summary>Draws a job.</summary>
    /// <param name="job">What it says.</param>
    /// <param name="paper">What fits on the paper.</param>
    /// <param name="zone">The time zone of the site.</param>
    /// <param name="isTest">Whether it is only a test, so that nobody should work on it.</param>
    /// <returns>The pages. A roll has one.</returns>
    public static IReadOnlyList<DotImage> Draw(JobInfo job, PaperSize paper, TimeZoneInfo zone, bool isTest) => Draw(job, paper, zone, isTest, out _);

    /// <summary>Also tells where each text is.</summary>
    internal static IReadOnlyList<DotImage> Draw(JobInfo job, PaperSize paper, TimeZoneInfo zone, bool isTest, out IReadOnlyList<PlacedText> texts)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(paper);
        var (usual, large) = (new TextStyle(paper.TextSize), new TextStyle(paper.TextSize * 1.5f, IsBold: true));
        using var writer = new PaperWriter(paper, isRightToLeft: false);
        foreach (var mark in isTest ? Test : []) writer.Stamp(mark, large);
        if (job.State != JobState.Waiting) writer.Stamp(Reprint, large);
        writer.Centre(job.Content.Title, large);
        writer.Pair(job.Content.Destination, TimeZoneInfo.ConvertTime(job.QueuedAt, zone).ToString("dd-MM HH:mm", CultureInfo.InvariantCulture), usual);
        writer.Rule();
        foreach (var line in job.Content.Lines)
        {
            var text = new Cell(line.Text, large, 1, Side.Start);
            if (line.Quantity is { } quantity) writer.Row(new Cell($"{quantity.ToString("0.###", CultureInfo.InvariantCulture)} ×", large, 0, Side.Start, IsNumber: true), text);
            else writer.Row(text);
            if (!string.IsNullOrWhiteSpace(line.Note)) writer.Row(new Cell(line.Note, usual with { IsBold = true }, 1, Side.Start));
            writer.Space(paper.TextSize / 3f);
        }

        writer.Rule();
        var pages = writer.Print();
        texts = writer.Texts;
        return pages;
    }
}
