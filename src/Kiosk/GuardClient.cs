using System.ComponentModel;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Kiosk;

/// <summary>
/// The app's side of the elevated helper. Administrator rights are asked for once, and the
/// helper then serves every kiosk start until the app closes. Use it from the UI thread.
/// </summary>
static class GuardClient
{
    static Process? _guard;
    static Mutex? _alive;
    static EventWaitHandle? _lock, _unlock, _done;
    static Task<bool>? _starting;

    static bool Running => _guard is { HasExited: false };

    /// <summary>Asks for administrator rights if the helper is not running yet.</summary>
    public static Task<bool> EnsureStartedAsync()
    {
        if (Running) return Task.FromResult(true);
        if (_starting is { IsCompleted: false }) return _starting;
        return _starting = StartAsync();
    }

    public static async Task<bool> LockAsync() =>
        await EnsureStartedAsync() && await SendAsync(_lock!);

    public static async Task UnlockAsync()
    {
        if (Running) await SendAsync(_unlock!);
    }

    static async Task<bool> SendAsync(EventWaitHandle signal)
    {
        _done!.Reset();
        signal.Set();
        return await WaitForAsync(_done);
    }

    static async Task<bool> WaitForAsync(EventWaitHandle answer)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < TimeSpan.FromSeconds(60))
        {
            if (answer.WaitOne(0)) return true;
            if (_guard is not { HasExited: false }) return false;
            await Task.Delay(100);
        }
        return false;
    }

    static async Task<bool> StartAsync()
    {
        Close();
        var me = WindowsIdentity.GetCurrent().User!;
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var id = Guid.NewGuid().ToString("N");
        string Name(string kind) => $@"Local\KioskSO-{kind}-{id}";

        var mutexRules = new MutexSecurity();
        mutexRules.AddAccessRule(new MutexAccessRule(me, MutexRights.FullControl, AccessControlType.Allow));
        mutexRules.AddAccessRule(new MutexAccessRule(admins, MutexRights.Synchronize | MutexRights.Modify, AccessControlType.Allow));
        var eventRules = new EventWaitHandleSecurity();
        eventRules.AddAccessRule(new EventWaitHandleAccessRule(me, EventWaitHandleRights.FullControl, AccessControlType.Allow));
        eventRules.AddAccessRule(new EventWaitHandleAccessRule(admins,
            EventWaitHandleRights.Synchronize | EventWaitHandleRights.Modify, AccessControlType.Allow));
        EventWaitHandle Create(string kind) =>
            EventWaitHandleAcl.Create(false, EventResetMode.AutoReset, Name(kind), out _, eventRules);

        _alive = MutexAcl.Create(true, Name("alive"), out _, mutexRules);
        (_lock, _unlock, _done) = (Create("lock"), Create("unlock"), Create("done"));
        using var ready = Create("ready");

        var started = false;
        try
        {
            var info = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
            foreach (var a in new[] { "--guard", me.Value, Name("alive"), Name("lock"), Name("unlock"), Name("done"), Name("ready") })
                info.ArgumentList.Add(a);
            _guard = Process.Start(info);
            started = _guard is not null && await WaitForAsync(ready);
        }
        catch (Win32Exception) { /* the Windows prompt was cancelled */ }

        if (!started) Close();
        return started;
    }

    /// <summary>Lets the helper go; it restores Windows before it exits.</summary>
    public static void Close()
    {
        if (_alive is not null)
        {
            _alive.ReleaseMutex();
            _alive.Dispose();
        }
        _lock?.Dispose();
        _unlock?.Dispose();
        _done?.Dispose();
        _guard?.Dispose();
        (_alive, _lock, _unlock, _done, _guard) = (null, null, null, null, null);
    }
}
