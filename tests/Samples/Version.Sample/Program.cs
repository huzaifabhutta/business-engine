namespace Version.Sample;

/// <summary>
/// Stands for one version of the real program. The file "does.txt" beside it says what it does at each start: one line for each, and the
/// last one for all that follow. It writes down each start in the data folder.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        var data = args[Array.IndexOf(args, "--data") + 1];
        var isTrial = args.Contains("--trial");
        var diary = Path.Combine(data, "starts.txt");
        var version = Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
        var count = File.Exists(diary) ? File.ReadAllLines(diary).Count(l => l.StartsWith($"{version} ", StringComparison.Ordinal)) : 0;
        File.AppendAllText(diary, $"{version} {(isTrial ? "trial" : "start")}\n");

        var all = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "does.txt"));
        var step = all[Math.Min(count, all.Length - 1)].Split(' ');
        if (isTrial) File.AppendAllText(Path.Combine(data, "site.db"), $"changed by {version}\n");
        switch (step[0])
        {
            case "end": return int.Parse(step[1], System.Globalization.CultureInfo.InvariantCulture);
            case "hang": Thread.Sleep(Timeout.Infinite); return 0;
            default:
                while (Console.In.Read() >= 0)
                {
                }

                File.AppendAllText(diary, $"{version} clean\n");
                return 0;
        }
    }
}
