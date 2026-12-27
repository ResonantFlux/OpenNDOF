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

// Compile once when the binding changes. A single chord is held, a sequence taps each chord.
internal sealed record PressBinding(string Text, int[][] Steps)
{
    internal static readonly PressBinding Empty = new("", []);
    private static string Normalize(string token) => token.Replace(" ", "").ToUpperInvariant();
    private static readonly Dictionary<string, int> Keys = BuildKeys();

    private static Dictionary<string, int> BuildKeys()
    {
        var keys = PressTargets.Names.ToDictionary(pair => Normalize(pair.Value), pair => pair.Key);
        foreach (string arrow in new[] { "Left", "Right", "Up", "Down" })
            keys[Normalize(arrow)] = keys[Normalize(arrow + " arrow")];
        keys["CONTROL"] = 17;
        keys["ESC"] = 27;
        keys["RETURN"] = 13;
        keys["DEL"] = 46;
        keys["WIN"] = 91;
        keys["PLUS"] = 187;
        keys["MINUS"] = 189;
        keys["COMMA"] = 188;
        keys["PERIOD"] = 190;
        return keys;
    }

    internal static PressBinding? Parse(string? text)
    {
        if (text is null || text.Length > 512) return null;
        if (string.IsNullOrWhiteSpace(text) || Normalize(text) == "NONE") return new(text, []);
        string[] steps = text.Split(',');
        if (steps.Length > 32) return null;
        var result = new int[steps.Length][];
        for (int i = 0; i < steps.Length; i++)
        {
            var chord = new List<int>();
            foreach (string key in steps[i].Split('+'))
            {
                if (!Keys.TryGetValue(Normalize(key), out int id) || id == 0 || chord.Contains(id))
                    return null;
                chord.Add(id);
            }
            if (chord.Count > 8) return null;
            result[i] = chord.OrderBy(id => id is 16 or 17 or 18 or 91 ? 0 : 1).ToArray();
        }
        return new(text, result);
    }
}

// Preview 1 stored signed numeric IDs. Preserve those assignments on upgrade.
public sealed class PressTextConverter : System.Text.Json.Serialization.JsonConverter<string>
{
    public override string Read(ref System.Text.Json.Utf8JsonReader reader, Type type,
        System.Text.Json.JsonSerializerOptions options)
    {
        if (reader.TokenType == System.Text.Json.JsonTokenType.String) return reader.GetString()!;
        if (reader.TokenType == System.Text.Json.JsonTokenType.Number &&
            reader.TryGetInt32(out int id) && PressTargets.Names.TryGetValue(id, out string? name))
            return id == 0 ? "" : name;
        throw new System.Text.Json.JsonException("Unknown press assignment.");
    }

    public override void Write(System.Text.Json.Utf8JsonWriter writer, string value,
        System.Text.Json.JsonSerializerOptions options) => writer.WriteStringValue(value);
}
