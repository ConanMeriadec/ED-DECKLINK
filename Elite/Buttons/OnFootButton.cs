using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using BarRaider.SdTools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// ReSharper disable StringLiteralTypo

namespace Elite.Buttons
{
    /// <summary>
    /// Boutons "à pied" à icône dynamique : l'icône de base (orange, charte Elite) est recolorée selon l'état.
    /// Types (kind) : health, shield, battery, holster, tool, grenade.
    /// </summary>
    [PluginActionId("com.conandecklink.elite.onfoot")]
    public class OnFootButton : EliteKeypadBase
    {
        protected class PluginSettings
        {
            public static PluginSettings CreateDefaultSettings()
            {
                return new PluginSettings { Kind = "health" };
            }

            [JsonProperty(PropertyName = "kind")]
            public string Kind { get; set; }

            // Durée (ms) pendant laquelle la touche de l'Insight hub reste enfoncée (kind = options)
            [JsonProperty(PropertyName = "holdMs")]
            public int HoldMs { get; set; }
        }

        private static readonly Color Orange = Color.FromArgb(218, 91, 3);
        private static readonly Color Cyan = Color.FromArgb(3, 184, 218);
        private static readonly Color Red = Color.FromArgb(225, 30, 30);
        private static readonly Color Green = Color.FromArgb(60, 200, 80);
        private static readonly Color Purple = Color.FromArgb(160, 70, 230);
        private static readonly Color Background = Color.FromArgb(10, 10, 10);

        private const int ForceResendTicks = 15;
        private const int MedkitsForGreen = 2;   // nombre de medipacks à partir duquel l'icône est verte
        private static readonly Dictionary<string, Bitmap> Cache = new Dictionary<string, Bitmap>();

        private PluginSettings settings;
        private string _lastKey = null;
        private int _count = -1;   // batterie : nombre de cellules d'énergie en stock, -1 = inconnu
        private int _cells = -1;   // batterie : nombre de segments allumés (0 à 3), -1 = pas concerné
        private int _ticksSinceSend = 0;

        public OnFootButton(SDConnection connection, InitialPayload payload) : base(connection, payload)
        {
            if (payload.Settings == null || payload.Settings.Count == 0)
            {
                settings = PluginSettings.CreateDefaultSettings();
                Connection.SetSettingsAsync(JObject.FromObject(settings)).Wait();
            }
            else
            {
                settings = payload.Settings.ToObject<PluginSettings>();
            }

            AsyncHelper.RunSync(HandleDisplay);
        }

        // ---------- Classification de ce que le joueur a en main (Status.json : SelectedWeapon) ----------

        private static bool IsHolstered(string w)
        {
            if (string.IsNullOrWhiteSpace(w)) return true;
            w = w.ToLowerInvariant();
            return w.Contains("fist") || w.Contains("none") || w.Contains("unarmed");
        }

        private static bool IsGrenade(string w)
        {
            return !string.IsNullOrEmpty(w) && w.ToLowerInvariant().Contains("grenade");
        }

        private static string GrenadeKind(string w)
        {
            w = (w ?? "").ToLowerInvariant();
            if (w.Contains("emp") || w.Contains("disrupt")) return "emp";
            if (w.Contains("shield") || w.Contains("project")) return "shield";
            return "frag";
        }

        // Noms renvoyés par le jeu (Status.json) : $humanoid_rechargetool_name; $humanoid_companalyser_name;
        // $humanoid_repairtool_name; $humanoid_sampletool_name;
        // renvoie energylink / analyser / arc / sampler / generic, ou null si ce n'est pas un outil
        private static string ToolKind(string w)
        {
            if (IsHolstered(w) || IsGrenade(w)) return null;
            w = w.ToLowerInvariant();

            // Les armes ont un nom de la forme $wpn_... (ex. $wpn_m_assaultrifle_kinetic_fauto_name;)
            if (w.StartsWith("$wpn_")) return null;

            if (w.Contains("rechargetool") || w.Contains("energylink") || w.Contains("recharge")) return "energylink";
            if (w.Contains("companalyser") || w.Contains("analys") || w.Contains("scanner")) return "analyser";
            if (w.Contains("repairtool") || w.Contains("repair") || w.Contains("cutter") || w.Contains("arc")) return "arc";
            if (w.Contains("sampletool") || w.Contains("sample") || w.Contains("genetic")) return "sampler";
            if (w.Contains("tool")) return "generic";

            return null;
        }

