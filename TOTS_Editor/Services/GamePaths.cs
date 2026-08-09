using System.Reflection;

namespace TOTS_Editor.Services;

/// <summary>
/// Locates the Tales of the Shire install and the folders the editor must probe for game /
/// mod assemblies. Deliberately contains NO references to game or mod types so it is safe to
/// use before the assembly resolver is wired up.
/// </summary>
public static class GamePaths
{
    private static string s_gameRoot;

    /// <summary>Directory containing the running editor executable.</summary>
    public static string ExeDir => AppContext.BaseDirectory.TrimEnd('\\', '/');

    /// <summary>
    /// The Tales of the Shire install root (the folder containing TotS.exe / TotS_Data), or null
    /// if it could not be found. Resolved from, in order: env var, walking up from the exe,
    /// then the path baked in at build time.
    /// </summary>
    public static string GameRoot
    {
        get
        {
            if (s_gameRoot != null)
            {
                return s_gameRoot.Length == 0 ? null : s_gameRoot;
            }

            string found = ResolveGameRoot();
            s_gameRoot = found ?? string.Empty;
            return found;
        }
    }

    /// <summary>Explicitly override the detected game root (e.g. from a folder picker).</summary>
    public static void SetGameRoot(string root)
    {
        s_gameRoot = string.IsNullOrWhiteSpace(root) ? string.Empty : root.TrimEnd('\\', '/');
    }

    public static bool IsGameRoot(string dir)
    {
        return !string.IsNullOrEmpty(dir)
               && (File.Exists(Path.Combine(dir, "TotS.exe")) || Directory.Exists(Path.Combine(dir, "TotS_Data")));
    }

    public static string ManagedDir => GameRoot == null ? null : Path.Combine(GameRoot, "TotS_Data", "Managed");
    public static string CorlibDir => GameRoot == null ? null : Path.Combine(GameRoot, "unstripped_corlib");
    public static string BepInExCoreDir => GameRoot == null ? null : Path.Combine(GameRoot, "BepInEx", "core");
    public static string PluginsDir => GameRoot == null ? null : Path.Combine(GameRoot, "BepInEx", "plugins");

    /// <summary>Value of an [assembly: AssemblyMetadata(key, value)] baked in at build time.</summary>
    public static string BuildMetadata(string key)
    {
        foreach (AssemblyMetadataAttribute attr in
                 Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>())
        {
            if (string.Equals(attr.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return attr.Value;
            }
        }
        return null;
    }

    private static string ResolveGameRoot()
    {
        // 1. Environment override.
        string env = Environment.GetEnvironmentVariable("TOTS_PATH");
        if (IsGameRoot(env))
        {
            return env.TrimEnd('\\', '/');
        }

        // 2. Walk up from the exe (production: <root>\BepInEx\plugins\ModdingTools\Editor).
        DirectoryInfo dir = new DirectoryInfo(ExeDir);
        while (dir != null)
        {
            if (IsGameRoot(dir.FullName))
            {
                return dir.FullName.TrimEnd('\\', '/');
            }
            dir = dir.Parent;
        }

        // 3. Path baked in at build time (dev fallback).
        string baked = BuildMetadata("TOTSPath");
        if (IsGameRoot(baked))
        {
            return baked.TrimEnd('\\', '/');
        }

        return null;
    }
}
