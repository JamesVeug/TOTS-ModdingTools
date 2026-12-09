using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TOTS_ModdingTools;

/// <summary>
/// The in-game developer console: an IMGUI panel over the top of the screen with a scrolling
/// output and one input line. Off unless <see cref="Configs.EnableDeveloperConsole"/> is on;
/// opened and closed with <see cref="Configs.DeveloperConsoleKey"/>.
/// <para>
/// Keys are read straight from the Input System (<c>Keyboard.current</c>), not from IMGUI events,
/// so typing works whatever input handling the game was built with. While the console is open the
/// game's own action maps are held disabled (<see cref="GameInputBlocker"/>) so typed keys do not
/// move the hobbit.
/// </para>
/// </summary>
internal sealed class DeveloperConsole : MonoBehaviour
{
    public static readonly Color OutputColor = new Color(0.92f, 0.92f, 0.92f);
    public static readonly Color EchoColor = new Color(0.55f, 0.75f, 1f);
    public static readonly Color HintColor = new Color(0.65f, 0.65f, 0.65f);
    public static readonly Color WarningColor = new Color(1f, 0.85f, 0.4f);
    public static readonly Color ErrorColor = new Color(1f, 0.45f, 0.45f);
    public static readonly Color LogColor = new Color(0.6f, 0.8f, 0.6f);

    private const int MaxLines = 1000;
    private const int MaxHistory = 100;
    private const float KeyRepeatDelay = 0.4f;
    private const float KeyRepeatInterval = 0.035f;

    private struct Line
    {
        public string Text;
        public Color Color;
    }

    private static DeveloperConsole s_instance;

    private readonly object m_lock = new object();
    private readonly List<Line> m_lines = new List<Line>();
    private readonly List<string> m_history = new List<string>();
    private readonly StringBuilder m_input = new StringBuilder();

    private bool m_open;
    private int m_toggleFrame = -1;
    private int m_hiddenUntilFrame = -1;
    private int m_historyIndex = -1;
    private string m_historyDraft = "";
    private int m_scrollFromBottom;
    private float m_backspaceHeldSince = -1f;
    private float m_nextBackspaceRepeat;

    private bool m_cursorWasVisible;
    private CursorLockMode m_cursorLockWas;

    private ConsoleLogListener m_logListener;
    private bool m_logTail = true;
    private LogLevel m_logTailLevel = LogLevel.Error;
    private bool m_capturingCommandOutput;

    private GUIStyle m_lineStyle;
    private GUIStyle m_titleStyle;
    private Texture2D m_background;
    private Texture2D m_inputBackground;

    public static bool IsOpen => s_instance != null && s_instance.m_open;

    public static DeveloperConsole Instance => s_instance;

    public IReadOnlyList<string> History => m_history;

    public bool LogTail
    {
        get => m_logTail;
        set => m_logTail = value;
    }

    public LogLevel LogTailLevel
    {
        get => m_logTailLevel;
        set => m_logTailLevel = value;
    }

    // ---- lifecycle -----------------------------------------------------------------------

    /// <summary>Creates the console component once. Called from the plugin's Awake.</summary>
    public static void Initialize(ModdingToolsPlugin plugin)
    {
        if (s_instance != null)
        {
            return;
        }

        GameObject go = new GameObject("ModdingTools_DeveloperConsole");
        go.transform.SetParent(plugin.transform, false);
        go.hideFlags = HideFlags.HideAndDontSave;
        s_instance = go.AddComponent<DeveloperConsole>();

        Configs.EnableDeveloperConsoleEntry.SettingChanged += (_, _) =>
        {
            if (!Configs.EnableDeveloperConsole && s_instance != null && s_instance.m_open)
            {
                s_instance.Close();
            }
        };
    }

    private void Awake()
    {
        m_logListener = new ConsoleLogListener(this);
        BepInEx.Logging.Logger.Listeners.Add(m_logListener);
    }

    private void OnDestroy()
    {
        if (m_open)
        {
            Close();
        }
        if (m_logListener != null)
        {
            BepInEx.Logging.Logger.Listeners.Remove(m_logListener);
            m_logListener = null;
        }
        if (s_instance == this)
        {
            s_instance = null;
        }
    }

    // ---- open / close --------------------------------------------------------------------

    public void Toggle()
    {
        if (m_open) Close();
        else Open();
    }

