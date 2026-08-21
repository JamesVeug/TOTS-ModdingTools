using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using TOTS_Editor.Services;

namespace TOTS_Editor.Forms;

/// <summary>
/// One collapsible aspect on the item editor: an "Enable" checkbox mapped to the
/// <c>HasXAspect</c> flag plus a reflected editor for the <c>XAspect</c> data object. Encapsulates
/// the flag semantics so authored files keep the right shape (see <see cref="CommitTo"/>).
/// </summary>
internal sealed class AspectSection
{
    private readonly object _owner;
    private readonly FieldInfo _has;
    private readonly FieldInfo _data;
    private readonly bool _isEdit;
    private readonly bool? _originalHas;
    private readonly bool _originalHadData;

    private readonly CheckBox _enable;
    private readonly CheckBox _override; // null when the item has no game default for this aspect
    private readonly Panel _body;
    private readonly ReflectionFieldEditor _editor;

    public Control Control { get; }

    public AspectSection(object owner, FieldInfo has, FieldInfo data, ItemCatalog catalog, bool isEdit, object defaults = null, bool? defaultEnabled = null, string imageDir = null)
    {
        _owner = owner;
        _has = has;
        _data = data;
        _isEdit = isEdit;

        _originalHas = (bool?)has.GetValue(owner);
        object dataObj = data.GetValue(owner);
        _originalHadData = dataObj != null;
        if (dataObj == null)
        {
            dataObj = Activator.CreateInstance(data.FieldType);
            data.SetValue(owner, dataObj);
        }

        _editor = new ReflectionFieldEditor(dataObj, catalog, defaults: defaults, imageImportDir: imageDir);

        bool enabledInit = _originalHas == true || (_originalHas == null && _originalHadData);

        _enable = new CheckBox
        {
            Text = "Enable " + ReflectionFieldEditor.Humanize(data.Name),
            Checked = enabledInit,
            AutoSize = true,
            Font = new Font(Control.DefaultFont, FontStyle.Bold),
            Margin = new Padding(2, 6, 2, 2),
        };

        // The body must NOT dock the reflected editor: a Top-docked child inside an AutoSize
        // container collapses to zero width, so the fields lay out but never become visible (the
        // aspect shows only its "Enable" checkbox over an empty box). Let the flow layout size to
        // the editor's own preferred size instead.
        _body = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Visible = enabledInit, Padding = new Padding(14, 2, 2, 8) };
        _editor.Control.Dock = DockStyle.None;
        _editor.Control.Margin = new Padding(0);
        _body.Controls.Add(_editor.Control);

        Control top = _enable;
        if (defaultEnabled.HasValue)
        {
            // The item has game default data, so this aspect can be overridden. The "Override" toggle
            // governs whether ANYTHING is written for the aspect: off -> omitted from the file, so it
            // inherits the game data unchanged; on -> the "Enable" state is written (enabled writes the
            // aspect data, disabled writes an explicit removal), overriding the game either way.
            // Initially on when the loaded file already touched this aspect (a Has flag or aspect data).
            bool overrideInit = _originalHas.HasValue || _originalHadData;
            _override = new CheckBox
            {
                Text = "Override",
                Checked = overrideInit,
                AutoSize = true,
                Font = new Font(Control.DefaultFont, FontStyle.Bold),
                Margin = new Padding(2, 6, 12, 2),
            };

            var resetButton = new Button
            {
                Text = "Default: " + (defaultEnabled.Value ? "On" : "Off"),
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(10, 5, 2, 2),
            };

            void RefreshToggle()
            {
                bool overriding = _override.Checked;
                // When not overriding, the Enable toggle and its data are irrelevant - disable them.
                _enable.Enabled = overriding;
                resetButton.Enabled = overriding;
                _body.Visible = overriding && _enable.Checked;

                _override.ForeColor = overriding
                    ? ReflectionFieldEditor.DiffersFromDefaultColor
                    : ReflectionFieldEditor.SameAsDefaultColor;
                _enable.ForeColor = !overriding || _enable.Checked == defaultEnabled.Value
                    ? ReflectionFieldEditor.SameAsDefaultColor
                    : ReflectionFieldEditor.DiffersFromDefaultColor;
                ReflectionFieldEditor.StyleDefaultButton(resetButton, subdued: _enable.Checked);
            }

            resetButton.Click += (_, _) => { _enable.Checked = defaultEnabled.Value; RefreshToggle(); };
            _override.CheckedChanged += (_, _) => RefreshToggle();
            _enable.CheckedChanged += (_, _) => RefreshToggle();
            RefreshToggle();

            var toggleRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0),
            };
            toggleRow.Controls.Add(_override);
            toggleRow.Controls.Add(_enable);
            toggleRow.Controls.Add(resetButton);
            top = toggleRow;
        }
        else
        {
            // No game default: the Enable toggle directly controls the aspect (legacy behaviour).
            _enable.CheckedChanged += (_, _) => _body.Visible = _enable.Checked;
        }

        var container = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(4),
            Width = 660,
        };
        container.Controls.Add(top);
        container.Controls.Add(_body);
        Control = container;
    }

    /// <summary>Write the section's state back onto the owning DTO.</summary>
    public void CommitTo()
    {
        // Overridable aspect (item has game defaults): the Override toggle decides whether we write.
        if (_override != null)
        {
            if (!_override.Checked)
            {
                // Not overriding -> omit the aspect entirely so it inherits the game data.
                _has.SetValue(_owner, (bool?)null);
                _data.SetValue(_owner, null);
                return;
            }

            if (_enable.Checked)
            {
                _editor.Commit();
                // Preserve the minimal "data without a Has flag" style when the file used it.
                _has.SetValue(_owner, (_originalHas == null && _originalHadData) ? (bool?)null : (bool?)true);
            }
            else
            {
                // Overriding but disabled -> explicit removal of the game's aspect.
                _has.SetValue(_owner, (bool?)false);
                _data.SetValue(_owner, null);
            }
            return;
        }

        // No game default: the Enable toggle alone controls the aspect (legacy behaviour).
        if (_enable.Checked)
        {
            _editor.Commit();

            // Preserve the minimal partial-override style: if the file originally supplied the
            // aspect DATA without a Has flag (e.g. Milk's SellableAspect), keep the flag null so we
            // don't bloat the file. Otherwise mark it explicitly enabled.
            if (_originalHas == null && _originalHadData)
            {
                _has.SetValue(_owner, (bool?)null);
            }
            else
            {
                _has.SetValue(_owner, (bool?)true);
            }
        }
        else
        {
            if (_isEdit && (_originalHas == true || _originalHadData))
            {
                // The aspect existed and the user turned it off -> explicit removal.
                _has.SetValue(_owner, (bool?)false);
            }
            else
            {
                _has.SetValue(_owner, (bool?)null);
            }
            _data.SetValue(_owner, null);
        }
    }
}
