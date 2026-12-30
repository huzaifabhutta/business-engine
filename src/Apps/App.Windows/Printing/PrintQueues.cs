using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace App.Windows.Printing;

/// <summary>The few functions of the Windows print queues that are needed. The numbers are those of the documentation of Windows (winspool.h).</summary>
internal static partial class PrintQueues
{
    private const string Library = "winspool.drv";

    [LibraryImport(Library, EntryPoint = "OpenPrinterW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial bool Open(string name, out QueueHandle queue, nint defaults);

    [LibraryImport(Library, EntryPoint = "ClosePrinter")]
    [return: MarshalAs(UnmanagedType.Bool)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial bool Close(nint queue);

    [LibraryImport(Library, EntryPoint = "EnumPrintersW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial bool List(int kinds, string? server, int level, Span<byte> buffer, int size, out int needed, out int count);

    [LibraryImport(Library, EntryPoint = "GetPrinterW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial bool Read(QueueHandle queue, int level, Span<byte> buffer, int size, out int needed);

    [LibraryImport(Library, EntryPoint = "StartDocPrinterW", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int Start(QueueHandle queue, int level, in Document document);

    [LibraryImport(Library, EntryPoint = "WritePrinter", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial bool Write(QueueHandle queue, ReadOnlySpan<byte> bytes, int count, out int written);

    [LibraryImport(Library, EntryPoint = "EndDocPrinter", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial bool End(QueueHandle queue);

    [LibraryImport(Library, EntryPoint = "AbortPrinter", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial bool Abort(QueueHandle queue);

    [LibraryImport(Library, EntryPoint = "GetJobW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial bool ReadEntry(QueueHandle queue, int entry, int level, Span<byte> buffer, int size, out int needed);

    [LibraryImport(Library, EntryPoint = "SetJobW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial bool ChangeEntry(QueueHandle queue, int entry, int level, nint details, int change);

    /// <summary>What is printed (DOC_INFO_1).</summary>
    /// <param name="Name">The address of its name.</param>
    /// <param name="File">Nothing, because it goes to the printer.</param>
    /// <param name="Kind">The address of the kind of data.</param>
    [StructLayout(LayoutKind.Sequential)]
    public readonly record struct Document(nint Name, nint File, nint Kind);

    /// <summary>An open queue.</summary>
    public sealed class QueueHandle() : SafeHandleZeroOrMinusOneIsInvalid(ownsHandle: true)
    {
        /// <inheritdoc/>
        protected override bool ReleaseHandle() => PrintQueues.Close(handle);
    }
}