    public void Open()
    {
        if (m_open || !Configs.EnableDeveloperConsole)
        {
            return;
        }

        m_open = true;
        m_toggleFrame = Time.frameCount;
        m_historyIndex = -1;
        m_scrollFromBottom = 0;

        m_cursorWasVisible = Cursor.visible;
        m_cursorLockWas = Cursor.lockState;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        GameInputBlocker.Acquire();
        if (Keyboard.current != null) Keyboard.current.onTextInput += OnTextInput;

        if (m_lines.Count == 0)
        {
            Print($"Developer console. '{Configs.DeveloperConsoleKey}' or Esc closes it; 'help' lists commands; Tab completes a name.", HintColor);
        }
    }

    public void Close()
    {
        if (!m_open)
        {
            return;
        }

        m_open = false;
        m_toggleFrame = Time.frameCount;
        if (Keyboard.current != null) Keyboard.current.onTextInput -= OnTextInput;
        GameInputBlocker.Release();

        Cursor.visible = m_cursorWasVisible;
        Cursor.lockState = m_cursorLockWas;
    }

    /// <summary>Keeps the panel off screen for a few frames, e.g. around a screenshot.</summary>
    public void HideFor(int frames)
    {
        m_hiddenUntilFrame = Time.frameCount + frames;
    }

    // ---- output --------------------------------------------------------------------------

    public static void Print(string text, Color color)
    {
        s_instance?.AddLine(text, color);
    }

    public static void Print(string text)
    {
        Print(text, OutputColor);
    }

    public void Clear()
    {
        lock (m_lock)
        {
            m_lines.Clear();
        }
        m_scrollFromBottom = 0;
    }

    private void AddLine(string text, Color color)
    {
        if (text == null)
        {
            text = "null";
        }

        lock (m_lock)
        {
            foreach (string part in text.Split('\n'))
            {
                m_lines.Add(new Line { Text = part.TrimEnd('\r'), Color = color });
            }
            if (m_lines.Count > MaxLines)
            {
                m_lines.RemoveRange(0, m_lines.Count - MaxLines);
            }
        }
        m_scrollFromBottom = 0;
    }

    /// <summary>A BepInEx log line. Shown when tailing is on and the level is severe enough, or
    /// while a command runs, when everything it logs is shown too.</summary>
    private void OnLogEvent(LogEventArgs e)
    {
        if (e.Data is string s && s.StartsWith("[Console] ", StringComparison.Ordinal))
        {
            return; // our own echo of what the console already shows
        }

        bool wanted = m_capturingCommandOutput
            ? (int)e.Level <= (int)LogLevel.Info
            : m_logTail && (int)e.Level <= (int)m_logTailLevel;
        if (!wanted)
        {
            return;
        }

        Color color = e.Level switch
        {
            LogLevel.Fatal or LogLevel.Error => ErrorColor,
            LogLevel.Warning => WarningColor,
            _ => LogColor,
        };
        string source = e.Source != null ? e.Source.SourceName : "?";
        AddLine($"[{e.Level}:{source}] {e.Data}", color);
    }

    // ---- input ---------------------------------------------------------------------------

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (!Configs.EnableDeveloperConsole)
        {
            if (m_open) Close();
            return;
        }

        // Every plugin has loaded by the first frame, so the scan can run and log its count now
        // instead of on the first open.
        ConsoleCommandRegistry.EnsureDiscovered();

        if (ToggleKeyPressed(keyboard) && m_toggleFrame != Time.frameCount)
        {
            Toggle();
            return;
        }

        if (!m_open)
        {
            return;
        }

