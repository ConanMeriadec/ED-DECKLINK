using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace EDDeckLinkSetup
{
    internal class Keyboard
    {
        public string Uuid;
        public string Serial;
        public string Model;
        /// <summary>Modèle vide (non reconnu) : scènes complètes, comme Install.ps1.</summary>
        public bool Full { get { return string.IsNullOrEmpty(Model) || Detect.FullModels.Contains(Model); } }
    }

    /// <summary>Ce que l'installeur sait de la machine : logiciels de deck, plugin, claviers StreamDock.</summary>
    internal static class Detect
    {
        public const string PluginId = "com.conandecklink.elite.sdPlugin";
        /// <summary>Modèles qui reçoivent les scènes complètes (identique à $fullModels d'Install.ps1).
        /// Ajouter ici les modèles identiques au S15 (ex. VSD 293 V3, code à confirmer).</summary>
        public static readonly string[] FullModels = { "20GBA9901" };

        public static string AppData { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
        public static string StreamDockDir { get { return Path.Combine(AppData, "HotSpot", "StreamDock"); } }
        public static string ElgatoDir { get { return Path.Combine(AppData, "Elgato", "StreamDeck"); } }

        public static bool StreamDockPresent { get { return Directory.Exists(StreamDockDir); } }
        public static bool ElgatoPresent { get { return Directory.Exists(ElgatoDir); } }
        public static bool StreamDockPluginInstalled { get { return Directory.Exists(Path.Combine(StreamDockDir, "plugins", PluginId)); } }
        public static bool ElgatoPluginInstalled { get { return Directory.Exists(Path.Combine(ElgatoDir, "Plugins", PluginId)); } }

        /// <summary>Dossier des fichiers d'installation (plugin, scènes, scripts) à côté de l'exe.</summary>
        public static string FilesDir
        {
            get
            {
                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                var files = Path.Combine(baseDir, "files");
                return Directory.Exists(files) ? files : baseDir;
            }
        }

        public static string BaseDir { get { return AppDomain.CurrentDomain.BaseDirectory; } }

        // ---- StreamDock ouvert ----

        private static readonly Regex StreamDockProcess = new Regex("StreamDock|HotSpot|VSD ?Craft|Soomfon|Mars ?Gaming|MSD ?Software", RegexOptions.IgnoreCase);

        public static List<Process> StreamDockProcesses()
        {
            return Process.GetProcesses().Where(p =>
            {
                try { return StreamDockProcess.IsMatch(p.ProcessName); }
                catch { return false; }
            }).ToList();
        }

        public static bool StreamDockRunning { get { return StreamDockProcesses().Count > 0; } }

        /// <summary>Chemin de StreamDock.exe, retenu avant de le fermer pour pouvoir le relancer à la fin.</summary>
        public static string StreamDockExe;

        public static void RememberStreamDockExe()
        {
            foreach (var p in StreamDockProcesses())
            {
                try
                {
                    var path = p.MainModule != null ? p.MainModule.FileName : null;
                    // logiciel du deck (StreamDock, VSD Craft, Soomfon Stream Controller, Mars Gaming MSD Software)
                    if (!string.IsNullOrEmpty(path) && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        StreamDockExe = path;
                        return;
                    }
                }
                catch
                {
                    // processus protégé ou 32/64 bits : on passe au suivant
                }
            }
        }

        public static bool CloseStreamDock()
        {
            RememberStreamDockExe();
            foreach (var p in StreamDockProcesses())
            {
                try
                {
                    if (!p.CloseMainWindow() || !p.WaitForExit(1500)) p.Kill();
                    p.WaitForExit(3000);
                }
                catch
                {
                    // déjà fermé
                }
            }
            System.Threading.Thread.Sleep(500);
            return !StreamDockRunning;
        }

        // ---- Claviers StreamDock (même logique que Install.ps1) ----

        public static List<Keyboard> Keyboards()
        {
            var result = new List<Keyboard>();
            try
            {
                var ini = Path.Combine(StreamDockDir, "config", "StreamDockConfig.ini");
                if (File.Exists(ini))
                {
                    var lines = File.ReadAllLines(ini);

                    // [<uuid><série>DeviceConfig] + DeviceUUID= ; le nom de section peut contenir des '_'
                    // (VSD Craft : [VSD_293SV3...DeviceConfig] pour DeviceUUID=VSD293SV3)
                    string section = null;
                    foreach (var raw in lines)
                    {
                        var line = raw.Trim();
                        var m = Regex.Match(line, @"^\[(.+)DeviceConfig\]$");
                        if (m.Success) { section = m.Groups[1].Value; continue; }
                        if (line.StartsWith("[")) { section = null; continue; }
                        if (section == null || !line.StartsWith("DeviceUUID=")) continue;

                        var uuid = line.Substring("DeviceUUID=".Length).Trim();
                        var secN = section.Replace("_", "");
                        if (!secN.StartsWith(uuid) || secN.Length <= uuid.Length) continue;
                        AddKeyboard(result, uuid, secN.Substring(uuid.Length));
                    }

                    // secours : [StreamDockCurrentDevice], lignes <uuid>\SerialNumber=<série>
                    var inCurrent = false;
                    foreach (var raw in lines)
                    {
                        var line = raw.Trim();
                        var s = Regex.Match(line, @"^\[(.+)\]$");
                        if (s.Success) { inCurrent = s.Groups[1].Value == "StreamDockCurrentDevice"; continue; }
                        if (!inCurrent) continue;
                        var m = Regex.Match(line, @"^(.+)\\SerialNumber=(.*)$");
                        if (m.Success) AddKeyboard(result, m.Groups[1].Value.Trim(), m.Groups[2].Value.Trim());
                    }
                }

                // modèle de chaque clavier, lu dans ses scènes existantes
                var profiles = Path.Combine(StreamDockDir, "profiles");
                var known = new List<string[]>();
                if (Directory.Exists(profiles))
                {
                    foreach (var dir in Directory.GetDirectories(profiles, "*.sdProfile"))
                    {
                        var mf = Path.Combine(dir, "manifest.json");
                        if (!File.Exists(mf)) continue;
                        var t = File.ReadAllText(mf);
                        known.Add(new[] { Field(t, "DeviceUUID"), Field(t, "DeviceSerialNumber"), Field(t, "DeviceModel") });
                    }
                }

                foreach (var k in result)
                {
                    var hit = known.FirstOrDefault(x => x[0] == k.Uuid && x[1] == k.Serial && x[2] != "")
                              ?? known.FirstOrDefault(x => x[0] == k.Uuid && x[2] != "");
                    if (hit != null) k.Model = hit[2];
                }
            }
            catch
            {
                // lecture impossible : la liste reste vide, l'installation fera sa propre recherche
            }
            return result;
        }

        private static void AddKeyboard(List<Keyboard> list, string uuid, string serial)
        {
            if (uuid == "" || serial == "") return;
            if (!list.Any(k => k.Uuid == uuid && k.Serial == serial))
                list.Add(new Keyboard { Uuid = uuid, Serial = serial, Model = "" });
        }

        private static string Field(string json, string name)
        {
            var m = Regex.Match(json, "\"" + name + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : "";
        }

        public static string ShortSerial(string serial)
        {
            if (string.IsNullOrEmpty(serial) || serial.Length <= 6) return serial;
            return "…" + serial.Substring(serial.Length - 4);
        }
    }
}
