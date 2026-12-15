using System.IO;
using System.Text.Json;

namespace YierPet.Windows.Core;

public sealed class AppSettings
{
    public bool DesktopEnabled { get; set; } = true;
    public bool DeskEnabled { get; set; }
    public DeskOptions Desk { get; set; } = new();
    public bool RandomBehaviourEnabled { get; set; } = true;
    public bool AutomaticInteractionsEnabled { get; set; } = true;
    public bool BubuFollowsYier { get; set; }
    public bool YierVisible { get; set; } = true;
    public bool BubuVisible { get; set; } = true;
    public HashSet<string> DisabledStickerIds { get; set; } = [];
    public Dictionary<string, bool> ReminderEnabled { get; set; } = [];

    public bool IsEnabled(ReminderKind kind) =>
        !ReminderEnabled.TryGetValue(kind.ToString(), out var enabled) || enabled;

    public void SetEnabled(ReminderKind kind, bool enabled) =>
        ReminderEnabled[kind.ToString()] = enabled;
}

public sealed class DeskOptions
{
    public string Character { get; set; } = "一二";
    public string KeyboardLayout { get; set; } = "87";
    public int Scale { get; set; } = 100;
    public int Opacity { get; set; } = 100;
    public bool AlwaysOnTop { get; set; } = true;
    public bool KeyProjection { get; set; }
    public bool DevicesFacePet { get; set; }
    public bool InputEnabled { get; set; } = true;
    public bool ClickThrough { get; set; }
    public bool RestEnabled { get; set; }
    public bool FixedInterval { get; set; }
    public int RestMinutes { get; set; } = 30;
    public double? Left { get; set; }
    public double? Top { get; set; }

    public void Normalize()
    {
        if (Character != "布布") Character = "一二";
        if (KeyboardLayout is not ("87" or "98" or "104" or "108")) KeyboardLayout = "87";
        Scale = Math.Clamp(Scale, 25, 150);
        Opacity = Math.Clamp(Opacity, 10, 100);
        RestMinutes = Math.Clamp(RestMinutes, 1, 180);
    }
}

public static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    internal static string DirectoryPath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "YierPet-Windows");
    private static string FilePath => Path.Combine(DirectoryPath, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options) ?? new AppSettings();
                settings.Desk ??= new();
                settings.Desk.Normalize();
                return settings;
            }
        }
        catch (JsonException)
        {
            // Keep the pet usable if a manually edited settings file is invalid.
        }

        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        Directory.CreateDirectory(DirectoryPath);
        var temporaryPath = FilePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, Options));
        File.Move(temporaryPath, FilePath, overwrite: true);
    }
}
