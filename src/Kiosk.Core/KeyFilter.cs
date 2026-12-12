namespace Kiosk.Core;

/// <summary>Which key presses reach Windows while the kiosk runs: only typing and text editing.</summary>
public static class KeyFilter
{
    const int LControl = 0xA2, RControl = 0xA3, LAlt = 0xA4, RAlt = 0xA5, LWin = 0x5B, RWin = 0x5C;
    const int AltGrPhantomScan = 0x21D;

    /// <param name="ctrl">Ctrl already held.</param>
    /// <param name="alt">Alt already held.</param>
    /// <param name="altGr">Right Alt already held.</param>
    public static bool BlockKeyDown(int vk, int scan, bool ctrl, bool alt, bool altGr, bool win)
    {
        if (vk is LWin or RWin || win) return true;
        // AltGr sends a phantom left Ctrl plus right Alt; both are needed for ą, ę, ł...
        if (vk == LControl) return scan != AltGrPhantomScan;
        if (vk == RAlt) return false;
        if (vk is RControl or LAlt) return true;
        if (altGr) return !IsCharacter(vk);
        if (ctrl || alt) return true;
        return !(IsCharacter(vk) || IsEditing(vk));
    }

    static bool IsCharacter(int vk) =>
        vk is (>= 0x30 and <= 0x39) or (>= 0x41 and <= 0x5A) or (>= 0x60 and <= 0x6F)
            or (>= 0xBA and <= 0xC0) or (>= 0xDB and <= 0xDF) or 0xE2 or 0xE5 or 0xE7;

    static bool IsEditing(int vk) =>
        vk is 0x08 or 0x09 or 0x0D or 0x10 or 0xA0 or 0xA1 or 0x14 or 0x20
            or (>= 0x21 and <= 0x28) or 0x2E or 0x90;
}
