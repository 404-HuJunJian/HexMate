using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace HexMate.Services;

internal static class Win
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? name, string? title);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int show);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr h, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLongW(IntPtr h, int index, int value);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint id);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out RECT rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref POINT origin);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr h, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr from, int sx, int sy, uint flags);
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    private delegate bool MonitorCallback(IntPtr monitor, IntPtr hdc, ref RECT r, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorCallback callback, IntPtr data);
    public static List<Rect> Monitors()
    {
        var rects = new List<Rect>();
        bool Add(IntPtr h, IntPtr dc, ref RECT r, IntPtr data)
        {
            var bounds = new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
            if (bounds.X == 0 && bounds.Y == 0) rects.Insert(0, bounds); else rects.Add(bounds);
            return true;
        }
        EnumDisplayMonitors(0, 0, Add, 0); return rects;
    }
    public static void RestoreExisting()
    {
        var hwnd = FindWindow(null, "海克斯搭档");
        if (hwnd == 0) return;
        if (IsIconic(hwnd)) ShowWindow(hwnd, 9);
        SetForegroundWindow(hwnd);
    }
    public static void ClickThrough(Window w, bool enable)
    {
        IntPtr h = new WindowInteropHelper(w).Handle;
        const int flags = 0x20 | 0x08000000 | 0x80; // transparent, no activation, tool window
        int old = GetWindowLongW(h, -20);
        SetWindowLongW(h, -20, enable ? old | flags : (old & ~flags) | 0x80);
    }
    public static IntPtr ForegroundGame()
    {
        try
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == 0 || IsIconic(hwnd)) return 0;
            GetWindowThreadProcessId(hwnd, out uint pid);
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName.Equals("League of Legends", StringComparison.OrdinalIgnoreCase) ? hwnd : 0;
        }
        catch { return 0; }
    }
    // Read visible client pixels only while the user has opted in and the game has focus.
    // A context switch or unsupported capture cancels the sample. Never save the frame.
    public static BitmapSource? VisibleGame(IntPtr hwnd)
    {
        if (hwnd == 0 || hwnd != ForegroundGame() || !GetClientRect(hwnd, out var r)) return null;
        int w = r.Right, h = r.Bottom;
        var pt = new POINT();
        if (w < 900 || h < 500 || w > 7680 || h > 4320 || !ClientToScreen(hwnd, ref pt)) return null;
        IntPtr src = GetDC(0);
        if (src == 0) return null;
        IntPtr dest = 0, bitmap = 0, prev = 0;
        try
        {
            dest = CreateCompatibleDC(src); bitmap = CreateCompatibleBitmap(src, w, h);
            if (dest == 0 || bitmap == 0) return null;
            prev = SelectObject(dest, bitmap);
            if (!BitBlt(dest, 0, 0, w, h, src, pt.X, pt.Y, 0x00CC0020) || GetForegroundWindow() != hwnd) return null;
            var frame = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(Math.Min(2048, w), Math.Min(h, (int)(2048.0 * h / w))));
            frame.Freeze(); return frame;
        }
        finally
        {
            if (prev != 0) SelectObject(dest, prev);
            if (bitmap != 0) DeleteObject(bitmap);
            if (dest != 0) DeleteDC(dest);
            ReleaseDC(0, src);
        }
    }
}
