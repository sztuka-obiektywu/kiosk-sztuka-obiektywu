using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Text;
using Kiosk.Core;
using Microsoft.Win32;

namespace Kiosk;

/// <summary>
/// Runs elevated for as long as the app is open. Locks Windows when a kiosk starts and puts
/// everything back when it ends or when the app disappears. After a hard power-off the
/// scheduled task does the same at the next sign-in.
/// </summary>
static class Guard
{
    // Program Files: only administrators can change a script that SYSTEM will run.
    static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "KioskSztukaObiektywu");

    public static int Run(string sid, string aliveName, string lockName, string unlockName, string doneName, string readyName)
    {
        try
        {
            var plan = LockPlan.For(sid);
            using var alive = MutexAcl.OpenExisting(aliveName, MutexRights.Synchronize | MutexRights.Modify);
            using var lockSignal = Open(lockName);
            using var unlockSignal = Open(unlockName);
            using var done = Open(doneName);
            using var ready = Open(readyName);

            var script = Path.Combine(Folder, $"restore-{sid}.cmd");
            var task = $"KioskSztukaObiektywu-{sid}";

            void Apply()
            {
                if (File.Exists(script)) Restore(script); // leftovers from an interrupted run
                var saved = plan.Select(v => v with { Previous = Read(v) }).ToList();
                Directory.CreateDirectory(Folder);
                File.WriteAllText(script, LockPlan.RestoreScript(sid, saved, task), Encoding.ASCII);
                RegisterTask(task, script);
                foreach (var v in saved) Write(v);
            }

            void Undo()
            {
                if (File.Exists(script)) Restore(script);
            }

            ready.Set();
            GuardLoop.Run(lockSignal, unlockSignal, alive, () => done.Set(), Apply, Undo);
            try { alive.ReleaseMutex(); } catch (ApplicationException) { /* not ours */ }
            return 0;
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
            return 1;
        }
    }

    static EventWaitHandle Open(string name) =>
        EventWaitHandleAcl.OpenExisting(name, EventWaitHandleRights.Synchronize | EventWaitHandleRights.Modify);

    static void Restore(string script)
    {
        RunAndWait("cmd.exe", "/c", script);
        // The script bails out while the user's hive is not loaded; keep it for the task then.
        if (!TaskExists(Path.GetFileNameWithoutExtension(script)["restore-".Length..])) File.Delete(script);
    }

    static bool TaskExists(string sid) =>
        RunAndWait("schtasks.exe", "/query", "/tn", $"KioskSztukaObiektywu-{sid}") == 0;

    static void RegisterTask(string task, string script)
    {
        var command =
            "$ErrorActionPreference='Stop';" +
            $"$a=New-ScheduledTaskAction -Execute 'cmd.exe' -Argument '/c \"\"{script}\"\"';" +
            "$t=New-ScheduledTaskTrigger -AtLogOn;" +
            "$p=New-ScheduledTaskPrincipal -UserId 'S-1-5-18' -RunLevel Highest;" +
            "$s=New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries;" +
            $"Register-ScheduledTask -TaskName '{task}' -Action $a -Trigger $t -Principal $p -Settings $s -Force|Out-Null";
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(command));
        if (RunAndWait("powershell.exe", "-NoProfile", "-NonInteractive", "-EncodedCommand", encoded) != 0)
            throw new InvalidOperationException("Cannot register the restore task");
    }

    static int RunAndWait(string file, params string[] args)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,
            file == "powershell.exe" ? @"WindowsPowerShell\v1.0\powershell.exe" : file))
        { CreateNoWindow = true, UseShellExecute = false };
        foreach (var a in args) info.ArgumentList.Add(a);
        using var process = Process.Start(info)!;
        process.WaitForExit();
        return process.ExitCode;
    }

    static (RegistryKey Root, string Path) Split(string key)
    {
        var cut = key.IndexOf('\\');
        var hive = key[..cut] == "HKU" ? RegistryHive.Users : RegistryHive.LocalMachine;
        return (RegistryKey.OpenBaseKey(hive, RegistryView.Registry64), key[(cut + 1)..]);
    }

    static int? Read(LockValue v)
    {
        var (root, path) = Split(v.Key);
        using (root)
        using (var key = root.OpenSubKey(path))
            return key?.GetValue(v.Name) as int?;
    }

    static void Write(LockValue v)
    {
        var (root, path) = Split(v.Key);
        using (root)
        using (var key = root.CreateSubKey(path))
            key.SetValue(v.Name, v.Locked, RegistryValueKind.DWord);
    }
}
