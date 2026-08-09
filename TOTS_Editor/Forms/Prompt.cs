using System.Windows.Forms;

namespace TOTS_Editor.Forms;

/// <summary>Small modal single-line text prompt (WinForms has no built-in input box).</summary>
internal static class Prompt
{
    public static string Text(IWin32Window owner, string title, string label, string defaultValue = "")
    {
        using var form = new Form
        {
            Text = title,
            Width = 460,
            Height = 170,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
        };

        var lbl = new Label { Text = label, Left = 12, Top = 12, Width = 420, AutoSize = false, Height = 20 };
        var box = new TextBox { Left = 12, Top = 40, Width = 420, Text = defaultValue };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 276, Top = 80, Width = 75 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Left = 357, Top = 80, Width = 75 };

        form.Controls.Add(lbl);
        form.Controls.Add(box);
        form.Controls.Add(ok);
        form.Controls.Add(cancel);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        box.SelectAll();
        return form.ShowDialog(owner) == DialogResult.OK ? box.Text.Trim() : null;
    }
}
