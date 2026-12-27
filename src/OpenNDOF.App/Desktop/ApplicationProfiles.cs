using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenNDOF.App.Desktop;

internal sealed class ApplicationProfiles(string fileName)
{
    internal const string General = "";
    private readonly Dictionary<string, MouseOptions> _saved = new(StringComparer.OrdinalIgnoreCase)
    {
        [General] = new()
    };
    private readonly Dictionary<string, MouseOptions> _session = new(StringComparer.OrdinalIgnoreCase);

    internal static string Normalize(string process)
    {
        string name = process.Trim().Replace('\\', '/').Split('/')[^1];
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    internal string[] Names => _saved.Keys.Where(k => k.Length > 0).Order(StringComparer.OrdinalIgnoreCase).ToArray();
    internal bool Contains(string key) => _saved.ContainsKey(key);
    internal string Resolve(string process) => Contains(process) ? process : General;

    // Hardware toggles live for this session. Saving another profile never persists them.
    internal MouseOptions Runtime(string key)
    {
        if (!_session.TryGetValue(key, out var options))
            _session[key] = options = _saved[key].Snapshot();
        return options;
    }

    internal void Load()
    {
        if (!File.Exists(fileName)) return;
        var root = JsonNode.Parse(File.ReadAllText(fileName)) as JsonObject;
        if (root == null) return;
        if (root.Deserialize<MouseOptions>() is { Valid: true } general) _saved[General] = general;
        if (root["Applications"] is not JsonObject apps) return;
        foreach (var (name, node) in apps)
        {
            if (name.Length == 0) continue;
            try
            {
                if (node?.Deserialize<MouseOptions>() is { Valid: true } options) _saved[name] = options;
            }
            catch (JsonException) { /* Discard only the damaged override. */ }
        }
    }

    internal void Store(string key, MouseOptions? options)
    {
        if (options == null && key == General) throw new ArgumentException("General is required.");
        if (options is { Valid: false }) throw new ArgumentException("Invalid mouse settings.");
        if (options == null) _saved.Remove(key);
        else _saved[key] = options.Snapshot();
        _session.Remove(key);
        // Keep General at the root for compatibility with the earlier mouse.json format.
        var root = JsonSerializer.SerializeToNode(_saved[General])!.AsObject();
        var apps = new JsonObject();
        foreach (string name in Names) apps[name] = JsonSerializer.SerializeToNode(_saved[name]);
        root["Applications"] = apps;
        Directory.CreateDirectory(Path.GetDirectoryName(fileName)!);
        File.WriteAllText(fileName + ".tmp", root.ToJsonString());
        File.Move(fileName + ".tmp", fileName, true);
    }
}
