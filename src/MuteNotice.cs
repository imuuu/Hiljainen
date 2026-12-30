using System.Drawing;
using System.Windows.Forms;

sealed class MuteNotice : Form
{
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 4000 };
    readonly Label detail = new Label();
    protected override bool ShowWithoutActivation
    {
        get {
            return true;
        }
    }
    protected override CreateParams CreateParams
    {
        get {
            var p = base.CreateParams; // NOACTIVATE | LAYERED | TOOLWINDOW | TRANSPARENT
            p.ExStyle |= 0x080800A0;
            return p;
        }
    }
    public MuteNotice()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(354, 90);
        BackColor = Color.FromArgb(21, 39, 52);
        Controls.Add(new Panel { BackColor = Color.MediumTurquoise, Bounds = new Rectangle(0, 0, 5, 90) });
        Controls.Add(new Label { Text = "Uusi äänilähde mykistetty", ForeColor = Color.White,
                                 Font = new Font("Segoe UI", 12, FontStyle.Bold),
                                 Bounds = new Rectangle(20, 14, 326, 30) });
        detail.ForeColor = Color.MediumTurquoise;
        detail.Font = new Font("Segoe UI", 10);
        detail.AutoEllipsis = true;
        detail.UseMnemonic = false;
        detail.SetBounds(21, 48, 314, 26);
        Controls.Add(detail);
        timer.Tick += (s, e) => Dismiss();
    }
    public void Dismiss()
    {
        timer.Stop();
        Hide();
    }
    public void Notify(string name, int pid)
    {
        timer.Stop();
        detail.Text = name + "   ·   PID " + pid;
        var area = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(area.Right - Width - 16, area.Bottom - Height - 16);
        if (!Visible)
            Show();
        timer.Start();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            timer.Dispose();
        base.Dispose(disposing);
    }
}
