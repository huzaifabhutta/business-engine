using Microsoft.Extensions.Logging.Abstractions;

namespace App.Site.Printing.Tests;

public sealed class PrintingStopTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("printing-stop-");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public async Task Printing_has_not_stopped_while_it_still_looks_for_the_site_in_the_records()
    {
        using var folder = DataFolder.Open(_folder.FullName);
        var printing = new SitePrinting(folder, new SiteNodeOptions(_folder.FullName), NullLogger<SitePrinting>.Instance);
        var (isLooking, goOn) = (new TaskCompletionSource(), new TaskCompletionSource());
        printing.Start(async stop =>
        {
            isLooking.SetResult();
            await goOn.Task;
            throw new OperationCanceledException(stop);
        });
        await isLooking.Task;

        // No printer is linked, so nobody else waits for it.
        var stopped = printing.DisposeAsync().AsTask();
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.False(stopped.IsCompleted);
        goOn.SetResult();
        await stopped.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }
}
