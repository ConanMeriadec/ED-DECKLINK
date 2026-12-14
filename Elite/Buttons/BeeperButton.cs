using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Threading.Tasks;
using BarRaider.SdTools;
using BarRaider.SdTools.Events;
using BarRaider.SdTools.Wrappers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// ReSharper disable StringLiteralTypo

namespace Elite.Buttons
{
    /// <summary>
    /// Dessin commun des touches BEEPER : cadre et traits comme les autres touches dessinées par le plugin,
    /// symbole du Beeper (Images\Beeper\Beeper_glyph.png) recoloré selon l'état.
    /// </summary>
    public static class BeeperDraw
    {
        public static readonly Color Orange = Color.FromArgb(218, 91, 3);
        public static readonly Color Cyan = Color.FromArgb(3, 184, 218);
        public static readonly Color Green = Color.FromArgb(40, 205, 70);
        public static readonly Color Red = Color.FromArgb(225, 30, 30);

        private static readonly Color Background = Color.FromArgb(10, 10, 10);

        public const int ImageSize = 144;

        private static Bitmap _glyph;
        private static bool _glyphTried;
        private static readonly object GlyphLock = new object();

        private static Bitmap Glyph
        {
            get
            {
                lock (GlyphLock)
                {
                    if (!_glyphTried)
                    {
                        _glyphTried = true;
                        try
                        {
                            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Images", "Beeper", "Beeper_glyph.png");
                            if (File.Exists(path))
                            {
                                using (var img = Image.FromFile(path)) _glyph = new Bitmap(img);
                            }
                            else
                            {
                                Logger.Instance.LogMessage(TracingLevel.WARN, "Beeper : symbole introuvable " + path);
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.Instance.LogMessage(TracingLevel.WARN, "Beeper : symbole illisible : " + ex.Message);
                        }
                    }

                    return _glyph;
                }
            }
        }

        public static Color Scale(Color c, double k)
        {
            return Color.FromArgb((int) Math.Round(c.R * k), (int) Math.Round(c.G * k), (int) Math.Round(c.B * k));
        }

        // Cœur du trait à 95 % de la couleur de la touche, comme les icônes PNG
        private static Color Core(Color accent)
        {
            return Color.FromArgb(
                (int) Math.Round(Background.R + (accent.R - Background.R) * 0.95),
                (int) Math.Round(Background.G + (accent.G - Background.G) * 0.95),
                (int) Math.Round(Background.B + (accent.B - Background.B) * 0.95));
        }

        // Texte sur une ou deux lignes, avec la plus grande police qui tient dans le cadre (comme Docking Request)
        public static void DrawFitted(Graphics graphics, string text, Color color, float centerX, float centerY, float maxWidth, float maxHeight, float startSize, float minSize)
        {
            if (string.IsNullOrEmpty(text)) return;

            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisWord })
            {
                var size = startSize;

                while (true)
                {
                    using (var font = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        var measured = graphics.MeasureString(text, font, new SizeF(maxWidth, 1000f), format);

                        if (size <= minSize || measured.Height <= maxHeight)
                        {
                            KeyFrame.DrawText(graphics, text, font, color, new RectangleF(centerX - maxWidth / 2f, centerY - maxHeight / 2f, maxWidth, maxHeight), format);
                            return;
                        }
                    }

                    size -= 1f;
                }
            }
        }

        private static void DrawGlyph(Graphics graphics, Color accent, float u, float centerY, float height)
        {
            var glyph = Glyph;
            if (glyph == null) return;

            var h = height * u;
            var w = h * glyph.Width / glyph.Height;
            var dest = Rectangle.Round(new RectangleF(ImageSize / 2f - w / 2f, centerY * u - h / 2f, w, h));
            var core = Core(accent);

            // Masque blanc + transparence -> couleur de la touche, transparence conservée
            var matrix = new ColorMatrix(new[]
            {
                new float[] { 0, 0, 0, 0, 0 },
                new float[] { 0, 0, 0, 0, 0 },
                new float[] { 0, 0, 0, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 },
                new[] { core.R / 255f, core.G / 255f, core.B / 255f, 0, 1 }
            });

            using (var attributes = new ImageAttributes())
            {
                attributes.SetColorMatrix(matrix);
                var oldMode = graphics.InterpolationMode;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(glyph, dest, 0, 0, glyph.Width, glyph.Height, GraphicsUnit.Pixel, attributes);
                graphics.InterpolationMode = oldMode;
            }
        }

        /// <summary>
        /// withGlyph : symbole en haut et "center" en dessous (touche BEEPER) ;
        /// sinon "top" en petit et "center" en grand (sélecteur de son, volume).
        /// </summary>
        public static Bitmap Render(Color accent, string top, string center, bool withGlyph)
        {
            var bitmap = new Bitmap(ImageSize, ImageSize);
            var u = ImageSize / 120f;
            var middle = ImageSize / 2f;

            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                using (var topBrush = new SolidBrush(Scale(accent, 0.45)))
                using (var bottomBrush = new SolidBrush(accent))
                {
                    KeyFrame.Draw(graphics, u, accent);
                    graphics.FillRectangle(topBrush, 17f * u, 14f * u, 86f * u, 2f * u);
                    graphics.FillRectangle(bottomBrush, 17f * u, 102f * u, 86f * u, 2.2f * u);
                }

                if (withGlyph)
                {
                    DrawGlyph(graphics, accent, u, 41f, 40f);
                    DrawFitted(graphics, center, accent, middle, 82f * u, 104f * u, 26f * u, 22f * u, 10f * u);
                }
                else
                {
                    DrawFitted(graphics, top, accent, middle, 34f * u, 104f * u, 26f * u, 20f * u, 10f * u);
                    DrawFitted(graphics, center, accent, middle, 66f * u, 108f * u, 40f * u, 30f * u, 11f * u);
                }
            }

