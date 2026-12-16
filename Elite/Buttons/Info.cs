using System;
using System.Collections.Generic;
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
    /// Bouton d'information en direct (jauge dessinée par le plugin).
    /// La donnée affichée se choisit dans le Property Inspector :
    /// carburant, cargaison, coque, bouclier, alertes, sauts restants,
    /// pips, système actuel, groupe de tir, statut légal.
    /// </summary>
    [PluginActionId("com.conandecklink.elite.info")]
    public class Info : EliteKeypadBase
    {
        protected class PluginSettings
        {
            public static PluginSettings CreateDefaultSettings()
            {
                var instance = new PluginSettings
                {
                    Metric = "fuel"
                };

                return instance;
            }

            [JsonProperty(PropertyName = "metric")]
            public string Metric { get; set; }
        }

        private class View
        {
            public string Label = string.Empty;
            public string Value = string.Empty;
            public string Sub = string.Empty;
            public List<string> Lines = null; // texte sur 1 ou 2 lignes (remplace Value)
            public int[] Pips = null;         // 3 valeurs de 0 à 8 (demi-pips) : SYS, ENG, WEP
            public double Bar = -1;           // 0..1, -1 = pas de barre
            public Color Accent = Orange;
            public bool BigValue = false;     // compteurs : grand chiffre entre le titre et la barre
        }

        // Couleurs de la charte des icônes Elite
        private static readonly Color Orange = Color.FromArgb(218, 91, 3);
        private static readonly Color Cyan = Color.FromArgb(3, 184, 218);
        private static readonly Color Red = Color.FromArgb(235, 45, 35);
        private static readonly Color IceBlue = Color.FromArgb(120, 210, 255);
        private static readonly Color Purple = Color.FromArgb(170, 70, 230);
        private static readonly Color Background = Color.FromArgb(10, 10, 10);

        // Couleurs des niveaux (carburant, coque) : rouge < 25 %, orange 50 %, jaune 75 %, vert 100 %
        private static readonly Color LevelRed = Color.FromArgb(235, 45, 35);
        private static readonly Color LevelOrange = Color.FromArgb(240, 120, 10);
        private static readonly Color LevelYellow = Color.FromArgb(240, 205, 30);
        private static readonly Color LevelGreen = Color.FromArgb(60, 200, 70);

        private const int ImageSize = 144;
        private const int ForceResendTicks = 15; // renvoie l'image au moins toutes les ~15 s

        private PluginSettings settings;
        private string _lastKey = null;
        private int _ticksSinceSend = 0;

        public Info(SDConnection connection, InitialPayload payload) : base(connection, payload)
        {
            if (payload.Settings == null || payload.Settings.Count == 0)
            {
                settings = PluginSettings.CreateDefaultSettings();
                Connection.SetSettingsAsync(JObject.FromObject(settings)).Wait();
            }
            else
            {
                settings = payload.Settings.ToObject<PluginSettings>();

                if (string.IsNullOrEmpty(settings.Metric))
                {
                    settings.Metric = "fuel";
                }
            }

            AsyncHelper.RunSync(HandleDisplay);
        }

        public override void KeyPressed(KeyPayload payload)
        {
            // Bouton d'affichage uniquement : un appui force simplement le rafraichissement.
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

            if (string.IsNullOrEmpty(settings.Metric))
            {
                settings.Metric = "fuel";
            }

            _lastKey = null;

            AsyncHelper.RunSync(HandleDisplay);
        }

        // ---------------------------------------------------------------------------------
        // Données à afficher
        // ---------------------------------------------------------------------------------

        private static string F(double value, string format)
        {
            return value.ToString(format, CultureInfo.InvariantCulture);
        }

        private static double Clamp01(double value)
        {
            return Math.Max(0.0, Math.Min(1.0, value));
        }

        private static Color Lerp(Color a, Color b, double t)
        {
            t = Clamp01(t);

            return Color.FromArgb(
                (int) Math.Round(a.R + (b.R - a.R) * t),
                (int) Math.Round(a.G + (b.G - a.G) * t),
                (int) Math.Round(a.B + (b.B - a.B) * t));
        }

        /// <summary>
        /// Couleur selon le niveau (0..1) : rouge à 25 % et en dessous, orange à 50 %,
        /// jaune à 75 %, vert à 100 %, avec un dégradé progressif entre ces paliers.
        /// </summary>
        private static Color LevelColor(double level)
        {
            level = Clamp01(level);

            if (level <= 0.25) return LevelRed;
            if (level < 0.50) return Lerp(LevelRed, LevelOrange, (level - 0.25) / 0.25);
            if (level < 0.75) return Lerp(LevelOrange, LevelYellow, (level - 0.50) / 0.25);
            if (level < 1.00) return Lerp(LevelYellow, LevelGreen, (level - 0.75) / 0.25);

            return LevelGreen;
        }

        private static List<string> SplitInTwo(string text)
        {
            // Coupe au plus près du milieu, sur un espace, pour les noms longs (ex. nom de système)
            var result = new List<string>();
            var middle = text.Length / 2;
            var best = -1;

            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == ' ' && (best < 0 || Math.Abs(i - middle) < Math.Abs(best - middle)))
                {
                    best = i;
                }
            }

            if (best < 0)
            {
                result.Add(text);
            }
            else
            {
                result.Add(text.Substring(0, best));
                result.Add(text.Substring(best + 1));
            }

            return result;
        }

        private View BuildView()
        {
            var status = EliteData.StatusData;
            var v = new View();

            switch (settings.Metric)
            {
                case "cargo":
                {
                    var cargo = status.Cargo;
                    var capacity = EliteData.CargoCapacity;

                    if (status.InRhino)
                    {
                        // Rhino : soute de 72 t, tonnes raffinées depuis la sortie
                        v.Label = "RHINO CARGO";
                        v.Value = F(cargo, "0") + "/" + EliteData.RhinoCargoCapacity;
                        v.Sub = "REFINED " + EliteData.RhinoRefined;
                        v.Bar = Clamp01(cargo / EliteData.RhinoCargoCapacity);
                        v.Accent = Orange;
                        break;
                    }

                    if (status.InSRV)
                    {
                        // Soute du SRV : Status.json donne le chargement, la capacité vient du type de SRV (journal, LaunchSRV)
                        var srvCap = EliteData.SrvCargoCapacity;

                        v.Label = string.IsNullOrEmpty(EliteData.SrvName) ? "SRV CARGO" : EliteData.SrvName + " CARGO";
                        v.Value = srvCap > 0 ? F(cargo, "0.#") + "/" + srvCap + " t" : F(cargo, "0.#") + " t";
                        v.Bar = srvCap > 0 ? Clamp01(cargo / srvCap) : -1;
                        v.Accent = Orange;
                        break;
                    }

                    // Marchandise illégale dans la juridiction actuelle (Status.json : LegalState = IllegalCargo) : touche violette
                    var illegal = (status.LegalState ?? "").IndexOf("IllegalCargo", StringComparison.OrdinalIgnoreCase) >= 0;

                    v.Label = illegal ? "ILLEGAL" : "CARGO";
                    v.Value = capacity > 0 ? F(cargo, "0") + "/" + capacity : F(cargo, "0") + " t";
                    v.Sub = "LIMPETS " + EliteData.LimpetCount;
                    v.Bar = capacity > 0 ? Clamp01(cargo / capacity) : -1;
                    v.Accent = illegal ? Purple : Orange;
                    break;
                }

                case "chaff":
                case "heatsink":
                case "shieldcell":
                {
                    Countermeasures.Get(settings.Metric, out var present, out var total, out var max, out var reloading);

                    v.Label = settings.Metric == "chaff" ? "CHAFF" : settings.Metric == "heatsink" ? "HEATSINK" : "SHIELD CELL";

                    if (!present)
                    {
                        v.Value = "-";
                        v.Sub = "NONE FITTED";
                        v.Accent = Orange;
                    }
                    else
                    {
                        var level = max > 0 ? Clamp01((double) total / max) : 0;

                        var premium = Countermeasures.IsPremium(settings.Metric);

                        v.BigValue = true;
                        v.Value = total.ToString();
                        v.Sub = premium ? (reloading ? "PREMIUM  RELOAD" : "PREMIUM") : (reloading ? "RELOAD" : "");
                        v.Bar = level;
                        v.Accent = total == 0 ? Red : premium ? Cyan : LevelColor(level);
                    }
                    break;
                }

                case "heading":
                {
                    v.Label = status.InNomad ? "NOMAD HEADING" : status.InSRV ? "SRV HEADING" : "HEADING";
                    v.Value = status.HasLatLong ? ((int) Math.Round(status.Heading)) + "\u00B0" : "-";
                    v.Sub = status.HasLatLong ? Compass((int) Math.Round(status.Heading)) : "";
                    v.Accent = Cyan;
                    break;
                }

                case "hull":
                {
                    if (status.OnFoot)
                    {
                        // À pied : santé du joueur (Status.json)
                        var body = Clamp01(status.Health);

                        v.Label = "HEALTH";
                        v.Value = F(body * 100, "0") + "%";
                        v.Bar = body;
                        v.Accent = LevelColor(body);
                        break;
                    }

                    var health = Clamp01(EliteData.HullHealth);

                    v.Label = "HULL";
                    v.Value = F(health * 100, "0") + "%";
                    v.Bar = health;
                    v.Accent = LevelColor(health);
                    break;
                }

                case "temperature":
                {
                    // Température ambiante à pied (Status.json : Kelvin) ; rouge = alerte chaud, bleu glace = alerte froid
                    v.Label = "TEMPERATURE";

                    if (status.Temperature <= 0)
                    {
                        v.Value = "-";
                        v.Accent = Orange;
                    }
                    else
                    {
                        v.Value = F(status.Temperature - 273.15, "0") + "\u00B0C";
                        // chaud / froid : couleur fixe ; très chaud / très froid : la couleur clignote (une seconde sur deux)
                        var on = DateTime.UtcNow.Second % 2 == 0;

                        if (status.TempVeryHot) v.Accent = on ? Red : Color.FromArgb(Red.R / 4, Red.G / 4, Red.B / 4);
                        else if (status.TempHot) v.Accent = Red;
                        else if (status.TempVeryCold) v.Accent = on ? IceBlue : Color.FromArgb(IceBlue.R / 4, IceBlue.G / 4, IceBlue.B / 4);
                        else if (status.TempCold) v.Accent = IceBlue;
                        else v.Accent = Orange;
                    }
                    break;
                }

                case "battery":
                {
                    // Oxygène de la combinaison (Status.json : 0.0 à 1.0)
                    var oxygen = Clamp01(status.Oxygen);

                    v.Label = "OXYGEN";
                    v.Value = F(oxygen * 100, "0") + "%";
                    v.Bar = oxygen;
                    v.Accent = status.LowOxygen ? Red : LevelColor(oxygen);
                    break;
                }

                case "altitude":
                {
                    v.Label = status.InNomad ? "NOMAD ALTITUDE" : status.InSRV ? "SRV ALTITUDE" : "ALTITUDE";

                    if (!status.HasLatLong)
                    {
                        v.Value = "-";
                    }
                    else if (status.Altitude >= 10000)
                    {
                        v.Value = F(status.Altitude / 1000.0, "0.0") + " km";
                    }
                    else
                    {
                        v.Value = F(status.Altitude, "0") + " m";
                    }

                    v.Accent = Cyan;
                    break;
                }

                case "shield":
                {
                    if (status.OnFoot)
                    {
                        // Bouclier de combinaison : le jeu ne donne pas de pourcentage, seulement actif / coupé
                        v.Label = "SUIT SHIELD";
                        v.Value = EliteData.SuitShieldState < 0 ? "-" : EliteData.SuitShieldState == 1 ? "UP" : "DOWN";
                        v.Accent = EliteData.SuitShieldState < 0 ? Orange : EliteData.SuitShieldState == 1 ? LevelGreen : Red;
                        break;
                    }

                    v.Label = status.InNomad ? "NOMAD SHIELD" : status.InSRV ? "SRV SHIELD" : "SHIELDS";
                    v.Value = status.ShieldsUp ? "UP" : "DOWN";
                    v.Accent = status.ShieldsUp ? LevelGreen : Red;
                    break;
                }

                case "alerts":
                {
                    var alerts = new List<string>();

                    if (status.Overheating) alerts.Add("OVERHEAT");
                    if (status.BeingInterdicted) alerts.Add("INTERDICTED");
                    if (status.IsInDanger) alerts.Add("DANGER");
                    if (status.LowFuel) alerts.Add("LOW FUEL");

                    v.Label = "ALERTS";

                    if (alerts.Count == 0)
                    {
                        v.Value = "OK";
                        v.Accent = LevelGreen;
                    }
                    else
                    {
                        v.Lines = alerts.GetRange(0, Math.Min(2, alerts.Count));
                        v.Accent = Red;
                    }
                    break;
                }

                case "jumps":
                {
                    v.Label = "JUMPS";
                    v.Value = EliteData.RemainingJumpsInRoute > 0 ? EliteData.RemainingJumpsInRoute.ToString() : "-";

                    var target = EliteData.FsdTargetName ?? string.Empty;
                    v.Sub = target.Length > 14 ? target.Substring(0, 14) : target;
                    v.Accent = Orange;
                    break;
                }

                case "pips":
                {
                    v.Label = "PIPS";
                    v.Pips = new[] { status.Pips[0], status.Pips[1], status.Pips[2] };
                    v.Accent = Orange;
                    break;
                }

                case "system":
                {
                    var system = EliteData.StarSystem;

                    v.Label = "SYSTEM";

                    if (string.IsNullOrWhiteSpace(system))
                    {
                        v.Value = "-";
                    }
                    else
                    {
                        v.Lines = SplitInTwo(system.ToUpperInvariant());
                    }

                    v.Accent = Orange;
                    break;
                }

                case "firegroup":
                {
                    v.Label = "FIRE GROUP";

                    var group = status.Firegroup;
                    v.Value = group >= 0 && group < 26 ? ((char) ('A' + group)).ToString() : "-";
                    v.Accent = Orange;
                    break;
                }

                case "legal":
                {
                    var legal = status.LegalState;

                    v.Label = "LEGAL";

                    if (string.IsNullOrWhiteSpace(legal))
                    {
                        v.Value = "-";
                        v.Accent = Orange;
                    }
                    else
                    {
                        v.Value = legal.ToUpperInvariant();
                        v.Accent = string.Equals(legal, "Clean", StringComparison.OrdinalIgnoreCase) ? LevelGreen : Red;
                    }
                    break;
                }

                default: // "fuel"
                {
                    if (status.InSRV)
                    {
                        // En SRV, Status.json donne le carburant du SRV (FuelReservoir, ou FuelMain selon le cas)
                        var f = status.Fuel;
                        var srv = f != null ? (f.FuelReservoir > 0 ? f.FuelReservoir : f.FuelMain) : 0.0;

                        // Réservoir plein du SRV mesuré en jeu : 0,395 t (Rhino : 0,80 t) (au besoin relevé si le jeu envoie plus)
                        if (_fuelRhino != status.InRhino) { _fuelRhino = status.InRhino; _srvFuelMax = 0; }
                        var srvCapacity = status.InRhino ? EliteData.RhinoFuelCapacity : SrvFuelCapacity;
                        if (_srvFuelMax < srvCapacity) _srvFuelMax = srvCapacity;
                        if (srv > _srvFuelMax && !status.InNomad) _srvFuelMax = srv;

                        // Nomad : capacité inconnue, le maximum est la plus forte valeur vue depuis le LaunchVessel
                        var fuelMax = _srvFuelMax;
                        if (status.InNomad) fuelMax = Math.Max(EliteData.NomadFuelMax, srv);

                        v.Label = status.InNomad ? "NOMAD FUEL" : status.InRhino ? "RHINO FUEL" : "SRV FUEL";

                        if (fuelMax > 0)
                        {
                            var level = Clamp01(srv / fuelMax);

                            v.Value = F(level * 100, "0") + "%";
                            v.Sub = F(srv, "0.00") + " t";
                            v.Bar = level;
                            v.Accent = LevelColor(level);
                        }
                        else
                        {
                            v.Value = "0%";
                            v.Bar = 0;
                            v.Accent = Red;
                        }

                        break;
                    }

                    _srvFuelMax = 0;

                    // À pied : pas de carburant propre, on affiche le dernier niveau connu du vaisseau
                    var offShip = status.OnFoot;
                    var fuel = offShip ? status.ShipFuel : status.Fuel;
                    var main = fuel != null ? fuel.FuelMain : 0.0;
                    var capacity = EliteData.FuelMainCapacity;

                    v.Label = offShip ? "SHIP FUEL" : "FUEL";

                    if (offShip && main <= 0)
                    {
                        v.Value = "-";
                        v.Accent = Orange;
                    }
                    else if (capacity > 0)
                    {
                        var level = Clamp01(main / capacity);

                        v.Value = F(level * 100, "0") + "%";
                        v.Sub = F(main, "0.0") + " t";
                        v.Bar = level;
                        v.Accent = status.ScoopingFuel ? Cyan : LevelColor(level);
                    }
                    else
                    {
                        // La capacité n'est connue qu'après l'événement "Loadout" du journal
                        v.Value = F(main, "0.0") + " t";
                        v.Accent = status.ScoopingFuel ? Cyan : (status.LowFuel ? Red : Orange);
                    }

                    break;
                }
            }

            return v;
        }

        // ---------------------------------------------------------------------------------
        // Dessin
        // ---------------------------------------------------------------------------------

        private const double SrvFuelCapacity = 0.395;
        private static double _srvFuelMax;
        private static bool _fuelRhino;

        private static string Compass(int heading)
        {
            var names = new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            return names[(((heading % 360) + 360) % 360 + 22) / 45 % 8];
        }

        private static Color Scale(Color c, double k)
        {
            return Color.FromArgb(
                (int) Math.Round(Background.R + (c.R - Background.R) * k),
                (int) Math.Round(Background.G + (c.G - Background.G) * k),
                (int) Math.Round(Background.B + (c.B - Background.B) * k));
        }

        private static Font FitFont(Graphics graphics, string text, float maxSize, float minSize, float maxWidth, FontStyle style)
        {
            for (var size = maxSize; size >= minSize; size -= 1f)
            {
                var font = new Font("Segoe UI", size, style, GraphicsUnit.Pixel);

                if (graphics.MeasureString(text, font).Width <= maxWidth)
                {
                    return font;
                }

                font.Dispose();
            }

            return new Font("Segoe UI", minSize, style, GraphicsUnit.Pixel);
        }

        private static void DrawCentered(Graphics graphics, string text, Font font, Color color, float centerX, float centerY)
        {
            if (string.IsNullOrEmpty(text)) return;

            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                KeyFrame.DrawText(graphics, text, font, color, centerX, centerY, format);
            }
        }

        private static void DrawPips(Graphics graphics, int[] pips, Color accent, float u)
        {
            string[] names = { "SYS", "ENG", "WEP" };
            float[] centers = { 28f, 60f, 92f };

            const int segments = 8;
            var barWidth = 18f * u;
            var bottom = 83f * u;
            var segmentHeight = 4.6f * u;
            var gap = 1.2f * u;

            using (var filled = new SolidBrush(accent))
            using (var empty = new SolidBrush(Scale(accent, 0.2)))
            using (var nameFont = new Font("Segoe UI", 12f * u, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                for (var column = 0; column < 3; column++)
                {
                    var value = Math.Max(0, Math.Min(segments, pips[column]));
                    var left = centers[column] * u - barWidth / 2f;

                    for (var s = 0; s < segments; s++)
                    {
                        var top = bottom - (s + 1) * segmentHeight - s * gap;

                        graphics.FillRectangle(s < value ? filled : empty, left, top, barWidth, segmentHeight);
                    }

                    DrawCentered(graphics, names[column], nameFont, accent, centers[column] * u, 93.5f * u);
                }
            }
        }

        private Bitmap Render(View v)
        {
            var bitmap = new Bitmap(ImageSize, ImageSize);
            var u = ImageSize / 120f;
            var middle = ImageSize / 2f;

            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                graphics.Clear(Background);

                // Cadre, trait du haut et trait du bas (même charte que les icônes)
                using (var framePen = new Pen(Scale(v.Accent, 0.5), 2f * u))
                using (var topBrush = new SolidBrush(Scale(v.Accent, 0.45)))
                using (var bottomBrush = new SolidBrush(v.Accent))
                {
                    KeyFrame.Draw(graphics, u, v.Accent);
                    graphics.FillRectangle(topBrush, 17f * u, 14f * u, 86f * u, 2f * u);
                    graphics.FillRectangle(bottomBrush, 17f * u, 102f * u, 86f * u, 2.2f * u);
                }

                // Titre : grand, gras et à pleine intensité pour rester lisible
                using (var labelFont = FitFont(graphics, v.Label, 18f * u, 10f * u, 98f * u, FontStyle.Bold))
                {
                    DrawCentered(graphics, v.Label, labelFont, v.Accent, middle, 26f * u);
                }

                if (v.Pips != null)
                {
                    DrawPips(graphics, v.Pips, v.Accent, u);
                }
                else if (v.Lines != null)
                {
                    // Texte sur 1 ou 2 lignes (alertes, nom de système)
                    var lineHeight = 26f * u;
                    var firstY = (v.Lines.Count == 1 ? 62f : 52f) * u;

                    // Même taille de police pour toutes les lignes (la plus petite nécessaire)
                    var lineSize = 24f * u;

                    foreach (var line in v.Lines)
                    {
                        using (var fitted = FitFont(graphics, line, 24f * u, 10f * u, 100f * u, FontStyle.Bold))
                        {
                            lineSize = Math.Min(lineSize, fitted.Size);
                        }
                    }

                    using (var font = new Font("Segoe UI", lineSize, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        for (var i = 0; i < v.Lines.Count; i++)
                        {
                            DrawCentered(graphics, v.Lines[i], font, v.Accent, middle, firstY + i * lineHeight);
                        }
                    }
                }
                else if (v.BigValue)
                {
                    // Compteurs (chaff, heatsink, cellules) : grand chiffre entre le titre et la barre
                    using (var font = FitFont(graphics, v.Value, 44f * u, 12f * u, 100f * u, FontStyle.Bold))
                    {
                        DrawCentered(graphics, v.Value, font, v.Accent, middle, 57f * u);
                    }

                    // PREMIUM / RELOAD : petite ligne juste au-dessus de la barre
                    if (!string.IsNullOrEmpty(v.Sub))
                    {
                        using (var font = FitFont(graphics, v.Sub, 12f * u, 8f * u, 98f * u, FontStyle.Bold))
                        {
                            DrawCentered(graphics, v.Sub, font, v.Accent, middle, 81f * u);
                        }
                    }

                    if (v.Bar >= 0)
                    {
                        var x = 22f * u;
                        var y = 89f * u;
                        var width = 76f * u;
                        var height = 8f * u;

                        using (var outline = new Pen(Scale(v.Accent, 0.6), 1.5f * u))
                        using (var fill = new SolidBrush(v.Accent))
                        {
                            graphics.DrawRectangle(outline, x, y, width, height);

                            var fillWidth = (float) (width * v.Bar);

                            if (fillWidth > 0.5f)
                            {
                                graphics.FillRectangle(fill, x, y, fillWidth, height);
                            }
                        }
                    }
                }
                else
                {
                    var hasExtras = !string.IsNullOrEmpty(v.Sub) || v.Bar >= 0;
                    var valueY = (hasExtras ? 52f : 64f) * u;

                    using (var font = FitFont(graphics, v.Value, hasExtras ? 32f * u : 44f * u, 12f * u, 100f * u, FontStyle.Bold))
                    {
                        DrawCentered(graphics, v.Value, font, v.Accent, middle, valueY);
                    }

                    // Sous-texte (ex. "LIMPETS 4", "28.8 t") : plus grand et à pleine intensité
                    if (!string.IsNullOrEmpty(v.Sub))
                    {
                        using (var font = FitFont(graphics, v.Sub, 17f * u, 9f * u, 98f * u, FontStyle.Bold))
                        {
                            DrawCentered(graphics, v.Sub, font, v.Accent, middle, 77f * u);
                        }
                    }

                    // Barre de jauge
                    if (v.Bar >= 0)
                    {
                        var x = 22f * u;
                        var y = 89f * u;
                        var width = 76f * u;
                        var height = 8f * u;

                        using (var outline = new Pen(Scale(v.Accent, 0.6), 1.5f * u))
                        using (var fill = new SolidBrush(v.Accent))
                        {
                            graphics.DrawRectangle(outline, x, y, width, height);

                            var fillWidth = (float) (width * v.Bar);

                            if (fillWidth > 0.5f)
                            {
                                graphics.FillRectangle(fill, x, y, fillWidth, height);
                            }
                        }
                    }
                }
            }

            return bitmap;
        }

        private async Task HandleDisplay()
        {
            try
            {
                var v = BuildView();

                var key = string.Join("|", settings.Metric, v.Label, v.Value, v.Sub, v.Bar.ToString("0.00", CultureInfo.InvariantCulture),
                    v.Accent.ToArgb().ToString(), v.Lines != null ? string.Join(",", v.Lines) : string.Empty,
                    v.Pips != null ? string.Join(",", v.Pips) : string.Empty);

                if (key == _lastKey && _ticksSinceSend < ForceResendTicks)
                {
                    _ticksSinceSend++;
                    return;
                }

                using (var bitmap = Render(v))
                {
                    var imgBase64 = BarRaider.SdTools.Tools.ImageToBase64(bitmap, true);

                    await Connection.SetImageAsync(imgBase64);
                }

                _lastKey = key;
                _ticksSinceSend = 0;
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.FATAL, "Info HandleDisplay " + ex);
            }
        }
    }
}
