using Kiosk.Core;

namespace Kiosk.Core.Tests;

public class PageZoomTests
{
    [Theory]
    [InlineData(1280, 0, 0.8333)]   // 1920 px laptop at 150% Windows scaling
    [InlineData(1366, 0, 0.8893)]
    [InlineData(1920, 0, 1.0)]      // never enlarges on its own
    [InlineData(400, 0, 0.5)]
    [InlineData(1280, 75, 0.75)]    // a chosen percentage wins
    [InlineData(1920, 125, 1.25)]
    public void Keeps_the_page_in_desktop_width(double width, int percent, double expected) =>
        Assert.Equal(expected, PageZoom.For(width, percent), 3);
}

public sealed class GuardLoopTests : IDisposable
{
    readonly AutoResetEvent _lock = new(false), _unlock = new(false), _done = new(false);
    readonly ManualResetEvent _alive = new(false);
    readonly List<string> _log = [];

    Thread Start(Action? apply = null)
    {
        var thread = new Thread(() => GuardLoop.Run(_lock, _unlock, _alive, () => _done.Set(),
            apply ?? (() => _log.Add("apply")), () => _log.Add("restore")));
        thread.Start();
        return thread;
    }

    void Send(EventWaitHandle signal)
    {
        signal.Set();
        Assert.True(_done.WaitOne(2000));
    }

    void Finish(Thread thread)
    {
        _alive.Set();
        Assert.True(thread.Join(2000));
    }

    [Fact]
    public void Locks_and_unlocks_many_times_in_one_run()
    {
        var thread = Start();
        Send(_lock); Send(_unlock); Send(_lock); Send(_unlock);
        Finish(thread);
        Assert.Equal(["apply", "restore", "apply", "restore"], _log);
    }

    [Fact]
    public void Restores_when_the_app_ends_while_locked()
    {
        var thread = Start();
        Send(_lock);
        Finish(thread);
        Assert.Equal(["apply", "restore"], _log);
    }

    [Fact]
    public void Does_nothing_when_never_asked_to_lock()
    {
        var thread = Start();
        Finish(thread);
        Assert.Empty(_log);
    }

    [Fact]
    public void A_failed_lock_is_undone_and_not_reported_as_done()
    {
        var thread = Start(() => throw new InvalidOperationException());
        _lock.Set();
        Assert.True(thread.Join(2000));
        Assert.False(_done.WaitOne(0));
        Assert.Equal(["restore"], _log);
    }

    public void Dispose() { _lock.Dispose(); _unlock.Dispose(); _done.Dispose(); _alive.Dispose(); }
}
