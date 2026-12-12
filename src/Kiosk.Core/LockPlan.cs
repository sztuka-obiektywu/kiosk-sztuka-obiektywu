using System.Text;
using System.Text.RegularExpressions;

namespace Kiosk.Core;

/// <summary>One DWORD the kiosk changes. Previous is null when the value did not exist.</summary>
public sealed record LockValue(string Key, string Name, int Locked, int? Previous = null);

/// <summary>The Windows policies switched on for the kiosk user, and how to undo them.</summary>
public static class LockPlan
{
    public static IReadOnlyList<LockValue> For(string userSid)
    {
        // The SID ends up in a script run by SYSTEM, so only a real account SID is accepted.
        if (!Regex.IsMatch(userSid, @"^S-1-(5-21|12-1)(-\d+)+\z")) throw new ArgumentException("Not a user SID", nameof(userSid));
        var user = $@"HKU\{userSid}\Software\Microsoft\Windows\CurrentVersion\Policies";
        const string machine = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
        return
        [
            new($@"{user}\System", "DisableTaskMgr", 1),
            new($@"{user}\System", "DisableLockWorkstation", 1),
            new($@"{user}\System", "DisableChangePassword", 1),
            new($@"{user}\Explorer", "NoLogoff", 1),
            new(machine, "HideFastUserSwitching", 1),
            new(@"HKLM\SOFTWARE\Policies\Microsoft\Windows\EdgeUI", "AllowEdgeSwipe", 0),
        ];
    }

    public static string RestoreScript(string userSid, IEnumerable<LockValue> values, string taskName)
    {
        For(userSid);
        var script = new StringBuilder("@echo off\r\n");
        // Before the kiosk user signs in their hive is not loaded: keep the task for later.
        script.Append($"reg query \"HKU\\{userSid}\" >nul 2>&1 || exit /b\r\n");
        foreach (var v in values)
            script.Append(v.Previous is { } old
                ? $"reg add \"{v.Key}\" /v {v.Name} /t REG_DWORD /d {old} /f >nul\r\n"
                : $"reg delete \"{v.Key}\" /v {v.Name} /f >nul 2>&1\r\n");
        script.Append($"schtasks /delete /tn \"{taskName}\" /f >nul\r\n");
        return script.ToString();
    }
}
