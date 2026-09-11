using System;

namespace TOTS_ModdingTools;

/// <summary>Displays a parameterless void method on a BepInEx plugin as a button in its Mods section.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class ConfigButtonAttribute : Attribute
{
    public string Label { get; }

    public ConfigButtonAttribute(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new ArgumentException("A button label is required.", nameof(label));
        Label = label;
    }
}
