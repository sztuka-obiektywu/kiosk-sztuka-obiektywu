using System.Runtime.InteropServices;
using System.Windows;

namespace Kiosk;

static class Screens
{
    delegate bool Callback(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, Callback callback, IntPtr data);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref Info info);
    [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Info { public int Size; public Box Monitor, Work; public uint Flags; }

    /// <summary>Pixel bounds of every monitor except the primary one.</summary>
    public static List<Rect> Secondary()
    {
        var result = new List<Rect>();
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new Info { Size = Marshal.SizeOf<Info>() };
            if (GetMonitorInfo(monitor, ref info) && (info.Flags & 1) == 0)
                result.Add(new Rect(info.Monitor.Left, info.Monitor.Top,
                    info.Monitor.Right - info.Monitor.Left, info.Monitor.Bottom - info.Monitor.Top));
            return true;
        }, 0);
        return result;
    }
}
