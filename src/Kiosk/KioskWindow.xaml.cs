using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Kiosk.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Kiosk;

public partial class KioskWindow : Window
{
    static readonly CultureInfo Polish = CultureInfo.GetCultureInfo("pl-PL");

    // Stops context menu, copying, dragging and the Windows file picker inside pages.
    const string PageGuard = """
        (() => {
          const stop = e => { e.preventDefault(); e.stopImmediatePropagation(); };
          const field = t => t && t.closest && t.closest('input,textarea,[contenteditable=""],[contenteditable=true]');
          for (const n of ['contextmenu','dragstart','drop','dragover','copy','cut']) window.addEventListener(n, stop, true);
          window.addEventListener('selectstart', e => { if (!field(e.target)) stop(e); }, true);
          const isFile = t => t instanceof HTMLInputElement && t.type === 'file';
          window.addEventListener('click', e => {
            const t = e.composedPath()[0], label = t && t.closest && t.closest('label');
            if (isFile(t) || (label && isFile(label.control))) stop(e);
          }, true);
          for (const name of ['click','showPicker']) {
            const original = HTMLInputElement.prototype[name];
            if (original) HTMLInputElement.prototype[name] = function () { if (!isFile(this)) return original.apply(this, arguments); };
          }
          for (const name of ['showOpenFilePicker','showSaveFilePicker','showDirectoryPicker'])
            if (name in window) window[name] = () => Promise.reject(new DOMException('blocked', 'AbortError'));
          window.print = () => {};
          // No scrollbars; wheel, touchpad, touch and arrow keys still scroll.
          // An adopted sheet also works on pages that forbid inline styles.
          const bars = new CSSStyleSheet();
          bars.replaceSync('*{scrollbar-width:none!important}::-webkit-scrollbar{display:none!important}');
          const hide = () => { if (!document.adoptedStyleSheets.includes(bars)) document.adoptedStyleSheets = [...document.adoptedStyleSheets, bars]; };
          hide();
          window.addEventListener('load', hide);
        })();
        """;

