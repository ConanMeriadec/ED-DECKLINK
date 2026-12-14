// HotasWatcher.cs - Détection des boutons HOTAS / joystick pour les compteurs du plugin Elite
// Auteur : Conan Meriadec
//
// Principe :
//  - lit dans les fichiers .binds d'Elite les associations joystick (Primary ou Secondary)
//    de FireChaffLauncher, DeployHeatSink et UseShieldCell (modificateurs compris) ;
//  - interroge tous les contrôleurs de jeu toutes les 20 ms (API winmm de Windows, aucune
//    dépendance, aucun pilote) ;
//  - quand un bouton passe de relâché à appuyé et correspond à une de ces commandes,
//    déclenche l'événement CommandPressed("DeployHeatSink"), etc.
//
// Les appuis faits depuis le S15 passent par le clavier : ils ne sont PAS vus ici,
// donc pas de double décompte.
//
// Limites : 32 boutons et 1 chapeau (POV1) par périphérique (limite de l'API winmm).
// Journal de diagnostic : hotas.log dans le dossier du plugin.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Xml.Linq;

namespace Elite
{
    public static class HotasWatcher
    {
        /// <summary>Déclenché (sur un fil de fond) avec le nom de la commande Elite, ex. "DeployHeatSink".</summary>
        public static event Action<string> CommandPressed;

        /// <summary>Commandes surveillées. Ajouter ici d'autres commandes si besoin.</summary>
        public static readonly string[] WatchedCommands =
        {
            "FireChaffLauncher",
            "DeployHeatSink",
            "UseShieldCell"
        };

        // ------------------------------------------------------------------ données

        private class JoyKey
        {
            public string Device;
            public string Key;
        }

        private class Binding
        {
            public string Command;
            public JoyKey Main;
            public List<JoyKey> Modifiers = new List<JoyKey>();
        }

        private class JoyState
        {
            public int Id;
            public string DeviceId;   // "VVVVPPPP" en hexadécimal, comme dans les .binds
            public string Name;
            public bool Connected;
            public bool First = true;
            public HashSet<string> Previous = new HashSet<string>();
            public HashSet<string> Current = new HashSet<string>();
        }

        private static readonly object Sync = new object();
        private static List<Binding> _bindings = new List<Binding>();
        private static Dictionary<string, List<string>> _deviceNames = BuiltInDeviceNames();
        private static string _gameControlSchemesDir;
        private static bool _deviceMappingsLoaded;

        private static Thread _thread;
        private static volatile bool _running;
        private static long _reloadAtTicks = DateTime.UtcNow.Ticks;
        private static FileSystemWatcher _bindsWatcher;

        private static string _logPath;
        private static readonly object LogSync = new object();
        private static readonly HashSet<string> LoggedOnce = new HashSet<string>();
        private const long MaxLogBytes = 1024 * 1024;

        // ------------------------------------------------------------------ démarrage / arrêt

        public static void Start()
        {
            if (_running) return;
            _running = true;

            try
            {
                _logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "hotas.log");
                File.WriteAllText(_logPath, "");
            }
            catch
            {
                _logPath = null;
            }

            Log("Démarrage de HotasWatcher");

            try
            {
                var dir = BindingsDirectory;
                if (Directory.Exists(dir))
                {
                    _bindsWatcher = new FileSystemWatcher(dir);
                    _bindsWatcher.Filter = "*.*";
                    _bindsWatcher.Changed += (s, e) => ScheduleReload();
                    _bindsWatcher.Created += (s, e) => ScheduleReload();
                    _bindsWatcher.Renamed += (s, e) => ScheduleReload();
                    _bindsWatcher.EnableRaisingEvents = true;
                }
                else
                {
                    Log("Dossier des binds introuvable : " + dir);
                }
            }
            catch (Exception ex)
            {
                Log("Surveillance du dossier des binds impossible : " + ex.Message);
            }

            _thread = new Thread(Loop) { IsBackground = true, Name = "HotasWatcher" };
            _thread.Start();
        }

