using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Threading.Tasks;
using BarRaider.SdTools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// ReSharper disable StringLiteralTypo

namespace Elite.Buttons
{
    /// <summary>
    /// Boutons d'affichage du Rhino (SRV de minage), à icône dynamique.
    /// Types (kind) :
    ///   rigs  : foreuses déployées / rétractées (bit « cargo scoop » du Status.json en SRV)
    ///   cargo : soute du Rhino (tonnes / 72) et tonnes raffinées depuis la sortie
    ///   total : total raffiné (appui = remise à zéro)
    ///   drop  : distance et flèche vers le point de largage, dans n'importe quel SRV
    ///           (hors SRV : « NO SRV ») ; rigs, cargo et total restent réservés au Rhino (« NO RHINO »)
    /// Ces boutons sont des indicateurs : appuyer dessus ne fait rien.
    /// </summary>
    [PluginActionId("com.conandecklink.elite.rhino")]
    public class RhinoButton : EliteKeypadBase
    {
        protected class PluginSettings
        {
            public static PluginSettings CreateDefaultSettings()
            {
                return new PluginSettings { Kind = "rigs" };
            }

            [JsonProperty(PropertyName = "kind")]
            public string Kind { get; set; }
        }

        private static readonly Color Orange = Color.FromArgb(218, 91, 3);
        private static readonly Color Cyan = Color.FromArgb(3, 184, 218);
        private static readonly Color Green = Color.FromArgb(40, 205, 70);
        private static readonly Color Yellow = Color.FromArgb(240, 200, 40);
        private static readonly Color Red = Color.FromArgb(225, 30, 30);
        private static readonly Color Background = Color.FromArgb(10, 10, 10);

        private const int ImageSize = 144;
        private const int ForceResendTicks = 15;

        private PluginSettings settings;
        private string _lastKey = null;
        private int _ticksSinceSend = 0;

        public RhinoButton(SDConnection connection, InitialPayload payload) : base(connection, payload)
        {
            if (payload.Settings == null || payload.Settings.Count == 0)
            {
                settings = PluginSettings.CreateDefaultSettings();
                Connection.SetSettingsAsync(JObject.FromObject(settings)).Wait();
            }
            else
            {
                settings = payload.Settings.ToObject<PluginSettings>();
                if (string.IsNullOrWhiteSpace(settings.Kind)) settings.Kind = "rigs";
            }

            AsyncHelper.RunSync(HandleDisplay);
        }

        public override void KeyPressed(KeyPayload payload)
        {
            // Bouton « total » : remise à zéro du total raffiné. Les autres sont des indicateurs.
            if (settings.Kind == "total")
            {
                EliteData.RhinoRefined = 0;
                _lastKey = null;
                AsyncHelper.RunSync(HandleDisplay);
            }
        }

        public override async void OnTick()
        {
            base.OnTick();

            await HandleDisplay();
        }

        public override void ReceivedSettings(ReceivedSettingsPayload payload)
        {
            BarRaider.SdTools.Tools.AutoPopulateSettings(settings, payload.Settings);
            if (string.IsNullOrWhiteSpace(settings.Kind)) settings.Kind = "rigs";
            _lastKey = null;

            AsyncHelper.RunSync(HandleDisplay);
        }

        private static Color Scale(Color c, double k)
        {
            return Color.FromArgb((int) Math.Round(c.R * k), (int) Math.Round(c.G * k), (int) Math.Round(c.B * k));
        }

