using System;

namespace TOTS_ModdingTools;

/// <summary>Icons available on mod settings action buttons.</summary>
public enum ConfigButtonIcon
{
    None,
    ExternalLink
}

/// <summary>Displays a parameterless void method on a BepInEx plugin as a button in its Mods section.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class ConfigButtonAttribute : Attribute
{
    public string Label { get; }

    public ConfigButtonIcon Icon { get; }

    public ConfigButtonAttribute(string label) : this(label, ConfigButtonIcon.None) { }

    public ConfigButtonAttribute(string label, ConfigButtonIcon icon)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new ArgumentException("A button label is required.", nameof(label));
        Label = label;
        Icon = icon;
    }
}
