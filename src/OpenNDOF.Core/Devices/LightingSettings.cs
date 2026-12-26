using System.IO;
using System.Text.Json;

namespace OpenNDOF.Core.Devices;

public enum LightMode { Off, On, Slow, Fast }

public sealed record LightingSettings(LightMode Mode = LightMode.Off, bool Alerts = false,
    LightMode AlertMode = LightMode.Slow)
{
    public static LightingSettings Load(string path)
    {
        try
        {
            var saved = JsonSerializer.Deserialize<LightingSettings>(File.ReadAllText(path));
            if (saved is { AlertMode: LightMode.Slow or LightMode.Fast } && Enum.IsDefined(saved.Mode))
                return saved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Missing or damaged settings must never enable alerts.
        }
        return new();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this));
        File.Move(path + ".tmp", path, true);
    }
}