        // Texte centré, la plus grande police qui tient dans le cadre
        private static void DrawFitted(Graphics graphics, string text, Color color, float centerX, float centerY, float maxWidth, float maxHeight, float startSize, float minSize)
        {
            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisWord, FormatFlags = StringFormatFlags.NoWrap })
            {
                var size = startSize;

                while (true)
                {
                    using (var font = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        var measured = graphics.MeasureString(text, font, new SizeF(1000f, 1000f), format);

                        if (size <= minSize || (measured.Width <= maxWidth && measured.Height <= maxHeight))
                        {
                            KeyFrame.DrawText(graphics, text, font, color, new RectangleF(centerX - maxWidth / 2f, centerY - maxHeight / 2f, maxWidth, maxHeight), format);
                            return;
                        }
                    }

                    size -= 1f;
                }
            }
        }

        private static Color LevelColor(double level)
        {
            if (level >= 0.95) return Red;
            if (level >= 0.75) return Yellow;
            return Green;
        }

        private Bitmap Render(string label, string value, string sub, Color accent, double bar, string total = null, double? arrow = null)
        {
            var bitmap = new Bitmap(ImageSize, ImageSize);
            var u = ImageSize / 120f;
            var middle = ImageSize / 2f;

            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                graphics.Clear(Background);

                using (var framePen = new Pen(Scale(accent, 0.5), 2f * u))
                using (var topBrush = new SolidBrush(Scale(accent, 0.45)))
                {
                    KeyFrame.Draw(graphics, u, accent);
                    graphics.FillRectangle(topBrush, 17f * u, 14f * u, 86f * u, 2f * u);
                }

                if (arrow != null)
                {
                    // Disposition « drop » : DROP / flèche vers le point de largage (relative au cap : vers le haut = droit devant) / distance
                    DrawFitted(graphics, label, Scale(accent, 0.9), middle, 20f * u, 108f * u, 20f * u, 26f * u, 9f * u);

                    var state = graphics.Save();
                    graphics.TranslateTransform(middle, 49f * u);
                    graphics.RotateTransform((float) arrow.Value);

                    var r = 21f * u;
                    var pts = new[]
                    {
                        new PointF(0, -r), new PointF(r * 0.72f, r * 0.75f), new PointF(0, r * 0.35f), new PointF(-r * 0.72f, r * 0.75f)
                    };

                    using (var brush = new SolidBrush(accent)) graphics.FillPolygon(brush, pts);
                    graphics.Restore(state);

                    DrawFitted(graphics, value, accent, middle, 97f * u, 110f * u, 36f * u, 56f * u, 12f * u);
                    return bitmap;
                }

                if (total != null)
                {
                    // Disposition minage : RIG / x/12t / TOT / total
                    DrawFitted(graphics, label, Scale(accent, 0.9), middle, 24f * u, 108f * u, 24f * u, 34f * u, 9f * u);
                    DrawFitted(graphics, value, accent, middle, 50f * u, 108f * u, 30f * u, 44f * u, 12f * u);
                    DrawFitted(graphics, "QUALITY", Scale(accent, 0.9), middle, 76f * u, 108f * u, 22f * u, 34f * u, 9f * u);
                    DrawFitted(graphics, total, accent, middle, 100f * u, 108f * u, 30f * u, 48f * u, 12f * u);
                    return bitmap;
                }

                DrawFitted(graphics, label, Scale(accent, 0.9), middle, 25f * u, 108f * u, 26f * u, 32f * u, 9f * u);
                DrawFitted(graphics, value, accent, middle, 66f * u, 108f * u, 56f * u, 64f * u, 12f * u);

                if (bar >= 0)
                {
                    var x = 17f * u;
                    var w = 86f * u;
                    var y = 82f * u;
                    var h = 7f * u;

                    using (var back = new SolidBrush(Scale(accent, 0.25)))
                    using (var fill = new SolidBrush(accent))
                    {
                        graphics.FillRectangle(back, x, y, w, h);
                        graphics.FillRectangle(fill, x, y, (float) (w * Math.Max(0, Math.Min(1, bar))), h);
                    }
                }

                if (!string.IsNullOrEmpty(sub))
                {
                    DrawFitted(graphics, sub, Scale(accent, 0.85), middle, 100f * u, 100f * u, 16f * u, 13f * u, 8f * u);
                }
            }

            return bitmap;
        }

        private async Task HandleDisplay()
        {
            try
            {
                var s = EliteData.StatusData;
                string label, value, sub = "";
                Color accent;
                double bar = -1;
                string total = null;
                double? arrow = null;

                if (settings.Kind == "total")
                {
                    label = "TOTAL";
                    value = EliteData.RhinoRefined + " t";
                    accent = EliteData.RhinoRefined >= 1 ? Green : Orange;
                }
                else if (settings.Kind == "drop" && !s.InSRV)
                {
                    label = "DROP";
                    value = "-";
                    sub = "NO SRV";
                    accent = Scale(Orange, 0.6);
                }
                else if (settings.Kind != "drop" && !s.InRhino)
                {
                    label = settings.Kind == "cargo" ? "CARGO" : settings.Kind == "total" ? "TOTAL" : settings.Kind == "drop" ? "DROP" : "EFFICIENCY";
                    value = "-";
                    sub = "NO RHINO";
                    accent = Scale(Orange, 0.6);
                }
                else if (settings.Kind == "drop")
                {
                    label = "DROP";

                    double dist, bearing;

                    if (EliteData.TryGetDrop(out dist, out bearing))
                    {
                        value = dist < 1000 ? Math.Round(dist).ToString("0") + " m" : (dist / 1000.0).ToString("0.0") + " km";
                        // Flèche relative au cap du SRV : 0° = droit devant, 90° = à droite.
                        // (avant : relèvement géographique, 0° = nord, faux dès que le Rhino ne regarde pas au nord)
                        var relative = (bearing - s.Heading + 360.0) % 360.0;
                        arrow = Math.Round(relative / 5.0) * 5.0;
                        accent = Cyan;
                    }
                    else
                    {
                        value = "-";
                        sub = "NO DROP";
                        accent = Orange;
                    }
                }
                else if (settings.Kind == "cargo")
                {
                    var cargo = s.Cargo;
                    var level = Math.Max(0, Math.Min(1, cargo / EliteData.RhinoCargoCapacity));

                    label = "CARGO";
                    value = Math.Round(cargo).ToString("0") + "/" + EliteData.RhinoCargoCapacity + " t";
                    bar = level;
                    accent = LevelColor(level);
                }
                else
                {
                    // Vert dès qu'une tonne a été raffinée ; les compteurs repartent à la sortie du Rhino suivante
                    label = "EFFICIENCY";
                    sub = "";

                    // Efficacité de la session = moyenne des rafales terminées / 12 t (la rafale en cours compte quand elle est finie)
                    var burstDone = EliteData.RhinoBurst >= 12 || (DateTime.UtcNow - EliteData.RhinoLastRefinedUtc).TotalSeconds > 4;
                    var countCurrent = burstDone && EliteData.RhinoBurst > 0 && !EliteData.CurrentBurstTruncated;
                    var sum = EliteData.RhinoBurstSum + (countCurrent ? EliteData.RhinoBurst : 0);
                    var count = EliteData.RhinoBurstCount + (countCurrent ? 1 : 0);

                    if (count == 0)
                    {
                        value = "-";
                        accent = EliteData.RhinoBurst > 0 ? Green : Orange;
                    }
                    else
                    {
                        var quality = Math.Min(100, (int) Math.Round(sum * 100.0 / (count * 12.0)));

                        value = quality + "%";
                        accent = quality >= 90 ? Green : quality >= 80 ? Yellow : quality >= 70 ? Orange : Red;
                    }
                }

                var key = string.Join("|", label, value, sub, total ?? "", arrow.HasValue ? arrow.Value.ToString("0") : "", accent.ToArgb().ToString(), ((int) (bar * 100)).ToString());

                if (key == _lastKey && _ticksSinceSend < ForceResendTicks)
                {
                    _ticksSinceSend++;
                    return;
                }

                using (var bitmap = Render(label, value, sub, accent, bar, total, arrow))
                {
                    await Connection.SetImageAsync(BarRaider.SdTools.Tools.ImageToBase64(bitmap, true));
                }

                _lastKey = key;
                _ticksSinceSend = 0;
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.FATAL, "RhinoButton HandleDisplay " + ex);
            }
        }
    }
}
