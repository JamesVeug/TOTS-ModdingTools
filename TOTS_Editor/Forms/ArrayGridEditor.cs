using System.Globalization;
using System.Reflection;
using System.Windows.Forms;

namespace TOTS_Editor.Forms;

/// <summary>
/// Grid editor for an array of simple DTO objects (e.g. NpcFondnesses, RelationshipXPQuality,
/// SeasonalChances). One column per serializable field of the element type; enum fields become
/// dropdown columns, bools become checkboxes.
/// </summary>
internal sealed class ArrayGridEditor
{
    private readonly Type _element;
    private readonly List<FieldInfo> _fields = new();
    private readonly DataGridView _grid;

    public Control Control { get; }

    public ArrayGridEditor(Type element)
    {
        _element = element;

        _grid = new DataGridView
        {
            Width = 600,
            Height = 150,
            AllowUserToAddRows = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EditMode = DataGridViewEditMode.EditOnEnter,
        };

        foreach (FieldInfo field in ReflectionFieldEditor.GetFields(element))
        {
            Type core = Nullable.GetUnderlyingType(field.FieldType) ?? field.FieldType;
            if (!ReflectionFieldEditor.IsSimple(core))
            {
                continue; // grids only handle flat rows
            }

            DataGridViewColumn column;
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
                    _grid.Rows[r].Cells[c].Value = core.IsEnum ? v.ToString() : System.Convert.ToString(v, CultureInfo.InvariantCulture);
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
            object item = Activator.CreateInstance(_element);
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