        GameInputBlocker.Tick();
        HandleKeys(keyboard);

        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel > 0.01f) ScrollBy(3);
            else if (wheel < -0.01f) ScrollBy(-3);
        }
    }

    private static bool ToggleKeyPressed(Keyboard keyboard)
    {
        Key key = Configs.DeveloperConsoleKey;
        if (key == Key.None)
        {
            return false;
        }
        try
        {
            return keyboard[key].wasPressedThisFrame;
        }
        catch (Exception)
        {
            return false; // a Key value this keyboard layout has no control for
        }
    }

    private void OnTextInput(char ch)
    {
        // The toggle key's own character arrives a frame or two after the key press that opened
        // the console, so a small window after a toggle is ignored, not just the toggle frame.
        if (!m_open || Time.frameCount - m_toggleFrame <= 2 || char.IsControl(ch))
        {
            return;
        }

        m_input.Append(ch);
        m_historyIndex = -1;
    }

    private void HandleKeys(Keyboard kb)
    {
        bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;

        if (kb.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }

        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
        {
            Submit();
            return;
        }

        if (BackspacePressed(kb))
        {
            if (m_input.Length > 0)
            {
                if (ctrl)
                {
                    int end = m_input.Length;
                    while (end > 0 && m_input[end - 1] == ' ') end--;
                    while (end > 0 && m_input[end - 1] != ' ') end--;
                    m_input.Length = end;
                }
                else
                {
                    m_input.Length--;
                }
            }
        }

        if (kb.upArrowKey.wasPressedThisFrame) StepHistory(-1);
        if (kb.downArrowKey.wasPressedThisFrame) StepHistory(+1);
        if (kb.tabKey.wasPressedThisFrame) CompleteInput();
        if (kb.pageUpKey.wasPressedThisFrame) ScrollBy(10);
        if (kb.pageDownKey.wasPressedThisFrame) ScrollBy(-10);
        if (kb.homeKey.wasPressedThisFrame && ctrl) m_scrollFromBottom = int.MaxValue / 2;
        if (kb.endKey.wasPressedThisFrame && ctrl) m_scrollFromBottom = 0;

        if (ctrl && kb.vKey.wasPressedThisFrame)
        {
            string clip = GUIUtility.systemCopyBuffer;
            if (!string.IsNullOrEmpty(clip))
            {
                m_input.Append(clip.Replace("\r", "").Replace('\n', ' '));
            }
        }

        if (ctrl && kb.lKey.wasPressedThisFrame)
        {
            Clear();
        }
    }

    private bool BackspacePressed(Keyboard kb)
    {
        if (kb.backspaceKey.wasPressedThisFrame)
        {
            m_backspaceHeldSince = Time.unscaledTime;
            m_nextBackspaceRepeat = m_backspaceHeldSince + KeyRepeatDelay;
            return true;
        }

        if (kb.backspaceKey.isPressed && m_backspaceHeldSince >= 0f && Time.unscaledTime >= m_nextBackspaceRepeat)
        {
            m_nextBackspaceRepeat = Time.unscaledTime + KeyRepeatInterval;
            return true;
        }

        if (!kb.backspaceKey.isPressed)
        {
            m_backspaceHeldSince = -1f;
        }
        return false;
    }

    private void ScrollBy(int lines)
    {
        int total;
        lock (m_lock) total = m_lines.Count;
        m_scrollFromBottom = Mathf.Clamp(m_scrollFromBottom + lines, 0, Mathf.Max(0, total - 1));
    }

    private void StepHistory(int direction)
    {
        if (m_history.Count == 0)
        {
            return;
        }

        if (m_historyIndex == -1)
        {
            if (direction > 0) return;
            m_historyDraft = m_input.ToString();
            m_historyIndex = m_history.Count - 1;
        }
        else
        {
            m_historyIndex += direction;
            if (m_historyIndex >= m_history.Count)
            {
                m_historyIndex = -1;
                SetInput(m_historyDraft);
                return;
            }
            if (m_historyIndex < 0)
            {
                m_historyIndex = 0;
            }
        }

        SetInput(m_history[m_historyIndex]);
    }

    private void SetInput(string text)
    {
        m_input.Length = 0;
        m_input.Append(text);
    }

    private void CompleteInput()
    {
        string current = m_input.ToString();
        if (current.Contains(' '))
        {
            return; // only the command name completes
        }

        List<string> matches = ConsoleCommandRegistry.Complete(current);
        if (matches.Count == 0)
        {
            return;
        }
        if (matches.Count == 1)
        {
            SetInput(matches[0] + " ");
            return;
        }

        string common = matches[0];
        foreach (string m in matches.Skip(1))
        {
            int n = 0;
            while (n < common.Length && n < m.Length && char.ToLowerInvariant(common[n]) == char.ToLowerInvariant(m[n])) n++;
            common = common.Substring(0, n);
        }
        if (common.Length > current.Length)
        {
            SetInput(common);
        }
        AddLine(string.Join("  ", matches), HintColor);
    }

    private void Submit()
    {
        string line = m_input.ToString().Trim();
        m_input.Length = 0;
        m_historyIndex = -1;
        if (line.Length == 0)
        {
            return;
        }

        if (m_history.Count == 0 || m_history[m_history.Count - 1] != line)
        {
            m_history.Add(line);
            if (m_history.Count > MaxHistory)
            {
                m_history.RemoveAt(0);
            }
        }

        AddLine("> " + line, EchoColor);
        APILogger.LogInfo("[Console] > " + line);

        m_capturingCommandOutput = true;
        try
        {
            ConsoleCommandRegistry.Execute(line, AddLine);
        }
        finally
        {
            m_capturingCommandOutput = false;
        }
    }

    // ---- drawing -------------------------------------------------------------------------

    private void OnGUI()
    {
        if (!m_open || Time.frameCount < m_hiddenUntilFrame)
        {
            return;
        }

        EnsureStyles();

        float width = Screen.width;
        float height = Mathf.Round(Screen.height * 0.45f);
        float padding = 8f;
        float inputHeight = m_lineStyle.lineHeight + 8f;
        float titleHeight = m_titleStyle.lineHeight + 4f;

        GUI.depth = -10000;
        GUI.DrawTexture(new Rect(0, 0, width, height), m_background);
        GUI.DrawTexture(new Rect(0, height - inputHeight, width, inputHeight), m_inputBackground);

        GUI.Label(new Rect(padding, 2f, width - padding * 2f, titleHeight),
            $"Developer Console   [{Configs.DeveloperConsoleKey}] close   PgUp/PgDn scroll   Tab complete",
            m_titleStyle);

        // Output: fill upwards from the input line, skipping m_scrollFromBottom lines.
        Line[] lines;
        lock (m_lock) lines = m_lines.ToArray();

        float textWidth = width - padding * 2f;
        float y = height - inputHeight - 2f;
        float top = titleHeight;
        int index = lines.Length - 1 - m_scrollFromBottom;
        Color previous = GUI.contentColor;
        while (index >= 0 && y > top)
        {
            Line line = lines[index--];
            GUIContent content = new GUIContent(line.Text);
            float h = m_lineStyle.CalcHeight(content, textWidth) + 2f;
            y -= h;
            if (y < top) break;
            GUI.contentColor = line.Color;
            GUI.Label(new Rect(padding, y, textWidth, h), content, m_lineStyle);
        }

        if (m_scrollFromBottom > 0)
        {
            GUI.contentColor = HintColor;
            GUI.Label(new Rect(width - 160f, 2f, 150f, titleHeight), $"↓ {m_scrollFromBottom} more", m_titleStyle);
        }

        bool blink = (int)(Time.unscaledTime * 2f) % 2 == 0;
        GUI.contentColor = OutputColor;
        GUI.Label(new Rect(padding, height - inputHeight + 4f, textWidth, inputHeight),
            "> " + m_input + (blink ? "_" : " "), m_lineStyle);
        GUI.contentColor = previous;
    }

    private void EnsureStyles()
    {
        if (m_lineStyle != null)
        {
            return;
        }

        // A monospace font keeps help's columns straight; size follows the screen so 1440p and
        // 1080p read the same.
        int fontSize = Mathf.Max(13, Mathf.RoundToInt(Screen.height / 72f));
        Font font = null;
        try
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Cascadia Mono", "Courier New", "Lucida Console" }, fontSize);
        }
        catch (Exception)
        {
            // fall back to the skin's font
        }

        m_lineStyle = new GUIStyle(GUI.skin.label)
        {
            font = font != null ? font : GUI.skin.label.font,
            fontSize = fontSize,
            wordWrap = true,
            richText = false,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
        };
        m_lineStyle.normal.textColor = Color.white;

        m_titleStyle = new GUIStyle(m_lineStyle) { fontSize = Mathf.Max(11, fontSize - 4), wordWrap = false };
        m_titleStyle.normal.textColor = HintColor;

        m_background = MakeTexture(new Color(0.05f, 0.05f, 0.07f, 0.88f));
        m_inputBackground = MakeTexture(new Color(0.12f, 0.12f, 0.16f, 0.95f));
    }

    private static Texture2D MakeTexture(Color color)
    {
        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        texture.hideFlags = HideFlags.HideAndDontSave;
        return texture;
    }

    // ---- BepInEx log tail ----------------------------------------------------------------

    private sealed class ConsoleLogListener : ILogListener
    {
        private readonly DeveloperConsole m_owner;

        public ConsoleLogListener(DeveloperConsole owner)
        {
            m_owner = owner;
        }

        public void LogEvent(object sender, LogEventArgs eventArgs)
        {
            try
            {
                m_owner.OnLogEvent(eventArgs);
            }
            catch (Exception)
            {
                // never let the console break logging
            }
        }

        public void Dispose()
        {
        }
    }
}