        // Niveau d'autorité : le jeu ne le publie pas directement, on s'appuie sur l'état légal (Status.json : LegalState)
        private static bool IsWanted(string legal)
        {
            return !string.IsNullOrWhiteSpace(legal) && !string.Equals(legal, "Clean", StringComparison.OrdinalIgnoreCase);
        }

        // ---------- Touche ----------

        public override void KeyPressed(KeyPayload payload)
        {
            if (!EliteData.StatusData.OnFoot) return;

            switch (settings.Kind)
            {
                case "health":
                    EliteKeys.SendKeypress("HumanoidHealthPack");
                    break;
                case "shield":
                    EliteKeys.SendKeypress("HumanoidToggleShieldsButton");
                    break;
                case "battery":
                    EliteKeys.SendKeypress("HumanoidBattery");
                    break;
                case "holster":
                    EliteKeys.SendKeypress("HumanoidHideWeaponButton");
                    break;
                case "tool":
                    EliteKeys.SendKeypress("HumanoidToggleToolModeButton");

                    // Le jeu ne donne pas le mode (légal / illégal) : on le suit nous-mêmes, une pression = un changement de mode
                    if (ToolKind(EliteData.StatusData.SelectedWeapon ?? "") != null) EliteData.ToolIllegal = !EliteData.ToolIllegal;
                    break;
                case "authority":
                    EliteKeys.SendKeypress("HumanoidClearAuthorityLevel");
                    break;
                case "options":
                    // Open Access Panel (Insight hub) est une touche à maintenir : on la garde enfoncée un court instant
                    var holdMs = settings.HoldMs > 0 ? settings.HoldMs : 1500;
                    Task.Run(() =>
                    {
                        EliteKeys.SendKeypressDown("HumanoidOpenAccessPanelButton");
                        System.Threading.Thread.Sleep(holdMs);
                        EliteKeys.SendKeypressUp("HumanoidOpenAccessPanelButton");
                    });
                    break;
                case "backpack":
                    // Même séquence que l'ancienne touche multi-action : panneau d'accès maintenu, puis Bas, puis Valider
                    var backpackHoldMs = settings.HoldMs > 0 ? settings.HoldMs : 1500;
                    Task.Run(() =>
                    {
                        EliteKeys.SendKeypressDown("HumanoidOpenAccessPanelButton");
                        System.Threading.Thread.Sleep(backpackHoldMs);
                        EliteKeys.SendKeypressUp("HumanoidOpenAccessPanelButton");
                        System.Threading.Thread.Sleep(200);
                        EliteKeys.SendKeypress("UI_Down");
                        System.Threading.Thread.Sleep(120);
                        EliteKeys.SendKeypress("UI_Select");
                    });
                    break;
                case "grenade":
                    // On choisit explicitement le type suivant (touches F5 / F6 / F7) pour connaître toujours le type en main
                    var next = EliteData.GrenadeType == "frag" ? "emp" : EliteData.GrenadeType == "emp" ? "shield" : "frag";

                    EliteData.GrenadeType = next;

                    EliteKeys.SendKeypress(next == "emp" ? "HumanoidSelectEMPGrenade" : next == "shield" ? "HumanoidSelectShieldGrenade" : "HumanoidSelectFragGrenade");
                    break;
            }
        }

        // ---------- Affichage ----------

