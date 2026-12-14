using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using BarRaider.SdTools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// ReSharper disable StringLiteralTypo

namespace Elite.Buttons
{
    /// <summary>
    /// Demande d'appontage : pas de touche dans Elite, ce bouton rejoue la manipulation du panneau de gauche
    /// (onglet Contacts, station, "Demande d'appontage"). Séquence réglable.
    /// </summary>
    [PluginActionId("com.conandecklink.elite.dockreq")]
    public class DockingRequest : EliteKeypadBase
    {
        protected class PluginSettings
        {
            public const string DefaultSequence = "UIFocus+UI_Left; wait 120; CycleNextPanel; wait 120; CycleNextPanel; wait 120; UI_Left; wait 120; UI_Right; wait 120; UI_Select; wait 120; CyclePreviousPanel; wait 120; CyclePreviousPanel; wait 120; UIFocus";

            public static PluginSettings CreateDefaultSettings()
            {
                return new PluginSettings { Sequence = DefaultSequence };
            }

            [JsonProperty(PropertyName = "sequence")]
            public string Sequence { get; set; }
        }

        private static readonly Color Orange = Color.FromArgb(218, 91, 3);
        private static readonly Color Cyan = Color.FromArgb(3, 184, 218);
        private static readonly Color Green = Color.FromArgb(40, 205, 70);
        private static readonly Color Red = Color.FromArgb(225, 30, 30);
        private static readonly Color Background = Color.FromArgb(10, 10, 10);

        private const int ImageSize = 144;
        private const int ForceResendTicks = 15;
        private const int MaxStepWait = 5000;

        private static volatile bool _running;


        private PluginSettings settings;
        private string _lastKey = null;
        private int _ticksSinceSend = 0;

        public DockingRequest(SDConnection connection, InitialPayload payload) : base(connection, payload)
        {
            if (payload.Settings == null || payload.Settings.Count == 0)
            {
                settings = PluginSettings.CreateDefaultSettings();
                Connection.SetSettingsAsync(JObject.FromObject(settings)).Wait();
            }
            else
            {
                settings = payload.Settings.ToObject<PluginSettings>();
                if (string.IsNullOrWhiteSpace(settings.Sequence)) settings.Sequence = PluginSettings.DefaultSequence;
            }

            AsyncHelper.RunSync(HandleDisplay);
        }

        private static bool IsReady()
        {
            var s = EliteData.StatusData;

            return EliteData.NearStation && !s.Supercruise && !s.Docked && !s.Landed && !s.FsdJump && !s.InSRV && !s.OnFoot;
        }

        public override void KeyPressed(KeyPayload payload)
        {
            if (Program.Binding == null || _running || StreamDeckCommon.InputRunning)
            {
                return;
            }

            // Sécurité : seulement en supercroisière et avec une cible sélectionnée
            if (!IsReady())
            {
                AsyncHelper.RunSync(() => Connection.ShowAlert());
                return;
            }

            var sequence = settings.Sequence;

            // Toutes les commandes de la séquence doivent avoir une touche clavier dans Elite
            var problem = CheckSequence(sequence);

            if (problem != null)
            {
                Logger.Instance.LogMessage(TracingLevel.WARN, "DockingRequest : " + problem);
                AsyncHelper.RunSync(() => Connection.ShowAlert());
                return;
            }

            _running = true;

            Task.Run(() =>
            {
                try
                {
                    Run(sequence);
                }
                catch (Exception ex)
                {
                    Logger.Instance.LogMessage(TracingLevel.FATAL, "DockingRequest " + ex);
                }
                finally
                {
                    _running = false;
                }
            });
        }

        private static StandardBindingInfo GetInfo(UserBindings bindings, string name)
        {
            return typeof(UserBindings).GetProperty(name)?.GetValue(bindings) as StandardBindingInfo;
        }

