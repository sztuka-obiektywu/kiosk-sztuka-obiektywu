using System.Runtime.InteropServices;
using System.Windows.Threading;
using Kiosk.Core;

namespace Kiosk;

/// <summary>Low-level keyboard hook on its own thread, so a busy UI never makes Windows drop it.</summary>
sealed class KeyboardHook : IDisposable
{
    delegate IntPtr Proc(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string? name);

    readonly Proc _proc;
    readonly Thread _thread;
    Dispatcher? _dispatcher;
    IntPtr _hook;

    public KeyboardHook()
    {
        _proc = OnKey;
        using var ready = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            _dispatcher = Dispatcher.CurrentDispatcher;
            _hook = SetWindowsHookEx(13 /* WH_KEYBOARD_LL */, _proc, GetModuleHandle(null), 0);
            ready.Set();
            Dispatcher.Run();
            UnhookWindowsHookEx(_hook);
        }) { IsBackground = true, Priority = ThreadPriority.Highest };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        ready.Wait();
    }

    static bool IsDown(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    IntPtr OnKey(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0)
        {
            var vk = Marshal.ReadInt32(data);
            var scan = Marshal.ReadInt32(data, 4);
            var down = message is 0x100 or 0x104;
            var block = down
                ? KeyFilter.BlockKeyDown(vk, scan, IsDown(0x11), IsDown(0x12), IsDown(0xA5), IsDown(0x5B) || IsDown(0x5C))
                : vk is 0x5B or 0x5C; // other releases pass, so no key stays stuck
            if (block) return 1;
        }
        return CallNextHookEx(_hook, code, message, data);
    }

    public void Dispose()
    {
        _dispatcher?.InvokeShutdown();
        _thread.Join(1000);
    }
}
