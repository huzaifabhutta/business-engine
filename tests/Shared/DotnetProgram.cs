using System.Runtime.InteropServices;

namespace Engine.TestSupport;

/// <summary>The .NET that runs these tests, for starting another program with it.</summary>
internal static class DotnetProgram
{
    public static string Path => System.IO.Path.Combine(
        RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
}
