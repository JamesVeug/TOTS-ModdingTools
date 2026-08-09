using System;
using System.IO;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace TOTS_ModdingTools;

/// <summary>
/// Entry point for the standalone <c>TOTS Editor</c> GUI so it can safely reuse the JSONLoader
/// serialization code (<c>TinyJson.JSONParser</c>, the <c>*Data</c> DTOs, <c>LocalizableField</c>)
/// outside of the running game / BepInEx host.
///
/// The editor is NOT a BepInEx plugin - it references <c>ModdingTools.dll</c> directly and calls
/// <see cref="Initialize"/> once at startup. Without this, <see cref="APILogger"/> and
/// <see cref="Configs"/> would throw a <see cref="NullReferenceException"/> because they are
/// normally wired up by <c>ModdingToolsPlugin.Awake</c> (which never runs standalone):
///   - <c>APILogger.logger</c> is null until the plugin sets it.
///   - <c>Configs.APILogLevel</c> reads a <see cref="ConfigEntry{T}"/> that is null until
///     <c>Configs.InitializeConfigs</c> has bound it.
/// Both are internal, so only code compiled into this assembly can initialize them.
/// </summary>
public static class EditorSupport
{
    private static bool s_initialized;

    /// <summary>
    /// Prepare the JSONLoader code for use outside the game. Safe to call multiple times.
    /// </summary>
    public static void Initialize()
    {
        if (s_initialized)
        {
            return;
        }
        s_initialized = true;

        // A ManualLogSource with no listeners is a silent no-op, which is exactly what we want:
        // it keeps APILogger.LogError/LogWarning/LogInfo from dereferencing a null logger.
        if (APILogger.logger == null)
        {
            APILogger.logger = new ManualLogSource("TOTS_Editor");
        }

        try
        {
            // Bind Configs against a throwaway config file so APILogger.LogLevel (which reads
            // Configs.APILogLevel) can be evaluated without the plugin's Awake having run.
            string configPath = Path.Combine(Path.GetTempPath(), "TOTS_Editor.APILogger.cfg");
            Configs.InitializeConfigs(new ConfigFile(configPath, saveOnInit: true));
        }
        catch
        {
            // If config binding fails for any reason we still have a non-null (silent) logger,
            // which is enough for the read/serialize paths the editor uses.
        }
    }
}
