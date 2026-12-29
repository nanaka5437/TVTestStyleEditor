using System.Text.Json;

namespace TVTestStyleEditor.Models;

public sealed class ProfileEntry
{
    public string Name { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;

    public override string ToString() => string.IsNullOrWhiteSpace(Name) ? FilePath : Name;
}

public sealed class AppConfig
{
    public List<ProfileEntry> Profiles { get; set; } = [];
    public List<StylePreset> CustomPresets { get; set; } = [];
    public string? LastOpenedPath { get; set; }
    public string ThemeMode { get; set; } = "System"; // System, Dark, Light
    public bool CreateBackupOnSave { get; set; } = true;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string GetConfigFilePath()
    {
        var appDir = AppContext.BaseDirectory;
        var portablePath = Path.Combine(appDir, "TVTestStyleEditor.config.json");
        try
        {
            if (File.Exists(portablePath))
            {
                using var fs = new FileStream(portablePath, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
                return portablePath;
            }

            var probe = Path.Combine(appDir, $".write_test_{Environment.ProcessId}");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return portablePath;
        }
        catch
        {
            var localDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TVTestStyleEditor");
            Directory.CreateDirectory(localDir);
            return Path.Combine(localDir, "config.json");
        }
    }

    public static AppConfig Load()
    {
        try
        {
            var path = GetConfigFilePath();
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
                config.Profiles ??= [];
                config.Profiles.RemoveAll(p => p is null || string.IsNullOrWhiteSpace(p.FilePath));
                config.CustomPresets ??= [];
                config.CustomPresets.RemoveAll(p => p is null);
                foreach (var preset in config.CustomPresets)
                {
                    preset.Name ??= string.Empty;
                    preset.Description ??= string.Empty;
                    preset.Entries ??= [];
                    preset.Entries.RemoveAll(e => e is null || string.IsNullOrWhiteSpace(e.Section) || string.IsNullOrWhiteSpace(e.Key) || e.Value is null);
                }
                return config;
            }
        }
        catch
        {
            // Ignore malformed config and return default
        }
        return new AppConfig();
    }

    public void Save()
    {
        try
        {
            var path = GetConfigFilePath();
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
            // Non-fatal
        }
    }
}
