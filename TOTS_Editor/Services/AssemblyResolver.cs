using System.Reflection;

namespace TOTS_Editor.Services;

/// <summary>
/// Resolves game / mod assemblies (ModdingTools.dll, Assembly-CSharp.dll, UnityEngine*.dll,
/// Newtonsoft.Json.dll, BepInEx.dll, ...) at runtime from the game install, since the editor
/// does not ship copies of them. Must be registered BEFORE any game/mod type is used - keep
/// this class free of references to those types.
/// </summary>
public static class AssemblyResolver
{
    private static bool s_registered;
    private static readonly List<string> s_probeDirs = new();

    public static void Register()
    {
        if (s_registered)
        {
            return;
        }
        s_registered = true;

        // Order matters: nearest / most-specific first.
        AddDir(GamePaths.ExeDir);                                   // our own folder
        AddDir(Directory.GetParent(GamePaths.ExeDir)?.FullName);   // prod: plugins\ModdingTools (has ModdingTools.dll)
        AddDir(GamePaths.BuildMetadata("ModdingToolsDir"));        // dev: mod build output
        AddDir(GamePaths.ManagedDir);                              // Assembly-CSharp, UnityEngine.*, Newtonsoft
        AddDir(GamePaths.CorlibDir);                               // Unity netstandard/mscorlib copies
        AddDir(GamePaths.BepInExCoreDir);                          // BepInEx.dll, 0Harmony, etc.

        AppDomain.CurrentDomain.AssemblyResolve += OnResolve;
    }

    /// <summary>The directories that will be probed, in order (for diagnostics).</summary>
    public static IReadOnlyList<string> ProbeDirs => s_probeDirs;

    private static void AddDir(string dir)
    {
        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir) && !s_probeDirs.Contains(dir))
        {
            s_probeDirs.Add(dir);
        }
    }

    private static Assembly OnResolve(object sender, ResolveEventArgs args)
    {
        string simpleName = new AssemblyName(args.Name).Name;
        if (string.IsNullOrEmpty(simpleName))
        {
            return null;
        }

        foreach (string dir in s_probeDirs)
        {
            foreach (string ext in new[] { ".dll", ".exe" })
            {
                string candidate = Path.Combine(dir, simpleName + ext);
                if (File.Exists(candidate))
                {
                    try
                    {
                        return Assembly.LoadFrom(candidate);
                    }
                    catch
                    {
                        // Try the next candidate / directory.
                    }
                }
            }
        }

        return null;
    }
}
