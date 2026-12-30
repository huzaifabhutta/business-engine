using System.Runtime.InteropServices;

namespace App.Windows.Running;

/// <summary>The window with typed lines, for the few things that support does by hand.</summary>
internal static partial class TextWindow
{
    /// <summary>Opens it. A program with a window of its own has none.</summary>
    public static void Open() => AllocConsole();

    /// <summary>Leaves the words there until someone has read them.</summary>
    public static void WaitForReader()
    {
        Console.WriteLine();
        Console.Write("Press Enter to close.");
        Console.ReadLine();
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllocConsole();
}
