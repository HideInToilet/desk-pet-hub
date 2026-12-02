using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using DeskPetHub.Models;

namespace DeskPetHub.Services;

public static class SettingsStore
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppRunValueName = "DeskPetHub";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string SettingsFilePath
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DeskPetHub");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "settings.json");
        }
    }

    public static PetSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                var json = File.ReadAllText(SettingsFilePath);
                var parsed = JsonSerializer.Deserialize<PetSettings>(json, JsonOptions);
                if (parsed != null)
                {
                    parsed.Scale = Math.Clamp(parsed.Scale, 0.55, 1.85);
                    parsed.Opacity = Math.Clamp(parsed.Opacity, 0.45, 1.0);
                    return parsed;
                }
            }
        }
        catch
        {
        }
        return new PetSettings();
    }

    public static void Save(PetSettings settings)
    {
        try
        {
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(SettingsFilePath, json);
        }
        catch
        {
        }
    }

    public static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
            return key?.GetValue(AppRunValueName) is string s && !string.IsNullOrWhiteSpace(s);
        }
        catch
        {
            return false;
        }
    }

    public static void SetAutoStart(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true);
            if (key == null) return;
            if (enabled)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath))
                    key.SetValue(AppRunValueName, $"\"{exePath}\"");
            }
            else
            {
                key.DeleteValue(AppRunValueName, false);
            }
        }
        catch
        {
        }
    }
}
