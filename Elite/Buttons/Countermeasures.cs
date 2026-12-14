using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using BarRaider.SdTools;
using EliteJournalReader;
using EliteJournalReader.Events;

namespace Elite
{
    // Estime le stock de paillettes, dissipateurs et cellules de bouclier.
    // Le jeu ne publie que le stock au moment du "Loadout" : on décompte ensuite chaque appui
    // sur les touches clavier configurées dans Elite (touches du plugin comprises).
    // Le crochet clavier ne réagit qu'à ces 3 touches, uniquement quand Elite est au premier plan,
    // et ne mémorise ni n'enregistre rien d'autre.
    internal static class Countermeasures
    {
        internal class Counter
        {
            public string Kind;
            public string ItemPart;      // fragment du nom de module dans le Loadout
            public string BindingName;   // nom de la commande dans Custom.binds
            public double DefaultReload; // secondes
            public int Max, Total, ClipSize, ClipLeft;
            public double Reload;
            public DateTime ReloadAt = DateTime.MinValue;
            public bool Present;
            public bool Premium; // stock issu d'une synthèse premium
            public HashSet<int> Keys = new HashSet<int>();
            public int[] ModifierKeys = new int[0];
        }

        private static readonly Counter[] Counters =
        {
            new Counter { Kind = "chaff", ItemPart = "chafflauncher", BindingName = "FireChaffLauncher", DefaultReload = 10 },
            new Counter { Kind = "heatsink", ItemPart = "heatsinklauncher", BindingName = "DeployHeatSink", DefaultReload = 10 },
            new Counter { Kind = "shieldcell", ItemPart = "shieldcellbank", BindingName = "UseShieldCell", DefaultReload = 10 },
        };

        private static readonly object Lock = new object();
        private static Module[] _lastModules;
        private static string _shipId = "";

        // Plus grand stock (chargeur + réserve) vu pour chaque module, par vaisseau : c'est le "plein".
        // Le Loadout donne le stock ACTUEL (pas le maximum) : on garde le meilleur relevé, sauvegardé
        // dans countermeasures_max.txt (dossier du plugin) pour survivre aux redémarrages.
        private static Dictionary<string, int> _maxSeen;

        // Stock de base d'un module non modifié (chargeur + réserve)
        private static int BaseCapacity(string item)
        {
            item = (item ?? "").ToLowerInvariant();
            if (item.Contains("chafflauncher")) return 11;     // 1 + 10
            if (item.Contains("heatsinklauncher")) return 3;   // 1 + 2
            return 0;
        }

        private static string MaxFile => System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "countermeasures_max.txt");

        private static void LoadMax()
        {
            if (_maxSeen != null) return;
            _maxSeen = new Dictionary<string, int>();
            try
            {
                if (!System.IO.File.Exists(MaxFile)) return;
                foreach (var line in System.IO.File.ReadAllLines(MaxFile))
                {
                    var i = line.LastIndexOf('=');
                    if (i > 0 && int.TryParse(line.Substring(i + 1), out var v)) _maxSeen[line.Substring(0, i)] = v;
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.ERROR, "Countermeasures LoadMax " + ex.Message);
            }
        }