        private static string CheckSequence(string sequence)
        {
            var bindings = Program.Binding[BindingType.Ship];

            foreach (var raw in (sequence ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || parts[0].Equals("wait", StringComparison.OrdinalIgnoreCase)) continue;

                foreach (var name in parts[0].Split('+'))
                {
                    if (typeof(UserBindings).GetProperty(name) == null) return "commande inconnue : " + name;

                    var info = GetInfo(bindings, name);
                    if (info == null || string.IsNullOrEmpty(CommandTools.BuildInputText(info)))
                    {
                        return "aucune touche clavier n'est assignée à " + name + " dans les commandes Elite";
                    }
                }
            }

            return null;
        }

        private static bool Run(string sequence)
        {
            var bindings = Program.Binding[BindingType.Ship];

            foreach (var raw in (sequence ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;

                // On s'arrête si le joueur est parti en supercroisière ou s'est posé
                if (EliteData.StatusData.Supercruise || EliteData.StatusData.Docked || EliteData.StatusData.Landed) return false;

                if (parts[0].Equals("wait", StringComparison.OrdinalIgnoreCase))
                {
                    if (parts.Length > 1 && int.TryParse(parts[1], out var ms))
                    {
                        Thread.Sleep(Math.Max(0, Math.Min(MaxStepWait, ms)));
                    }
                    continue;
                }

                // Combinaison "A+B" : on maintient A, on appuie sur B, on relâche A (ex. UIFocus+UI_Left)
                var chord = parts[0].Split('+');

                if (chord.Length == 2)
                {
                    var hold = GetInfo(bindings, chord[0]);
                    var press = GetInfo(bindings, chord[1]);

                    if (hold == null || press == null)
                    {
                        Logger.Instance.LogMessage(TracingLevel.WARN, "DockingRequest : commande inconnue " + parts[0]);
                        continue;
                    }

                    StreamDeckCommon.SendKeypressDown(hold);
                    Thread.Sleep(50);
                    StreamDeckCommon.SendKeypress(press);
                    Thread.Sleep(50);
                    StreamDeckCommon.SendKeypressUp(hold);
                    Thread.Sleep(40);
                    continue;
                }

                var info = GetInfo(bindings, parts[0]);

                if (info == null)
                {
                    Logger.Instance.LogMessage(TracingLevel.WARN, "DockingRequest : commande inconnue " + parts[0]);
                    continue;
                }

                var repeat = 1;
                if (parts.Length > 1 && int.TryParse(parts[1], out var n)) repeat = Math.Max(1, Math.Min(20, n));

                for (var i = 0; i < repeat; i++)
                {
                    StreamDeckCommon.SendKeypress(info);
                    Thread.Sleep(40);
                }
            }

            return true;
        }

        public override async void OnTick()
        {
            base.OnTick();

            await HandleDisplay();
        }

        public override void ReceivedSettings(ReceivedSettingsPayload payload)
        {
            BarRaider.SdTools.Tools.AutoPopulateSettings(settings, payload.Settings);
            if (string.IsNullOrWhiteSpace(settings.Sequence)) settings.Sequence = PluginSettings.DefaultSequence;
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
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                KeyFrame.DrawText(graphics, text, font, color, new RectangleF(centerX - 56f, centerY - 14f, 112f, 28f), format);
            }
        }

