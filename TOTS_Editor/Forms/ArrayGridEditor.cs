using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using TOTS_Editor.Services;

namespace TOTS_Editor.Forms;

/// <summary>
/// Grid editor for an array of simple DTO objects (e.g. NpcFondnesses, RelationshipXPQuality,
/// SeasonalChances). One column per serializable field of the element type; enum fields become
/// dropdown columns, bools become checkboxes.
/// </summary>
internal sealed class ArrayGridEditor
{
    private readonly Type _element;
    private readonly ItemCatalog _catalog;
    private readonly List<FieldInfo> _fields = new();
    private readonly DataGridView _grid;

    public Control Control { get; }

    public ArrayGridEditor(Type element, ItemCatalog catalog = null)
    {
        _element = element;
        _catalog = catalog;

        _grid = new DataGridView
        {
            Width = 600,
            Height = 150,
            AllowUserToAddRows = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EditMode = DataGridViewEditMode.EditOnEnter,
        };

        // A bad combo value (a reference the catalog hasn't seen) must not throw - just keep it.
        _grid.DataError += (_, e) => e.ThrowException = false;
        // Let reference combo columns be typed into, not only picked from, since the game's fields are
        // open strings; a typed value is added to the column so it commits cleanly.
        _grid.EditingControlShowing += (_, e) =>
        {
            if (_grid.CurrentCell?.OwningColumn is DataGridViewComboBoxColumn && e.Control is ComboBox cb)
            {
                cb.DropDownStyle = ComboBoxStyle.DropDown;
            }
        };
        _grid.CellValidating += (_, e) =>
        {
            if (e.ColumnIndex >= 0 && _grid.Columns[e.ColumnIndex] is DataGridViewComboBoxColumn col)
            {
                string v = e.FormattedValue?.ToString();
                if (!string.IsNullOrEmpty(v) && !col.Items.Contains(v))
                {
                    col.Items.Add(v);
                }
            }
        };

        foreach (FieldInfo field in ReflectionFieldEditor.GetFields(element))
        {
            Type core = Nullable.GetUnderlyingType(field.FieldType) ?? field.FieldType;
            if (!ReflectionFieldEditor.IsSimple(core))
            {
                continue; // grids only handle flat rows
            }

            DataGridViewColumn column;
            IReadOnlyCollection<string> refs = core == typeof(string)
                ? ReflectionFieldEditor.ReferenceSuggestions(field.Name, _catalog)
                : null;
            if (core.IsEnum)
            {
                var combo = new DataGridViewComboBoxColumn();
                combo.Items.AddRange(Enum.GetNames(core));
                column = combo;
            }
            else if (core == typeof(bool))
            {
                column = new DataGridViewCheckBoxColumn();
            }
            else if (refs != null)
            {
                // Item-name / reference field -> a dropdown of known values (still typable).
                var combo = new DataGridViewComboBoxColumn();
                foreach (string s in refs)
                {
                    combo.Items.Add(s);
                }
                column = combo;
            }
            else
            {
                column = new DataGridViewTextBoxColumn();
            }

            column.HeaderText = ReflectionFieldEditor.Humanize(field.Name);
            column.Tag = field;
            _grid.Columns.Add(column);
            _fields.Add(field);
        }

        var add = new Button { Text = "Add", AutoSize = true };
        add.Click += (_, _) => _grid.Rows.Add();
        var del = new Button { Text = "Remove selected", AutoSize = true };
        del.Click += (_, _) =>
        {
            foreach (DataGridViewRow row in _grid.SelectedRows.Cast<DataGridViewRow>().ToList())
            {
                if (!row.IsNewRow)
                {
                    _grid.Rows.Remove(row);
                }
            }
        };

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };
        buttons.Controls.Add(add);
        buttons.Controls.Add(del);

        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
        };
        panel.Controls.Add(_grid);
        panel.Controls.Add(buttons);
        Control = panel;
    }

    public void Load(Array current)
    {
        _grid.Rows.Clear();
        if (current == null)
        {
            return;
        }
        foreach (object item in current)
        {
            int r = _grid.Rows.Add();
            // Keep the original element instance on the row so BuildArray can write the edited simple
            // columns back onto it - preserving any fields the grid doesn't show (nested objects,
            // arrays) instead of dropping them by newing up a fresh instance.
            _grid.Rows[r].Tag = item;
            for (int c = 0; c < _fields.Count; c++)
            {
                object v = _fields[c].GetValue(item);
                Type core = Nullable.GetUnderlyingType(_fields[c].FieldType) ?? _fields[c].FieldType;
                if (core == typeof(bool))
                {
                    _grid.Rows[r].Cells[c].Value = v is bool bv && bv;
                }
                else if (v != null)
                {
                    string text = core.IsEnum ? v.ToString() : System.Convert.ToString(v, CultureInfo.InvariantCulture);
                    // A combo cell rejects (and drops) a value not in its item list - add authored
                    // values the catalog hasn't seen so they survive the round-trip.
                    if (_grid.Columns[c] is DataGridViewComboBoxColumn col && !string.IsNullOrEmpty(text) && !col.Items.Contains(text))
                    {
                        col.Items.Add(text);
                    }
                    _grid.Rows[r].Cells[c].Value = text;
                }
            }
        }
    }

    public Array BuildArray()
    {
        var rows = _grid.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow).ToList();
        Array arr = Array.CreateInstance(_element, rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            // Reuse the row's original element (edited rows) so unshown fields survive; only new rows
            // added in the UI (no Tag) get a fresh instance.
            object item = rows[i].Tag ?? Activator.CreateInstance(_element);
            for (int c = 0; c < _fields.Count; c++)
            {
                FieldInfo field = _fields[c];
                Type core = Nullable.GetUnderlyingType(field.FieldType) ?? field.FieldType;
                object cell = rows[i].Cells[c].Value;

                if (core == typeof(bool))
                {
                    field.SetValue(item, cell is bool b && b);
                }
                else if (core.IsEnum)
                {
                    if (cell != null)
                    {
                        field.SetValue(item, Enum.Parse(core, cell.ToString()));
                    }
                }
                else
                {
                    string s = cell?.ToString()?.Trim() ?? "";
                    if (s.Length == 0)
                    {
                        field.SetValue(item, core == typeof(string) ? null : Activator.CreateInstance(core));
                    }
                    else
                    {
                        field.SetValue(item, core == typeof(string) ? s : System.Convert.ChangeType(s, core, CultureInfo.InvariantCulture));
                    }
                }
            }
            arr.SetValue(item, i);
        }
        return arr;
    }
}
