using App.Updates.Exchange;
using App.Updates.Packages;

namespace App.Updates.Tests;

public sealed class UpdateFolderTests : IDisposable
{
    private readonly DirectoryInfo _data = Directory.CreateTempSubdirectory("engine-update-folder");

    public void Dispose() => _data.Delete(recursive: true);

    [Fact]
    public async Task An_update_that_is_taken_back_while_someone_looks_for_it_is_just_not_there()
    {
        var updates = new UpdateFolder(_data.FullName);
        var signed = new SignedPackage("{}", "unknown").Write();
        using var stop = new CancellationTokenSource();
        var look = Task.Run(() =>
        {
            var (found, missed) = (0, 0);
            while (!stop.IsCancellationRequested) _ = updates.Find() is null ? missed++ : found++;
            return (found, missed);
        }, TestContext.Current.CancellationToken);
        for (var i = 0; i < 2_000 && !look.IsCompleted; i++)
        {
            var folder = Directory.CreateDirectory(updates.Path).FullName;
            await File.WriteAllTextAsync(Path.Combine(folder, "new.part"), signed, TestContext.Current.CancellationToken);
            File.Move(Path.Combine(folder, "new.part"), Path.Combine(folder, "new.json"));
            updates.Clear();
        }

        await stop.CancelAsync();
        var (seen, gone) = await look;
        Assert.True(seen > 0 && gone > 0);
    }
}
