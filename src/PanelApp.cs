using System;
using System.Drawing;
using System.Windows.Forms;

using System.Linq;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;

class PanelApp : Form
{
    readonly MuteNotice notice = new MuteNotice();
    readonly CheckBox alerts = new CheckBox { Checked = true };
    Audio engine = new Audio();
    NotifyIcon tray = new NotifyIcon();
    CheckedListBox rules = new CheckedListBox();
    ListBox live = new ListBox(), history = new ListBox();
    Label status;
    Thread worker;
    bool quitting;
    static EventWaitHandle show;
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr h);
    static Icon Badge()
    {
        using (var b = new Bitmap(32, 32)) using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillEllipse(Brushes.MediumTurquoise, 0, 0, 32, 32);
            g.FillPolygon(Brushes.MidnightBlue,
                          new Point[] { new Point(5, 13), new Point(10, 13), new Point(16, 7),
                                        new Point(16, 25), new Point(10, 19), new Point(5, 19) });
            using (var pen = new Pen(Color.MidnightBlue, 3))
            {
                g.DrawLine(pen, 19, 12, 26, 20);
                g.DrawLine(pen, 19, 20, 26, 12);
            }
            IntPtr h = b.GetHicon();
            var icon = (Icon)Icon.FromHandle(h).Clone();
            DestroyIcon(h);
            return icon;
        }
    }
    T Put<T>(T c, int x, int y, int w, int h, string t)
        where T : Control
    {
        c.SetBounds(x, y, w, h);
        c.Text = t;
        Controls.Add(c);
        return c;
    }
    Label Caption(string text, int y)
    {
        var l = Put(new Label(), 22, y, 590, 25, text);
        l.Font = new Font(Font, FontStyle.Bold);
        return l;
    }
    void Open()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }
    void Log(string t)
    {
        history.Items.Insert(0, DateTime.Now.ToString("HH:mm:ss") + "    " + t);
        if (history.Items.Count > 100)
            history.Items.RemoveAt(100);
    }
    void Apply()
    {
        engine.rules = rules.CheckedItems.Cast<string>().ToArray();
        engine.signal.changed.Set();
    }
    void Add(string name)
    {
        name = name.Trim();
        if (name.Length == 0)
            return;
        if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name += ".exe";
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Length < 5)
        {
            MessageBox.Show("Kirjoita pelkkä tiedostonimi, esimerkiksi Peli.exe.");
            return;
        }
        for (int i = 3; i < rules.Items.Count; i++)
            if (string.Equals((string)rules.Items[i], name, StringComparison.OrdinalIgnoreCase))
            {
                rules.SetItemChecked(i, true);
                return;
            }
        rules.Items.Add(name, true);
        rules.TopIndex = rules.Items.Count - 1;
    }
    PanelApp()
    {
        Text = "Hiljainen 0.1.0-beta.1";
        Font = new Font("Segoe UI", 10);
        BackColor = Color.FromArgb(245, 248, 250);
        ForeColor = Color.FromArgb(24, 44, 58);
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(628, 693);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        Icon = Badge();
        status = Caption("Tarkistetaan äänilaitteita…", 18);
        status.ForeColor = Color.Teal;
        Caption("Mykistä niin kauan kuin valinta on päällä", 54);
        Put(rules, 22, 81, 584, 98, "");
        rules.CheckOnClick = true;
        rules.IntegralHeight = false;
        foreach (string r in new[] { Audio.Editor, Audio.Games, Audio.Godot })
            rules.Items.Add(r, true);
        rules.ItemCheck += (s, e) =>
        {
            Log((e.NewValue == CheckState.Checked ? "Päälle    " : "Pois    ") + rules.Items[e.Index]);
            BeginInvoke((Action)Apply);
        };
        var entry = Put(new TextBox(), 22, 190, 420, 30, "");
        Put(new Button(), 449, 187, 157, 33, "Lisää .exe-nimi").Click += (s, e) =>
        {
            Add(entry.Text);
            entry.Clear();
        };
        Caption("Windowsin ääni-istunnot   ·   kaksoisnapsauta lisätäksesi", 237);
        Put(live, 22, 265, 584, 113, "");
        live.HorizontalScrollbar = true;
        live.DoubleClick += (s, e) =>
        {
            if (live.SelectedItem != null)
                Add(live.SelectedItem.ToString().Split(new[] { "   ·   " }, StringSplitOptions.None)[0]);
        };
        Caption("Tapahtumat   ·   viimeiset 100 vain muistissa", 388);
        Put(history, 22, 415, 584, 78, "");
        history.HorizontalScrollbar = true;
        Put(new Label(), 22, 530, 584, 102,
            "Tarkistaa toistoistuntojen prosessinimet. Unity-pelin tunnisteet ovat UnityPlayer.dll ja " +
            "pelin _Data-kansio. Godot tunnistetaan nimestä.\n\nX piilottaa ikkunan ilmoitusalueelle. " +
            "Lopetus yrittää palauttaa omat mykistykset. Valinnat nollautuvat, kun ohjelma suljetaan.");
        Put(new Button(), 22, 640, 280, 36, "Piilota ilmoitusalueelle").Click += (s, e) => Hide();
        Put(new Button(), 318, 640, 288, 36, "Palauta äänet ja lopeta").Click += (s, e) => Quit();
        tray.Icon = Icon;
        tray.Text = "Hiljainen";
        tray.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left)
                Open();
        };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Avaa Hiljainen", null, (s, e) => Open());
        menu.Items.Add("Palauta äänet ja lopeta", null, (s, e) => Quit());
        tray.ContextMenuStrip = menu;
        Put(alerts, 22, 495, 584, 28, "Näytä mykistysilmoitus näytön oikeassa alakulmassa");
        alerts.CheckedChanged += (s, e) =>
        {
            if (!alerts.Checked)
                notice.Dismiss();
        };
        engine.muted = (name, pid) => BeginInvoke((Action)(() =>
                                                           {
                                                               if (!quitting && alerts.Checked)
                                                                   notice.Notify(name, pid);
                                                           }));
        engine.log = t => BeginInvoke((Action)(() => Log(t)));
        engine.report = (t, lines) =>
            BeginInvoke((Action)(() =>
                                 {
                                     status.Text = t;
                                     tray.Text = "Hiljainen • " + t.Substring(0, Math.Min(49, t.Length));
                                     if (!live.Items.Cast<string>().SequenceEqual(lines))
                                     {
                                         live.BeginUpdate();
                                         live.Items.Clear();
                                         live.Items.AddRange(lines);
                                         live.EndUpdate();
                                     }
                                 }));
        var timer = new System.Windows.Forms.Timer { Interval = 400 };
        timer.Tick += (s, e) =>
        {
            if (show.WaitOne(0))
                Open();
        };
        timer.Start();
        Shown += (s, e) =>
        {
            tray.Visible = true;
            Log("Valvonta alkoi    Unity-editorit, Unity-pelit ja Godot");
            Apply();
            worker = new Thread(engine.Run);
            worker.IsBackground = true;
            worker.Start();
        };
        FormClosing += (s, e) =>
        {
            if (!quitting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            timer.Stop();
            engine.stop = true;
            engine.signal.changed.Set();
            if (worker != null)
                worker.Join(3000);
            tray.Dispose();
            notice.Dispose();
        };
    }
    void Quit()
    {
        quitting = true;
        Close();
    }
    [STAThread]
    static void Main()
    {
        bool first;
        using (show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Hiljainen_71df9029",
                                          out first))
        {
            if (!first)
            {
                show.Set();
                return;
            }
            Application.EnableVisualStyles();
            Application.Run(new PanelApp());
        }
    }
}
