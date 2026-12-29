using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Engine.Contracts.Events;
using Engine.Contracts.Items;

namespace App.Site.Tests;

public sealed class SiteNodeTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public void Pins_take_as_long_to_try_out_as_the_advice_says() =>
        Assert.Equal((600_000, 600_000), (new SiteNodeOptions("").PinRounds, SiteNodeOptions.Read(["--address", "http://127.0.0.1:0"])!.PinRounds));

    [Fact]
    public async Task A_node_that_is_started_again_has_the_same_id_and_records()
    {
        await using var node = await TestNode.OpenAsync();
        var before = await node.Counter.AskAsync(new ListChanges(0));
        await node.RestartAsync();
        var after = await node.Counter.AskAsync(new ListChanges(0));
        Assert.Equal((before.NodeId, before.Latest), (after.NodeId, after.Latest));
        Assert.Equal("Tea", Assert.Single(await node.Counter.AskAsync(new FindItems("tea"))).Name);
    }

    [Fact]
    public async Task Two_programs_cannot_use_the_same_folder()
    {
        await using var node = await TestNode.StartAsync();
        var problem = await Assert.ThrowsAsync<IOException>(() => SiteNode.StartAsync(node.Options(), Cancel));
        Assert.Contains("already running", problem.Message, StringComparison.Ordinal);

        using var program = Start("--data", node.Folder, "--address", "http://127.0.0.1:0");
        Assert.Contains("already running", await program.StandardError.ReadToEndAsync(Cancel), StringComparison.Ordinal);
        await program.WaitForExitAsync(Cancel);
        Assert.Equal(1, program.ExitCode);
    }

    [Theory]
    [InlineData(true, "missing")]
    [InlineData(false, "damaged")]
    public async Task A_node_does_not_invent_a_new_id_for_an_old_database(bool isMissing, string expected)
    {
        await using var node = await TestNode.StartAsync();
        await node.Node.DisposeAsync();
        var file = Path.Combine(node.Folder, "node-id");
        if (isMissing) File.Delete(file);
        else await File.WriteAllTextAsync(file, "0199", Cancel);

        var problem = await Assert.ThrowsAsync<IOException>(() => SiteNode.StartAsync(node.Options(), Cancel));
        Assert.Contains(expected, problem.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_node_also_runs_as_a_program_of_its_own_and_only_listens_to_this_computer()
    {
        var folder = Directory.CreateTempSubdirectory("engine-program");
        using var program = Start("--data", folder.FullName, "--address", "http://127.0.0.1:0");
        try
        {
            var ready = await program.StandardOutput.ReadLineAsync(Cancel).AsTask().WaitAsync(TimeSpan.FromSeconds(20), Cancel);
            using var http = new HttpClient();
            var health = await http.GetFromJsonAsync<JsonElement>($"{ready!["Ready at ".Length..]}v1/health", Cancel);
            Assert.Equal("ready", health.GetProperty("status").GetString());
        }
        finally
        {
            program.Kill();
            await program.WaitForExitAsync(CancellationToken.None);
            folder.Delete(recursive: true);
        }

        Assert.Equal("http://127.0.0.1:5080", SiteNodeOptions.Read([])!.Address);
    }

    [Theory]
    [InlineData("--data")]
    [InlineData("--port", "80")]
    public void Words_that_are_not_understood_stop_the_start(params string[] args) => Assert.Null(SiteNodeOptions.Read(args));

    private static Process Start(params string[] args) => Process.Start(new ProcessStartInfo(
        DotnetProgram.Path,
        [Path.Combine(AppContext.BaseDirectory, "App.Site.dll"), .. args])
    { RedirectStandardOutput = true, RedirectStandardError = true })!;
}
