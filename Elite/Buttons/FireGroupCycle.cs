using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Threading.Tasks;
using BarRaider.SdTools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// ReSharper disable StringLiteralTypo

namespace Elite.Buttons
{
    /// <summary>
    /// Bouton de changement de groupe de tir (suivant / précédent)
    /// avec affichage en direct de la lettre du groupe actif (A à H).
    /// </summary>
    [PluginActionId("com.conandecklink.elite.firegroupcycle")]
    public class FireGroupCycle : EliteKeypadBase
    {
        protected class PluginSettings
        {
            public static PluginSettings CreateDefaultSettings()
            {
                return new PluginSettings { Direction = "next" };
            }

            [JsonProperty(PropertyName = "direction")]
            public string Direction { get; set; }
        }

        private static readonly Color Orange = Color.FromArgb(218, 91, 3);
        private static readonly Color Red = Color.FromArgb(225, 30, 30);
        private static readonly Color Cyan = Color.FromArgb(3, 184, 218);
        private static readonly Color Background = Color.FromArgb(10, 10, 10);

        private const int ImageSize = 144;
        private const int GroupCount = 8;
        private const int ForceResendTicks = 15;

        private PluginSettings settings;
        private string _lastKey = null;
        private int _ticksSinceSend = 0;

        public FireGroupCycle(SDConnection connection, InitialPayload payload) : base(connection, payload)
        {
            if (payload.Settings == null || payload.Settings.Count == 0)
            {
                settings = PluginSettings.CreateDefaultSettings();
                Connection.SetSettingsAsync(JObject.FromObject(settings)).Wait();
            }
            else
            {
                settings = payload.Settings.ToObject<PluginSettings>();
                Normalize();
            }

            AsyncHelper.RunSync(HandleDisplay);
        }

        private void Normalize()
        {
            if (settings.Direction != "previous")
            {
                settings.Direction = "next";
            }
        }

        private static bool IsDisabled()
        {
            var s = EliteData.StatusData;

            if (s.OnFoot)
            {
                return true;
            }

            // En SRV les groupes de tir existent aussi (commandes "Buggy")
            if (s.InSRV)
            {
                return false;
            }

            return s.Docked || s.Landed || s.LandingGearDown || s.FsdJump;
        }

        // Munitions d'armes premium (synthèse "Ammo Premium") : en vol seulement en mode combat,
        // et toujours visibles une fois docké ou posé
        private static bool ShowAmmoPremium()
        {
            var s = EliteData.StatusData;
            if (s.OnFoot || s.InSRV || !Countermeasures.IsAmmoPremium()) return false;
            return s.Docked || s.Landed || !s.HudInAnalysisMode;
        }

        public override void KeyPressed(KeyPayload payload)
        {
            if (StreamDeckCommon.InputRunning || Program.Binding == null)
            {
                StreamDeckCommon.ForceStop = true;
                return;
            }

            StreamDeckCommon.ForceStop = false;

            if (!IsDisabled())
            {
                var inSrv = EliteData.StatusData.InSRV;

                if (settings.Direction == "previous")
                {
                    StreamDeckCommon.SendKeypress(inSrv
                        ? Program.Binding[BindingType.Srv].BuggyCycleFireGroupPrevious
                        : Program.Binding[BindingType.Ship].CycleFireGroupPrevious);
                }
                else
                {
                    StreamDeckCommon.SendKeypress(inSrv
                        ? Program.Binding[BindingType.Srv].BuggyCycleFireGroupNext
                        : Program.Binding[BindingType.Ship].CycleFireGroupNext);
                }
            }

            // Le groupe change dès que le jeu a réécrit Status.json : rafraichissement au prochain tick
            _lastKey = null;
        }

        public override async void OnTick()
        {
            base.OnTick();

            await HandleDisplay();
        }

        public override void ReceivedSettings(ReceivedSettingsPayload payload)
        {
            BarRaider.SdTools.Tools.AutoPopulateSettings(settings, payload.Settings);
            Normalize();
            _lastKey = null;

            AsyncHelper.RunSync(HandleDisplay);
        }

        private static Color Scale(Color c, double k)
        {
            return Color.FromArgb((int) Math.Round(c.R * k), (int) Math.Round(c.G * k), (int) Math.Round(c.B * k));
        }

