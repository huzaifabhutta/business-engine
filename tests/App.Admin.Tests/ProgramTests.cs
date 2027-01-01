using System.Diagnostics;
using Engine.Storage.Tests;

namespace App.Admin.Tests;

/// <summary>Whoever starts the program at the server reads what is wrong, in one sentence.</summary>
public sealed class ProgramTests(PostgresServer server)
{
    private const string GoodKey = "00112233445566778899aabbccddeeff00112233445566778899aabbccddeeff";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("a key of my own", "64 digits")]
    [InlineData(GoodKey, "does not exist")]
    public async Task A_wrong_key_or_database_is_named_and_nobody_is_told_to_send_a_link(string key, string expected)
    {
        var (code, output, error) = await RunAsync(key, "--invite", "huma", "Huma");
        Assert.Equal((1, string.Empty), (code, output));
        Assert.Contains(expected, error, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_its_settings_it_explains_itself()
    {
        var (code, _, error) = await RunAsync(string.Empty);
        Assert.Equal(2, code);
        Assert.Contains("ENGINE_DATABASE_OWNER", error, StringComparison.Ordinal);
    }

    private async Task<(int Code, string Output, string Error)> RunAsync(string key, params string[] args)
    {
        var start = new ProcessStartInfo(DotnetProgram.Path, [Path.Combine(AppContext.BaseDirectory, "App.Admin.dll"), .. args]) { RedirectStandardOutput = true, RedirectStandardError = true };
        start.Environment["ENGINE_DATABASE"] = start.Environment["ENGINE_DATABASE_OWNER"] = server.ConnectionString("nothing_here", "owner");
        start.Environment["ENGINE_SECRET_KEY"] = key;
        using var program = Process.Start(start)!;
        var (output, error) = (program.StandardOutput.ReadToEndAsync(Cancel), program.StandardError.ReadToEndAsync(Cancel));
        await program.WaitForExitAsync(Cancel);
        return (program.ExitCode, await output, await error);
    }
}
