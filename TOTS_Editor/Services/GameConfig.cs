using BepInEx.Configuration;

namespace TOTS_Editor.Services;

/// <summary>Reads/updates the ModdingTools mod's BepInEx configuration.</summary>
public static class GameConfig
{
    public const string PluginGuid = "TOTS.ModdingTools";

    public static string ConfigPath =>
        GamePaths.GameRoot == null ? null : Path.Combine(GamePaths.GameRoot, "BepInEx", "config", PluginGuid + ".cfg");

    /// <summary>
    /// Set the mod's "Export Game to JSON" flag to true so the next game launch writes the exported
    /// data the editor needs. Uses BepInEx's own ConfigFile so the format matches what the mod reads.
    /// </summary>
    public static bool TryEnableExport(out string message)
    {
        string path = ConfigPath;
        if (path == null)
        {
            message = "Game folder not found - set it on the main screen first.";
            return false;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var cfg = new ConfigFile(path, saveOnInit: false);
            ConfigEntry<bool> entry = cfg.Bind("Exporting", "Export Game to JSON", false);
            entry.Value = true;
            cfg.Save();
            message = "Enabled 'Export Game to JSON' in:\n" + path +
                      "\n\nNow launch Tales of the Shire once so the mod exports its data, then come back and click \"Re-check\".";
            return true;
        }
        catch (Exception ex)
        {
            message = "Couldn't update the config automatically:\n" + ex.Message +
                      "\n\nSet [Exporting] \"Export Game to JSON\" = true in:\n" + path;
            return false;
        }
    }
}