        private static void DrawCentered(Graphics graphics, string text, Font font, Color color, float centerX, float centerY)
        {
            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                KeyFrame.DrawText(graphics, text, font, color, centerX, centerY, format);
            }
        }

        private Bitmap Render(int group, bool disabled)
        {
            var bitmap = new Bitmap(ImageSize, ImageSize);
            var u = ImageSize / 120f;
            var middle = ImageSize / 2f;

            // Hors vol (au sol, train sorti, saut...) : même icône, éteinte
            var docked = EliteData.StatusData.Docked || EliteData.StatusData.Landed;
            var premium = ShowAmmoPremium();
            var baseColor = premium ? Cyan : Orange;
            var accent = docked ? Red : disabled ? Scale(baseColor, 0.6) : baseColor;

            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                graphics.Clear(Background);

                // Cadre, trait du haut et trait du bas (charte des icônes Elite)
                using (var framePen = new Pen(Scale(accent, 0.5), 2f * u))
                using (var topBrush = new SolidBrush(Scale(accent, 0.45)))
                using (var bottomBrush = new SolidBrush(accent))
                {
                    KeyFrame.Draw(graphics, u, accent);
                    graphics.FillRectangle(topBrush, 17f * u, 14f * u, 86f * u, 2f * u);
                    graphics.FillRectangle(bottomBrush, 17f * u, 102f * u, 86f * u, 2.2f * u);
                }

                if (docked)
                {
                    if (premium)
                    {
                        using (var premiumFont = new Font("Segoe UI", 15f * u, FontStyle.Bold, GraphicsUnit.Pixel))
                        {
                            DrawCentered(graphics, "PREMIUM", premiumFont, Cyan, middle, 26f * u);
                        }
                    }

                    using (var dockedFont = new Font("Segoe UI", 24f * u, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        DrawCentered(graphics, (EliteData.StatusData.Docked ? "DOCKED" : "LANDED"), dockedFont, accent, middle, 58f * u);
                    }

                    return bitmap;
                }

                // Titre : sens du changement, ou PREMIUM quand les munitions d'armes le sont
                var label = premium ? "PREMIUM" : settings.Direction == "previous" ? "PREV GROUP" : "NEXT GROUP";

                using (var labelFont = new Font("Segoe UI", 15f * u, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    DrawCentered(graphics, label, labelFont, accent, middle, 26f * u);
                }

                // Lettre du groupe actif, en grand
                var letter = group >= 0 && group < 26 ? ((char) ('A' + group)).ToString() : "-";

                using (var letterFont = new Font("Segoe UI", 46f * u, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    DrawCentered(graphics, letter, letterFont, accent, middle, 57f * u);
                }

                // 8 repères : le groupe actif est plein, les autres sont éteints
                var dot = 8f * u;
                var gap = 2.5f * u;
                var total = GroupCount * dot + (GroupCount - 1) * gap;
                var left = middle - total / 2f;
                var top = 86f * u;

                using (var on = new SolidBrush(accent))
                using (var off = new SolidBrush(Scale(accent, 0.22)))
                {
                    for (var i = 0; i < GroupCount; i++)
                    {
                        graphics.FillRectangle(i == group ? on : off, left + i * (dot + gap), top, dot, 7f * u);
                    }
                }
            }

            return bitmap;
        }

        private async Task HandleDisplay()
        {
            try
            {
                var group = EliteData.StatusData.Firegroup;
                var disabled = IsDisabled();

                var key = string.Join("|", settings.Direction, group.ToString(CultureInfo.InvariantCulture), disabled ? "1" : "0", EliteData.StatusData.Docked ? "D" : EliteData.StatusData.Landed ? "L" : "", ShowAmmoPremium() ? "P" : "");

                if (key == _lastKey && _ticksSinceSend < ForceResendTicks)
                {
                    _ticksSinceSend++;
                    return;
                }

                using (var bitmap = Render(group, disabled))
                {
                    await Connection.SetImageAsync(BarRaider.SdTools.Tools.ImageToBase64(bitmap, true));
                }

                _lastKey = key;
                _ticksSinceSend = 0;
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.FATAL, "FireGroupCycle HandleDisplay " + ex);
            }
        }
    }
}
