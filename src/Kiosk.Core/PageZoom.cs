namespace Kiosk.Core;

/// <summary>How much to shrink a page so that a small screen still gets the desktop layout.</summary>
public static class PageZoom
{
    public const int DesktopWidth = 1536;

    /// <param name="width">Width of the browser area in Windows units.</param>
    public static double For(double width) => Math.Clamp(width / DesktopWidth, 0.5, 1.0);
}
