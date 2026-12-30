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
    readonly Audio engine = new Audio();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly FlowLayoutPanel rules = new FlowLayoutPanel();
    readonly ListBox live = new ListBox(), history = new ListBox();
    readonly Panel[] pages = { new Panel(), new Panel(), new Panel() };
    readonly Button[] tabs = new Button[3];
    readonly Label status = new Label();
    Thread worker;
    bool quitting;
    static EventWaitHandle show;
    static string T(string fi, string en)
    {
        return Theme.T(fi, en);
    }
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr h);
    static Icon Badge()
    {
        using (var b = new Bitmap(32, 32)) using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillRectangle(Brushes.MediumTurquoise, 0, 0, 32, 32);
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

    static void Place(Control parent, Control c, int x, int y, int w, int h)
    {
        c.SetBounds(x, y, w, h);
        parent.Controls.Add(c);
    }
    static Label Caption(Control parent, string text, int x, int y, int w, int h, Font font, Color ink)
    {
        var c = new Label { Text = text, ForeColor = ink, Font = font,
                            TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        Place(parent, c, x, y, w, h);
        return c;
    }
    static Button ActionButton(Control parent, string text, int x, int y, int w, int h, Action action,
                               bool primary = false)
    {
        var b = new Button { Text = text, FlatStyle = FlatStyle.Flat,
                             ForeColor = primary ? Theme.Ink : Theme.Light,
                             BackColor = primary ? Theme.Mint : Theme.Surface, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = primary ? Color.Aquamarine : Theme.Hover;
        Place(parent, b, x, y, w, h);
        b.Click += (s, e) => action();
        return b;
    }
    void SelectPage(int n)
    {
        for (int i = 0; i < 3; i++)
        {
            pages[i].Visible = i == n;
            tabs[i].ForeColor = i == n ? Theme.Mint : Theme.Dim;
            tabs[i].BackColor = i == n ? Theme.Surface : Theme.Ink;
        }
    }
    void Open()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }
    void Log(string message)
    {
        history.Items.Insert(0, DateTime.Now.ToString("HH:mm:ss") + "    " + message);
        if (history.Items.Count > 100)
            history.Items.RemoveAt(100);
    }
    void Apply()
    {
        engine.rules =
            rules.Controls.OfType<RuleSwitch>().Where(r => r.Checked).Select(r => r.Text).ToArray();
        engine.signal.changed.Set();
    }
    void Rule(string title, string description, string icon)
    {
        var r = new RuleSwitch(title, description, icon) {
            Checked = title != Audio.Games || !Environment.GetCommandLineArgs().Contains("--no-games"),
            Margin = new Padding(0, 0, 0, 4), Size = new Size(604, 64)
        };
        r.CheckedChanged += (s, e) =>
        {
            Log((r.Checked ? T("Päälle   ", "Enabled   ") : T("Pois   ", "Disabled   ")) + r.Text);
            Apply();
        };
        rules.Controls.Add(r);
    }
    string ChooseApp()
    {
        using (var dialog = new Form { Text = T("Lisää ohjelma", "Add app"), ClientSize = new Size(500, 395),
                                       BackColor = Theme.Ink, ForeColor = Theme.Light, Font = Theme.Body,
                                       StartPosition = FormStartPosition.CenterParent, MinimizeBox = false,
                                       MaximizeBox = false, FormBorderStyle = FormBorderStyle.FixedDialog,
                                       ShowInTaskbar = false, Icon = Icon })
        {
            Caption(dialog, T("Valitse äänilähde", "Choose an audio source"), 20, 12, 458, 32, Theme.Bold,
                    Theme.Light);
            Caption(dialog,
                    T("Sääntö koskee kaikkia samannimisiä prosesseja.",
                      "The rule applies to all processes with this name."),
                    20, 46, 458, 26, Theme.Small, Theme.Dim);
            var choices =
                new ListBox { BackColor = Theme.Surface, ForeColor = Theme.Light,
                              BorderStyle = BorderStyle.None, Font = Theme.Bold, IntegralHeight = false };
            Place(dialog, choices, 20, 86, 460, 225);
            choices.Items.AddRange(live.Items.Cast<string>()
                                       .Select(SessionName)
                                       .Distinct(StringComparer.OrdinalIgnoreCase)
                                       .ToArray());
            if (choices.Items.Count == 0)
            {
                choices.Visible = false;
                Caption(dialog,
                        T("Ei ääni-istuntoja. Valitse ohjelma tiedostosta.",
                          "No audio sessions. Browse for an executable."),
                        20, 127, 460, 42, Theme.Body, Theme.Dim);
            }
            string selected = null;
            Action confirm = () =>
            {
                if (choices.SelectedItem == null)
                    return;
                selected = choices.SelectedItem.ToString();
                dialog.DialogResult = DialogResult.OK;
            };
            var ok = ActionButton(dialog, T("Lisää", "Add"), 365, 333, 115, 40, confirm, true);
            ok.Enabled = false;
            choices.SelectedIndexChanged += (s, e) => ok.Enabled = choices.SelectedIndex >= 0;
            choices.DoubleClick += (s, e) => confirm();
            dialog.AcceptButton = ok;
            var cancel = ActionButton(dialog, T("Peruuta", "Cancel"), 245, 333, 108, 40,
                                      () => dialog.DialogResult = DialogResult.Cancel);
            dialog.CancelButton = cancel;
            ActionButton(dialog, T("Selaa .exe-tiedostoja…", "Browse for .exe…"), 20, 333, 209, 40,
                         () =>
                         {
                             using (var file = new OpenFileDialog {
                                 CheckFileExists = true, Multiselect = false, RestoreDirectory = true,
                                 Filter = T("Ohjelmat (*.exe)|*.exe", "Applications (*.exe)|*.exe")
                             })
                             {
                                 if (file.ShowDialog(dialog) != DialogResult.OK)
                                     return;
                                 if (!file.FileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                                     return;
                                 selected = Path.GetFileName(file.FileName);
                                 dialog.DialogResult = DialogResult.OK;
                             }
                         });
            return dialog.ShowDialog(this) == DialogResult.OK ? selected : null;
        }
    }

    static string SessionName(string row)
    {
        int end = row.LastIndexOf(".exe   ·   ", StringComparison.OrdinalIgnoreCase);
        return end < 0 ? row : row.Substring(0, end + 4);
    }
    bool Add(string input)
    {
        var name = input.Trim().Trim('"');
        if (name.Contains("\\") || name.Contains("/"))
        {
            if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, T("Valitse .exe-tiedosto.", "Choose an .exe file."));
                return false;
            }
            name = name.Substring(Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\')) + 1);
        }
        if (name.Length == 0)
            return false;
        if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name += ".exe";
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Length < 5)
        {
            MessageBox.Show(this, T("Kirjoita pelkkä tiedostonimi, esimerkiksi Peli.exe.",
                                    "Enter a file name such as Game.exe."));
            return false;
        }
        SelectPage(0);
        var match = rules.Controls.OfType<RuleSwitch>().FirstOrDefault(
            r => string.Equals(r.Text, name, StringComparison.OrdinalIgnoreCase));
        if (match == null)
        {
            Rule(name, T("Kaikki samannimiset prosessit", "All processes with this file name"), "\uECAA");
            match = (RuleSwitch)rules.Controls[rules.Controls.Count - 1];
            Log(T("Lisätty   ", "Added   ") + name);
            Apply();
        }
        match.Checked = true;
        rules.Controls.SetChildIndex(match, 0);
        ResizeRules();
        rules.PerformLayout();
        rules.AutoScrollPosition = Point.Empty;
        match.Focus();
        return true;
    }
    void SetUpList(ListBox list, int index, string title)
    {
        Caption(pages[index], title, 0, 0, 620, 36, Theme.Body, Theme.Dim);
        list.BackColor = Theme.Surface;
        list.ForeColor = Theme.Light;
        list.BorderStyle = BorderStyle.None;
        list.IntegralHeight = false;
        list.DrawMode = DrawMode.OwnerDrawFixed;
        list.ItemHeight = 38;
        list.HorizontalScrollbar = true;
        list.AccessibleName = tabs[index].Text;
        list.DrawItem += (s, e) =>
        {
            if (e.Index < 0)
                return;
            using (var fill =
                       new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Theme.Line : Theme.Surface))
                e.Graphics.FillRectangle(fill, e.Bounds);
            Theme.Print(e.Graphics, list.Items[e.Index].ToString(), Theme.Body, Theme.Light, e.Bounds.X + 10,
                        e.Bounds.Y, Math.Max(list.HorizontalExtent, 600), 38);
        };
        Place(pages[index], list, 0, 44, 624, 312);
    }
    static int Extent(ListBox list)
    {
        return list.Items.Cast<string>()
            .Select(t => TextRenderer.MeasureText(t, Theme.Body).Width + 38)
            .DefaultIfEmpty(0)
            .Max();
    }
    PanelApp()
    {
        Text = "Hiljainen   /   0.1.0-beta.3";
        Font = Theme.Body;
        BackColor = Theme.Ink;
        ForeColor = Theme.Light;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(680, 590);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        Icon = Badge();
        Place(this, new PictureBox { Image = Icon.ToBitmap(), SizeMode = PictureBoxSizeMode.StretchImage },
              28, 26, 38, 38);
        Caption(this, "Hiljainen", 78, 20, 190, 48, new Font("Segoe UI Semibold", 21), Theme.Light);
        status.TextAlign = ContentAlignment.MiddleRight;
        status.ForeColor = Theme.Mint;
        status.Font = Theme.Small;
        status.Text = T("Haetaan laitteita…", "Checking devices…");
        Place(this, status, 247, 25, 405, 40);
        var labels = new[] { T("Mykistykset", "Mute rules"), T("Ääni-istunnot", "Audio sessions"),
                             T("Tapahtumat", "Activity") };
        for (int i = 0; i < 3; i++)
        {
            int n = i;
            tabs[i] = ActionButton(this, labels[i], 28 + 208 * i, 87, 206, 40, () => SelectPage(n));
            Place(this, pages[i], 28, 145, 624, 362);
        }
        var main = pages[0];
        rules.FlowDirection = FlowDirection.TopDown;
        rules.WrapContents = false;
        rules.AutoScroll = true;
        Place(main, rules, 0, 0, 624, 204);
        Rule(Audio.Editor, T("Kaikki Unity.exe-istunnot", "All Unity.exe sessions"), "\uE943");
        Rule(Audio.Games,
             T("UnityPlayer.dll ja pelin _Data-kansio", "UnityPlayer.dll and the game's _Data folder"),
             "\uE7FC");
        Rule(Audio.Godot, T("Godot.exe ja yleiset versionimet", "Godot.exe and common versioned names"),
             "\uE7C1");
        rules.SizeChanged += (s, e) => ResizeRules();
        rules.ControlAdded += (s, e) => BeginInvoke((Action)ResizeRules);
        ResizeRules();
        var field = new Panel { BackColor = Theme.Surface };
        Place(main, field, 0, 221, 450, 42);
        var entry =
            new TextBox { BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Light,
                          AccessibleName = T("Ohjelman nimi", "Executable name") };
        Caption(field, T("Ohjelma (.exe)", "App (.exe)"), 12, 0, 114, 42, Theme.Small, Theme.Dim);
        Place(field, new Panel { BackColor = Theme.Line }, 126, 10, 1, 22);
        Place(field, entry, 139, 11, 300, 22);
        var add = ActionButton(main, T("+  Lisää ohjelma", "+  Add app"), 462, 221, 162, 42,
                               () =>
                               {
                                   var input =
                                       string.IsNullOrWhiteSpace(entry.Text) ? ChooseApp() : entry.Text;
                                   if (input != null && Add(input))
                                   {
                                       entry.Clear();
                                   }
                               },
                               true);
        entry.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                add.PerformClick();
            }
        };
        var alerts = new RuleSwitch(T("Mykistysilmoitukset", "Mute notifications"),
                                    T("Näytä ilmoitus oikeassa alakulmassa 4 sekunnin ajan",
                                      "Show a notice in the bottom right for 4 seconds"),
                                    "\uEA8F") { Checked = true };
        Place(main, alerts, 0, 285, 624, 64);
        alerts.CheckedChanged += (s, e) =>
        {
            if (!alerts.Checked)
                notice.Dismiss();
        };
        SetUpList(live, 1,
                  T("Lisää mykistyssääntö kaksoisnapsauttamalla istuntoa.",
                    "Double-click a session to add a mute rule."));
        SetUpList(history, 2,
                  T("Viimeiset 100 tapahtumaa säilyvät vain tämän istunnon ajan.",
                    "The last 100 events are kept in memory until you quit."));
        live.DoubleClick += (s, e) =>
        {
            if (live.SelectedItem != null)
                Add(SessionName(live.SelectedItem.ToString()));
        };
        SelectPage(0);
        Place(this, new Panel { BackColor = Theme.Line }, 28, 515, 624, 1);
        string quit = T("Palauta äänet ja lopeta", "Restore audio and quit");
        ActionButton(this, T("Piilota ilmoitusalueelle", "Hide to tray"), 28, 532, 220, 40, Hide);
        ActionButton(this, quit, 429, 532, 223, 40, Quit);
        tray.Icon = Icon;
        tray.Text = "Hiljainen";
        tray.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left)
                Open();
        };
        var menu = new ContextMenuStrip();
        menu.Items.Add(T("Avaa Hiljainen", "Open Hiljainen"), null, (s, e) => Open());
        menu.Items.Add(quit, null, (s, e) => Quit());
        tray.ContextMenuStrip = menu;
        engine.muted = (name, pid) => BeginInvoke((Action)(() =>
                                                           {
                                                               if (!quitting && alerts.Checked)
                                                                   notice.Notify(name, pid);
                                                           }));
        engine.log = t => BeginInvoke((Action)(() =>
                                               {
                                                   Log(t);
                                                   history.HorizontalExtent = Extent(history);
                                               }));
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
                                         live.HorizontalExtent = Extent(live);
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
            Log(T("Valvonta alkoi", "Monitoring started"));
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
    void ResizeRules()
    {
        foreach (Control r in rules.Controls)
            r.Width = 624 - (rules.Controls.Count > 3 ? SystemInformation.VerticalScrollBarWidth : 0);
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
            Theme.English = Environment.GetCommandLineArgs().Contains("--en");
            Application.EnableVisualStyles();
            Application.Run(new PanelApp());
        }
    }
}
