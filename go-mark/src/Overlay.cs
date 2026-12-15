using System.ComponentModel;
using System.Runtime.InteropServices;

namespace GoMark;

/// <summary>Borderless, topmost, click-through window that never takes focus (plain Win32).</summary>
public sealed class Overlay : IDisposable
{
    private readonly Marker _marker;
    private readonly WndProc _wndProc;          // held so the callback is not garbage collected
    private readonly IntPtr _window;

    public int X { get; }
    public int Y { get; }
    public int ScreenWidth { get; }
    public int ScreenHeight { get; }

    public Overlay(Marker marker, Corner corner)
    {
        _marker = marker;
        // Physical pixels, whatever the display scaling. Must come before any window.
        if (!SetProcessDpiAwarenessContext(new IntPtr(-4))) SetProcessDPIAware();
        timeBeginPeriod(1);

        ScreenWidth = GetSystemMetrics(0);
        ScreenHeight = GetSystemMetrics(1);
        X = corner is Corner.TopRight or Corner.BottomRight ? ScreenWidth - marker.Width : 0;
        Y = corner is Corner.BottomLeft or Corner.BottomRight ? ScreenHeight - marker.Height : 0;

        _wndProc = HandleMessage;
        var cls = new WNDCLASSEX
        {
            cbSize = Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = GetModuleHandle(null),
            lpszClassName = "GoMarkOverlay",
        };
        if (RegisterClassEx(ref cls) == 0) throw new Win32Exception();

        const int topmost = 0x8, toolWindow = 0x80, noActivate = 0x08000000, clickThrough = 0x20, layered = 0x80000;
        const int popup = unchecked((int)0x80000000);
        _window = CreateWindowEx(topmost | toolWindow | noActivate | clickThrough | layered,
            cls.lpszClassName, "go-mark", popup, X, Y, marker.Width, marker.Height,
            IntPtr.Zero, IntPtr.Zero, cls.hInstance, IntPtr.Zero);
        if (_window == IntPtr.Zero) throw new Win32Exception();

        SetLayeredWindowAttributes(_window, 0, 255, 0x2);     // fully opaque
        ShowWindow(_window, 4);                               // show without activating
    }

    /// <summary>Wait for the next desktop composition.</summary>
    public static void WaitForComposition()
    {
        if (DwmFlush() != 0) Thread.Sleep(1);
    }

    /// <summary>Paint the marker's current pixels now.</summary>
    public void Present()
    {
        InvalidateRect(_window, IntPtr.Zero, false);
        UpdateWindow(_window);
        while (PeekMessage(out MSG msg, IntPtr.Zero, 0, 0, 1))
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }
    }

    /// <summary>Stay above windows opened later.</summary>
    public void KeepOnTop() => SetWindowPos(_window, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);

    /// <summary>
    /// Set when the window was asked to close (WM_CLOSE, as sent by `taskkill /im` without /f).
    /// The window is left for Dispose, so the program can stop normally and finish its log.
    /// </summary>
    public bool CloseRequested { get; private set; }

    private IntPtr HandleMessage(IntPtr hwnd, uint message, IntPtr w, IntPtr l)
    {
        if (message == 0x0010) { CloseRequested = true; return IntPtr.Zero; }  // WM_CLOSE
        if (message != 0x000F) return DefWindowProc(hwnd, message, w, l);     // only WM_PAINT

        IntPtr dc = BeginPaint(hwnd, out PAINTSTRUCT paint);
        var info = new BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = _marker.Width,
            biHeight = -_marker.Height,          // negative = top row first
            biPlanes = 1,
            biBitCount = 32,
        };
        SetDIBitsToDevice(dc, 0, 0, _marker.Width, _marker.Height, 0, 0, 0, _marker.Height,
            _marker.Pixels, ref info, 0);
        EndPaint(hwnd, ref paint);
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        DestroyWindow(_window);
        timeEndPeriod(1);
    }

    private delegate IntPtr WndProc(IntPtr hwnd, uint message, IntPtr w, IntPtr l);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public int cbSize, style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public IntPtr hInstance, hIcon, hCursor, hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct PAINTSTRUCT
    {
        public IntPtr hdc; public int fErase, left, top, right, bottom, fRestore, fIncUpdate;
        public long r0, r1, r2, r3;              // 32 reserved bytes
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassEx(ref WNDCLASSEX cls);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(int exStyle, string cls, string title, int style, int x, int y,
        int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int command);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool InvalidateRect(IntPtr h, IntPtr rect, bool erase);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PeekMessage(out MSG m, IntPtr h, uint min, uint max, uint remove);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr h, out PAINTSTRUCT paint);
    [DllImport("user32.dll")] private static extern bool EndPaint(IntPtr h, ref PAINTSTRUCT paint);
    [DllImport("gdi32.dll")]
    private static extern int SetDIBitsToDevice(IntPtr dc, int x, int y, int width, int height, int srcX, int srcY,
        int startScan, int scanLines, int[] bits, ref BITMAPINFOHEADER info, uint usage);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
    [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint ms);
}