        private static Color Lerp(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int) Math.Round(a.R + (b.R - a.R) * t), (int) Math.Round(a.G + (b.G - a.G) * t), (int) Math.Round(a.B + (b.B - a.B) * t));
        }

        // dégradé : rouge (0) -> orange (0,5) -> vert (1)
        private static Color Gradient(double v)
        {
            v = Math.Max(0, Math.Min(1, v));

            if (v < 0.5) return Lerp(Red, Orange, v / 0.5);
            return Lerp(Orange, Green, (v - 0.5) / 0.5);
        }

        private static Bitmap LoadBase(string name)
        {
            lock (Cache)
            {
                if (Cache.TryGetValue(name, out var cached)) return cached;

                var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Images", "OnFoot", name + ".png");

                if (!File.Exists(path))
                {
                    Logger.Instance.LogMessage(TracingLevel.WARN, "OnFootButton : image introuvable " + path);
                    return null;
                }

                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read))
                using (var img = new Bitmap(fs))
                {
                    var bmp = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppArgb);

                    using (var g = Graphics.FromImage(bmp)) g.DrawImage(img, 0, 0, img.Width, img.Height);

                    Cache[name] = bmp;
                    return bmp;
                }
            }
        }

        // L'icône d'origine est : fond + (orange - fond) * intensité. On remplace l'orange par la couleur voulue.
        private static Bitmap Recolor(Bitmap src, Color target)
        {
            var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
            var rect = new Rectangle(0, 0, src.Width, src.Height);

            var sd = src.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var dd = bmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);

            try
            {
                var bytes = new byte[sd.Stride * sd.Height];
                Marshal.Copy(sd.Scan0, bytes, 0, bytes.Length);

                for (var i = 0; i < bytes.Length; i += 4)
                {
                    // BGRA
                    var a = Math.Max(0.0, Math.Min(1.0, (bytes[i + 2] - Background.R) / (double) (Orange.R - Background.R)));

                    bytes[i + 2] = (byte) Math.Round(Background.R + (target.R - Background.R) * a);
                    bytes[i + 1] = (byte) Math.Round(Background.G + (target.G - Background.G) * a);
                    bytes[i] = (byte) Math.Round(Background.B + (target.B - Background.B) * a);
                    bytes[i + 3] = 255;
                }

                Marshal.Copy(bytes, 0, dd.Scan0, bytes.Length);
            }
            finally
            {
                src.UnlockBits(sd);
                bmp.UnlockBits(dd);
            }

            return bmp;
        }

        private static Color Dim(Color c)
        {
            return Color.FromArgb((int) Math.Round(c.R * 0.4), (int) Math.Round(c.G * 0.4), (int) Math.Round(c.B * 0.4));
        }

        // Icône de base et couleur pour l'état actuel
        private void Describe(out string icon, out Color color)
        {
            var s = EliteData.StatusData;
            var weapon = s.SelectedWeapon ?? "";

            switch (settings.Kind)
            {
                case "health":
                    // Compteur de medipacks (Medkit) dans le sac à dos : 0 rouge, 1 orange, 2 et plus vert
                    icon = "Health_Pack_OFF_sans_texte";

                    if (!EliteData.BackpackKnown)
                    {
                        _count = -1;
                        color = Orange;
                    }
                    else
                    {
                        _count = EliteData.BackpackCount("healthpack");
                        color = Gradient(Math.Min(MedkitsForGreen, _count) / (double) MedkitsForGreen);
                    }
                    break;

                case "shield":
                    icon = "Suit_Shield_OFF_sans_texte";
                    color = EliteData.SuitShieldState < 0 ? Orange : EliteData.SuitShieldState == 1 ? Cyan : Red;
                    break;

                case "battery":
                    // Cellules d'énergie dans le sac à dos (l'énergie de la combinaison n'est pas fournie par le jeu)
                    icon = "Battery_OFF_sans_texte";

                    if (!EliteData.BackpackKnown)
                    {
                        _cells = 3;
                        _count = -1;
                        color = Orange;
                    }
                    else
                    {
                        var cells = EliteData.BackpackCount("energycell");
                        _count = cells;
                        _cells = Math.Min(3, cells);
                        color = Gradient(_cells / 3.0);   // 0 rouge, 1-2 orange, 3 et plus vert (comme la santé)
                    }
                    break;

                case "holster":
                    icon = "holster";
                    color = IsHolstered(weapon) ? Orange : Cyan;
                    break;

                case "tool":
                    var tool = ToolKind(weapon);

                    // Un autre outil (ou plus d'outil) en main : on repart en mode légal
                    if (weapon != EliteData.ToolWeapon)
                    {
                        EliteData.ToolWeapon = weapon;
                        EliteData.ToolIllegal = false;
                    }

                    icon = "tool_" + (tool ?? "generic");
                    color = tool != null && EliteData.ToolIllegal ? Purple : Orange;
                    break;

                case "options":
                    icon = "wheel";
                    color = Orange;
                    break;

                case "backpack":
                    icon = "Option_Backpack";
                    // Violet quand le sac contient un objet volé (suivi du journal : CollectItems "Stolen")
                    // ou quand le jeu signale une cargaison illicite à pied (Status.json : LegalState = IllegalCargo),
                    // ce qui reste juste après une relance du jeu ou du plugin
                    var illegalOnFoot = s.OnFoot && (s.LegalState ?? "").IndexOf("IllegalCargo", StringComparison.OrdinalIgnoreCase) >= 0;
                    color = EliteData.HasStolenItems || illegalOnFoot ? Purple : Orange;
                    break;

                case "authority":
                    icon = "authority";
                    color = IsWanted(s.LegalState) ? Purple : Orange;   // violet quand on n'est pas "Clean"
                    break;

                case "grenade":
                    if (IsGrenade(weapon)) EliteData.GrenadeType = GrenadeKind(weapon);

                    icon = "grenade_" + EliteData.GrenadeType;
                    color = IsGrenade(weapon) ? Cyan : Orange;
                    break;

                default:
                    icon = "tool_generic";
                    color = Orange;
                    break;
            }

            if (!s.OnFoot) color = Dim(color);
        }

        private async Task HandleDisplay()
        {
            try
            {
                Describe(out var icon, out var color);

                var key = icon + "|" + color.ToArgb().ToString(CultureInfo.InvariantCulture) + "|" + _cells + "|" + _count;

                if (key == _lastKey && _ticksSinceSend < ForceResendTicks)
                {
                    _ticksSinceSend++;
                    return;
                }

                var baseImage = LoadBase(icon);

                if (baseImage == null) return;

                Bitmap working = null;

                if (settings.Kind == "battery" && _cells >= 0 && _cells < 3)
                {
                    // Segments éteints : on les efface dans l'icône avant la recoloration (de droite à gauche)
                    working = (Bitmap) baseImage.Clone();

                    using (var g = Graphics.FromImage(working))
                    using (var br = new SolidBrush(Background))
                    {
                        // positions des 3 segments dans l'icône harmonisée (logo recentré et agrandi)
                        var xs = new[] { 35, 50, 66 };
                        var ws = new[] { 14, 15, 14 };

                        for (var i = _cells; i < 3; i++) g.FillRectangle(br, xs[i], 38, ws[i], 24);
                    }
                }

                using (var bitmap = Recolor(working ?? baseImage, color))
                {
                    if ((settings.Kind == "battery" || settings.Kind == "health") && _count >= 0)
                    {
                        // Décompte des cellules d'énergie en stock, sous la pile
                        using (var g = Graphics.FromImage(bitmap))
                        using (var font = new Font("Segoe UI", 21, FontStyle.Bold, GraphicsUnit.Pixel))
                        using (var br = new SolidBrush(color))
                        using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        {
                            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                            g.DrawString("x" + _count.ToString(CultureInfo.InvariantCulture), font, br, new RectangleF(20, 68, 80, 30), fmt);
                        }
                    }

                    await Connection.SetImageAsync(BarRaider.SdTools.Tools.ImageToBase64(bitmap, true));
                }

                working?.Dispose();

                _lastKey = key;
                _ticksSinceSend = 0;
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.FATAL, "OnFootButton HandleDisplay " + ex);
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
            _lastKey = null;

            AsyncHelper.RunSync(HandleDisplay);
        }
    }
}
