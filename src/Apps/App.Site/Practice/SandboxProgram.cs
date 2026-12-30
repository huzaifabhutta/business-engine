using App.Updates.Programs;

namespace App.Site.Practice;

/// <summary>The sandbox as a program of its own. It does what the real server says, and ends together with it.</summary>
internal static class SandboxProgram
{
    /// <summary>Runs until the input ends.</summary>
    /// <param name="options">The options of the sandbox.</param>
    /// <param name="input">What the real server says.</param>
    /// <param name="output">Where to answer.</param>
    /// <exception cref="IOException">It cannot start.</exception>
    public static async Task<int> RunAsync(SiteNodeOptions options, TextReader input, TextWriter output)
    {
        var node = await SiteNode.StartAsync(options).ConfigureAwait(false);
        await using (node.ConfigureAwait(false))
        {
            if (node.Damage is { } damage) throw new IOException($"The test database is damaged. Open it again to make it anew. {damage}");
            await SayAsync($"{SandboxLines.Ready}{node.Address}").ConfigureAwait(false);
            var isOpened = false;
            while (await input.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                if (!line.StartsWith(SandboxLines.Networks, StringComparison.Ordinal))
                {
                    Follow(node, line);
                    continue;
                }

                await node.Sharing.FollowAsync(line[SandboxLines.Networks.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries)).ConfigureAwait(false);

                // Nobody reads it a second time.
                if (!isOpened) await SayAsync(SandboxLines.Opened).ConfigureAwait(false);
                isOpened = true;
            }

            return SiteExit.Done;
        }

        async Task SayAsync(string line)
        {
            await output.WriteLineAsync(line).ConfigureAwait(false);
            await output.FlushAsync().ConfigureAwait(false);
        }
    }

    private static void Follow(SiteNode node, string line)
    {
        switch (line)
        {
            case SandboxLines.Closing: node.SayClosing(); break;
            case SandboxLines.Print: node.Printing?.Allow(true); break;
            case SandboxLines.PrintNothing: node.Printing?.Allow(false); break;
        }
    }
}
