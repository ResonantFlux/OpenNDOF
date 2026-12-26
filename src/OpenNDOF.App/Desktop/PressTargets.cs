namespace OpenNDOF.App.Desktop;

// Negative IDs denote mouse buttons. Positive IDs are Windows virtual keys.
public static class PressTargets
{
    public static IReadOnlyDictionary<int, string> Names { get; } = Build();

    private static Dictionary<int, string> Build()
    {
        Dictionary<int, string> names = new()
        {
            [0] = "None", [-1] = "Mouse left", [-2] = "Mouse right", [-3] = "Mouse middle",
            [32] = "Space", [13] = "Enter", [27] = "Escape", [9] = "Tab", [8] = "Backspace",
            [16] = "Shift", [17] = "Ctrl", [18] = "Alt",
            [37] = "Left arrow", [38] = "Up arrow", [39] = "Right arrow", [40] = "Down arrow",
            [33] = "Page up", [34] = "Page down", [35] = "End", [36] = "Home",
            [45] = "Insert", [46] = "Delete"
        };
        foreach (char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789") names[c] = c.ToString();
        for (int i = 1; i <= 24; i++) names[111 + i] = $"F{i}";
        return names;
    }
}
