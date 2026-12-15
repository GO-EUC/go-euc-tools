using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace GoMark;

/// <summary>
/// The program is built as a Windows GUI program, so it has no console of its own.
/// This gives it one on request (--console) and a way to show help and errors.
/// </summary>
internal static class ConsoleHost
{
    /// <summary>Open a new console window and send Console output to it.</summary>
    public static void Open()
    {
        if (!OperatingSystem.IsWindows() || !AllocConsole()) return;
        Redirect();
    }

    /// <summary>
    /// Show help or an error: in the terminal the program was started from, if there is one,
    /// otherwise (started from Explorer, a shortcut or a task) in a message box.
    /// </summary>
    public static void Print(string text, bool isError)
    {
        if (!OperatingSystem.IsWindows())
        {
            (isError ? Console.Error : Console.Out).WriteLine(text);
            return;
        }
        if (AttachConsole(ParentProcess))
        {
            Redirect();
            (isError ? Console.Error : Console.Out).WriteLine(text);
        }
        else
        {
            MessageBoxW(IntPtr.Zero, text, "go-mark", isError ? 0x10u : 0x40u);
        }
    }

    private static void Redirect()
    {
        // A GUI program has no usable standard handles, so write to the console directly.
        IntPtr handle = CreateFileW("CONOUT$", 0x40000000, 0x2, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (handle == new IntPtr(-1)) return;
        var stream = new FileStream(new SafeFileHandle(handle, true), FileAccess.Write);
        var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
        Console.SetOut(writer);
        Console.SetError(writer);
    }

    private const uint ParentProcess = 0xFFFFFFFF;

    [DllImport("kernel32.dll")] private static extern bool AllocConsole();
    [DllImport("kernel32.dll")] private static extern bool AttachConsole(uint processId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security,
        uint disposition, uint flags, IntPtr template);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr window, string text, string caption, uint type);
}
