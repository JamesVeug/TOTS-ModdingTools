using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using TOTS_ModdingTools;

/// <summary>
/// Watches the BepInEx plugins folder for changes to mod .json files and reloads only the changed
/// ones via <see cref="ModdingToolsPlugin.LoadFiles"/> when the game window regains focus.
///
/// The FileSystemWatcher fires on a background thread and only ever records the changed paths - the
/// actual reload runs on Unity's main thread inside OnApplicationFocus, keeping all Unity/manager
/// calls thread-safe. Reloading only happens when a change was detected and the feature is enabled.
/// </summary>
public static class HotReloadManager
{
    private static bool s_initialized;
    private static FileSystemWatcher s_watcher;

    // Guards s_changedFiles; the watcher writes from a background thread, OnFocus drains on the main thread.
    private static readonly object s_lock = new object();
    private static readonly HashSet<string> s_changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static void Initialize()
    {
        if (s_initialized)
        {
            return;
        }
        s_initialized = true;

        try
        {
            s_watcher = new FileSystemWatcher(Paths.PluginPath, "*.json")
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            };

            s_watcher.Changed += OnFileChanged;
            s_watcher.Created += OnFileChanged;
            s_watcher.Deleted += OnFileChanged;
            s_watcher.Renamed += OnFileChanged;

            s_watcher.EnableRaisingEvents = Configs.HotReloadJSONOnFocus;

            // Keep the watcher in sync when the user toggles the config live from the in-game Mods menu.
            ConfigEntry<bool> entry = Configs.HotReloadJSONOnFocusEntry;
            if (entry != null)
            {
                entry.SettingChanged += (_, _) =>
                {
                    if (s_watcher != null)
                    {
                        s_watcher.EnableRaisingEvents = Configs.HotReloadJSONOnFocus;
                    }
                };
            }

            APILogger.LogInfo($"HotReloadManager watching '{Paths.PluginPath}' for .json changes " +
                              $"(enabled: {Configs.HotReloadJSONOnFocus}).");
        }
        catch (Exception e)
        {
            APILogger.LogError("HotReloadManager failed to start the file watcher; hot reload is unavailable.");
            APILogger.LogException(e);
            s_watcher = null;
        }
    }

    /// <summary>
    /// Called from <see cref="ModdingToolsPlugin"/>'s OnApplicationFocus on the Unity main thread.
    /// Reloads only the JSON files that changed while unfocused, if the feature is enabled.
    /// </summary>
    public static void OnFocus(bool hasFocus)
    {
        if (!hasFocus || !Configs.HotReloadJSONOnFocus)
        {
            return;
        }

        List<string> changed;
        lock (s_lock)
        {
            if (s_changedFiles.Count == 0)
            {
                return;
            }

            // Only reload files that still exist (a deleted/renamed-away path can't be loaded).
            changed = s_changedFiles.Where(File.Exists).ToList();
            s_changedFiles.Clear();
        }

        if (changed.Count == 0)
        {
            return;
        }

        try
        {
            APILogger.LogInfo($"HotReloadManager: reloading {changed.Count} changed JSON file(s) on focus: " +
                              string.Join(", ", changed.Select(Path.GetFileName)));
            ModdingToolsPlugin.LoadFiles(changed);
        }
        catch (Exception e)
        {
            APILogger.LogError("HotReloadManager: reload on focus failed.");
            APILogger.LogException(e);
        }
    }

    private static void OnFileChanged(object sender, FileSystemEventArgs e)
    {
        // Runs on a background thread - only record the path here, never touch Unity APIs.
        // Ignore our own export output and the bundled examples (mirrors GetFilesInPluginsFolder).
        string path = e.FullPath;
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        string exportedFolder = Path.Combine(ModdingToolsPlugin.JSONLoaderDirectory, "Exported");
        string examplesFolder = Path.Combine(ModdingToolsPlugin.JSONLoaderDirectory, "Examples");
        if (path.Contains(exportedFolder) || path.Contains(examplesFolder))
        {
            return;
        }

        lock (s_lock)
        {
            s_changedFiles.Add(path);
        }
    }
}
