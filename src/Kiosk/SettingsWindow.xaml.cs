using System.IO;
using System.Windows;
using Kiosk.Core;
using Microsoft.Web.WebView2.Core;

namespace Kiosk;

public partial class SettingsWindow : Window
{
    readonly KioskSettings _settings;

    public SettingsWindow() : this(KioskSettings.Load(App.SettingsPath)) { }

    public SettingsWindow(KioskSettings settings)
    {
        InitializeComponent();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        _settings = settings;
        HomeUrl.Text = settings.HomeUrl;
        ExtraDomains.Text = string.Join(Environment.NewLine, settings.ExtraDomains);
        IdleMinutes.Text = settings.IdleMinutes.ToString();
        ClearData.IsChecked = settings.ClearDataOnIdle;
        LockWindows.IsChecked = settings.LockWindows;
        PageScale.Text = settings.PageScale.ToString();
        ShowPasswordHint();
    }

    /// <summary>Asks for administrator rights once, as the app opens.</summary>
    public async void PrepareLocks()
    {
        if (!_settings.LockWindows) return;
        StartButton.IsEnabled = false;
        if (!await GuardClient.EnsureStartedAsync())
            Say("Nie przyznano uprawnień administratora. Windows zapyta o nie ponownie przy starcie kiosku.");
        StartButton.IsEnabled = true;
    }

    void ShowPasswordHint() => PasswordLabel.Text = _settings.HasPassword
        ? "Nowe hasło administratora (puste = bez zmian)"
        : "Hasło administratora (co najmniej 4 znaki)";

    void Say(string text, bool good = false)
    {
        Message.Text = text;
        Message.Foreground = (System.Windows.Media.Brush)FindResource(good ? "Gold" : "Danger");
        Message.Visibility = Visibility.Visible;
    }

    /// <summary>Validates the form and writes it to disk.</summary>
    UrlPolicy? Apply()
    {
        var extras = ExtraDomains.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        var policy = UrlPolicy.Create(HomeUrl.Text, extras);
        if (policy is null) { Say("Podaj poprawny adres strony, np. sztukaobiektywu.pl"); return null; }
        if (!int.TryParse(IdleMinutes.Text, out var minutes) || minutes is < 0 or > 240) { Say("Czas bezczynności to liczba od 0 do 240."); return null; }
        if (!int.TryParse(PageScale.Text, out var scale) || scale != 0 && scale is < 50 or > 200) { Say("Skala strony to 0 (automatycznie) albo liczba od 50 do 200."); return null; }
        var password = Password.Password;
        if (password.Length > 0 || PasswordRepeat.Password.Length > 0 || !_settings.HasPassword)
        {
            if (password.Length < 4) { Say("Hasło musi mieć co najmniej 4 znaki."); return null; }
            if (password != PasswordRepeat.Password) { Say("Hasła się różnią."); return null; }
            _settings.SetPassword(password);
        }

        _settings.HomeUrl = HomeUrl.Text.Trim();
        _settings.ExtraDomains = extras;
        _settings.IdleMinutes = minutes;
        _settings.PageScale = scale;
        _settings.ClearDataOnIdle = ClearData.IsChecked == true;
        _settings.LockWindows = LockWindows.IsChecked == true;
        try { _settings.Save(App.SettingsPath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Say("Nie udało się zapisać ustawień: " + e.Message);
            return null;
        }

        Password.Clear();
        PasswordRepeat.Clear();
        ShowPasswordHint();
        return policy;
    }

    void OnSave(object sender, RoutedEventArgs e)
    {
        if (Apply() is not null) Say("Zapisano.", good: true);
    }

    async void OnStart(object sender, RoutedEventArgs e)
    {
        if (Apply() is not { } policy) return;
        try { CoreWebView2Environment.GetAvailableBrowserVersionString(); }
        catch (WebView2RuntimeNotFoundException)
        {
            Say("Brakuje składnika Microsoft Edge WebView2 Runtime. Pobierz go z developer.microsoft.com/microsoft-edge/webview2");
            return;
        }

        StartButton.IsEnabled = SaveButton.IsEnabled = false;
        Message.Visibility = Visibility.Collapsed;
        var locked = _settings.LockWindows;
        if (locked && !await GuardClient.LockAsync())
        {
            Say("Blokady Windows nie zostały włączone, więc kiosk nie wystartował. Podaj hasło administratora albo odznacz blokowanie.");
            StartButton.IsEnabled = SaveButton.IsEnabled = true;
            return;
        }

        var kiosk = new KioskWindow(_settings, policy);
        kiosk.Closed += async (_, _) =>
        {
            Show();
            Activate();
            if (locked) await GuardClient.UnlockAsync();
            StartButton.IsEnabled = SaveButton.IsEnabled = true;
        };
        Hide();
        kiosk.Show();
    }
}
