using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace EDDeckLinkSetup
{
    internal enum Page { Welcome, StreamDock, Elgato, Ulanzi, Keys, Uninstall, Finish }

    internal class MainForm : Form
    {
        private const int SideWidth = 232;
        private const int Pad = 34;

        // Version affichée (« v1.1.1 »), lue dans l'AssemblyVersion sans le dernier nombre.
        private static readonly string AppVersion = "v" + typeof(MainForm).Assembly.GetName().Version.ToString(3);

        private readonly Panel _side = new Panel();
        private readonly Panel _content = new Panel();
        private readonly ScriptRunner _runner;
        private readonly Image _logo = Theme.LoadImage("logo.png");
        private readonly Image _emblem = Theme.LoadImage("emblem.png");

        private Page _page = Page.Welcome;
        private bool _busy;
        private string _lastFlow = "streamdock";

        // état gardé entre deux affichages d'une page (changement de langue)
        private readonly List<KeyValuePair<string, Color>> _log = new List<KeyValuePair<string, Color>>();
        private int _progress;
        private string _status = "";
        private Color _statusColor = Theme.TextDim;
        private bool _installDone;

        public MainForm()
        {
            _runner = new ScriptRunner(this);

            Text = "ED-DECKLINK " + AppVersion + " — Setup";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(980, 660);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            DoubleBuffered = true;
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            Texts.French = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr";

            _side.SetBounds(0, 0, SideWidth, ClientSize.Height);
            _side.BackColor = Theme.Sidebar;
            _side.Paint += PaintSide;
            Controls.Add(_side);

            _content.SetBounds(SideWidth, 0, ClientSize.Width - SideWidth, ClientSize.Height);
            _content.BackColor = Theme.Background;
            _content.AutoScroll = true;
            Controls.Add(_content);

            Navigate(Page.Welcome);
        }

        // ------------------------------------------------------------ barre latérale

        private void BuildSide()
        {
            _side.Controls.Clear();

            var lang = Ui.Button(Texts.S("side.lang"), Theme.Cyan, false, 24, ClientSize.Height - 62, SideWidth - 48, 36);
            lang.Enabled = !_busy;
            lang.Click += (s, e) => { Texts.French = !Texts.French; Navigate(_page); };
            _side.Controls.Add(lang);

            var author = Ui.Label("CMDR Conan Meriadec", Theme.Author, Color.FromArgb(198, 206, 214), 0, ClientSize.Height - 96, SideWidth, 24);
            author.TextAlign = ContentAlignment.MiddleCenter;
            _side.Controls.Add(author);
            _side.Invalidate();
        }

        private void PaintSide(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            if (_emblem != null) g.DrawImage(_emblem, (SideWidth - 112) / 2, 28, 112, 112);
            TextRenderer.DrawText(g, "ED-DECKLINK", Theme.Heading, new Rectangle(0, 150, SideWidth, 26), Theme.Text, TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g, "ELITE DANGEROUS PLUGIN", Theme.Small, new Rectangle(0, 176, SideWidth, 18), Theme.Cyan, TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g, AppVersion, Theme.Small, new Rectangle(0, 196, SideWidth, 18), Theme.OrangeLight, TextFormatFlags.HorizontalCenter);

            // étapes
            var steps = new[] { "side.welcome", "side.install", "side.keys", "side.done" };
            int current;
            switch (_page)
            {
                case Page.Welcome: current = 0; break;
                case Page.Keys: current = 2; break;
                case Page.Finish: current = 3; break;
                default: current = 1; break;
            }

            var y = 250;
            for (var i = 0; i < steps.Length; i++)
            {
                var active = i == current;
                var done = i < current;
                var color = active ? Theme.Orange : done ? Theme.Cyan : Theme.Border;

                using (var path = Theme.Chamfer(new RectangleF(28, y, 26, 26), 6f))
                {
                    using (var b = new SolidBrush(active ? Theme.Alpha(Theme.Orange, 60) : Theme.Sidebar)) g.FillPath(b, path);
                    using (var p = new Pen(color, 1.6f)) g.DrawPath(p, path);
                }
                Theme.DrawCentered(g, (i + 1).ToString(), Theme.Button, new RectangleF(28, y, 26, 26), active ? Theme.Text : done ? Theme.Cyan : Theme.TextDim);
                TextRenderer.DrawText(g, Texts.S(steps[i]), active ? Theme.StepOn : Theme.Step, new Rectangle(66, y - 2, SideWidth - 72, 30),
                    active ? Theme.Text : done ? Theme.Cyan : Theme.TextDim, TextFormatFlags.VerticalCenter);

                if (i < steps.Length - 1)
                    using (var p = new Pen(done ? Theme.Alpha(Theme.Cyan, 140) : Theme.Border, 1.4f)) g.DrawLine(p, 41, y + 28, 41, y + 48);
                y += 50;
            }

            using (var p = new Pen(Theme.Border)) g.DrawLine(p, SideWidth - 1, 0, SideWidth - 1, ClientSize.Height);
        }

        // ------------------------------------------------------------ navigation

        private void Navigate(Page page)
        {
            _page = page;
            _content.SuspendLayout();
            _content.Controls.Clear();
            _content.AutoScrollPosition = new Point(0, 0);

            switch (page)
            {
                case Page.Welcome: BuildWelcome(); break;
                case Page.StreamDock: BuildStreamDock(); break;
                case Page.Elgato: BuildElgato(); break;
                case Page.Ulanzi: BuildUlanzi(); break;
                case Page.Keys: BuildKeys(); break;
                case Page.Uninstall: BuildUninstall(); break;
                case Page.Finish: BuildFinish(); break;
            }

            _content.ResumeLayout();
            BuildSide();
        }

        private int Width2 { get { return _content.ClientSize.Width - 2 * Pad; } }

        private int Header(string title, string text)
        {
            var t = Ui.Label(title, Theme.Title, Theme.Text, Pad, 30, Width2);
            _content.Controls.Add(t);
            var line = new Panel { BackColor = Theme.Orange, Location = new Point(Pad, t.Bottom + 4), Size = new Size(70, 3) };
            _content.Controls.Add(line);
            var y = line.Bottom + 16;
            if (!string.IsNullOrEmpty(text))
            {
                var l = Ui.Label(text, Theme.Body, Theme.TextDim, Pad, y, Width2);
                _content.Controls.Add(l);
                y = l.Bottom + 12;
            }
            return y;
        }

        private ChamferButton Back(Page target, int y)
        {
            var b = Ui.Button(Texts.S("back"), Theme.TextDim, false, Pad, y, 130, 36);
            b.Enabled = !_busy;
            b.Click += (s, e) => Navigate(target);
            _content.Controls.Add(b);
            return b;
        }

        private int BottomY { get { return _content.ClientSize.Height - 62; } }

        // ------------------------------------------------------------ accueil

        private void BuildWelcome()
        {
            var y = 14;
            if (_logo != null)
            {
                var pic = new PictureBox { Image = _logo, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
                pic.SetBounds((_content.ClientSize.Width - 126) / 2, y, 126, 105);
                _content.Controls.Add(pic);
                y = pic.Bottom + 4;
            }

            var title = Ui.Label(Texts.S("w.title"), Theme.Title, Theme.Text, Pad, y, Width2);
            title.TextAlign = ContentAlignment.MiddleCenter;
            _content.Controls.Add(title);
            y = title.Bottom + 2;
            var choose = Ui.Label(Texts.S("w.choose"), Theme.Choose, Color.FromArgb(212, 219, 226), Pad, y, Width2, 30);
            choose.TextAlign = ContentAlignment.MiddleCenter;
            _content.Controls.Add(choose);
            y = choose.Bottom + 10;

            var cw = (Width2 - 2 * 16) / 3;
            var cards = new[]
            {
                Card("w.sd.title", Detect.StreamDockPresent, Detect.StreamDockPluginInstalled, Theme.Orange, Page.StreamDock,
                    new[] { "w.sd.i1", "w.sd.s1", "w.sd.i2", "w.sd.s2", "w.sd.i3", "w.sd.s3", "w.sd.i4", "w.sd.s4" }),
                Card("w.el.title", Detect.ElgatoPresent, Detect.ElgatoPluginInstalled, Theme.Cyan, Page.Elgato,
                    new[] { "w.el.i2", "w.el.s2" }),
                Card("w.ul.title", false, false, Theme.Green, Page.Ulanzi,
                    new[] { "w.ul.i1", "w.ul.s1", "w.ul.i2", "w.ul.s2" })
            };
            // hauteur du cadre le plus rempli, sans dépasser l'espace disponible
            var ch = Math.Min(BottomY - y - 14, cards.Max(c => c.NeededHeight(cw)));
            for (var i = 0; i < cards.Length; i++)
            {
                cards[i].SetBounds(Pad + i * (cw + 16), y, cw, ch);
                _content.Controls.Add(cards[i]);
            }
            // Ulanzi : pas de détection possible, installation par Taurilanzi ou OpenDeck
            cards[2].Status = Texts.S("w.manualinstall");
            cards[2].StatusColor = Theme.TextDim;

            var by = BottomY;
            var manual = Ui.Button(Texts.S("w.manual"), Theme.Cyan, false, Pad, by, 140, 36);
            manual.Click += (s, e) =>
            {
                var pdf = Path.Combine(Detect.BaseDir, Texts.French ? "Manuel_FR.pdf" : "Manual_EN.pdf");
                Ui.Open(pdf);
            };
            _content.Controls.Add(manual);

            var keys = Ui.Button(Texts.S("w.keys"), Theme.Cyan, false, Pad + 152, by, 190, 36);
            keys.Click += (s, e) => Navigate(Page.Keys);
            _content.Controls.Add(keys);

            var un = Ui.Button(Texts.S("w.uninstall"), Theme.Red, false, _content.ClientSize.Width - Pad - 160, by, 160, 36);
            un.Click += (s, e) => Navigate(Page.Uninstall);
            _content.Controls.Add(un);
        }

        private ChoiceCard Card(string title, bool present, bool installed, Color accent, Page target, string[] itemKeys)
        {
            var c = new ChoiceCard
            {
                Title = Texts.S(title),
                Accent = accent,
                Status = installed ? Texts.S("w.installed") : present ? Texts.S("w.detected") : Texts.S("w.notdetected"),
                StatusColor = installed ? Theme.Cyan : present ? Theme.Green : Theme.TextDim
            };
            for (var i = 0; i + 1 < itemKeys.Length; i += 2)
                c.Items.Add(new[] { Texts.S(itemKeys[i]), Texts.S(itemKeys[i + 1]) });
            c.Click += (s, e) =>
            {
                _lastFlow = target == Page.Elgato ? "elgato" : target == Page.Ulanzi ? "ulanzi" : "streamdock";
                Navigate(target);
            };
            return c;
        }

        // ------------------------------------------------------------ StreamDock

        private RichTextBox _logBox;
        private ThinProgress _bar;
        private Label _statusLabel, _runningLabel;
        private ChamferButton _installBtn, _closeBtn, _nextBtn;

        private void BuildStreamDock()
        {
            var y = Header(Texts.S("sd.title"), Texts.S("sd.text"));

            // claviers
            _content.Controls.Add(Ui.Label(Texts.S("sd.keyboards"), Theme.Heading, Theme.Text, Pad, y, Width2, 24));
            y += 28;
            var kbs = Detect.Keyboards();
            if (kbs.Count == 0)
            {
                var l = Ui.Label(Texts.S("sd.none"), Theme.Body, Theme.Yellow, Pad + 12, y, Width2 - 12);
                _content.Controls.Add(l);
                y = l.Bottom + 4;
            }
            foreach (var k in kbs)
            {
                var what = string.IsNullOrEmpty(k.Model) ? Texts.S("sd.unknown") : k.Full ? Texts.S("sd.full") : Texts.S("sd.base");
                var color = string.IsNullOrEmpty(k.Model) ? Theme.Yellow : k.Full ? Theme.Cyan : Theme.Green;
                var l = Ui.Label("▸  " + k.Uuid + "  (" + Detect.ShortSerial(k.Serial) + ")  —  " + what, Theme.Body, color, Pad + 12, y, Width2 - 12, 22);
                _content.Controls.Add(l);
                y += 22;
            }
            y += 10;

            // StreamDock ouvert ?
            _runningLabel = Ui.Label("", Theme.Body, Theme.TextDim, Pad, y + 9, Width2 - 210, 22);
            _content.Controls.Add(_runningLabel);
            _closeBtn = Ui.Button(Texts.S("sd.close"), Theme.Yellow, false, _content.ClientSize.Width - Pad - 200, y, 200, 36);
            _closeBtn.Click += (s, e) => CloseStreamDock();
            _content.Controls.Add(_closeBtn);
            y += 48;

            // progression
            _bar = new ThinProgress { Location = new Point(Pad, y), Size = new Size(Width2, 8), Value = _progress };
            _content.Controls.Add(_bar);
            y += 16;
            _statusLabel = Ui.Label(_status, Theme.Body, _statusColor, Pad, y, Width2, 22);
            _content.Controls.Add(_statusLabel);
            y += 28;

            _logBox = Ui.Log(Pad, y, Width2, BottomY - y - 14);
            foreach (var kv in _log) Ui.Append(_logBox, kv.Key, kv.Value);
            _content.Controls.Add(_logBox);

            Back(Page.Welcome, BottomY);
            _installBtn = Ui.Button(Texts.S("sd.install"), Theme.Orange, true, _content.ClientSize.Width - Pad - 180, BottomY, 180, 38);
            _installBtn.Click += (s, e) => RunInstall();
            _content.Controls.Add(_installBtn);

            _nextBtn = Ui.Button(Texts.S("sd.next"), Theme.Cyan, true, _content.ClientSize.Width - Pad - 180, BottomY, 180, 38);
            _nextBtn.Click += (s, e) => Navigate(Page.Keys);
            _content.Controls.Add(_nextBtn);

            RefreshStreamDockState();
        }

        private void RefreshStreamDockState()
        {
            if (_runningLabel == null || _runningLabel.IsDisposed) return;
            var running = Detect.StreamDockRunning;
            _runningLabel.Text = running ? Texts.S("sd.running") : Texts.S("sd.closed");
            _runningLabel.ForeColor = running ? Theme.Yellow : Theme.Green;
            _closeBtn.Visible = running && !_busy;
            _installBtn.Visible = !_installDone;
            _installBtn.Enabled = !_busy && !running;
            _nextBtn.Visible = _installDone;
        }

        private void CloseStreamDock()
        {
            if (MessageBox.Show(this, Texts.S("sd.closeask"), "ED-DECKLINK", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            Cursor = Cursors.WaitCursor;
            Detect.CloseStreamDock();
            Cursor = Cursors.Default;
            if (_page == Page.StreamDock) RefreshStreamDockState();
            if (_page == Page.Uninstall) Navigate(Page.Uninstall);
        }

        private void AddLog(string text, Color color)
        {
            _log.Add(new KeyValuePair<string, Color>(text, color));
            if (_logBox != null && !_logBox.IsDisposed) Ui.Append(_logBox, text, color);
        }

        private void SetStatus(string text, Color color)
        {
            _status = text;
            _statusColor = color;
            if (_statusLabel != null && !_statusLabel.IsDisposed)
            {
                _statusLabel.Text = text;
                _statusLabel.ForeColor = color;
            }
        }

        private void SetProgress(int value)
        {
            _progress = value;
            if (_bar != null && !_bar.IsDisposed) _bar.Value = value;
        }

        /// <summary>Traite une ligne d'un script : repères ##, texte dans la langue choisie.</summary>
        private void HandleLine(string line, Action<int> onStep)
        {
            if (line.StartsWith("##STEP "))
            {
                int n;
                if (int.TryParse(line.Substring(7).Trim(), out n) && onStep != null) onStep(n);
                return;
            }
            if (line.StartsWith("##FR ")) { if (Texts.French) AddLog(line.Substring(5), Theme.Text); return; }
            if (line.StartsWith("##EN ")) { if (!Texts.French) AddLog(line.Substring(5), Theme.Text); return; }
            if (line.StartsWith("##STDERR ")) { AddLog(line.Substring(9), Theme.Red); return; }
            if (line.StartsWith("##WARN unknown-model ")) { AddLog("⚠  " + string.Format(Texts.S("sd.warn.unknown"), line.Substring(21).Trim()), Theme.Yellow); return; }
            if (line.StartsWith("##WARN no-keyboard")) { AddLog("⚠  " + Texts.S("sd.warn.nokb"), Theme.Yellow); return; }
            if (line.StartsWith("##")) return;
            if (!string.IsNullOrWhiteSpace(line)) AddLog(line.Trim(), Theme.TextDim);
        }

        private void RunInstall()
        {
            if (Detect.StreamDockRunning) { RefreshStreamDockState(); return; }

            _busy = true;
            _installDone = false;
            _log.Clear();
            if (_logBox != null) _logBox.Clear();
            SetProgress(3);
            SetStatus(Texts.S("sd.working"), Theme.OrangeLight);
            RefreshStreamDockState();
            BuildSide();

            var script = Path.Combine(Detect.FilesDir, "Install.ps1");
            _runner.Run(script, "-NoPrompt",
                line => HandleLine(line, n =>
                {
                    SetProgress(Math.Min(100, n * 100 / 7));
                    SetStatus(Texts.S("step" + Math.Min(7, Math.Max(1, n))) + "…", Theme.OrangeLight);
                }),
                code =>
                {
                    _busy = false;
                    if (code == 0)
                    {
                        _installDone = true;
                        SetProgress(100);
                        SetStatus("✔  " + Texts.S("sd.ok"), Theme.Green);
                    }
                    else if (code == 4)
                    {
                        _installDone = true;
                        SetProgress(100);
                        SetStatus("⚠  " + Texts.S("sd.noscene"), Theme.Yellow);
                    }
                    else
                    {
                        SetStatus(code == 3 ? Texts.S("sd.running") : Texts.S("sd.fail"), Theme.Red);
                    }
                    RefreshStreamDockState();
                    BuildSide();
                });
        }

        // ------------------------------------------------------------ touches du jeu

        private ListView _keys;
        private Label _keysSummary, _keysPreset;
        private string _reportPath;

        private void BuildKeys()
        {
            var y = Header(Texts.S("k.title"), Texts.S("k.text"));

            _keysSummary = Ui.Label(Texts.S("k.checking"), Theme.Heading, Theme.OrangeLight, Pad, y, Width2, 26);
            _content.Controls.Add(_keysSummary);
            y += 28;
            _keysPreset = Ui.Label("", Theme.Small, Theme.TextDim, Pad, y, Width2, 18);
            _content.Controls.Add(_keysPreset);
            y += 24;

            _keys = new ListView
            {
                Location = new Point(Pad, y),
                Size = new Size(Width2, BottomY - y - 14),
                View = View.Details,
                FullRowSelect = true,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Panel,
                ForeColor = Theme.Text,
                Font = Theme.Body,
                MultiSelect = false
            };
            _keys.Columns.Add(Texts.S("k.col.state"), 120);
            _keys.Columns.Add(Texts.S("k.col.fn"), Width2 - 120 - 190 - 24);
            _keys.Columns.Add(Texts.S("k.col.key"), 190);
            _content.Controls.Add(_keys);

            Back(Page.Welcome, BottomY);
            var re = Ui.Button(Texts.S("k.recheck"), Theme.Cyan, false, Pad + 142, BottomY, 150, 36);
            re.Click += (s, e) => RunCheck();
            _content.Controls.Add(re);
            var rep = Ui.Button(Texts.S("k.report"), Theme.Cyan, false, Pad + 304, BottomY, 190, 36);
            rep.Click += (s, e) => { if (!string.IsNullOrEmpty(_reportPath)) Ui.Open(_reportPath); };
            _content.Controls.Add(rep);
            var fin = Ui.Button(Texts.S("k.finish"), Theme.Orange, true, _content.ClientSize.Width - Pad - 160, BottomY, 160, 38);
            fin.Click += (s, e) => Navigate(Page.Finish);
            _content.Controls.Add(fin);

            RunCheck();
        }

        private void RunCheck()
        {
            var json = Path.Combine(Path.GetTempPath(), "ed-decklink-binds.json");
            try { if (File.Exists(json)) File.Delete(json); } catch { }
            _keysSummary.Text = Texts.S("k.checking");
            _keysSummary.ForeColor = Theme.OrangeLight;
            _keys.Items.Clear();

            var script = Path.Combine(Detect.FilesDir, "Check-Binds.ps1");
            var errors = new List<string>();
            _runner.Run(script, "-NoPause -NoNotepad -JsonOut '" + json.Replace("'", "''") + "'",
                line => { if (line.StartsWith("##STDERR ")) errors.Add(line.Substring(9)); },
                code =>
                {
                    if (_page != Page.Keys || _keys == null || _keys.IsDisposed) return;
                    try
                    {
                        if (!File.Exists(json)) throw new Exception(errors.Count > 0 ? errors[0] : "Check-Binds");
                        ShowKeys(File.ReadAllText(json));
                    }
                    catch (Exception ex)
                    {
                        _keysSummary.Text = Texts.S("error") + " : " + ex.Message;
                        _keysSummary.ForeColor = Theme.Red;
                    }
                });
        }

        private void ShowKeys(string json)
        {
            var doc = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
            _reportPath = doc.ContainsKey("report") ? Convert.ToString(doc["report"]) : null;
            var found = doc.ContainsKey("found") && Convert.ToBoolean(doc["found"]);
            _keysPreset.Text = found ? Texts.S("k.preset") + Convert.ToString(doc["preset"]) : "";

            var items = new List<Dictionary<string, object>>();
            var raw = doc.ContainsKey("items") ? doc["items"] as IEnumerable : null;
            if (raw != null) foreach (var o in raw) { var d = o as Dictionary<string, object>; if (d != null) items.Add(d); }

            _keys.BeginUpdate();
            _keys.Items.Clear();
            var missing = 0;
            var unknown = 0;
            string lastGroup = null;
            foreach (var it in items)
            {
                var group = Convert.ToString(it["group"]);
                if (group != lastGroup)
                {
                    lastGroup = group;
                    var gi = new ListViewItem("") { BackColor = Theme.Sidebar, ForeColor = Theme.OrangeLight, Font = Theme.Button };
                    gi.SubItems.Add(Texts.S("k.g." + group));
                    gi.SubItems.Add("");
                    gi.UseItemStyleForSubItems = true;
                    _keys.Items.Add(gi);
                }

                var state = Convert.ToString(it["state"]);
                var required = Convert.ToBoolean(it["required"]);
                string label;
                Color color;
                switch (state)
                {
                    case "ok": label = Texts.S("k.st.ok"); color = Theme.Green; break;
                    case "nokb": label = Texts.S("k.st.nokb"); color = Theme.Red; if (required) missing++; break;
                    case "missing":
                        if (required) { label = Texts.S("k.st.missing"); color = Theme.Red; missing++; }
                        else { label = Texts.S("k.st.advised"); color = Theme.Yellow; }
                        break;
                    default: label = Texts.S("k.st.unknown"); color = Theme.Yellow; unknown++; break;
                }

                var li = new ListViewItem("●  " + label) { ForeColor = color, BackColor = Theme.Panel, UseItemStyleForSubItems = false };
                li.SubItems.Add(new ListViewItem.ListViewSubItem(li, Convert.ToString(it[Texts.French ? "fr" : "en"]), Theme.Text, Theme.Panel, Theme.Body));
                var detail = Convert.ToString(it["detail"]);
                li.SubItems.Add(new ListViewItem.ListViewSubItem(li, string.IsNullOrEmpty(detail) ? Convert.ToString(it["cmd"]) : detail,
                    string.IsNullOrEmpty(detail) ? Theme.TextDim : Theme.Cyan, Theme.Panel, Theme.Body));
                _keys.Items.Add(li);
            }
            _keys.EndUpdate();

            if (unknown > 0)
            {
                _keysSummary.Text = Texts.S("k.unknown");
                _keysSummary.ForeColor = Theme.Yellow;
            }
            else if (missing == 0)
            {
                _keysSummary.Text = "✔  " + Texts.S("k.allok");
                _keysSummary.ForeColor = Theme.Green;
            }
            else
            {
                _keysSummary.Text = "✖  " + string.Format(Texts.S("k.missing"), missing);
                _keysSummary.ForeColor = Theme.Red;
            }
        }

        // ------------------------------------------------------------ Elgato

        private static readonly string[] ProfileNames = { "Elite Main", "Elite Main Combat", "Elite InSRV", "Elite InRhino", "Elite InNomad", "Elite OnFoot", "Elite Beeper" };

        private static readonly KeyValuePair<int, string>[] Models =
        {
            new KeyValuePair<int, string>(0, "Stream Deck / MK.2 (15)"),
            new KeyValuePair<int, string>(1, "Stream Deck Mini (6)"),
            new KeyValuePair<int, string>(2, "Stream Deck XL (32)"),
            new KeyValuePair<int, string>(7, "Stream Deck + (8 + 4)"),
            new KeyValuePair<int, string>(9, "Stream Deck Neo (8)"),
            new KeyValuePair<int, string>(5, "Stream Deck Pedal (3)"),
            new KeyValuePair<int, string>(3, "Stream Deck Mobile")
        };

        private static string ExportDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ED-DECKLINK profils Elgato"); }
        }

        private void BuildElgato()
        {
            var y = Header(Texts.S("el.title"), Texts.S("el.text"));
            var w = Width2;

            // 1. plugin
            _content.Controls.Add(Ui.Label(Texts.S("el.s1"), Theme.Heading, Theme.Text, Pad, y, w, 24));
            y += 30;
            var inst = Ui.Button(Texts.S("el.s1b"), Theme.Cyan, true, Pad, y, 200, 34);
            inst.Click += (s, e) => Ui.Open(Path.Combine(Detect.FilesDir, "elgato", "com.conandecklink.elite.streamDeckPlugin"));
            _content.Controls.Add(inst);
            var st = Ui.Label(Detect.ElgatoPluginInstalled ? Texts.S("el.plugin.ok") : Texts.S("el.plugin.no"), Theme.Body,
                Detect.ElgatoPluginInstalled ? Theme.Green : Theme.TextDim, Pad + 214, y + 8, 260, 22);
            _content.Controls.Add(st);
            var refresh = Ui.Button(Texts.S("el.refresh"), Theme.TextDim, false, Pad + w - 130, y, 130, 34);
            refresh.Click += (s, e) => Navigate(Page.Elgato);
            _content.Controls.Add(refresh);
            y += 46;

            // 2. profils
            var l2 = Ui.Label(Texts.S("el.s2"), Theme.Heading, Theme.Text, Pad, y, w);
            _content.Controls.Add(l2);
            y = l2.Bottom + 4;
            var x = Pad;
            foreach (var n in ProfileNames)
            {
                var size = TextRenderer.MeasureText(n, Theme.Button);
                var chip = Ui.Label(n, Theme.Button, n == "Elite Main" ? Theme.OrangeLight : Theme.Cyan, x, y, size.Width + 16, 24);
                chip.BackColor = Theme.Panel;
                chip.TextAlign = ContentAlignment.MiddleCenter;
                _content.Controls.Add(chip);
                x += chip.Width + 8;
            }
            y += 36;

            // 3. export
            var l3 = Ui.Label(Texts.S("el.s3"), Theme.Heading, Theme.Text, Pad, y, w);
            _content.Controls.Add(l3);
            y = l3.Bottom + 4;
            var count = 0;
            try { if (Directory.Exists(ExportDir)) count = Directory.GetFiles(ExportDir, "*.streamDeckProfile").Length; } catch { }
            _content.Controls.Add(Ui.Label(ExportDir, Theme.Small, Theme.TextDim, Pad, y + 2, w - 230, 18));
            _content.Controls.Add(Ui.Label(string.Format(Texts.S("el.found"), count), Theme.Body, count > 0 ? Theme.Green : Theme.TextDim, Pad, y + 22, w - 230, 22));
            var open = Ui.Button(Texts.S("el.s3b"), Theme.Cyan, false, Pad + w - 200, y, 200, 34);
            open.Click += (s, e) =>
            {
                try { Directory.CreateDirectory(ExportDir); } catch { }
                Ui.Open(ExportDir);
            };
            _content.Controls.Add(open);
            y += 54;

            // 4. déclaration
            var l4 = Ui.Label(Texts.S("el.s4"), Theme.Heading, Theme.Text, Pad, y, w);
            _content.Controls.Add(l4);
            y = l4.Bottom + 4;
            var combo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(Pad, y + 4),
                Width = 260,
                BackColor = Theme.Panel,
                ForeColor = Theme.Text,
                FlatStyle = FlatStyle.Flat,
                Font = Theme.Body
            };
            foreach (var m in Models) combo.Items.Add(m.Value);
            combo.SelectedIndex = 0;
            _content.Controls.Add(combo);
            var declare = Ui.Button(Texts.S("el.s4b"), Theme.Orange, true, Pad + 276, y, 210, 34);
            _content.Controls.Add(declare);
            y += 44;

            _logBox = Ui.Log(Pad, y, w, 70);
            _content.Controls.Add(_logBox);
            y += 80;
            declare.Click += (s, e) =>
            {
                if (_busy) return;
                if (!Detect.ElgatoPluginInstalled) { MessageBox.Show(this, Texts.S("el.err.plugin"), "ED-DECKLINK"); return; }
                _busy = true;
                _logBox.Clear();
                _log.Clear();
                var model = Models[combo.SelectedIndex].Key;
                var script = Path.Combine(Detect.FilesDir, "elgato", "Elgato_Assistant.ps1");
                _runner.Run(script, "-NoPrompt -ModelType " + model + " -ExportDir '" + ExportDir.Replace("'", "''") + "'",
                    line =>
                    {
                        if (line.StartsWith("##DONE "))
                            AddLog("✔  " + string.Format(Texts.S("el.done"), line.Substring(7).Trim()), Theme.Green);
                        else if (line == "##ERROR no-profiles") AddLog(Texts.S("el.err.none"), Theme.Red);
                        else if (line == "##ERROR plugin-missing") AddLog(Texts.S("el.err.plugin"), Theme.Red);
                        else HandleLine(line, null);
                    },
                    code => { _busy = false; BuildSide(); });
            };

            // 5. fin
            var l5 = Ui.Label(Texts.S("el.s5"), Theme.Heading, Theme.Text, Pad, y, w);
            _content.Controls.Add(l5);

            Back(Page.Welcome, BottomY);
            var next = Ui.Button(Texts.S("sd.next"), Theme.Cyan, true, _content.ClientSize.Width - Pad - 180, BottomY, 180, 38);
            next.Click += (s, e) => Navigate(Page.Keys);
            _content.Controls.Add(next);
        }

        // ------------------------------------------------------------ Ulanzi

        private void BuildUlanzi()
        {
            var y = Header(Texts.S("ul.title"), Texts.S("ul.text"));
            y = UlanziBlock("Taurilanzi", Texts.S("ul.tau"), "https://taurilanzi.com/en/downloads", Path.Combine(Detect.FilesDir, "plugin"), y);
            y = UlanziBlock("OpenDeck", Texts.S("ul.od"), "https://github.com/nekename/OpenDeck/releases/latest", Path.Combine(Detect.FilesDir, "elgato"), y + 12);

            Back(Page.Welcome, BottomY);
            var next = Ui.Button(Texts.S("sd.next"), Theme.Cyan, true, _content.ClientSize.Width - Pad - 180, BottomY, 180, 38);
            next.Click += (s, e) => Navigate(Page.Keys);
            _content.Controls.Add(next);
        }

        private int UlanziBlock(string name, string text, string url, string folder, int y)
        {
            var steps = Ui.Label(text, Theme.Body, Theme.Text, 18, 42, Width2 - 36);
            var h = steps.Bottom + 50;
            var box = new Panel { BackColor = Theme.Panel, Location = new Point(Pad, y), Size = new Size(Width2, h) };
            _content.Controls.Add(box);
            box.Controls.Add(Ui.Label(name, Theme.Heading, Theme.OrangeLight, 18, 12, Width2 - 36, 24));
            box.Controls.Add(steps);
            box.Controls.Add(Ui.Label(url, Theme.Small, Theme.Cyan, 18, h - 34, Width2 - 380, 18));
            var dl = Ui.Button(Texts.S("ul.dl"), Theme.Cyan, true, Width2 - 350, h - 44, 160, 34);
            dl.Click += (s, e) => Ui.Open(url);
            box.Controls.Add(dl);
            var fo = Ui.Button(Texts.S("ul.folder"), Theme.Cyan, false, Width2 - 180, h - 44, 162, 34);
            fo.Click += (s, e) => Ui.Open(folder);
            box.Controls.Add(fo);
            return box.Bottom;
        }

        // ------------------------------------------------------------ désinstallation

        private void BuildUninstall()
        {
            var y = Header(Texts.S("un.title"), Texts.S("un.text"));

            var running = Detect.StreamDockRunning;
            var rl = Ui.Label(running ? Texts.S("sd.running") : Texts.S("sd.closed"), Theme.Body, running ? Theme.Yellow : Theme.Green, Pad, y + 9, Width2 - 210, 22);
            _content.Controls.Add(rl);
            if (running)
            {
                var close = Ui.Button(Texts.S("sd.close"), Theme.Yellow, false, _content.ClientSize.Width - Pad - 200, y, 200, 36);
                close.Click += (s, e) => CloseStreamDock();
                _content.Controls.Add(close);
            }
            y += 50;

            _logBox = Ui.Log(Pad, y, Width2, BottomY - y - 14);
            _content.Controls.Add(_logBox);

            Back(Page.Welcome, BottomY);
            var go = Ui.Button(Texts.S("un.go"), Theme.Red, true, _content.ClientSize.Width - Pad - 180, BottomY, 180, 38);
            go.Enabled = !running && !_busy;
            go.Click += (s, e) =>
            {
                if (MessageBox.Show(this, Texts.S("un.ask"), "ED-DECKLINK", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                _busy = true;
                go.Enabled = false;
                _log.Clear();
                var script = Path.Combine(Detect.FilesDir, "Uninstall.ps1");
                _runner.Run(script, "-Yes",
                    line =>
                    {
                        if (line.StartsWith("##DONE")) AddLog("✔  " + Texts.S("un.ok"), Theme.Green);
                        else if (line == "##ERROR streamdock-running") AddLog(Texts.S("sd.running"), Theme.Red);
                        else HandleLine(line, null);
                    },
                    code => { _busy = false; BuildSide(); });
            };
            _content.Controls.Add(go);
        }

        // ------------------------------------------------------------ fin

        private void BuildFinish()
        {
            var y = 60;
            if (_logo != null)
            {
                var pic = new PictureBox { Image = _logo, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
                pic.SetBounds((_content.ClientSize.Width - 260) / 2, y, 260, 216);
                _content.Controls.Add(pic);
                y = pic.Bottom + 20;
            }
            var t = Ui.Label("✔  " + Texts.S("f.title"), Theme.Title, Theme.Green, Pad, y, Width2);
            t.TextAlign = ContentAlignment.MiddleCenter;
            _content.Controls.Add(t);
            y = t.Bottom + 10;
            var l = Ui.Label(Texts.S("f.text"), Theme.Body, Theme.TextDim, Pad + 40, y, Width2 - 80);
            l.TextAlign = ContentAlignment.TopCenter;
            _content.Controls.Add(l);
            y = l.Bottom + 14;

            var thanks = Ui.Label(Texts.S("f.thanks"), Theme.ItemName, Theme.OrangeLight, Pad, y, Width2, 22);
            thanks.TextAlign = ContentAlignment.MiddleCenter;
            _content.Controls.Add(thanks);
            y = thanks.Bottom + 24;

            var bw = 190;
            var buttons = new List<ChamferButton>();
            if (_lastFlow == "streamdock" && !string.IsNullOrEmpty(Detect.StreamDockExe) && File.Exists(Detect.StreamDockExe))
            {
                var launch = Ui.Button(Texts.S("f.launch"), Theme.Orange, true, 0, y, bw, 40);
                launch.Click += (s, e) => { Ui.Open(Detect.StreamDockExe); Close(); };
                buttons.Add(launch);
            }
            var manual = Ui.Button(Texts.S("w.manual"), Theme.Cyan, false, 0, y, bw, 40);
            manual.Click += (s, e) => Ui.Open(Path.Combine(Detect.BaseDir, Texts.French ? "Manuel_FR.pdf" : "Manual_EN.pdf"));
            buttons.Add(manual);
            var quit = Ui.Button(Texts.S("f.quit"), Theme.TextDim, false, 0, y, bw, 40);
            quit.Click += (s, e) => Close();
            buttons.Add(quit);

            var total = buttons.Count * bw + (buttons.Count - 1) * 14;
            var x = (_content.ClientSize.Width - total) / 2;
            foreach (var b in buttons)
            {
                b.Left = x;
                x += bw + 14;
                _content.Controls.Add(b);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_busy && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }
    }
}
