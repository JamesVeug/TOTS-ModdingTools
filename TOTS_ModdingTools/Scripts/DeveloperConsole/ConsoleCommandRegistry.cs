using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;

using BepInEx.Bootstrap;
using UnityEngine;

namespace TOTS_ModdingTools;

/// <summary>One registered console command: where it came from and how to call it.</summary>
internal sealed class ConsoleCommand
{
    public string Name;
    public string Description;
    public string ModName;
    public bool BuiltIn;
    public MethodInfo Method;
    public object Target;
    public ParameterInfo[] Parameters;
    public bool TakesContext;

    /// <summary>"name <a> [b=1]" for help and for errors.</summary>
    public string Usage
    {
        get
        {
            StringBuilder sb = new StringBuilder(Name);
            foreach (ParameterInfo p in Parameters)
            {
                sb.Append(' ');
                string label = p.ParameterType.IsArray ? p.Name + "..." : p.Name;
                if (p.HasDefaultValue)
                {
                    object d = p.DefaultValue;
                    sb.Append('[').Append(label);
                    if (d != null) sb.Append('=').Append(d);
                    sb.Append(']');
                }
                else
                {
                    sb.Append('<').Append(label).Append('>');
                }
            }
            return sb.ToString();
        }
    }
}

/// <summary>
/// Finds every <see cref="ConsoleCommandAttribute"/> across loaded plugins, parses typed lines and
/// calls the matching method. Discovery is lazy: the first open, or <c>reload</c>.
/// </summary>
internal static class ConsoleCommandRegistry
{
    private static readonly Dictionary<string, ConsoleCommand> s_commands =
        new Dictionary<string, ConsoleCommand>(StringComparer.OrdinalIgnoreCase);

    private static bool s_discovered;

