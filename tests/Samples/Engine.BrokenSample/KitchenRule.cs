using Modules.BrokenSample;

namespace Engine.BrokenSample;

/// <summary>Breaks every architecture rule on purpose, to prove that each one is caught.</summary>
public static class KitchenRule
{
    public static DateTimeOffset Clock() => DateTimeOffset.UtcNow;

    public static Guid RandomId() => Guid.NewGuid();

    public static bool ReadsFiles(string path) => File.Exists(path);

    public static int UsesModule() => SampleModule.Answer(1);

    public static double Imprecise(decimal amount) => (double)amount;

    public static object LoadsCode(string path) => System.Reflection.Assembly.LoadFrom(path);

    public static string Message() => "Ask the waiter";
}
