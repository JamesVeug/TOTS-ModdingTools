using System;

namespace TOTS_ModdingTools;

/// <summary>
/// Registers a method as a developer console command. Put it on any static method in your plugin's
/// assembly, or on an instance method of your <c>BaseUnityPlugin</c> subclass.
/// <para>
/// Parameters are parsed from the typed line: <c>string</c>, <c>int</c>, <c>long</c>, <c>ulong</c>,
/// <c>float</c>, <c>double</c>, <c>bool</c>, any <c>enum</c> (by name, case-insensitive) and
/// <c>string[]</c> (the remaining words). Optional parameters take their default when omitted.
/// A first parameter of type <see cref="ConsoleContext"/> receives the console itself.
/// </para>
/// <para>
/// The return value is printed: <c>void</c> prints nothing, a <c>string</c> prints as is, any other
/// <c>IEnumerable</c> prints one line per element, anything else prints its <c>ToString()</c>.
/// </para>
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class ConsoleCommandAttribute : Attribute
{
    /// <summary>The word typed to run the command, e.g. <c>"time.set"</c>. Case-insensitive.</summary>
    public string Name { get; }

    /// <summary>One line shown by <c>help</c>.</summary>
    public string Description { get; }

    public ConsoleCommandAttribute(string name) : this(name, null) { }

    public ConsoleCommandAttribute(string name, string description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A command name is required.", nameof(name));
        if (name.IndexOf(' ') >= 0)
            throw new ArgumentException("A command name cannot contain spaces.", nameof(name));
        Name = name.Trim();
        Description = description ?? "";
    }
}
