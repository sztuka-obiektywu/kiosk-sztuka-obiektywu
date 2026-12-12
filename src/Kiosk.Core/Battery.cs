namespace Kiosk.Core;

/// <summary>What the top bar shows about the battery.</summary>
public sealed record Battery(int Percent, bool PluggedIn)
{
    public bool IsLow => !PluggedIn && Percent <= 20;

    /// <summary>Null on a computer without a battery, or when Windows does not know.</summary>
    public static Battery? From(byte acLine, byte flag, byte percent) =>
        flag == 255 || (flag & 128) != 0 || percent > 100 ? null : new Battery(percent, acLine == 1);
}
