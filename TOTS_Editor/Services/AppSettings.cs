using System.Text.Json;

namespace TOTS_Editor.Services;

/// <summary>Small persisted settings (remembered between runs) stored next to the executable.</summary>
public sealed class AppSettings
{
    public string ModFolder { get; set; }
    public string GameRootOverride { get; set; }

    private static string FilePath => Path.Combine(GamePaths.ExeDir, "editor.settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
            }
        }
        catch
        {
            // Corrupt/unreadable settings - start fresh.
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Non-fatal.
        }
    }
}