        public static void Stop()
        {
            _running = false;
            try
            {
                if (_bindsWatcher != null)
                {
                    _bindsWatcher.EnableRaisingEvents = false;
                    _bindsWatcher.Dispose();
                    _bindsWatcher = null;
                }
            }
            catch
            {
            }
        }

        private static void ScheduleReload()
        {
            // Elite écrit le fichier en plusieurs fois : on attend 1 s avant de relire
            Interlocked.Exchange(ref _reloadAtTicks, DateTime.UtcNow.AddSeconds(1).Ticks);
        }

        // ------------------------------------------------------------------ boucle principale

        private static void Loop()
        {
            var joys = new List<JoyState>();
            var lastScan = DateTime.MinValue;
            var lastMappingTry = DateTime.MinValue;
            var lastError = DateTime.MinValue;

            while (_running)
            {
                try
                {
                    var now = DateTime.UtcNow;

                    var reloadAt = Interlocked.Read(ref _reloadAtTicks);
                    if (reloadAt != 0 && now.Ticks >= reloadAt)
                    {
                        Interlocked.Exchange(ref _reloadAtTicks, 0);
                        if (!LoadBindings())
                        {
                            ScheduleReload(); // fichier verrouillé : on réessaie
                        }
                    }

                    if (!_deviceMappingsLoaded && (now - lastMappingTry).TotalSeconds >= 10)
                    {
                        lastMappingTry = now;
                        TryLoadDeviceMappings();
                    }

                    if ((now - lastScan).TotalSeconds >= 5)
                    {
                        lastScan = now;
                        ScanJoysticks(joys);
                    }

                    PollAll(joys);
                }
                catch (Exception ex)
                {
                    if ((DateTime.UtcNow - lastError).TotalSeconds >= 30)
                    {
                        lastError = DateTime.UtcNow;
                        Log("Erreur dans la boucle : " + ex);
                    }
                }

                Thread.Sleep(20);
            }

            Log("Arrêt de HotasWatcher");
        }

        // ------------------------------------------------------------------ joysticks (winmm)

        private static void ScanJoysticks(List<JoyState> joys)
        {
            try
            {
                joyConfigChanged(0); // prise en compte des périphériques branchés à chaud
            }
            catch
            {
            }

            for (var id = 0; id < 16; id++)
            {
                var caps = new JOYCAPS();
                var capsOk = joyGetDevCaps(new IntPtr(id), ref caps, Marshal.SizeOf(typeof(JOYCAPS))) == 0;

                var info = NewJoyInfo();
                var connected = capsOk && joyGetPosEx(id, ref info) == 0;

                var state = joys.FirstOrDefault(j => j.Id == id);

                if (connected)
                {
                    var deviceId = caps.wMid.ToString("X4") + caps.wPid.ToString("X4");

                    if (state == null || !state.Connected || state.DeviceId != deviceId)
                    {
                        if (state == null)
                        {
                            state = new JoyState { Id = id };
                            joys.Add(state);
                        }

                        state.DeviceId = deviceId;
                        state.Name = caps.szPname;
                        state.Connected = true;
                        state.First = true;
                        state.Previous.Clear();
                        state.Current.Clear();

                        Log("Périphérique " + id + " détecté : \"" + caps.szPname + "\" ID " + deviceId +
                            " (" + caps.wNumButtons + " boutons)" + DescribeDevice(deviceId));
                    }
                }
                else if (state != null && state.Connected)
                {
                    state.Connected = false;
                    Log("Périphérique " + id + " débranché (" + state.DeviceId + ")");
                }
            }
        }

        private static string DescribeDevice(string deviceId)
        {
            lock (Sync)
            {
                var names = _deviceNames.Where(kv => kv.Value.Contains(deviceId, StringComparer.OrdinalIgnoreCase))
                    .Select(kv => kv.Key).ToList();
                return names.Count > 0 ? " = nom Elite " + string.Join(" / ", names) : "";
            }
        }

