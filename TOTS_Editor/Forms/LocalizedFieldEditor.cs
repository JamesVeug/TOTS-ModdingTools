using System.Windows.Forms;
using TinyJson;
using UnityEngine;

namespace TOTS_Editor.Forms;

/// <summary>
/// Edits every translation of a <see cref="LocalizableField"/>, not just English: an always-present
/// English row plus one row per other language, an "Add language" button, and per-row removal. Blank
/// rows are dropped on <see cref="Apply"/> (so clearing a language removes it), and an empty field is
/// stripped by the omitNulls writer.
/// </summary>
internal sealed class LocalizedFieldEditor
{
    /// <summary>Distinct language codes the game recognises (English handled by the fixed row).</summary>
    private static readonly string[] OtherLanguageCodes = BuildOtherLanguageCodes();

    private readonly string _englishFieldName;
    private readonly bool _multiline;
    private readonly FlowLayoutPanel _root;
    private readonly Button _addButton;
    private readonly List<Row> _rows = new();

    public Control Control => _root;

    private sealed class Row
    {
        public ComboBox LangCombo; // null on the fixed English row
        public TextBox Text;
        public Control Container;

        public SystemLanguage Language =>
            LangCombo == null ? SystemLanguage.English : LocalizableField.CodeToLanguage((string)LangCombo.SelectedItem);
    }

    public LocalizedFieldEditor(LocalizableField initial, string englishFieldName, bool multiline = false)
    {
        _englishFieldName = englishFieldName;
        _multiline = multiline;
        _root = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0) };

        AddRow(SystemLanguage.English, Get(initial, SystemLanguage.English), fixedEnglish: true);
        if (initial != null)
        {
            foreach (KeyValuePair<SystemLanguage, string> kv in initial.GetTranslations())
            {
                if (kv.Key != SystemLanguage.English)
                {
                    AddRow(kv.Key, kv.Value, fixedEnglish: false);
                }
            }
        }

        _addButton = new Button { Text = "＋ Add language", AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
        _addButton.Click += (_, _) => AddRow(FirstUnusedLanguage(), "", fixedEnglish: false);
        _root.Controls.Add(_addButton);
    }

    /// <summary>Rebuild <paramref name="field"/> from the rows (creating it if needed); blanks are dropped.</summary>
    public void Apply(ref LocalizableField field)
    {
        LocalizableField f = field ?? new LocalizableField(_englishFieldName);
        f.rows.Clear();
        foreach (Row r in _rows)
        {
            string v = r.Text.Text;
            if (!string.IsNullOrEmpty(v))
            {
                f.rows[r.Language] = v;
            }
        }
        field = f;
    }

    private void AddRow(SystemLanguage lang, string value, bool fixedEnglish)
    {
        var row = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0, 1, 0, 1) };
        var r = new Row { Container = row };

        if (fixedEnglish)
        {
            row.Controls.Add(new Label { Text = "EN", Width = 46, TextAlign = System.Drawing.ContentAlignment.MiddleLeft, AutoSize = false });
        }
        else
        {
            var combo = new ComboBox { Width = 90, DropDownStyle = ComboBoxStyle.DropDownList };
            combo.Items.AddRange(OtherLanguageCodes);
            string code = LocalizableField.LanguageToCode(lang);
            combo.SelectedItem = combo.Items.Contains(code) ? code : (OtherLanguageCodes.Length > 0 ? OtherLanguageCodes[0] : null);
            r.LangCombo = combo;
            row.Controls.Add(combo);
        }

        var tb = new TextBox
        {
            Width = 300,
            Text = value ?? "",
            Multiline = _multiline,
            Height = _multiline ? 48 : new TextBox().Height,
            ScrollBars = _multiline ? ScrollBars.Vertical : ScrollBars.None,
        };
        r.Text = tb;
        row.Controls.Add(tb);

        if (!fixedEnglish)
        {
            var remove = new Button { Text = "✕", AutoSize = true, Margin = new Padding(4, 1, 0, 1) };
            remove.Click += (_, _) =>
            {
                _root.Controls.Remove(row);
                _rows.Remove(r);
            };
            row.Controls.Add(remove);
        }

        _rows.Add(r);
        _root.Controls.Add(row);
        // Keep the "Add language" button below every row.
        if (_addButton != null)
        {
            _root.Controls.SetChildIndex(_addButton, _root.Controls.Count - 1);
        }
    }

    private SystemLanguage FirstUnusedLanguage()
    {
        var used = new HashSet<string>(_rows.Select(r => LocalizableField.LanguageToCode(r.Language)));
        foreach (string code in OtherLanguageCodes)
        {
            if (!used.Contains(code))
            {
                return LocalizableField.CodeToLanguage(code);
            }
        }
        return OtherLanguageCodes.Length > 0 ? LocalizableField.CodeToLanguage(OtherLanguageCodes[0]) : SystemLanguage.French;
    }

    private static string Get(LocalizableField field, SystemLanguage lang)
    {
        if (field != null && field.rows != null && field.rows.TryGetValue(lang, out string v))
        {
            return v;
        }
        return "";
    }

    private static string[] BuildOtherLanguageCodes()
    {
        var seen = new HashSet<string>();
        var codes = new List<string>();
        foreach (SystemLanguage lang in Enum.GetValues(typeof(SystemLanguage)))
        {
            string code = LocalizableField.LanguageToCode(lang);
            // LanguageToCode maps unknown languages to "en"; keep only the first real mapping per code
            // and exclude English (handled by the fixed row) so it can't be added twice.
            if (code != "en" && LocalizableField.CodeToLanguage(code) == lang && seen.Add(code))
            {
                codes.Add(code);
            }
        }
        codes.Sort(StringComparer.OrdinalIgnoreCase);
        return codes.ToArray();
    }
}