    readonly KioskSettings _settings;
    readonly UrlPolicy _policy;
    readonly bool _locked;
    readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(300) };
    readonly List<Window> _covers = [];
    KeyboardHook? _hook;
    CoreWebView2Environment? _environment;
    bool _mayClose, _idleHandled, _opening;
    DateTime _noticeUntil, _retryAt, _exitUntil;

    internal WebView2? Browser { get; private set; }

    public KioskWindow(KioskSettings settings, UrlPolicy policy, bool locked = true)
    {
        InitializeComponent();
        (_settings, _policy, _locked) = (settings, policy, locked);
        if (!locked)
        {
            (WindowState, WindowStyle, Topmost, ShowInTaskbar) = (WindowState.Normal, WindowStyle.SingleBorderWindow, false, true);
            (Width, Height) = (1280, 800);
        }
        Loaded += OnLoaded;
        Closing += OnClosing;
        _tick.Tick += OnTick;
    }

    async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_locked)
        {
            _hook = new KeyboardHook();
            Native.SetTaskbarVisible(false);
            Native.KeepAwake(true);
            CoverOtherScreens();
        }
        ShowClock();
        try
        {
            _environment = await CoreWebView2Environment.CreateAsync(userDataFolder: App.BrowserDataPath);
            await OpenBrowserAsync();
        }
        catch (Exception ex)
        {
            // Without a browser there is nothing to lock: go back to the settings.
            End();
            MessageBox.Show("Nie udało się uruchomić przeglądarki:\n" + ex.Message, "Kiosk");
            return;
        }
        _tick.Start();
    }

    /// <summary>A fresh browser control: no history, cookies or logins.</summary>
    async Task OpenBrowserAsync()
    {
        if (_opening) return;
        _opening = true;
        try
        {
            var old = Browser;
            Browser = null;
            BrowserHost.Children.Clear();
            old?.Dispose();

            var view = new WebView2 { AllowExternalDrop = false, DefaultBackgroundColor = System.Drawing.Color.FromArgb(10, 10, 10) };
            BrowserHost.Children.Add(view);
            await view.EnsureCoreWebView2Async(_environment);
            var core = view.CoreWebView2;
            await core.Profile.ClearBrowsingDataAsync(); // no cookies, logins or history from before
            await ConfigureAsync(core);
            view.SizeChanged += (_, _) => ApplyZoom(view);
            core.NavigationCompleted += (_, _) => ApplyZoom(view);

            BackButton.IsEnabled = ForwardButton.IsEnabled = false;
            Offline.Visibility = Visibility.Collapsed;
            Browser = view;
            UpdateBrowserVisibility();
            UpdateLayout();
            ApplyZoom(view);
            core.Navigate(_policy.HomeUrl.AbsoluteUri);
        }
        finally { _opening = false; }
    }

    void ApplyZoom(WebView2 view)
    {
        if (view.ActualWidth > 0) view.ZoomFactor = PageZoom.For(view.ActualWidth);
    }

    async Task ConfigureAsync(CoreWebView2 core)
    {
        var s = core.Settings;
        s.AreDefaultContextMenusEnabled = false;
        s.AreDevToolsEnabled = false;
        s.AreBrowserAcceleratorKeysEnabled = false;
        s.IsStatusBarEnabled = false;
        s.IsZoomControlEnabled = false;
        s.IsPinchZoomEnabled = false;
        s.IsSwipeNavigationEnabled = false;
        s.IsGeneralAutofillEnabled = false;
        s.IsPasswordAutosaveEnabled = false;
        s.HiddenPdfToolbarItems = CoreWebView2PdfToolbarItems.Save | CoreWebView2PdfToolbarItems.SaveAs
            | CoreWebView2PdfToolbarItems.Print | CoreWebView2PdfToolbarItems.MoreSettings;
        await core.AddScriptToExecuteOnDocumentCreatedAsync(PageGuard);

        core.NavigationStarting += (_, a) =>
        {
            if (_policy.IsAllowed(a.Uri)) return;
            a.Cancel = true;
            ShowNotice("Ta strona jest zablokowana.");
        };
        core.NewWindowRequested += (_, a) =>
        {
            a.Handled = true; // never a second window
            if (_policy.IsAllowed(a.Uri)) core.Navigate(a.Uri);
            else ShowNotice("Ta strona jest zablokowana.");
        };
        core.DownloadStarting += (_, a) =>
        {
            a.Cancel = a.Handled = true;
            ShowNotice("Pobieranie plików jest wyłączone.");
        };
        core.LaunchingExternalUriScheme += (_, a) => a.Cancel = true;
        core.PermissionRequested += (_, a) => a.State = CoreWebView2PermissionState.Deny;
        core.HistoryChanged += (_, _) =>
        {
            BackButton.IsEnabled = core.CanGoBack;
            ForwardButton.IsEnabled = core.CanGoForward;
        };
        core.NavigationCompleted += (_, a) =>
        {
            // HttpStatusCode 0 = no answer at all; our own cancellations are not a network problem.
            var offline = !a.IsSuccess && a.HttpStatusCode == 0
                && a.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled;
            Offline.Visibility = offline ? Visibility.Visible : Visibility.Collapsed;
            _retryAt = DateTime.Now.AddSeconds(10);
            UpdateBrowserVisibility();
        };
        core.ProcessFailed += async (_, a) =>
        {
            if (a.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited) await OpenBrowserAsync();
            else if (a.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) core.Reload();
        };
    }

    // The browser is a native window that always draws over WPF, so panels need it hidden.
    void UpdateBrowserVisibility()
    {
        if (Browser is not null)
            Browser.Visibility = ExitPanel.Visibility == Visibility.Visible || Offline.Visibility == Visibility.Visible
                ? Visibility.Hidden : Visibility.Visible;
    }

    void ShowNotice(string text)
    {
        NoticeText.Text = text;
        Notice.Visibility = Visibility.Visible;
        _noticeUntil = DateTime.Now.AddSeconds(2.5);
    }

    void ShowClock()
    {
        var now = DateTime.Now;
        Time.Text = now.ToString("HH:mm", Polish);
        Date.Text = now.ToString("dddd, d MMMM yyyy", Polish);
        ShowBattery();
    }

    void ShowBattery()
    {
        var battery = Native.Battery();
        BatteryPanel.Visibility = battery is null ? Visibility.Collapsed : Visibility.Visible;
        if (battery is null) return;

        var colour = (System.Windows.Media.Brush)FindResource(battery.IsLow ? "Danger" : "Paper");
        BatteryShell.BorderBrush = BatteryTip.Fill = BatteryLevel.Fill = BatteryText.Foreground = colour;
        BatteryLevel.Width = 22 * battery.Percent / 100.0; // 22 = room inside the shell
        BatteryText.Text = $"{battery.Percent}%";
        BatteryCharging.Visibility = battery.PluggedIn ? Visibility.Visible : Visibility.Collapsed;
    }

    async void OnTick(object? sender, EventArgs e)
    {
        ShowClock();
        if (_locked)
        {
            Native.SetTaskbarVisible(false);
            if (Native.KeepInFront(new WindowInteropHelper(this).Handle)) { Topmost = false; Topmost = true; }
        }
        var now = DateTime.Now;
        if (now > _noticeUntil) Notice.Visibility = Visibility.Collapsed;
        if (Offline.Visibility == Visibility.Visible && now > _retryAt) Retry();
        if (ExitPanel.Visibility == Visibility.Visible && now > _exitUntil) CloseExitPanel();

        if (_settings.IdleMinutes <= 0) return;
        var idle = Native.IdleTime() >= TimeSpan.FromMinutes(_settings.IdleMinutes);
        if (idle && !_idleHandled)
        {
            _idleHandled = true;
            CloseExitPanel();
            await OpenBrowserAsync();
        }
        else if (!idle) _idleHandled = false;
    }

    void Retry()
    {
        _retryAt = DateTime.Now.AddSeconds(10);
        // After a failed first load there is no page to reload.
        if (Browser?.CoreWebView2 is { } core)
        {
            if (_policy.IsAllowed(core.Source)) core.Reload();
            else core.Navigate(_policy.HomeUrl.AbsoluteUri);
        }
    }

    void OnBack(object sender, RoutedEventArgs e) => Browser?.CoreWebView2?.GoBack();
    void OnForward(object sender, RoutedEventArgs e) => Browser?.CoreWebView2?.GoForward();
    void OnRefresh(object sender, RoutedEventArgs e) => Browser?.CoreWebView2?.Reload();
    void OnHome(object sender, RoutedEventArgs e) => Browser?.CoreWebView2?.Navigate(_policy.HomeUrl.AbsoluteUri);
    void OnRetry(object sender, RoutedEventArgs e) => Retry();

    internal void OnExit(object? sender, RoutedEventArgs? e)
    {
        ExitPanel.Visibility = Visibility.Visible;
        ExitError.Visibility = Visibility.Hidden;
        ExitPassword.Clear();
        _exitUntil = DateTime.Now.AddSeconds(40);
        UpdateBrowserVisibility();
        UpdateLayout();
        // The page holds the Windows focus; take it back before focusing the password box.
        Native.SetFocus(new WindowInteropHelper(this).Handle);
        ExitPassword.Focus();
    }

    void CloseExitPanel()
    {
        ExitPanel.Visibility = Visibility.Collapsed;
        ExitPassword.Clear();
        UpdateBrowserVisibility();
        Browser?.Focus();
    }

    void OnCancelExit(object sender, RoutedEventArgs e) => CloseExitPanel();

    void OnExitKey(object sender, KeyEventArgs e)
    {
        _exitUntil = DateTime.Now.AddSeconds(40);
        if (e.Key == Key.Enter) OnConfirmExit(sender, e);
    }

    void OnConfirmExit(object sender, RoutedEventArgs e)
    {
        if (_settings.VerifyPassword(ExitPassword.Password)) { End(); return; }
        ExitPassword.Clear();
        ExitError.Visibility = Visibility.Visible;
    }

    void CoverOtherScreens()
    {
        // Offsets are in device-independent units of the primary screen.
        var scale = System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
        foreach (var bounds in Screens.Secondary())
        {
            var cover = new Window
            {
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
                Topmost = true, ShowActivated = false, Background = System.Windows.Media.Brushes.Black,
                Left = bounds.X / scale, Top = bounds.Y / scale, Width = bounds.Width / scale, Height = bounds.Height / scale,
                Owner = this,
            };
            cover.Show();
            _covers.Add(cover);
        }
    }

    void End()
    {
        _mayClose = true;
        Close();
    }

    void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_locked && !_mayClose) { e.Cancel = true; return; }
        _tick.Stop();
        _covers.ForEach(c => c.Close());
        _hook?.Dispose();
        Browser?.Dispose();
        Browser = null;
        if (_locked)
        {
            Native.SetTaskbarVisible(true);
            Native.KeepAwake(false);
        }
    }
}
