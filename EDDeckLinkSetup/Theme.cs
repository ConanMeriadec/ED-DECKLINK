using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace EDDeckLinkSetup
{
    /// <summary>Couleurs, polices et images de l'installeur, reprises du plugin ED-DECKLINK.</summary>
    internal static class Theme
    {
        public static readonly Color Background = Color.FromArgb(13, 17, 23);
        public static readonly Color Sidebar = Color.FromArgb(9, 12, 16);
        public static readonly Color Panel = Color.FromArgb(20, 26, 34);
        public static readonly Color PanelHover = Color.FromArgb(28, 36, 46);
        public static readonly Color Border = Color.FromArgb(48, 58, 70);
        public static readonly Color Text = Color.FromArgb(233, 237, 241);
        public static readonly Color TextDim = Color.FromArgb(150, 162, 174);
        public static readonly Color Orange = Color.FromArgb(218, 91, 3);
        public static readonly Color OrangeLight = Color.FromArgb(240, 122, 33);
        public static readonly Color Cyan = Color.FromArgb(3, 184, 218);
        public static readonly Color Green = Color.FromArgb(40, 205, 70);
        public static readonly Color Red = Color.FromArgb(225, 30, 30);
        public static readonly Color Yellow = Color.FromArgb(230, 190, 40);

        public static Font Title = new Font("Segoe UI Semibold", 17f);
        public static Font Heading = new Font("Segoe UI Semibold", 11.5f);
        public static Font Body = new Font("Segoe UI", 9.75f);
        public static Font Small = new Font("Segoe UI", 8.5f);
        public static Font Button = new Font("Segoe UI Semibold", 9.5f);
        public static Font Mono = new Font("Consolas", 9f);
        public static Font Choose = new Font("Segoe UI Semibold", 13f);
        public static Font CardTitle = new Font("Segoe UI Semibold", 14f);
        public static Font ItemName = new Font("Segoe UI Semibold", 11f);
        public static Font ItemNameSmall = new Font("Segoe UI Semibold", 10f);
        public static Font ItemSub = new Font("Segoe UI", 10f);
        public static Font Step = new Font("Segoe UI", 11f);
        public static Font StepOn = new Font("Segoe UI Semibold", 11f);
        public static Font Author = new Font("Segoe UI Semibold", 10f);

        public static Image LoadImage(string name)
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                {
                    if (s == null) return null;
                    using (var img = Image.FromStream(s)) return new Bitmap(img);
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Octogone à coins coupés, comme le cadre des icônes du plugin.</summary>
        public static GraphicsPath Chamfer(RectangleF r, float c)
        {
            var p = new GraphicsPath();
            p.AddLine(r.Left + c, r.Top, r.Right - c, r.Top);
            p.AddLine(r.Right - c, r.Top, r.Right, r.Top + c);
            p.AddLine(r.Right, r.Top + c, r.Right, r.Bottom - c);
            p.AddLine(r.Right, r.Bottom - c, r.Right - c, r.Bottom);
            p.AddLine(r.Right - c, r.Bottom, r.Left + c, r.Bottom);
            p.AddLine(r.Left + c, r.Bottom, r.Left, r.Bottom - c);
            p.AddLine(r.Left, r.Bottom - c, r.Left, r.Top + c);
            p.CloseFigure();
            return p;
        }

        /// <summary>
        /// Dessine un texte court centré au pixel près dans un rectangle, d'après la forme réelle de ses caractères
        /// (TextRenderer ajoute des marges qui décalent les chiffres dans les petites cases).
        /// </summary>
        public static void DrawCentered(Graphics g, string text, Font font, RectangleF r, Color color)
        {
            using (var path = new GraphicsPath())
            using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                var em = g.DpiY * font.SizeInPoints / 72f;
                path.AddString(text, font.FontFamily, (int)font.Style, em, PointF.Empty, format);
                var b = path.GetBounds();
                using (var m = new Matrix())
                {
                    m.Translate(r.X + (r.Width - b.Width) / 2f - b.X, r.Y + (r.Height - b.Height) / 2f - b.Y);
                    path.Transform(m);
                }
                var old = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(color)) g.FillPath(brush, path);
                g.SmoothingMode = old;
            }
        }

        public static Color Alpha(Color c, int a)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c.R, c.G, c.B);
        }
    }

    /// <summary>Bouton à coins coupés, contour lumineux de la couleur d'accent.</summary>
    internal class ChamferButton : Control
    {
        private bool _hover, _down;
        public Color Accent { get; set; } = Theme.Orange;
        public bool Filled { get; set; }

        public ChamferButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            Font = Theme.Button;
            ForeColor = Theme.Text;
            BackColor = Color.Transparent;
            Size = new Size(170, 38);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var accent = Enabled ? Accent : Theme.Border;
            var r = new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f);

            using (var path = Theme.Chamfer(r, 8f))
            {
                var fill = Filled ? Theme.Alpha(accent, _down ? 255 : _hover ? 230 : 200)
                                  : Theme.Alpha(accent, _down ? 70 : _hover ? 45 : 18);
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                if (_hover && Enabled)
                    using (var glow = new Pen(Theme.Alpha(accent, 70), 5f)) g.DrawPath(glow, path);
                using (var pen = new Pen(accent, 1.6f)) g.DrawPath(pen, path);
            }

            var color = !Enabled ? Theme.TextDim : Filled ? Color.White : Theme.Text;
            TextRenderer.DrawText(g, Text.ToUpperInvariant(), Font, ClientRectangle, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Carte de choix (StreamDock, Elgato, Ulanzi) avec titre, description et état.</summary>
    internal class ChoiceCard : Control
    {
        private bool _hover;
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";

        /// <summary>Entrées affichées : nom en gras, précision en dessous.</summary>
        public System.Collections.Generic.List<string[]> Items { get; } = new System.Collections.Generic.List<string[]>();
        public string Status { get; set; } = "";
        public Color StatusColor { get; set; } = Theme.TextDim;
        public Color Accent { get; set; } = Theme.Orange;
        public Image Icon2 { get; set; }

        public ChoiceCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
            Size = new Size(200, 170);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        /// <summary>Hauteur nécessaire pour afficher toutes les entrées et l'état, pour une largeur de carte donnée.</summary>
        public int NeededHeight(int width)
        {
            var w = width - 26;
            var y = 64;
            foreach (var item in Items)
            {
                y += 23;
                if (item.Length > 1 && !string.IsNullOrEmpty(item[1]))
                    y += TextRenderer.MeasureText(item[1], Theme.ItemSub, new Size(w, 0), TextFormatFlags.Left | TextFormatFlags.WordBreak).Height;
                y += 11;
            }
            return y + 14 + 46;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(2f, 2f, Width - 4f, Height - 4f);

            using (var path = Theme.Chamfer(r, 14f))
            {
                using (var b = new SolidBrush(_hover ? Theme.PanelHover : Theme.Panel)) g.FillPath(b, path);
                if (_hover)
                    using (var glow = new Pen(Theme.Alpha(Accent, 80), 6f)) g.DrawPath(glow, path);
                using (var pen = new Pen(_hover ? Accent : Theme.Alpha(Accent, 150), 1.6f)) g.DrawPath(pen, path);
            }

            // barres haute et basse, comme sur les touches du plugin
            using (var top = new SolidBrush(Theme.Alpha(Accent, 110)))
                g.FillRectangle(top, 22f, 12f, Width - 44f, 2f);
            using (var bottom = new SolidBrush(Accent))
                g.FillRectangle(bottom, 22f, Height - 14f, Width - 44f, 2.4f);

            const int x = 13;
            var w = Width - 2 * x;

            // titre centré, couleur de la carte
            TextRenderer.DrawText(g, Title, Theme.CardTitle, new Rectangle(0, 22, Width, 30), Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var y = 64;
            foreach (var item in Items)
            {
                var name = item.Length > 0 ? item[0] : "";
                var sub = item.Length > 1 ? item[1] : "";

                // nom en gras : une taille en dessous s'il ne tient pas sur la largeur du cadre
                var nameFont = TextRenderer.MeasureText(g, name, Theme.ItemName).Width <= w ? Theme.ItemName : Theme.ItemNameSmall;
                TextRenderer.DrawText(g, name, nameFont, new Rectangle(x, y, w, 22), Theme.Text, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                y += 23;
                if (!string.IsNullOrEmpty(sub))
                {
                    var flags = TextFormatFlags.Left | TextFormatFlags.WordBreak;
                    var h = TextRenderer.MeasureText(g, sub, Theme.ItemSub, new Size(w, 0), flags).Height;
                    TextRenderer.DrawText(g, sub, Theme.ItemSub, new Rectangle(x, y, w, h), Theme.TextDim, flags);
                    y += h;
                }
                y += 11;
            }

            if (!string.IsNullOrEmpty(Description))
                TextRenderer.DrawText(g, Description, Theme.Small, new Rectangle(x, y, w, Height - y - 50), Theme.TextDim, TextFormatFlags.Left | TextFormatFlags.WordBreak);

            TextRenderer.DrawText(g, Status, Theme.Button, new Rectangle(x, Height - 46, w, 22), StatusColor, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Barre de progression fine aux couleurs du plugin.</summary>
    internal class ThinProgress : Control
    {
        private int _value;
        public Color Accent { get; set; } = Theme.Orange;
        public int Value { get { return _value; } set { _value = Math.Max(0, Math.Min(100, value)); Invalidate(); } }

        public ThinProgress()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 8;
            BackColor = Theme.Panel;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Panel);
            var w = (int)(Width * _value / 100.0);
            if (w > 0)
                using (var b = new SolidBrush(Accent)) g.FillRectangle(b, 0, 0, w, Height);
        }
    }

    internal static class Ui
    {
        public static Label Label(string text, Font font, Color color, int x, int y, int width, int height = 0)
        {
            var l = new Label
            {
                Text = text,
                Font = font,
                ForeColor = color,
                BackColor = Color.Transparent,
                Location = new Point(x, y),
                AutoSize = false,
                Width = width
            };
            if (height > 0) l.Height = height;
            else
            {
                var size = TextRenderer.MeasureText(text, font, new Size(width, 0), TextFormatFlags.WordBreak);
                l.Height = size.Height + 4;
            }
            return l;
        }

        public static ChamferButton Button(string text, Color accent, bool filled, int x, int y, int width = 170, int height = 38)
        {
            return new ChamferButton { Text = text, Accent = accent, Filled = filled, Location = new Point(x, y), Size = new Size(width, height) };
        }

        public static RichTextBox Log(int x, int y, int width, int height)
        {
            return new RichTextBox
            {
                Location = new Point(x, y),
                Size = new Size(width, height),
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Panel,
                ForeColor = Theme.Text,
                Font = Theme.Mono,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                DetectUrls = false
            };
        }

        public static void Append(RichTextBox box, string text, Color color)
        {
            box.SelectionStart = box.TextLength;
            box.SelectionLength = 0;
            box.SelectionColor = color;
            box.AppendText(text + Environment.NewLine);
            box.SelectionColor = box.ForeColor;
            box.ScrollToCaret();
        }

        public static void Open(string target)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "ED-DECKLINK", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public static bool FileOrDir(string path)
        {
            return File.Exists(path) || Directory.Exists(path);
        }
    }
}