        // Texte sur une ou deux lignes, avec la plus grande police qui tient dans le cadre
        private static void DrawFitted(Graphics graphics, string text, Color color, float centerX, float centerY, float maxWidth, float maxHeight, float startSize, float minSize)
        {
            using (var brush = new SolidBrush(color))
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

        private long _lastDenied = EliteData.DockingDeniedTicks;

        // Clignote 3 fois en rouge avec DENIED quand l'appontage est refusé
        private async Task FlashDenied(string destination)
        {
            for (var i = 0; i < 3; i++)
            {
                using (var red = Render(true, false, "", destination, Red, "DENIED"))
                {
                    await Connection.SetImageAsync(BarRaider.SdTools.Tools.ImageToBase64(red, true));
                }

                await Task.Delay(280);

                using (var dark = Render(true, false, "", destination, Scale(Red, 0.12), "DENIED"))
                {
                    await Connection.SetImageAsync(BarRaider.SdTools.Tools.ImageToBase64(dark, true));
                }

                await Task.Delay(220);
            }
        }

        private Bitmap Render(bool ready, bool running, string state, string destination, Color? forced = null, string forcedText = null)
        {
            var bitmap = new Bitmap(ImageSize, ImageSize);
            var u = ImageSize / 120f;
            var middle = ImageSize / 2f;
            var docked = EliteData.StatusData.Docked || EliteData.StatusData.Landed;

            // Inactive : pas de station à proximité ou demande impossible (supercroisière, saut, SRV, à pied)
            var inactive = !docked && !ready && !running && string.IsNullOrEmpty(state);

            var accent = forced ?? (docked || inactive ? Red : state == "OK" ? Green : running || !string.IsNullOrEmpty(state) ? Cyan : Orange);

            // Texte central : SEND pendant la séquence et en attente de réponse, GRANTED une fois autorisé
            var centerText = forcedText ?? (running || state == "REQ" ? "SEND" : state == "OK" ? "GRANTED" : !string.IsNullOrEmpty(state) ? state : "REQUEST");

            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                graphics.Clear(Background);

                using (var framePen = new Pen(Scale(accent, 0.5), 2f * u))
                using (var topBrush = new SolidBrush(Scale(accent, 0.45)))
                using (var bottomBrush = new SolidBrush(accent))
                {
                    KeyFrame.Draw(graphics, u, accent);
                    graphics.FillRectangle(topBrush, 17f * u, 14f * u, 86f * u, 2f * u);
                    graphics.FillRectangle(bottomBrush, 17f * u, 102f * u, 86f * u, 2.2f * u);
                }

                using (var labelFont = new Font("Segoe UI", 15f * u, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var bigFont = new Font("Segoe UI", 30f * u, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var smallFont = new Font("Segoe UI", 13f * u, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    // Nom du système en haut ; le bas est laissé libre pour le texte ajouté par l'utilisateur
                    if (docked && forced == null)
                    {
                        DrawFitted(graphics, (EliteData.StatusData.Docked ? "DOCKED" : "LANDED"), accent, middle, 58f * u, 108f * u, 36f * u, 26f * u, 12f * u);
                    }
                    else if (inactive && forced == null)
                    {
                        // Même présentation et même luminosité que DOCKED / LANDED
                        DrawFitted(graphics, "DEACTIVATED", accent, middle, 58f * u, 108f * u, 36f * u, 26f * u, 12f * u);
                    }
                    else
                    {
                        DrawFitted(graphics, string.IsNullOrEmpty(destination) ? "NO STATION" : destination, accent, middle, 34f * u, 108f * u, 32f * u, 24f * u, 11f * u);
                        DrawFitted(graphics, centerText, accent, middle, 66f * u, 108f * u, 44f * u, 30f * u, 12f * u);
                    }
                }
            }

            return bitmap;
        }

        private async Task HandleDisplay()
        {
            try
            {
                var ready = IsReady();
                var destination = EliteData.NearStation ? EliteData.NearStationName ?? "" : "";
                var state = EliteData.DockingState ?? "";

                if (_lastDenied != EliteData.DockingDeniedTicks)
                {
                    _lastDenied = EliteData.DockingDeniedTicks;
                    await FlashDenied(destination);
                    _lastKey = null;
                }

                var key = string.Join("|", ready ? "1" : "0", _running ? "1" : "0", state, EliteData.StatusData.Docked ? "D" : EliteData.StatusData.Landed ? "L" : "", destination);

                if (key == _lastKey && _ticksSinceSend < ForceResendTicks)
                {
                    _ticksSinceSend++;
                    return;
                }

                using (var bitmap = Render(ready, _running, state, destination))
                {
                    await Connection.SetImageAsync(BarRaider.SdTools.Tools.ImageToBase64(bitmap, true));
                }

                _lastKey = key;
                _ticksSinceSend = 0;
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.FATAL, "DockingRequest HandleDisplay " + ex);
            }
        }
    }
}
