namespace Kiosk.Core;

/// <summary>
/// The life of the elevated helper: lock and unlock as often as asked, and always leave
/// Windows unlocked when the app that asked for it is gone.
/// </summary>
public static class GuardLoop
{
    public static void Run(WaitHandle lockSignal, WaitHandle unlockSignal, WaitHandle appGone,
        Action done, Action apply, Action restore)
    {
        var locked = false;
        try
        {
            while (true)
            {
                int which;
                try { which = WaitHandle.WaitAny([lockSignal, unlockSignal, appGone]); }
                catch (AbandonedMutexException) { which = 2; } // the app crashed or was killed
                if (which == 2) return;

                if (which == 0 && !locked)
                {
                    locked = true; // a half-applied lock must be undone too
                    apply();
                }
                else if (which == 1 && locked)
                {
                    restore();
                    locked = false;
                }
                done();
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // Ending the loop tells the app that locking failed; the finally block cleans up.
        }
        finally
        {
            if (locked) restore();
        }
    }
}
