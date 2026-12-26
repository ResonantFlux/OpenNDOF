using System.Runtime.InteropServices;
using System.Text;
using System.IO;

namespace OpenNDOF.App.Desktop;

internal static class RadialMenu
{
    private delegate bool WindowVisitor(nint window, nint state);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(WindowVisitor visitor, nint state);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint window, StringBuilder name, int capacity);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, StringBuilder title, int capacity);

    // AHK v1's hidden main window normally contains the full path and interpreter version.
    internal static bool Matches(string title)
    {
        string path = title.Split(" - AutoHotkey", StringSplitOptions.None)[0];
        string name = Path.GetFileName(path.Replace('\\', '/'));
        return name.Equals("Radial.ahk", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("GoldenRatio.ahk", StringComparison.OrdinalIgnoreCase);
    }

    internal static string Open()
    {
        bool found = false;
        var text = new StringBuilder(1024);
        EnumWindows((window, _) =>
        {
            if (GetClassName(window, text, text.Capacity) == 0 || text.ToString() != "AutoHotkey") return true;
            if (GetWindowText(window, text, text.Capacity) == 0 || !Matches(text.ToString())) return true;
            found = true;
            return false;
        }, 0);
        if (!found) return "Start Radial.ahk or GoldenRatio.ahk first.";
        return WindowsMouse.SendRadialShortcut() ? "Radial shortcut sent." : "Windows blocked the Radial shortcut.";
    }
}
