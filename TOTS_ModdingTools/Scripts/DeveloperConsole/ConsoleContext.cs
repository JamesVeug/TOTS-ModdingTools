using System;
using UnityEngine;

namespace TOTS_ModdingTools;

/// <summary>
/// Handed to a console command that declares it as its first parameter. Lets the command print
/// as it goes, and gives it the raw text after the command name.
/// </summary>
public sealed class ConsoleContext
{
    private readonly Action<string, Color> m_print;

    /// <summary>The whole line as typed.</summary>
    public string Line { get; }

    /// <summary>Everything after the command name, untrimmed of quotes.</summary>
    public string RawArguments { get; }

    internal ConsoleContext(string line, string rawArguments, Action<string, Color> print)
    {
        Line = line;
        RawArguments = rawArguments;
        m_print = print;
    }

    public void Print(string text) => m_print(text, DeveloperConsole.OutputColor);

    public void PrintWarning(string text) => m_print(text, DeveloperConsole.WarningColor);

    public void PrintError(string text) => m_print(text, DeveloperConsole.ErrorColor);

    public void Print(string text, Color color) => m_print(text, color);
}