        private static void SaveMax()
        {
            try
            {
                System.IO.File.WriteAllLines(MaxFile, _maxSeen.Select(kv => kv.Key + "=" + kv.Value));
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.ERROR, "Countermeasures SaveMax " + ex.Message);
            }
        }

        // État premium mémorisé par vaisseau et par type : "ShipID|kind" = stock restant.
        // Le jeu ne dit jamais si des munitions sont premium : l'état est retrouvé depuis ce fichier
        // au Loadout suivant (relance du jeu, retour sur ce vaisseau).
        private static Dictionary<string, int> _premium;

        private static string PremiumFile => System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "countermeasures_premium.txt");

        private static void LoadPremium()
        {
            if (_premium != null) return;
            _premium = new Dictionary<string, int>();
            try
            {
                if (!System.IO.File.Exists(PremiumFile)) return;
                foreach (var line in System.IO.File.ReadAllLines(PremiumFile))
                {
                    var i = line.LastIndexOf('=');
                    if (i > 0 && int.TryParse(line.Substring(i + 1), out var v)) _premium[line.Substring(0, i)] = v;
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.ERROR, "Countermeasures LoadPremium " + ex.Message);
            }
        }

        // Met à jour la mémoire premium d'un compteur (vaisseau courant) et l'enregistre si besoin
        private static void StorePremium(Counter c)
        {
            StorePremiumKey(ShipKey + "|" + c.Kind, c.Premium && c.Total > 0 ? c.Total : (int?) null);
        }

        // value null = effacer la clé
        private static void StorePremiumKey(string key, int? value)
        {
            LoadPremium();
            var changed = false;

            if (value.HasValue)
            {
                if (!_premium.TryGetValue(key, out var old) || old != value.Value)
                {
                    _premium[key] = value.Value;
                    changed = true;
                }
            }
            else if (_premium.Remove(key))
            {
                changed = true;
            }

            if (!changed) return;

            try
            {
                System.IO.File.WriteAllLines(PremiumFile, _premium.Select(kv => kv.Key + "=" + kv.Value));
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.ERROR, "Countermeasures SavePremium " + ex.Message);
            }
        }

        // ------------------------------------------------------------------ munitions d'armes premium

        // Synthèse "Ammo Premium" : recharge toutes les armes à munitions du vaisseau.
        // Le jeu ne signale ni les tirs ni l'état premium : l'indication reste, pour ce vaisseau,
        // jusqu'à une synthèse Ammo Basic / Standard (le réarmement en station la conserve).
        private static bool _ammoPremium;

        private static string AmmoKey => ShipKey + "|ammo";

        // Mode Opération : même vaisseau (même ShipID) mais configuration temporaire.
        // Au début, l'état premium du jeu normal est copié dans des clés à part ("OP|ShipID|...") ;
        // les changements pendant l'opération ne touchent que cette copie, effacée au retour.
        private static bool _operation;

        private static string ShipKey => (_operation ? "OP|" : "") + _shipId;

        public static void OnGameMode(string mode)
        {
            lock (Lock)
            {
                var operation = string.Equals(mode, "Operation", StringComparison.OrdinalIgnoreCase);

                // L'état en mémoire sera relu depuis le fichier au Loadout qui suit
                foreach (var c in Counters) c.Premium = false;
                _ammoPremium = false;

                LoadPremium();

                if (operation && !_operation)
                {
                    // Début d'opération : on part de l'état premium du jeu normal (copie)
                    foreach (var key in _premium.Keys.Where(k => k.StartsWith("OP|")).ToList())
                    {
                        StorePremiumKey(key, null);
                    }

                    foreach (var kv in _premium.Where(k => !k.Key.StartsWith("OP|")).ToList())
                    {
                        StorePremiumKey("OP|" + kv.Key, kv.Value);
                    }
                }
                else if (!operation && _operation)
                {
                    // Fin d'opération : on jette l'état de l'opération, celui du jeu normal n'a pas bougé
                    foreach (var key in _premium.Keys.Where(k => k.StartsWith("OP|")).ToList())
                    {
                        StorePremiumKey(key, null);
                    }
                }

                _operation = operation;
            }
        }

        // Somme des munitions des armes (chargeur + réserve) au dernier Loadout
        private static int WeaponAmmo()
        {
            var sum = 0;
            foreach (var m in _lastModules ?? new Module[0])
            {
                var item = (m?.Item ?? "").ToLowerInvariant();
                if (!item.StartsWith("hpt_") || m.AmmoInClip == null) continue;
                if (item.Contains("chafflauncher") || item.Contains("heatsinklauncher")) continue;
                sum += (m.AmmoInClip ?? 0) + (m.AmmoInHopper ?? 0);
            }
            return sum;
        }

        public static bool IsAmmoPremium()
        {
            lock (Lock)
            {
                return _ammoPremium;
            }
        }

        // ------------------------------------------------------------------ données

        public static void OnLoadout(string shipId, Module[] modules)
        {
            lock (Lock)
            {
                // Changement de vaisseau : les munitions premium restent sur l'ancien
                if (!string.Equals(_shipId, shipId ?? "", StringComparison.Ordinal))
                {
                    foreach (var c in Counters) c.Premium = false;
                    _ammoPremium = false;
                }

                _shipId = shipId ?? "";
                _lastModules = modules;
                Rebuild(null);

                // Munitions premium encore à bord ? (relance du jeu, retour sur ce vaisseau)
                LoadPremium();
                foreach (var c in Counters)
                {
                    if (_premium.ContainsKey(ShipKey + "|" + c.Kind))
                    {
                        c.Premium = c.Present && c.Total > 0;
                    }
                    StorePremium(c);
                }

                // Munitions d'armes : premium tant qu'aucune synthèse Basic / Standard ne l'a remplacé
                var ammo = WeaponAmmo();
                if (_premium.ContainsKey(AmmoKey))
                {
                    _ammoPremium = ammo > 0;
                }
                else if (ammo == 0)
                {
                    _ammoPremium = false;
                }
                StorePremiumKey(AmmoKey, _ammoPremium ? ammo : (int?) null);
            }
        }

        // Réarmement en station : tous les stocks au plein
        // Réarmement en station : le jeu écrit un BuyAmmo par module rechargé, avec son coût seulement.
        // Un module racheté perd son état premium. Règles :
        //  - paillettes / dissipateurs / cellules : racheté si le stock était entamé (le plugin compte
        //    les tirs) -> premium effacé ; stock plein -> rien n'est racheté, premium conservé ;
        //  - armes : le plugin ne voit pas leurs tirs. Dans une même série d'achats, s'il y a plus de
        //    BuyAmmo que de modules de contre-mesures entamés, le surplus vient des armes -> premium effacé.
        private static DateTime _restockBurstAt = DateTime.MinValue;
        private static int _restockCount;
        private static int _restockBudget;

        public static void OnRestock(DateTime timestamp)
        {
            lock (Lock)
            {
                // Nouvelle série d'achats si plus de 2 minutes depuis le dernier BuyAmmo
                if ((timestamp - _restockBurstAt).Duration().TotalSeconds > 120)
                {
                    _restockCount = 0;
                    _restockBudget = 0;

                    foreach (var c in Counters)
                    {
                        Refill(c);
                        if (!c.Present || c.Total >= c.Max) continue; // plein : rien à racheter

                        // entamé : sera racheté (un BuyAmmo par module de ce type)
                        _restockBudget += (_lastModules ?? new Module[0]).Count(m => m?.Item != null && m.Item.ToLowerInvariant().Contains(c.ItemPart));
                        c.Premium = false;
                        StorePremium(c);
                    }

                    // Tous les compteurs au plein (ceux déjà pleins ne changent pas)
                    Rebuild("all");
                }

                _restockBurstAt = timestamp;
                _restockCount++;

                if (_restockCount > _restockBudget && _ammoPremium)
                {
                    // Plus d'achats que de contre-mesures entamées : les armes ont été rechargées
                    _ammoPremium = false;
                    StorePremiumKey(AmmoKey, null);
                }

                foreach (var c in Counters) StorePremium(c);
            }
        }

        // Synthèse : "Chaff Basic", "Heat Sink Basic"... -> le stock concerné au plein
        public static void OnSynthesis(string name)
        {
            var n = (name ?? "").ToLowerInvariant().Replace(" ", "");

            if (n.Contains("ammo") && !n.Contains("srv"))
            {
                // "Ammo Premium", "Cannon Ammo Premium"... : munitions d'armes du vaisseau
                lock (Lock)
                {
                    _ammoPremium = n.Contains("premium");
                    // Après la synthèse les armes sont pleines : le prochain Loadout donnera le vrai total
                    StorePremiumKey(AmmoKey, _ammoPremium ? int.MaxValue : (int?) null);
                }
                return;
            }

            string kind = null;
            if (n.Contains("chaff")) kind = "chaff";
            else if (n.Contains("heatsink")) kind = "heatsink";
            else if (n.Contains("shieldcell") || n.Contains("scb")) kind = "shieldcell";

            if (kind == null) return; // synthèse sans rapport (carburant, réparation, munitions d'armes...)

            lock (Lock)
            {
                Rebuild(kind);
                var c = Counters.First(x => x.Kind == kind);
                c.Premium = c.Present && n.Contains("premium");
                StorePremium(c);
            }
        }

        // refill : null = stock lu dans le Loadout, "all" = tout au plein, sinon le type à remettre au plein
        private static void Rebuild(string refill)
        {
            LoadMax();
            var changed = false;

            foreach (var c in Counters)
            {
                var mods = (_lastModules ?? new Module[0]).Where(m => m?.Item != null && m.Item.ToLowerInvariant().Contains(c.ItemPart)).ToList();
                var full = refill == "all" || refill == c.Kind;

                if (refill != null && !full) continue; // synthèse d'un autre type : on ne touche pas à ce compteur

                c.Present = mods.Count > 0;
                c.Max = 0; c.Total = 0; c.ClipSize = 0; c.ClipLeft = 0; c.ReloadAt = DateTime.MinValue;
                c.Reload = c.DefaultReload;

                foreach (var m in mods)
                {
                    var clip = m.AmmoInClip ?? 0;
                    var hopper = m.AmmoInHopper ?? 0;
                    var current = clip + hopper;

                    var key = _shipId + "|" + m.Slot + "|" + m.Item;
                    _maxSeen.TryGetValue(key, out var seen);
                    var max = Math.Max(Math.Max(seen, current), BaseCapacity(m.Item));
                    if (max != seen)
                    {
                        _maxSeen[key] = max;
                        changed = true;
                    }

                    c.Max += max;
                    c.Total += full ? max : current;
                    var clipSize = Math.Max(1, clip);
                    c.ClipSize += clipSize;
                    c.ClipLeft += full ? clipSize : clip;

                    var rt = m.Engineering?.Modifiers?.Where(x => x.Label == ModuleAttribute.ReloadTime).Select(x => (double?) x.Value).FirstOrDefault();
                    if (rt.HasValue && rt.Value > 0) c.Reload = rt.Value;
                }

                if (c.ClipLeft > c.Total) c.ClipLeft = c.Total;
            }

            if (changed) SaveMax();
        }

        public static bool IsPremium(string kind)
        {
            lock (Lock)
            {
                var c = Counters.FirstOrDefault(x => x.Kind == kind);
                return c != null && c.Premium && c.Total > 0;
            }
        }

        public static void Get(string kind, out bool present, out int total, out int max, out bool reloading)
        {
            lock (Lock)
            {
                var c = Counters.First(x => x.Kind == kind);
                Refill(c);
                present = c.Present;
                total = c.Total;
                max = c.Max;
                reloading = c.ClipLeft == 0 && c.Total > 0;
            }
        }

        private static void Refill(Counter c)
        {
            if (c.ClipLeft == 0 && c.Total > 0 && DateTime.UtcNow >= c.ReloadAt)
            {
                c.ClipLeft = Math.Min(Math.Max(1, c.ClipSize), c.Total);
            }
        }

        private static void Fire(Counter c)
        {
            lock (Lock)
            {
                if (!c.Present) return;

                // Une cellule de bouclier ne se déclenche pas boucliers tombés (ni pendant un redémarrage)
                if (c.Kind == "shieldcell" && !EliteData.StatusData.ShieldsUp) return;

                Refill(c);

                if (c.ClipLeft <= 0 || c.Total <= 0) return; // en rechargement : l'appui ne fait rien en jeu

                c.ClipLeft--;
                c.Total--;

                if (c.Total <= 0) c.Premium = false; // plus de munitions premium

                if (c.Premium || c.Total <= 0) StorePremium(c);

                if (c.ClipLeft == 0)
                {
                    c.ReloadAt = DateTime.UtcNow.AddSeconds(c.Reload);
                }
            }
        }

        // ------------------------------------------------------------------ touches

        private static int KeyToVk(string key)
        {
            if (string.IsNullOrEmpty(key) || !key.StartsWith("Key_")) return 0;

            var k = key.Substring(4);

            if (k.Length == 1)
            {
                var ch = char.ToUpperInvariant(k[0]);
                if (ch >= 'A' && ch <= 'Z') return ch;
                if (ch >= '0' && ch <= '9') return ch;
            }

            if (k.Length >= 2 && k[0] == 'F' && int.TryParse(k.Substring(1), out var f) && f >= 1 && f <= 12) return 0x70 + f - 1;

            if (k.StartsWith("Numpad_") && int.TryParse(k.Substring(7), out var n) && n >= 0 && n <= 9) return 0x60 + n;

            switch (k)
            {
                case "Space": return 0x20;
                case "Tab": return 0x09;
                case "Enter": return 0x0D;
                case "Backspace": return 0x08;
                case "Insert": return 0x2D;
                case "Delete": return 0x2E;
                case "Home": return 0x24;
                case "End": return 0x23;
                case "PageUp": return 0x21;
                case "PageDown": return 0x22;
                case "UpArrow": return 0x26;
                case "DownArrow": return 0x28;
                case "LeftArrow": return 0x25;
                case "RightArrow": return 0x27;
                default: return 0;
            }
        }

        private static int ModifierToVk(string key)
        {
            switch (key)
            {
                case "Key_LeftShift": case "Key_RightShift": return 0x10;
                case "Key_LeftControl": case "Key_RightControl": return 0x11;
                case "Key_LeftAlt": case "Key_RightAlt": return 0x12;
                default: return 0;
            }
        }

        private static void LoadKeys()
        {
            var bindings = Program.Binding.ContainsKey(BindingType.Ship) ? Program.Binding[BindingType.Ship] : null;
            if (bindings == null) return;

            foreach (var c in Counters)
            {
                c.Keys.Clear();

                var info = (StandardBindingInfo) typeof(UserBindings).GetProperty(c.BindingName)?.GetValue(bindings);
                if (info == null) continue;

                if (info.Primary != null && info.Primary.Device == "Keyboard")
                {
                    var vk = KeyToVk(info.Primary.Key);
                    if (vk != 0) c.Keys.Add(vk);
                    c.ModifierKeys = (info.Primary.Modifier ?? new List<Binding>()).Select(b => ModifierToVk(b.Key)).Where(x => x != 0).ToArray();
                }

                if (info.Secondary != null && info.Secondary.Device == "Keyboard")
                {
                    var vk = KeyToVk(info.Secondary.Key);
                    if (vk != 0) c.Keys.Add(vk);
                }
            }
        }

        // ------------------------------------------------------------------ crochet clavier

        private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern int GetWindowThreadProcessId(IntPtr hWnd, out int processId);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int ptX; public int ptY; }

        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;

        private static HookProc _proc; // garde la référence pour éviter le ramasse-miettes
        private static Thread _thread;
        private static readonly HashSet<int> Down = new HashSet<int>();
        private static DateTime _lastKeyLoad = DateTime.MinValue;
        private static IntPtr _eliteWindowCache;

        public static void Start()
        {
            if (_thread != null) return;

            // Boutons HOTAS / joystick : décompte des appuis faits directement sur le HOTAS
            try
            {
                HotasWatcher.CommandPressed += OnHotasCommand;
                HotasWatcher.Start();
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.ERROR, "Countermeasures HOTAS " + ex);
            }

            _proc = HookCallback;

            _thread = new Thread(() =>
            {
                try
                {
                    SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);

                    MSG msg;
                    while (GetMessage(out msg, IntPtr.Zero, 0, 0)) { }
                }
                catch (Exception ex)
                {
                    Logger.Instance.LogMessage(TracingLevel.FATAL, "Countermeasures hook " + ex);
                }
            }) { IsBackground = true, Name = "CountermeasuresHook" };

            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
        }

        private static bool EliteIsForeground()
        {
            try
            {
                var hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero) return false;
                if (hwnd == _eliteWindowCache) return true;

                GetWindowThreadProcessId(hwnd, out var pid);
                using (var p = Process.GetProcessById(pid))
                {
                    var ok = p.ProcessName.Equals("EliteDangerous64", StringComparison.OrdinalIgnoreCase);
                    if (ok) _eliteWindowCache = hwnd;
                    return ok;
                }
            }
            catch
            {
                return false;
            }
        }

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0)
                {
                    var vk = Marshal.ReadInt32(lParam);
                    var msg = wParam.ToInt32();

                    if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                    {
                        // ignore la répétition automatique d'une touche maintenue
                        if (Down.Add(vk)) OnKeyDown(vk);
                    }
                    else
                    {
                        Down.Remove(vk);
                    }
                }
            }
            catch
            {
                // ne jamais bloquer le clavier
            }

            return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
        }

        private static void OnKeyDown(int vk)
        {
            if ((DateTime.UtcNow - _lastKeyLoad).TotalSeconds > 30)
            {
                _lastKeyLoad = DateTime.UtcNow;
                LoadKeys();
            }

            // Seules nos 3 touches nous intéressent
            Counter hit = null;
            foreach (var c in Counters)
            {
                if (c.Keys.Contains(vk)) { hit = c; break; }
            }
            if (hit == null) return;

            if (!EliteIsForeground()) return;

            // Pas de décompte si une fenêtre de jeu a le focus (chat, panneaux, cartes...)
            if (EliteData.StatusData.GuiFocus != StatusGuiFocus.NoFocus) return;

            foreach (var mod in hit.ModifierKeys)
            {
                if ((GetAsyncKeyState(mod) & 0x8000) == 0) return;
            }

            Fire(hit);
        }

        // ------------------------------------------------------------------ HOTAS

        // Appelé par HotasWatcher quand un bouton de joystick assigné à une de nos 3 commandes est pressé.
        // Mêmes règles que pour le clavier : Elite au premier plan, aucun panneau ouvert.
        private static void OnHotasCommand(string command)
        {
            var hit = Counters.FirstOrDefault(c => c.BindingName == command);
            if (hit == null) return;

            if (!EliteIsForeground()) return;

            if (EliteData.StatusData.GuiFocus != StatusGuiFocus.NoFocus) return;

            Fire(hit);
        }
    }
}
