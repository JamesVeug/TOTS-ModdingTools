using System.Drawing;
using System.Windows.Forms;

namespace TOTS_Editor.Forms;

/// <summary>
/// A content view that hosts an editor which may have unsaved edits. The shell calls
/// <see cref="ConfirmClose"/> before it swaps the view away (category switch, mod-folder change,
/// window close) so the user gets a chance to save or keep editing.
/// </summary>
internal interface IEditorHostView
{
    /// <summary>
    /// Returns true if it's OK to navigate away (nothing dirty, saved, or the user chose to discard);
    /// false to cancel the navigation and stay on the current editor.
    /// </summary>
    bool ConfirmClose();
}

internal static class UiHelpers
{
    /// <summary>
    /// Prompt for unsaved changes. Yes = save, No = discard, Cancel = stay. Callers map Yes to their
    /// own Save (and honour its success/failure).
    /// </summary>
    public static DialogResult AskSaveDiscardCancel(IWin32Window owner)
    {
        return MessageBox.Show(owner,
            "You have unsaved changes. Save them before continuing?",
            "Unsaved changes", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
    }


    public static Control LabeledRow(string label, Control editor, int labelWidth = 150)
    {
        var p = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(2) };
        p.Controls.Add(new Label { Text = label, Width = labelWidth, TextAlign = ContentAlignment.MiddleLeft, AutoSize = false });
        p.Controls.Add(editor);
        return p;
    }

    /// <summary>True for files under the ModdingTools Exported/Examples reference dumps (not user mod content).</summary>
    public static bool IsReferenceDump(string file)
    {
        string p = file.Replace('/', '\\');
        return p.IndexOf("\\ModdingTools\\Exported\\", StringComparison.OrdinalIgnoreCase) >= 0
            || p.IndexOf("\\ModdingTools\\Examples\\", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static string RelativeTo(string root, string file)
    {
        try
        {
            return Path.GetRelativePath(root, file);
        }
        catch
        {
            return Path.GetFileName(file);
        }
    }

    public static bool PathsEqual(string a, string b)
    {
        try
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Load a small icon image without keeping a lock on the file.</summary>
    public static Image LoadIconUnlocked(string path, int size = 28)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }
            using var src = Image.FromStream(new MemoryStream(File.ReadAllBytes(path)));
            return FitSquare(src, size);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Scale an image to fit a square of <paramref name="size"/> px, preserving aspect ratio (letterboxed, centered).</summary>
    public static Bitmap FitSquare(Image src, int size)
    {
        float scale = Math.Min((float)size / src.Width, (float)size / src.Height);
        int w = Math.Max(1, (int)Math.Round(src.Width * scale));
        int h = Math.Max(1, (int)Math.Round(src.Height * scale));
        var bmp = new Bitmap(size, size); // transparent canvas
        using var g = Graphics.FromImage(bmp);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.DrawImage(src, (size - w) / 2, (size - h) / 2, w, h);
        return bmp;
    }
}
