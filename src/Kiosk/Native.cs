using System.Runtime.InteropServices;
using System.Text;
using Kiosk.Core;

namespace Kiosk;

static class Native
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string? title);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] public static extern IntPtr SetFocus(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr window);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint from, uint to, bool attach);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int max);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);

    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerStatus status);
    [StructLayout(LayoutKind.Sequential)] struct PowerStatus { public byte AcLine, Flag, Percent, Saver; public uint LifeTime, FullLifeTime; }

    public static Battery? Battery() =>
        GetSystemPowerStatus(out var s) ? Kiosk.Core.Battery.From(s.AcLine, s.Flag, s.Percent) : null;

    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size; public uint Tick; }

    public static void SetTaskbarVisible(bool visible)
    {
        foreach (var cls in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            for (var bar = FindWindowEx(0, 0, cls, null); bar != 0; bar = FindWindowEx(0, bar, cls, null))
                ShowWindow(bar, visible ? 5 : 0);
    }

    public static TimeSpan IdleTime()
    {
        var info = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        return GetLastInputInfo(ref info)
            ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Tick))
            : TimeSpan.Zero;
    }

    public static void KeepAwake(bool on) => SetThreadExecutionState(on ? 0x80000000 | 0x1 | 0x2 : 0x80000000);

    /// <summary>Takes the focus back if a window that is not part of the kiosk got it.</summary>
    public static bool KeepInFront(IntPtr kiosk)
    {
        var other = GetForegroundWindow();
        if (other == 0 || other == kiosk || GetAncestor(other, 3 /* root owner */) == kiosk && !IsDialog(other)) return false;

        var thread = GetWindowThreadProcessId(other, out _);
        // File, print and save dialogs would open the disk: close them.
        if (IsDialog(other)) PostMessage(other, 0x0010 /* WM_CLOSE */, 0, 0);

        var mine = GetCurrentThreadId();
        AttachThreadInput(mine, thread, true);
        BringWindowToTop(kiosk);
        SetForegroundWindow(kiosk);
        AttachThreadInput(mine, thread, false);
        return true;
    }

    static bool IsDialog(IntPtr window)
    {
        var name = new StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        return name.ToString() == "#32770";
    }
}