            return bitmap;
        }
    }

    /// <summary>
    /// Touche BEEPER : appui = allumé / éteint (activé par défaut, réglage enregistré),
    /// ou ouverture de la scène "Elite Beeper" (réglage "Press" = open), avec le même affichage.
    /// Orange OFF, vert CLEAR (personne), rouge x CMDR (joueurs inconnus), cyan nom de l'ami ou x FRIENDS (amis seulement).
    /// </summary>
    [PluginActionId("com.conandecklink.elite.beeper")]
    public class BeeperButton : EliteKeypadBase
    {
        // Ouverture de la scène Beeper au RELÂCHEMENT : sinon le relâchement tombe sur la touche placée au même endroit
        // dans la scène Beeper, et StreamDock déclenche cette touche.
        public override void KeyReleased(KeyPayload payload)
        {
            if (!OpensScene) return;

            Connection.SwitchProfileAsync(Profile.GetBeeperProfileName(Connection.DeviceInfo().Type));
        }

        protected class PluginSettings
        {
            // "toggle" : allume / éteint le Beeper ; "open" : ouvre la scène Elite Beeper
            [JsonProperty(PropertyName = "mode")] public string Mode { get; set; } = "toggle";

            [JsonProperty(PropertyName = "useGameFriends")] public bool UseGameFriends { get; set; } = true;
            [JsonProperty(PropertyName = "gameFriendsInfo")] public string GameFriendsInfo { get; set; } = "";
        }

        public const string BeeperSceneName = "Elite Beeper";

        private const int ForceResendTicks = 15;

        private PluginSettings settings;
        private string _lastKey;
        private int _ticksSinceSend;

        public BeeperButton(SDConnection connection, InitialPayload payload) : base(connection, payload)
        {
            var mode = payload.Settings?.Value<string>("mode");
            settings = FromConfig(mode);
            Connection.SetSettingsAsync(JObject.FromObject(settings)).Wait();

            Connection.OnPropertyInspectorDidAppear += OnPropertyInspectorDidAppear;

            AsyncHelper.RunSync(HandleDisplay);
        }

        public override void Dispose()
        {
            Connection.OnPropertyInspectorDidAppear -= OnPropertyInspectorDidAppear;
            base.Dispose();
        }

        private bool OpensScene => string.Equals(settings.Mode, "open", StringComparison.OrdinalIgnoreCase);

        private static PluginSettings FromConfig(string mode)
        {
            return new PluginSettings
            {
                Mode = string.IsNullOrWhiteSpace(mode) ? "toggle" : mode,
                UseGameFriends = Beeper.GetConfigCopy().UseGameFriends,
                GameFriendsInfo = Beeper.GameFriendsReport()
            };
        }

        // À l'ouverture des réglages : liste des amis du jeu et des liens appris à jour
        private void OnPropertyInspectorDidAppear(object sender, SDEventReceivedEventArgs<PropertyInspectorDidAppear> e)
        {
            try
            {
                settings = FromConfig(settings.Mode);
                Connection.SetSettingsAsync(JObject.FromObject(settings));
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.ERROR, "BeeperButton PI " + ex.Message);
            }
        }

        public override void KeyPressed(KeyPayload payload)
        {
            // Touche de la scène Main : ouvre la scène Elite Beeper au relâchement (voir KeyReleased)
            if (OpensScene) return;

            Beeper.Toggle();
            _lastKey = null;
            AsyncHelper.RunSync(HandleDisplay);
        }

        public override async void OnTick()
        {
            base.OnTick();

            await HandleDisplay();
        }

        public override void ReceivedSettings(ReceivedSettingsPayload payload)
        {
            BarRaider.SdTools.Tools.AutoPopulateSettings(settings, payload.Settings);
            Beeper.SetUseGameFriends(settings.UseGameFriends);

            _lastKey = null;
            AsyncHelper.RunSync(HandleDisplay);
        }

        private static void CurrentState(out Color accent, out string text)
        {
            if (!Beeper.Enabled)
            {
                accent = BeeperDraw.Orange;
                text = "OFF";
                return;
            }

            if (!Beeper.HistoryAvailable)
            {
                accent = BeeperDraw.Red;
                text = "NO DATA";
                return;
            }

            Beeper.GetCounts(out var hostiles, out var friends, out var friendName);

            if (hostiles > 0)
            {
                accent = BeeperDraw.Red;
                text = hostiles + " CMDR";
            }
            else if (friends > 0)
            {
                accent = BeeperDraw.Cyan;
                text = friends == 1 ? friendName : friends + " FRIENDS";
            }
            else
            {
                accent = BeeperDraw.Green;
                text = "CLEAR";
            }
        }

        private async Task HandleDisplay()
        {
            try
            {
                CurrentState(out var accent, out var text);

                var key = accent.ToArgb() + "|" + text;

                if (key == _lastKey && _ticksSinceSend < ForceResendTicks)
                {
                    _ticksSinceSend++;
                    return;
                }

                using (var bitmap = BeeperDraw.Render(accent, "", text, true))
                {
                    await Connection.SetImageAsync(BarRaider.SdTools.Tools.ImageToBase64(bitmap, true));
                }

                _lastKey = key;
                _ticksSinceSend = 0;
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.FATAL, "BeeperButton HandleDisplay " + ex);
            }
        }
    }
}
