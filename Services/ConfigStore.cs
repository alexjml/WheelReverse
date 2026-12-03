using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using WheelReverse.Models;

namespace WheelReverse.Services;

public sealed class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public ConfigStore()
    {
        DirectoryPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WheelReverse");
        FilePath = Path.Combine(DirectoryPath, "config.json");
        Config = Load();
    }

    public string DirectoryPath { get; }

    public string FilePath { get; }

    public AppConfig Config { get; private set; }

    public string? LoadWarning { get; private set; }

    public AppConfig Load()
    {
        LoadWarning = null;
        Directory.CreateDirectory(DirectoryPath);

        if (!File.Exists(FilePath))
        {
            Config = new AppConfig();
            SaveInternal(Config);
            return Config;
        }

        try
        {
            var json = File.ReadAllText(FilePath, Encoding.UTF8);
            var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
            Normalize(loaded);
            Config = loaded;
            return Config;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            var backupPath = Path.Combine(
                DirectoryPath,
                $"config.invalid-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            try
            {
                File.Copy(FilePath, backupPath, overwrite: true);
            }
            catch
            {
                backupPath = "(备份失败)";
            }

            LoadWarning = $"配置文件无法读取，已使用默认配置。原文件备份到：{backupPath}";
            Config = new AppConfig();
            try
            {
                SaveInternal(Config);
            }
            catch
            {
                // The caller surfaces write failures when the user applies a profile.
            }

            return Config;
        }
    }

    public void Save()
    {
        SaveInternal(Config);
    }

    private void SaveInternal(AppConfig config)
    {
        Directory.CreateDirectory(DirectoryPath);
        Normalize(config);

        var json = JsonSerializer.Serialize(config, JsonOptions);
        var tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tempPath, FilePath, overwrite: true);
    }

    private static void Normalize(AppConfig config)
    {
        config.Version = 1;
        config.Profiles ??= [];

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalizedProfiles = new List<DeviceProfile>(config.Profiles.Count);
        foreach (var profile in config.Profiles)
        {
            if (profile is null || string.IsNullOrWhiteSpace(profile.InstanceId))
            {
                continue;
            }

            profile.InstanceId = profile.InstanceId.Trim();
            profile.HardwareId = (profile.HardwareId ?? string.Empty).Trim();
            profile.DisplayName = (profile.DisplayName ?? string.Empty).Trim();
            if (seen.Add(profile.InstanceId))
            {
                normalizedProfiles.Add(profile);
            }
            else
            {
                var existing = normalizedProfiles.First(item =>
                    item.InstanceId.Equals(profile.InstanceId, StringComparison.OrdinalIgnoreCase));
                existing.HardwareId = profile.HardwareId;
                existing.DisplayName = profile.DisplayName;
                existing.Direction = profile.Direction;
            }
        }

        config.Profiles = normalizedProfiles;
    }
}
