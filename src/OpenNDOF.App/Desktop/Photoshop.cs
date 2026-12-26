using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenNDOF.App.Desktop;

internal static class Photoshop
{
    internal static bool Matches(string name) => name.Equals("Photoshop", StringComparison.OrdinalIgnoreCase);

    internal static MouseOptions Defaults() => new()
    {
        Enabled = true,
        BlinkOnSave = true,
        First = ButtonTarget.Disabled,
        Second = ButtonTarget.Disabled,
        Dominant = true,
        DominantPlane = true,
        Axes =
        [
            new() { Output = Output.Horizontal },
            new() { Output = Output.Zoom, DeadZone = .18 },
            new() { Output = Output.Vertical, Invert = true },
            new(),
            new() { Output = Output.BrushSize, DeadZone = .18 },
            new()
        ]
    };

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, StringBuilder text, int length);

    internal static bool Saving()
    {
        var title = new StringBuilder(1024);
        GetWindowText(GetForegroundWindow(), title, title.Capacity);
        return IsProgress(title.ToString());
    }

    internal static bool IsProgress(string title) =>
        Regex.IsMatch(title, @"\bSaving\b[\s:.…(\-]*(?:100|\d{1,2})\s*%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