        private static void PollAll(List<JoyState> joys)
        {
            // 1) lecture de l'état de tous les périphériques
            foreach (var j in joys)
            {
                if (!j.Connected) continue;

                var info = NewJoyInfo();
                if (joyGetPosEx(j.Id, ref info) != 0)
                {
                    j.Connected = false;
                    Log("Périphérique " + j.Id + " perdu (" + j.DeviceId + ")");
                    continue;
                }

                var tmp = j.Previous;
                j.Previous = j.Current;
                j.Current = tmp;
                j.Current.Clear();

                for (var b = 0; b < 32; b++)
                {
                    if ((info.dwButtons & (1u << b)) != 0)
                    {
                        j.Current.Add("Joy_" + (b + 1));
                    }
                }

                var pov = info.dwPOV;
                if (pov >= 0 && pov <= 36000)
                {
                    if (pov >= 31500 || pov <= 4500) j.Current.Add("Joy_POV1Up");
                    if (pov >= 4500 && pov <= 13500) j.Current.Add("Joy_POV1Right");
                    if (pov >= 13500 && pov <= 22500) j.Current.Add("Joy_POV1Down");
                    if (pov >= 22500 && pov <= 31500) j.Current.Add("Joy_POV1Left");
                }
            }

            // 2) détection des nouveaux appuis
            List<Binding> bindings;
            lock (Sync)
            {
                bindings = _bindings;
            }

            foreach (var j in joys)
            {
                if (!j.Connected) continue;

                if (j.First)
                {
                    // ne pas compter un bouton déjà enfoncé au démarrage
                    j.First = false;
                    continue;
                }

                foreach (var key in j.Current)
                {
                    if (j.Previous.Contains(key)) continue;

                    var matched = false;

                    foreach (var b in bindings)
                    {
                        if (!string.Equals(b.Main.Key, key, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!DeviceMatches(b.Main.Device, j)) continue;
                        if (!ModifiersHeld(b, joys)) continue;

                        matched = true;
                        Log("Appui " + key + " sur " + j.DeviceId + " -> " + b.Command);
                        Raise(b.Command);
                    }

                    if (!matched)
                    {
                        Log("Appui " + key + " sur " + j.DeviceId + " (aucune commande surveillée)");
                    }
                }
            }
        }

        private static void Raise(string command)
        {
            var handler = CommandPressed;
            if (handler == null) return;

            foreach (Action<string> h in handler.GetInvocationList())
            {
                try
                {
                    h(command);
                }
                catch (Exception ex)
                {
                    Log("Erreur dans le gestionnaire de " + command + " : " + ex.Message);
                }
            }
        }

        private static bool DeviceMatches(string bindDevice, JoyState j)
        {
            if (string.IsNullOrEmpty(bindDevice)) return false;

            if (IsHexDeviceId(bindDevice))
            {
                return string.Equals(bindDevice, j.DeviceId, StringComparison.OrdinalIgnoreCase);
            }

            List<string> ids;
            lock (Sync)
            {
                _deviceNames.TryGetValue(bindDevice, out ids);
            }

            if (ids != null)
            {
                return ids.Contains(j.DeviceId, StringComparer.OrdinalIgnoreCase);
            }

            // Nom de périphérique inconnu : on accepte tous les joysticks (signalé une fois dans le journal)
            LogOnce("unknown:" + bindDevice,
                "Nom de périphérique Elite inconnu : " + bindDevice +
                " - tous les joysticks sont acceptés pour ce binding");
            return true;
        }

        private static bool ModifiersHeld(Binding b, List<JoyState> joys)
        {
            foreach (var m in b.Modifiers)
            {
                if (string.Equals(m.Device, "Keyboard", StringComparison.OrdinalIgnoreCase))
                {
                    int vk;
                    if (KeyboardVk.TryGetValue(m.Key, out vk))
                    {
                        if ((GetAsyncKeyState(vk) & 0x8000) == 0) return false;
                    }
                    else
                    {
                        LogOnce("mod:" + m.Key, "Modificateur clavier non géré : " + m.Key + " (ignoré)");
                    }
                }
                else if (IsJoystickDevice(m.Device))
                {
                    var held = joys.Any(j => j.Connected && DeviceMatches(m.Device, j) && j.Current.Contains(m.Key));
                    if (!held) return false;
                }
            }

            return true;
        }

        private static readonly Dictionary<string, int> KeyboardVk = BuildKeyboardVk();

        private static Dictionary<string, int> BuildKeyboardVk()
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { "Key_LeftShift", 0xA0 }, { "Key_RightShift", 0xA1 },
                { "Key_LeftControl", 0xA2 }, { "Key_RightControl", 0xA3 },
                { "Key_LeftAlt", 0xA4 }, { "Key_RightAlt", 0xA5 }
            };
            for (var c = 'A'; c <= 'Z'; c++) d["Key_" + c] = c;
            for (var n = 0; n <= 9; n++) d["Key_" + n] = '0' + n;
            return d;
        }

        // ------------------------------------------------------------------ lecture des .binds

        private static string BindingsDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Frontier Developments", "Elite Dangerous", "Options", "Bindings");
            }
        }

        /// <returns>false si un fichier n'a pas pu être lu (à réessayer)</returns>
        private static bool LoadBindings()
        {
            var dir = BindingsDirectory;
            if (!Directory.Exists(dir))
            {
                Log("Dossier des binds introuvable : " + dir);
                return true;
            }

            // presets actifs (général, vaisseau, SRV, à pied)
            var presets = new List<string>();
            var startFile = Directory.GetFiles(dir, "StartPreset*.start")
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();

            if (startFile != null)
            {
                foreach (var line in File.ReadAllLines(startFile))
                {
                    var p = line.Trim();
                    if (p.Length > 0 && !presets.Contains(p, StringComparer.OrdinalIgnoreCase)) presets.Add(p);
                }
            }

            if (presets.Count == 0) presets.Add("Custom");

            var result = new List<Binding>();
            var ok = true;

            foreach (var preset in presets)
            {
                var file = FindBindsFile(dir, preset);
                if (file == null && _gameControlSchemesDir != null)
                {
                    file = FindBindsFile(_gameControlSchemesDir, preset);
                }

                if (file == null)
                {
                    Log("Preset \"" + preset + "\" : fichier .binds introuvable (preset d'origine du jeu ? il sera trouvé quand le jeu tourne)");
                    continue;
                }

                try
                {
                    var doc = XDocument.Load(file);
                    var count = 0;

                    foreach (var cmd in WatchedCommands)
                    {
                        var el = doc.Root == null ? null : doc.Root.Element(cmd);
                        if (el == null) continue;

                        foreach (var slotName in new[] { "Primary", "Secondary" })
                        {
                            var slot = el.Element(slotName);
                            if (slot == null) continue;

                            var device = (string)slot.Attribute("Device");
                            var key = (string)slot.Attribute("Key");
                            if (!IsJoystickDevice(device) || string.IsNullOrEmpty(key)) continue;

                            var b = new Binding { Command = cmd, Main = new JoyKey { Device = device, Key = key } };
                            foreach (var m in slot.Elements("Modifier"))
                            {
                                b.Modifiers.Add(new JoyKey
                                {
                                    Device = (string)m.Attribute("Device"),
                                    Key = (string)m.Attribute("Key")
                                });
                            }

                            if (!result.Any(r => r.Command == b.Command && SameKey(r.Main, b.Main)))
                            {
                                result.Add(b);
                                count++;
                                Log("Binding HOTAS : " + cmd + " = " + device + " " + key +
                                    (b.Modifiers.Count > 0
                                        ? " + " + string.Join(" + ", b.Modifiers.Select(x => x.Device + " " + x.Key))
                                        : "") +
                                    " (" + Path.GetFileName(file) + ")");
                            }
                        }
                    }

                    if (count == 0)
                    {
                        Log("Preset \"" + preset + "\" (" + Path.GetFileName(file) + ") : aucune commande surveillée sur un joystick");
                    }
                }
                catch (IOException ex)
                {
                    Log("Lecture de " + file + " impossible pour l'instant : " + ex.Message);
                    ok = false;
                }
                catch (Exception ex)
                {
                    Log("Erreur de lecture de " + file + " : " + ex.Message);
                }
            }

            lock (Sync)
            {
                _bindings = result;
            }

            return ok;
        }

        private static string FindBindsFile(string dir, string preset)
        {
            try
            {
                if (!Directory.Exists(dir)) return null;

                var files = Directory.GetFiles(dir, preset + ".*.binds")
                    .Concat(Directory.GetFiles(dir, preset + ".binds"))
                    .Where(f =>
                    {
                        // éviter que "Custom" attrape "CustomXYZ.binds"
                        var name = Path.GetFileName(f);
                        return name.Equals(preset + ".binds", StringComparison.OrdinalIgnoreCase) ||
                               name.StartsWith(preset + ".", StringComparison.OrdinalIgnoreCase);
                    })
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                return files.OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }

        private static bool SameKey(JoyKey a, JoyKey b)
        {
            return string.Equals(a.Device, b.Device, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsJoystickDevice(string device)
        {
            if (string.IsNullOrEmpty(device)) return false;
            switch (device)
            {
                case "Keyboard":
                case "Mouse":
                case "{NoDevice}":
                case "GamePad":
                    return false;
                default:
                    return true;
            }
        }

        private static bool IsHexDeviceId(string device)
        {
            return device.Length == 8 && device.All(Uri.IsHexDigit);
        }

        // ------------------------------------------------------------------ noms de périphériques Elite

        // Elite écrit soit "VVVVPPPP" (VID+PID), soit un nom défini dans
        // <jeu>\Products\elite-dangerous-odyssey-64\ControlSchemes\DeviceMappings.xml.
        // Ce fichier est lu dès que le jeu tourne. La table ci-dessous ne sert qu'en attendant.
        private static Dictionary<string, List<string>> BuiltInDeviceNames()
        {
            var d = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            Action<string, string> add = (name, id) =>
            {
                List<string> l;
                if (!d.TryGetValue(name, out l))
                {
                    l = new List<string>();
                    d[name] = l;
                }
                if (!l.Contains(id)) l.Add(id);
            };

            add("ThrustMasterWarthogJoystick", "044F0402");
            add("ThrustMasterWarthogThrottle", "044F0404");
            add("T16000M", "044FB10A");
            add("T16000MTHROTTLE", "044FB687");
            add("ThrustMasterHOTAS4", "044FB67B");
            add("ThrustMasterHOTASX", "044FB108");
            add("SaitekX52", "06A3075C");
            add("SaitekX52", "06A30255");
            add("SaitekX52Pro", "06A30762");
            add("SaitekX55Joystick", "07382215");
            add("SaitekX55Throttle", "0738A215");
            add("SaitekX56Joystick", "07382221");
            add("SaitekX56Throttle", "0738A221");
            add("LogitechExtreme3DPro", "046DC215");
            return d;
        }

        private static void TryLoadDeviceMappings()
        {
            var exe = FindEliteExecutable();
            if (exe == null) return; // le jeu ne tourne pas : on réessaiera

            _deviceMappingsLoaded = true;

            var dir = Path.Combine(Path.GetDirectoryName(exe) ?? "", "ControlSchemes");
            _gameControlSchemesDir = Directory.Exists(dir) ? dir : null;

            var file = Path.Combine(dir, "DeviceMappings.xml");
            if (!File.Exists(file))
            {
                Log("DeviceMappings.xml introuvable : " + file);
                ScheduleReload();
                return;
            }

            try
            {
                var doc = XDocument.Load(file);
                var map = BuiltInDeviceNames();
                var count = 0;

                foreach (var dev in doc.Root.Elements())
                {
                    var vids = dev.Descendants("VID").Select(v => NormalizeHex(v.Value)).Where(v => v != null).ToList();
                    var pids = dev.Descendants("PID").Select(v => NormalizeHex(v.Value)).Where(v => v != null).ToList();
                    if (vids.Count == 0 || pids.Count == 0) continue;

                    List<string> list;
                    if (!map.TryGetValue(dev.Name.LocalName, out list))
                    {
                        list = new List<string>();
                        map[dev.Name.LocalName] = list;
                    }

                    foreach (var v in vids)
                    foreach (var p in pids)
                    {
                        var id = v + p;
                        if (!list.Contains(id)) list.Add(id);
                    }

                    count++;
                }

                lock (Sync)
                {
                    _deviceNames = map;
                }

                Log("DeviceMappings.xml chargé : " + count + " périphériques nommés (" + file + ")");
            }
            catch (Exception ex)
            {
                Log("Erreur de lecture de DeviceMappings.xml : " + ex.Message);
            }

            ScheduleReload(); // relire les binds (presets d'origine du jeu désormais accessibles)
        }

        private static string NormalizeHex(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = s.Trim();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s.Substring(2);
            if (s.Length == 0 || s.Length > 4 || !s.All(Uri.IsHexDigit)) return null;
            return s.ToUpperInvariant().PadLeft(4, '0');
        }

        private static string FindEliteExecutable()
        {
            foreach (var name in new[] { "EliteDangerous64", "EliteDangerous" })
            {
                Process[] procs;
                try
                {
                    procs = Process.GetProcessesByName(name);
                }
                catch
                {
                    continue;
                }

                try
                {
                    foreach (var p in procs)
                    {
                        var h = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, p.Id);
                        if (h == IntPtr.Zero) continue;
                        try
                        {
                            var sb = new StringBuilder(1024);
                            var size = sb.Capacity;
                            if (QueryFullProcessImageName(h, 0, sb, ref size)) return sb.ToString();
                        }
                        finally
                        {
                            CloseHandle(h);
                        }
                    }
                }
                finally
                {
                    foreach (var p in procs) p.Dispose();
                }
            }

            return null;
        }

        // ------------------------------------------------------------------ journal

        private static void Log(string message)
        {
            if (_logPath == null) return;
            lock (LogSync)
            {
                try
                {
                    var fi = new FileInfo(_logPath);
                    if (fi.Exists && fi.Length > MaxLogBytes) return;
                    File.AppendAllText(_logPath, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + message + Environment.NewLine);
                }
                catch
                {
                }
            }
        }

        private static void LogOnce(string key, string message)
        {
            lock (LogSync)
            {
                if (!LoggedOnce.Add(key)) return;
            }
            Log(message);
        }

        // ------------------------------------------------------------------ API Windows

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct JOYCAPS
        {
            public ushort wMid;
            public ushort wPid;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szPname;
            public uint wXmin, wXmax, wYmin, wYmax, wZmin, wZmax;
            public uint wNumButtons;
            public uint wPeriodMin, wPeriodMax;
            public uint wRmin, wRmax, wUmin, wUmax, wVmin, wVmax;
            public uint wCaps, wMaxAxes, wNumAxes, wMaxButtons;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szRegKey;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szOEMVxD;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOYINFOEX
        {
            public int dwSize;
            public int dwFlags;
            public int dwXpos, dwYpos, dwZpos, dwRpos, dwUpos, dwVpos;
            public uint dwButtons;
            public int dwButtonNumber;
            public int dwPOV;
            public int dwReserved1, dwReserved2;
        }

        private const int JOY_RETURNPOV = 0x40;
        private const int JOY_RETURNBUTTONS = 0x80;
        private const int JOY_RETURNPOVCTS = 0x200;

        private static JOYINFOEX NewJoyInfo()
        {
            return new JOYINFOEX
            {
                dwSize = Marshal.SizeOf(typeof(JOYINFOEX)),
                dwFlags = JOY_RETURNBUTTONS | JOY_RETURNPOV | JOY_RETURNPOVCTS
            };
        }

        [DllImport("winmm.dll", EntryPoint = "joyGetDevCapsW", CharSet = CharSet.Unicode)]
        private static extern int joyGetDevCaps(IntPtr uJoyID, ref JOYCAPS pjc, int cbjc);

        [DllImport("winmm.dll")]
        private static extern int joyGetPosEx(int uJoyID, ref JOYINFOEX pji);

        [DllImport("winmm.dll")]
        private static extern int joyConfigChanged(int dwFlags);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr hProcess, int flags, StringBuilder exeName, ref int size);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
