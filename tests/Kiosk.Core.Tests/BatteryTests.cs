using Kiosk.Core;

namespace Kiosk.Core.Tests;

public class BatteryTests
{
    // Windows reports: AC line 1 = plugged in; flag 128 = no battery; 255 = unknown.
    [Fact]
    public void Reports_level_and_power_source()
    {
        Assert.Equal(new Battery(57, false), Battery.From(0, 1, 57));
        Assert.Equal(new Battery(100, true), Battery.From(1, 8, 100));
    }

    [Theory]
    [InlineData(1, 128, 255)]
    [InlineData(0, 255, 255)]
    [InlineData(0, 1, 255)]
    public void Is_absent_without_a_readable_battery(byte ac, byte flag, byte percent) =>
        Assert.Null(Battery.From(ac, flag, percent));

    [Theory]
    [InlineData(20, false, true)]
    [InlineData(21, false, false)]
    [InlineData(5, true, false)]
    public void Is_low_only_at_twenty_percent_or_less_without_power(int percent, bool plugged, bool low) =>
        Assert.Equal(low, new Battery(percent, plugged).IsLow);
}