    public static IEnumerable<ConsoleCommand> Commands
    {
        get
        {
            EnsureDiscovered();
            return s_commands.Values.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase);
        }
    }

    public static bool TryGet(string name, out ConsoleCommand command)
    {
        EnsureDiscovered();
        return s_commands.TryGetValue(name, out command);
    }

    /// <summary>Command names starting with <paramref name="prefix"/>, sorted.</summary>
    public static List<string> Complete(string prefix)
    {
        EnsureDiscovered();
        return s_commands.Keys
            .Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static void EnsureDiscovered()
    {
        if (!s_discovered)
        {
            Discover();
        }
    }

    /// <summary>Scans every loaded plugin's assembly. Safe to call again; replaces the table.</summary>
    public static void Discover()
    {
        s_discovered = true;
        s_commands.Clear();

        HashSet<Assembly> scanned = new HashSet<Assembly>();
        foreach (KeyValuePair<string, BepInEx.PluginInfo> pair in Chainloader.PluginInfos)
        {
            BepInEx.PluginInfo info = pair.Value;
            if (info?.Instance == null)
            {
                continue;
            }

            Assembly assembly = info.Instance.GetType().Assembly;
            if (!scanned.Add(assembly))
            {
                continue;
            }

            string modName = ModsSettingsSection.GetModName(info);
            bool builtIn = assembly == typeof(ConsoleCommandRegistry).Assembly;

            foreach (Type type in SafeGetTypes(assembly))
            {
                ScanType(type, info, modName, builtIn);
            }
        }

        APILogger.LogInfo($"Developer console found {s_commands.Count} command(s).");
    }

    private static IEnumerable<Type> SafeGetTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            // A mod with one unloadable type still gets its other commands.
            return e.Types.Where(t => t != null);
        }
        catch (Exception e)
        {
            APILogger.LogWarning($"Developer console could not scan {assembly.GetName().Name}: {e.Message}");
            return Array.Empty<Type>();
        }
    }

    private static void ScanType(Type type, BepInEx.PluginInfo plugin, string modName, bool builtIn)
    {
        MethodInfo[] methods;
        try
        {
            methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                                      BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
        }
        catch (Exception)
        {
            return;
        }

        foreach (MethodInfo method in methods)
        {
            ConsoleCommandAttribute[] attributes;
            try
            {
                attributes = method.GetCustomAttributes<ConsoleCommandAttribute>(true).ToArray();
            }
            catch (Exception)
            {
                continue;
            }

            if (attributes.Length == 0)
            {
                continue;
            }

            if (!TryBuild(method, plugin, modName, builtIn, out ConsoleCommand template, out string problem))
            {
                APILogger.LogWarning($"Console command {modName}.{type.Name}.{method.Name} skipped: {problem}");
                continue;
            }

            foreach (ConsoleCommandAttribute attribute in attributes)
            {
                ConsoleCommand command = new ConsoleCommand
                {
                    Name = attribute.Name,
                    Description = attribute.Description,
                    ModName = modName,
                    BuiltIn = builtIn,
                    Method = template.Method,
                    Target = template.Target,
                    Parameters = template.Parameters,
                    TakesContext = template.TakesContext,
                };
                Register(command);
            }
        }
    }

    private static bool TryBuild(MethodInfo method, BepInEx.PluginInfo plugin, string modName, bool builtIn,
        out ConsoleCommand command, out string problem)
    {
        command = null;
        problem = null;

        if (method.ContainsGenericParameters)
        {
            problem = "generic methods are not supported.";
            return false;
        }

        object target = null;
        if (!method.IsStatic)
        {
            // The only instance we can call on is the plugin itself.
            if (method.DeclaringType != null && method.DeclaringType.IsInstanceOfType(plugin.Instance))
            {
                target = plugin.Instance;
            }
            else
            {
                problem = "an instance method must be on the plugin class; make it static.";
                return false;
            }
        }

        ParameterInfo[] all = method.GetParameters();
        bool takesContext = all.Length > 0 && all[0].ParameterType == typeof(ConsoleContext);
        ParameterInfo[] parameters = takesContext ? all.Skip(1).ToArray() : all;

        for (int i = 0; i < parameters.Length; i++)
        {
            ParameterInfo p = parameters[i];
            if (p.IsOut || p.ParameterType.IsByRef)
            {
                problem = $"parameter '{p.Name}' is by-ref.";
                return false;
            }
            if (p.ParameterType == typeof(ConsoleContext))
            {
                problem = "ConsoleContext must be the first parameter.";
                return false;
            }
            if (p.ParameterType.IsArray)
            {
                if (p.ParameterType != typeof(string[]))
                {
                    problem = $"parameter '{p.Name}': only string[] arrays are supported.";
                    return false;
                }
                if (i != parameters.Length - 1)
                {
                    problem = $"parameter '{p.Name}': a string[] must be the last parameter.";
                    return false;
                }
            }
            else if (!CanParse(p.ParameterType))
            {
                problem = $"parameter '{p.Name}' has unsupported type {p.ParameterType.Name}.";
                return false;
            }
        }

        command = new ConsoleCommand
        {
            ModName = modName,
            BuiltIn = builtIn,
            Method = method,
            Target = target,
            Parameters = parameters,
            TakesContext = takesContext,
        };
        return true;
    }

    private static void Register(ConsoleCommand command)
    {
        if (!s_commands.TryGetValue(command.Name, out ConsoleCommand existing))
        {
            s_commands.Add(command.Name, command);
            return;
        }

        // Same name twice. Built-in commands keep the bare name; everything else moves under its
        // mod's name so both stay reachable.
        if (existing.BuiltIn && !command.BuiltIn)
        {
            RegisterPrefixed(command, existing);
        }
        else if (command.BuiltIn && !existing.BuiltIn)
        {
            s_commands[command.Name] = command;
            RegisterPrefixed(existing, command);
        }
        else
        {
            s_commands.Remove(existing.Name);
            string bare = command.Name;
            existing.Name = $"{SafeModName(existing.ModName)}.{bare}";
            command.Name = $"{SafeModName(command.ModName)}.{bare}";
            s_commands[existing.Name] = existing;
            s_commands[command.Name] = command;
            APILogger.LogWarning($"Console command '{bare}' is defined by both {existing.ModName} and " +
                                 $"{command.ModName}; registered as '{existing.Name}' and '{command.Name}'.");
        }
    }

    private static void RegisterPrefixed(ConsoleCommand command, ConsoleCommand winner)
    {
        string bare = command.Name;
        command.Name = $"{SafeModName(command.ModName)}.{bare}";
        s_commands[command.Name] = command;
        APILogger.LogWarning($"Console command '{bare}' from {command.ModName} clashes with the built-in " +
                             $"one from {winner.ModName}; registered as '{command.Name}'.");
    }

    private static string SafeModName(string modName)
    {
        StringBuilder sb = new StringBuilder(modName.Length);
        foreach (char c in modName)
        {
            if (!char.IsWhiteSpace(c)) sb.Append(c);
        }
        return sb.Length == 0 ? "Mod" : sb.ToString();
    }

    // ---- running -------------------------------------------------------------------------

    /// <summary>Parses and runs one typed line. Everything it prints goes through <paramref name="print"/>.</summary>
    public static void Execute(string line, Action<string, Color> print)
    {
        EnsureDiscovered();

        List<string> words = Tokenize(line);
        if (words.Count == 0)
        {
            return;
        }

        string name = words[0];
        if (!TryGet(name, out ConsoleCommand command))
        {
            List<string> near = Complete(name);
            string hint = near.Count > 0 ? " Did you mean: " + string.Join(", ", near.Take(6)) + "?" : "";
            print($"Unknown command '{name}'.{hint} Type 'help' for the list.", DeveloperConsole.ErrorColor);
            return;
        }

        string rawArguments = line.Trim();
        rawArguments = rawArguments.Length > name.Length ? rawArguments.Substring(name.Length).TrimStart() : "";
        ConsoleContext context = new ConsoleContext(line, rawArguments, print);

        object[] arguments;
        try
        {
            arguments = BindArguments(command, words.Skip(1).ToList(), context);
        }
        catch (ArgumentException e)
        {
            print(e.Message, DeveloperConsole.ErrorColor);
            print("Usage: " + command.Usage, DeveloperConsole.HintColor);
            return;
        }

        object result;
        try
        {
            result = command.Method.Invoke(command.Target, arguments);
        }
        catch (TargetInvocationException e) when (e.InnerException != null)
        {
            print($"{command.Name} failed: {e.InnerException.GetType().Name}: {e.InnerException.Message}", DeveloperConsole.ErrorColor);
            APILogger.LogError($"Console command {command.Name} failed: {e.InnerException}");
            return;
        }
        catch (Exception e)
        {
            print($"{command.Name} failed: {e.GetType().Name}: {e.Message}", DeveloperConsole.ErrorColor);
            APILogger.LogError($"Console command {command.Name} failed: {e}");
            return;
        }

        PrintResult(result, print);
    }

    private static void PrintResult(object result, Action<string, Color> print)
    {
        switch (result)
        {
            case null:
                return;
            case string s:
                foreach (string part in s.Split('\n'))
                {
                    print(part.TrimEnd('\r'), DeveloperConsole.OutputColor);
                }
                return;
            case IEnumerable enumerable:
                foreach (object item in enumerable)
                {
                    print(item?.ToString() ?? "null", DeveloperConsole.OutputColor);
                }
                return;
            default:
                print(result.ToString(), DeveloperConsole.OutputColor);
                return;
        }
    }

    private static object[] BindArguments(ConsoleCommand command, List<string> words, ConsoleContext context)
    {
        ParameterInfo[] parameters = command.Parameters;
        int offset = command.TakesContext ? 1 : 0;
        object[] values = new object[parameters.Length + offset];
        if (command.TakesContext)
        {
            values[0] = context;
        }

        int wordIndex = 0;
        for (int i = 0; i < parameters.Length; i++)
        {
            ParameterInfo p = parameters[i];
            if (p.ParameterType.IsArray)
            {
                values[i + offset] = words.Skip(wordIndex).ToArray();
                wordIndex = words.Count;
                continue;
            }

            if (wordIndex >= words.Count)
            {
                if (p.HasDefaultValue)
                {
                    values[i + offset] = p.DefaultValue;
                    continue;
                }
                throw new ArgumentException($"Missing argument <{p.Name}>.");
            }

            string word = words[wordIndex++];
            if (!TryParse(p.ParameterType, word, out object value))
            {
                string expected = p.ParameterType.IsEnum
                    ? "one of " + string.Join(", ", Enum.GetNames(p.ParameterType))
                    : "a " + FriendlyTypeName(p.ParameterType);
                throw new ArgumentException($"'{word}' is not valid for <{p.Name}>: expected {expected}.");
            }
            values[i + offset] = value;
        }

        if (wordIndex < words.Count)
        {
            throw new ArgumentException($"Too many arguments: '{string.Join(" ", words.Skip(wordIndex))}'.");
        }

        return values;
    }

    private static bool CanParse(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type == typeof(string) || type == typeof(int) || type == typeof(long) || type == typeof(ulong) ||
               type == typeof(float) || type == typeof(double) || type == typeof(bool) || type.IsEnum;
    }

    private static string FriendlyTypeName(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(int) || type == typeof(long) || type == typeof(ulong)) return "whole number";
        if (type == typeof(float) || type == typeof(double)) return "number";
        if (type == typeof(bool)) return "yes/no (on, off, true, false, 1, 0)";
        return type.Name;
    }

    private static bool TryParse(Type type, string word, out object value)
    {
        value = null;
        type = Nullable.GetUnderlyingType(type) ?? type;
        CultureInfo c = CultureInfo.InvariantCulture;

        if (type == typeof(string)) { value = word; return true; }
        if (type == typeof(int)) { if (int.TryParse(word, NumberStyles.Integer, c, out int i)) { value = i; return true; } return false; }
        if (type == typeof(long)) { if (long.TryParse(word, NumberStyles.Integer, c, out long l)) { value = l; return true; } return false; }
        if (type == typeof(ulong)) { if (ulong.TryParse(word, NumberStyles.Integer, c, out ulong u)) { value = u; return true; } return false; }
        if (type == typeof(float)) { if (float.TryParse(word, NumberStyles.Float, c, out float f)) { value = f; return true; } return false; }
        if (type == typeof(double)) { if (double.TryParse(word, NumberStyles.Float, c, out double d)) { value = d; return true; } return false; }
        if (type == typeof(bool))
        {
            switch (word.ToLowerInvariant())
            {
                case "1": case "on": case "true": case "yes": case "y": value = true; return true;
                case "0": case "off": case "false": case "no": case "n": value = false; return true;
                default: return false;
            }
        }
        if (type.IsEnum)
        {
            try
            {
                value = Enum.Parse(type, word, true);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
        return false;
    }

    /// <summary>Splits on spaces; "double quotes" keep a phrase together and drop the quotes.</summary>
    internal static List<string> Tokenize(string line)
    {
        List<string> words = new List<string>();
        if (string.IsNullOrEmpty(line))
        {
            return words;
        }

        StringBuilder current = new StringBuilder();
        bool inQuotes = false;
        bool hasWord = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (ch == '"')
            {
                inQuotes = !inQuotes;
                hasWord = true;
                continue;
            }
            if (!inQuotes && char.IsWhiteSpace(ch))
            {
                if (hasWord)
                {
                    words.Add(current.ToString());
                    current.Length = 0;
                    hasWord = false;
                }
                continue;
            }
            current.Append(ch);
            hasWord = true;
        }
        if (hasWord)
        {
            words.Add(current.ToString());
        }
        return words;
    }
}
