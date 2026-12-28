namespace Engine.TestSupport;

/// <summary>Runs a test on many random cases. A failure names the seed that repeats it.</summary>
internal static class RandomCases
{
    public static void Run(int count, Action<Random> test)
    {
        var first = Environment.TickCount;
        Parallel.For(0, count, i =>
        {
            var seed = unchecked(first + i);
            try
            {
                test(new Random(seed));
            }
            catch (Exception e)
            {
                throw new InvalidOperationException($"Failed with seed {seed}: {e.Message}", e);
            }
        });
    }

    /// <summary>A random amount with 2 decimal places.</summary>
    public static decimal Amount(this Random random, int highestRupees) => random.Next(0, (highestRupees * 100) + 1) / 100m;
}
