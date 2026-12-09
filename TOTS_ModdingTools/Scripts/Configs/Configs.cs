using System;
using TOTS_ModdingTools;
using BepInEx.Configuration;

namespace TOTS_ModdingTools;

internal static class Configs
{
    public static APILogger.APILogLevel APILogLevel
    {
        get => m_LogLevel.Value;
        set
        {
            m_LogLevel.Value = value;
            ModdingToolsPlugin.Instance.Config.Save();
        }
    }

    internal static bool ExportGameToJSON
    {
        get
        {
            return m_ExportGameToJSON.Value;
        }
        set
        {
            m_ExportGameToJSON.Value = value;
            ModdingToolsPlugin.Instance.Config.Save();
        }
    }

    internal static bool HotReloadJSONOnFocus
    {
        get => m_HotReloadJSONOnFocus.Value;
        set
        {
            m_HotReloadJSONOnFocus.Value = value;
            ModdingToolsPlugin.Instance.Config.Save();
        }
    }

    internal static ConfigEntry<bool> HotReloadJSONOnFocusEntry => m_HotReloadJSONOnFocus;

    internal static bool AutoContinueSave
    {
        get => m_AutoContinueSave.Value;
        set
        {
            m_AutoContinueSave.Value = value;
            ModdingToolsPlugin.Instance.Config.Save();
        }
    }


    internal static bool EnableDeveloperConsole => m_EnableDeveloperConsole.Value;

    internal static ConfigEntry<bool> EnableDeveloperConsoleEntry => m_EnableDeveloperConsole;

    internal static UnityEngine.InputSystem.Key DeveloperConsoleKey => m_DeveloperConsoleKey.Value;

    private static ConfigEntry<bool> m_EnableDeveloperConsole;
    private static ConfigEntry<UnityEngine.InputSystem.Key> m_DeveloperConsoleKey;
    private static ConfigEntry<bool> m_ExportGameToJSON;
    private static ConfigEntry<bool> m_HotReloadJSONOnFocus;
    private static ConfigEntry<bool> m_AutoContinueSave;
    private static ConfigEntry<APILogger.APILogLevel> m_LogLevel;
    
    private static ConfigFile m_ConfigFile;
    
    public static void InitializeConfigs(ConfigFile config)
    {
        m_ConfigFile = config;
        
        m_LogLevel = Bind("General", "Log Level", APILogger.APILogLevel.Info, 
            "Set how much logging you want to see in the console. The higher the level the more you will see.\n" +
            "Errors - Only show errors\n" +
            "Warnings - Show errors and warnings\n" +
            "Info - Show errors, warnings and info\n" +
            "Debug - Show all logs including debug logs");
            
        m_ExportGameToJSON = Bind("Exporting", "Export Game to JSON", false,
            $"When set to true JSONLoader will export as much data as it can to '{ModdingToolsPlugin.ExportPath}'.");

        m_HotReloadJSONOnFocus = Bind("General", "Hot Reload JSON On Focus", true,
            "When true, editing any mod .json file and then re-focusing the game window reloads all JSON " +
            "without restarting. Handy while authoring content; leave off for normal play.\n" +
            "Note: edited values on existing content reload well, but removing content or changing set " +
            "membership may require a full restart to fully apply.");

        m_AutoContinueSave = Bind("General", "Auto Continue Save", false,
            "When true, the game skips the studio/legal splash screens and the main menu on startup and " +
            "loads your most recent save directly (equivalent to pressing 'Continue').\n" +
            "Only auto-continues on the initial boot; quitting to the main menu in-game leaves it up as " +
            "normal. If no save exists yet, the main menu is shown as normal. To reach the menu on boot, " +
            "turn this off.");

        m_EnableDeveloperConsole = Bind("Developer Console", "Enable Developer Console", false,
            "When true, a text console for testing mods can be opened in the game with the key below. " +
            "Type 'help' in it for the commands. Mods add their own commands with [ConsoleCommand]. " +
            "Leave off for normal play.");

        m_DeveloperConsoleKey = Bind("Developer Console", "Open Console Key", UnityEngine.InputSystem.Key.Backquote,
            "The key that opens and closes the developer console. Backquote is the key under Esc (` and ~).");
    }

    private static ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, string description)
	{
		return m_ConfigFile.Bind(section, key, defaultValue, new ConfigDescription(description, null, Array.Empty<object>()));
	}
}