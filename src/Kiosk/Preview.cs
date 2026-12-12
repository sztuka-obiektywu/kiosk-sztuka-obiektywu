#if DEBUG
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Kiosk.Core;

namespace Kiosk;

/// <summary>Debug builds only: opens both windows without any locking, takes pictures and reports.</summary>
static class Preview
{
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Box box);
    [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }

    public static async void Run(string home, string folder)
    {
        var log = new List<string>();
        try
        {
            Directory.CreateDirectory(folder);
            var settings = new KioskSettings { HomeUrl = home, IdleMinutes = 0 };
            var panel = new SettingsWindow(settings);
            panel.Show();
            await Task.Delay(1500);
            Shot(panel, Path.Combine(folder, "settings.png"));
            var scroller = (System.Windows.Controls.ScrollViewer)panel.FindName("Scroller");
            log.Add($"settings height: {panel.ActualHeight}, hidden by scrolling: {scroller.ScrollableHeight}");
            panel.SizeToContent = SizeToContent.Manual;
            panel.Height = 420;
            await Task.Delay(600);
            Shot(panel, Path.Combine(folder, "settings-small.png"));
            panel.Hide();

            var kiosk = new KioskWindow(settings, UrlPolicy.Create(home, [])!, locked: false);
            kiosk.Show();
            await Task.Delay(8000);
            var core = kiosk.Browser!.CoreWebView2;
            log.Add("home: " + core.Source);
            log.Add("battery: " + (Native.Battery()?.ToString() ?? "none"));
            log.Add("page width in CSS pixels: " + await core.ExecuteScriptAsync("window.innerWidth"));
            Shot(kiosk, Path.Combine(folder, "kiosk.png"));
            log.Add("scrollbar width: " + await core.ExecuteScriptAsync("window.innerWidth - document.documentElement.clientWidth"));
            await core.ExecuteScriptAsync("window.scrollTo({top:600,behavior:'instant'})");
            await Task.Delay(800);
            log.Add("scrolled to: " + await core.ExecuteScriptAsync("window.scrollY"));
            Shot(kiosk, Path.Combine(folder, "scrolled.png"));

            core.Navigate("https://example.com/");
            await Task.Delay(1200);
            Shot(kiosk, Path.Combine(folder, "blocked.png"));
            await Task.Delay(2500);
            log.Add("after external Navigate: " + core.Source);
            await core.ExecuteScriptAsync("window.open('https://example.org/'); location.href='https://example.net/'");
            await Task.Delay(3000);
            log.Add("after window.open + location: " + core.Source);
            log.Add("context menu cancelled: " + await core.ExecuteScriptAsync(
                "!document.body.dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true}))"));
            log.Add("file input click cancelled: " + await core.ExecuteScriptAsync(
                "(()=>{const i=document.createElement('input');i.type='file';document.body.appendChild(i);return !i.dispatchEvent(new MouseEvent('click',{bubbles:true,cancelable:true}))})()"));

            kiosk.Activate();
            kiosk.Browser.Focus();
            await Task.Delay(500);
            kiosk.OnExit(null, null);
            await Task.Delay(800);
            log.Add("password box focused: " + (System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.PasswordBox));
            Shot(kiosk, Path.Combine(folder, "exit.png"));
        }
        catch (Exception e) { log.Add(e.ToString()); }
        File.WriteAllLines(Path.Combine(folder, "report.txt"), log);
        Application.Current.Shutdown();
    }

    static void Shot(Window window, string path)
    {
        var handle = new WindowInteropHelper(window).Handle;
        GetWindowRect(handle, out var box);
        using var bitmap = new System.Drawing.Bitmap(box.Right - box.Left, box.Bottom - box.Top);
        using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
        {
            var dc = graphics.GetHdc();
            PrintWindow(handle, dc, 2 /* include DirectComposition content */);
            graphics.ReleaseHdc(dc);
        }
        bitmap.Save(path);
    }
}
#endif
