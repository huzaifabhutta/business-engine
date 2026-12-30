namespace App.Site;

/// <summary>Which version of the program this is.</summary>
public static class ProgramVersion
{
    /// <summary>Three numbers, for example "1.2.0". They stand in one place for all programs, in Directory.Build.props.</summary>
    public static string Current { get; } = typeof(ProgramVersion).Assembly.GetName().Version!.ToString(3);
}
