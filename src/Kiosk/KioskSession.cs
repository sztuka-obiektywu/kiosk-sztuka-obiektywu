using System.ComponentModel;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Kiosk;

/// <summary>Holds the Windows locks for as long as it lives. Create and dispose on the UI thread.</summary>
sealed class KioskSession : IDisposable
{
    readonly Mutex _alive;

    KioskSession(Mutex alive) => _alive = alive;

    /// <summary>Asks for administrator rights. Returns null if they were not given or locking failed.</summary>
    public static async Task<KioskSession?> LockWindowsAsync()
    {
        var me = WindowsIdentity.GetCurrent().User!;
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var id = Guid.NewGuid().ToString("N");
        var aliveName = $@"Local\KioskSO-alive-{id}";
        var readyName = $@"Local\KioskSO-ready-{id}";

        var mutexRules = new MutexSecurity();
        mutexRules.AddAccessRule(new MutexAccessRule(me, MutexRights.FullControl, AccessControlType.Allow));
        mutexRules.AddAccessRule(new MutexAccessRule(admins, MutexRights.Synchronize | MutexRights.Modify, AccessControlType.Allow));
        var eventRules = new EventWaitHandleSecurity();
        eventRules.AddAccessRule(new EventWaitHandleAccessRule(me, EventWaitHandleRights.FullControl, AccessControlType.Allow));
        eventRules.AddAccessRule(new EventWaitHandleAccessRule(admins, EventWaitHandleRights.Modify, AccessControlType.Allow));

        var alive = MutexAcl.Create(true, aliveName, out _, mutexRules);
        using var ready = EventWaitHandleAcl.Create(false, EventResetMode.ManualReset, readyName, out _, eventRules);
        var locked = false;
        try
        {
            var info = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
            foreach (var a in new[] { "--guard", me.Value, aliveName, readyName }) info.ArgumentList.Add(a);
            using var guard = Process.Start(info)!;
            var clock = Stopwatch.StartNew();
            while (!(locked = ready.WaitOne(0)) && !guard.HasExited && clock.Elapsed < TimeSpan.FromSeconds(60))
                await Task.Delay(150);
        }
        catch (Win32Exception) { /* UAC cancelled */ }

        if (locked) return new KioskSession(alive);
        alive.ReleaseMutex();
        alive.Dispose();
        return null;
    }

    public void Dispose()
    {
        _alive.ReleaseMutex();
        _alive.Dispose();
    }
}
