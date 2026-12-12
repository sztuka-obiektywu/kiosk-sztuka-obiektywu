using Kiosk.Core;

namespace Kiosk.Core.Tests;

public class UrlPolicyTests
{
    static readonly UrlPolicy Policy = UrlPolicy.Create("www.sztukaobiektywu.pl", ["przelewy24.pl"])!;

    [Theory]
    [InlineData("https://sztukaobiektywu.pl/")]
    [InlineData("https://www.sztukaobiektywu.pl/photography?x=1#a")]
    [InlineData("http://galeria.sztukaobiektywu.pl/x")]
    [InlineData("https://secure.przelewy24.pl/pay")]
    [InlineData("https://SZTUKAOBIEKTYWU.PL./about")]
    public void Allows_own_domain_subdomains_and_extras(string url) => Assert.True(Policy.IsAllowed(url));

    [Theory]
    [InlineData("https://google.com/")]
    [InlineData("https://sztukaobiektywu.pl.evil.com/")]
    [InlineData("https://evilsztukaobiektywu.pl/")]
    [InlineData("https://sztukaobiektywu.pl@evil.com/")]
    [InlineData("https://evil.com/?u=https://sztukaobiektywu.pl")]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("data:text/html,hi")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://sztukaobiektywu.pl/")]
    [InlineData("edge://settings")]
    [InlineData("nonsense")]
    public void Blocks_everything_else(string url) => Assert.False(Policy.IsAllowed(url));

    [Theory]
    [InlineData("sztukaobiektywu.pl", "https://sztukaobiektywu.pl/")]
    [InlineData("  http://example.com/start ", "http://example.com/start")]
    [InlineData("localhost:5000", "https://localhost:5000/")]
    public void Normalizes_home_url(string input, string expected) =>
        Assert.Equal(expected, UrlPolicy.Create(input, [])!.HomeUrl.AbsoluteUri);

    [Theory]
    [InlineData("")]
    [InlineData("file:///c:/x")]
    [InlineData("to nie adres")]
    public void Rejects_bad_home_url(string input) => Assert.Null(UrlPolicy.Create(input, []));

    [Fact]
    public void Extra_domains_accept_full_urls_and_skip_blank_or_bare_suffixes()
    {
        var p = UrlPolicy.Create("a.pl", ["https://pay.example.com/x", "", "pl"])!;
        Assert.True(p.IsAllowed("https://pay.example.com/"));
        Assert.False(p.IsAllowed("https://other.pl/"));
    }
}

public class KeyFilterTests
{
    static bool Down(int vk, bool ctrl = false, bool alt = false, bool altGr = false, bool win = false, int scan = 0) =>
        KeyFilter.BlockKeyDown(vk, scan, ctrl, alt, altGr, win);

    [Theory]
    [InlineData(0x41)] [InlineData(0x5A)] [InlineData(0x30)] [InlineData(0x60)] [InlineData(0x20)]
    [InlineData(0x0D)] [InlineData(0x08)] [InlineData(0x09)] [InlineData(0xBE)] [InlineData(0x25)]
    [InlineData(0x2E)] [InlineData(0xA0)] [InlineData(0x14)]
    public void Typing_keys_pass(int vk) => Assert.False(Down(vk));

    [Theory]
    [InlineData(0x5B)] [InlineData(0x5C)] [InlineData(0x5D)] [InlineData(0x1B)] [InlineData(0x2C)]
    [InlineData(0x70)] [InlineData(0x73)] [InlineData(0x7B)] [InlineData(0x2D)] [InlineData(0xAC)]
    [InlineData(0xB7)] [InlineData(0xA2)] [InlineData(0xA3)] [InlineData(0xA4)]
    public void Function_and_system_keys_are_blocked(int vk) => Assert.True(Down(vk));

    [Fact]
    public void Combinations_with_ctrl_alt_or_win_are_blocked()
    {
        Assert.True(Down(0x43, ctrl: true));
        Assert.True(Down(0x09, alt: true));
        Assert.True(Down(0x4C, win: true));
    }

    [Fact]
    public void AltGr_types_polish_letters_but_not_shortcuts()
    {
        Assert.False(Down(0xA2, scan: 0x21D));            // phantom left ctrl sent by AltGr
        Assert.False(Down(0xA5));                          // right alt itself
        Assert.False(Down(0x41, ctrl: true, alt: true, altGr: true)); // ą
        Assert.True(Down(0x09, alt: true, altGr: true));   // AltGr+Tab
        Assert.True(Down(0x73, alt: true, altGr: true));   // AltGr+F4
        Assert.True(Down(0x20, alt: true, altGr: true));   // AltGr+Space
    }
}

public class SettingsTests
{
    [Fact]
    public void Password_verifies_only_with_the_right_text()
    {
        var s = new KioskSettings();
        Assert.False(s.HasPassword);
        s.SetPassword("zażółć123");
        Assert.True(s.VerifyPassword("zażółć123"));
        Assert.False(s.VerifyPassword("zazolc123"));
        Assert.DoesNotContain("123", s.PasswordHash);
    }

    [Fact]
    public void Round_trips_and_survives_a_broken_file()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var s = new KioskSettings { HomeUrl = "a.pl", IdleMinutes = 7, ExtraDomains = ["b.pl"] };
            s.SetPassword("abcd");
            s.Save(path);
            var r = KioskSettings.Load(path);
            Assert.Equal(("a.pl", 7, "b.pl"), (r.HomeUrl, r.IdleMinutes, r.ExtraDomains[0]));
            Assert.True(r.VerifyPassword("abcd"));
            File.WriteAllText(path, "{broken");
            Assert.Equal(5, KioskSettings.Load(path).IdleMinutes);
        }
        finally { File.Delete(path); }
    }
}

public class LockPlanTests
{
    const string Sid = "S-1-5-21-111-222-333-1001";

    [Fact]
    public void Writes_to_the_kiosk_users_hive_and_machine()
    {
        var keys = LockPlan.For(Sid).Select(v => v.Key).ToList();
        Assert.Contains(keys, k => k.StartsWith($@"HKU\{Sid}\"));
        Assert.Contains(LockPlan.For(Sid), v => v.Name == "DisableLockWorkstation");
        Assert.Contains(LockPlan.For(Sid), v => v.Name == "DisableTaskMgr");
    }

    [Theory]
    [InlineData("S-1-5-21-1\" & calc & \"")]
    [InlineData(".DEFAULT")]
    [InlineData("")]
    public void Refuses_anything_that_is_not_a_user_sid(string sid) =>
        Assert.Throws<ArgumentException>(() => LockPlan.For(sid));

    [Fact]
    public void Restore_script_puts_back_old_values_and_deletes_new_ones_only_when_hive_is_loaded()
    {
        var old = LockPlan.For(Sid).Select(v => v with { Previous = v.Name == "DisableTaskMgr" ? 0 : null }).ToList();
        var script = LockPlan.RestoreScript(Sid, old, "KioskRestore");
        Assert.Contains($"reg query \"HKU\\{Sid}\" >nul 2>&1 || exit /b", script);
        Assert.Contains("/v DisableTaskMgr /t REG_DWORD /d 0 /f", script);
        Assert.Contains("/v DisableLockWorkstation /f", script);
        Assert.Contains("schtasks /delete /tn \"KioskRestore\" /f", script);
    }
}
