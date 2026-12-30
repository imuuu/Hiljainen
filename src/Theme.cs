using System;
using System.Drawing;
using System.Windows.Forms;

static class Theme
{
    public static readonly Color Ink = Color.FromArgb(16, 20, 27), Surface = Color.FromArgb(26, 32, 42),
                                 Hover = Color.FromArgb(35, 44, 56), Line = Color.FromArgb(53, 64, 78),
                                 Mint = Color.FromArgb(91, 234, 198), Light = Color.FromArgb(242, 246, 251),
                                 Dim = Color.FromArgb(170, 184, 201);
    public static readonly Font Body = new Font("Segoe UI", 10), Bold = new Font("Segoe UI Semibold", 11),
                                Small = new Font("Segoe UI", 9), Glyph = new Font("Segoe MDL2 Assets", 15);
    public static bool English;
    public static string T(string fi, string en)
    {
        return English ? en : fi;
    }
    public static void Print(Graphics g, string value, Font font, Color color, int x, int y, int width,
                             int height)
    {
        TextRenderer.DrawText(g, value, font, new Rectangle(x, y, width, height), color,
                              TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter |
                                  TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
}

// A native checkbox retains keyboard and accessibility support.
sealed class RuleSwitch : CheckBox
{
    readonly string description, glyph;
    bool hover;
    public RuleSwitch(string title, string summary, string icon)
    {
        Text = title;
        AccessibleName = title;
        AccessibleDescription = summary;
        description = summary;
        glyph = icon;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        AutoSize = false;
    }
    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        hover = true;
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hover = false;
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var accent = Checked ? Theme.Mint : Theme.Dim;
        g.Clear(hover ? Theme.Hover : Theme.Surface);
        Theme.Print(g, glyph, Theme.Glyph, accent, 16, 0, 38, Height);
        Theme.Print(g, Text, Theme.Bold, Theme.Light, 58, 8, Width - 215, 25);
        Theme.Print(g, description, Theme.Small, Theme.Dim, 58, 33, Width - 169, 23);
        Theme.Print(g, Checked ? Theme.T("Päällä", "On") : Theme.T("Pois", "Off"), Theme.Small, accent,
                    Width - 126, 0, 55, Height);
        int x = Width - 62, y = Height / 2 - 11;
        using (var track = new SolidBrush(Checked ? Theme.Mint : Theme.Line))
            g.FillRectangle(track, x, y, 42, 22);
        using (var thumb = new SolidBrush(Checked ? Theme.Ink : Theme.Light))
            g.FillRectangle(thumb, x + (Checked ? 23 : 3), y + 3, 16, 16);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g, ClientRectangle, Theme.Light, Theme.Surface);
    }
}
