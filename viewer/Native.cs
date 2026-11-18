using System.Runtime.InteropServices;

namespace EntityViewer;

internal static class Native
{
    public const uint WDA_NONE               = 0x00000000;
    public const uint WDA_MONITOR            = 0x00000001;
    public const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

    [DllImport("user32.dll", SetLastError = true)]
    public static extern int SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    public const int WS_EX_LAYERED     = 0x80000;
    public const int WS_EX_TRANSPARENT = 0x20;
    public const int WS_EX_TOPMOST     = 0x8;
    public const int WS_EX_TOOLWINDOW  = 0x80;
}