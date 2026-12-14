using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using BarRaider.SdTools;
using EliteJournalReader;
using EliteJournalReader.Events;
using NAudio.Wave;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Elite
{
    /// <summary>
    /// BEEPER : prévient quand un autre joueur arrive dans l'instance.
    ///
    /// Sources (vérifiées sur de vrais fichiers) :
    /// - %LOCALAPPDATA%\Frontier Developments\Elite Dangerous\CommanderHistory\Commander&lt;id&gt;.cmdrHistory : les 50 derniers joueurs croisés,
    ///   par numéro (CommanderID) + heure UTC + étiquettes (Met, WingMember, Operation, KilledBy...). Aucun nom.
    /// - Journal : événement "Friends" (nom + Online / Offline / Added / Lost...) = la liste d'amis du jeu, par nom seulement.
    ///
    /// Les deux ne sont reliés nulle part : le radar apprend tout seul quel numéro correspond à quel nom en recoupant
    /// les noms vus dans le journal (cible verrouillée sur un joueur, chat local, escadrille) avec les numéros apparus
    /// dans l'historique au même moment. Un ami du jeu est reconnu dès que son numéro est appris.
    /// </summary>
    public static class Beeper
    {
        public class RadarConfig
        {
            // Activé par défaut
            [JsonProperty("enabled")] public bool Enabled { get; set; } = true;

            // Nom de fichier dans Sounds\Beeper et volume (0 à 100) de chaque alerte
            [JsonProperty("cmdrSound")] public string CmdrSound { get; set; } = DefaultCmdrSound;
            [JsonProperty("friendSound")] public string FriendSound { get; set; } = DefaultFriendSound;
            [JsonProperty("cmdrVolume")] public int CmdrVolume { get; set; } = 80;
            [JsonProperty("friendVolume")] public int FriendVolume { get; set; } = 80;

            // Alerte ami muette (appui long sur la touche Beeper Sound ami) : affichage seulement, aucun son
            [JsonProperty("friendMuted")] public bool FriendMuted { get; set; } = false;

            [JsonProperty("useGameFriends")] public bool UseGameFriends { get; set; } = true;

            // Pas d'alerte pour les membres de l'escadrille en cours (ils suivent le joueur d'instance en instance)
            [JsonProperty("ignoreWingMates")] public bool IgnoreWingMates { get; set; } = true;

            // Liste d'amis du jeu (noms, lus dans le journal)
            [JsonProperty("gameFriends")] public List<string> GameFriends { get; set; } = new List<string>();

            // Numéro -> nom de joueur, appris automatiquement
            [JsonProperty("knownNames")] public Dictionary<long, string> KnownNames { get; set; } = new Dictionary<long, string>();

            // Nom (clé normalisée) -> numéros encore possibles
            [JsonProperty("nameCandidates")] public Dictionary<string, List<long>> NameCandidates { get; set; } = new Dictionary<string, List<long>>();
        }

        private class Meeting
        {
            public long Id;
            public DateTime Time;
            public List<string> Tags;
        }

        private class HistoryFile
        {
            public DateTime LastWrite;
            public DateTime MaxTime;
            public Dictionary<long, DateTime> Seen = new Dictionary<long, DateTime>();
        }

        // Une fenêtre d'observation : les noms vus pendant qu'elle est ouverte, et les numéros apparus dans l'historique pendant ce temps
        private class Window
        {
            public bool Wing;
            public DateTime ClosedUtc = DateTime.MaxValue;
            public readonly HashSet<string> Names = new HashSet<string>();
            public readonly HashSet<long> Ids = new HashSet<long>();
        }

        public const string DefaultCmdrSound = "Coyote.wav";
        public const string DefaultFriendSound = "Friend.mp3";

        // Délai minimum entre deux sons (sauf un CMDR juste après un ami : joué tout de suite)
        private const double CooldownSeconds = 5;

        // L'historique est parfois écrit avec retard : une fenêtre fermée continue de recevoir les numéros pendant ce délai
        private static readonly TimeSpan InstanceGrace = TimeSpan.FromMinutes(3);
        private static readonly TimeSpan WingGrace = TimeSpan.FromMinutes(15);

        // Événements du journal qui changent d'instance : le compteur de joueurs repart à zéro
        private static readonly HashSet<string> InstanceChangeEvents = new HashSet<string>
        {
            "FSDJump", "SupercruiseEntry", "SupercruiseExit", "Location", "CarrierJump", "Died", "Resurrect", "LoadGame", "Shutdown"
        };

        private static readonly Regex CmdrDecorate = new Regex("#name=(?<name>[^;]+);", RegexOptions.Compiled);

        private static readonly object Sync = new object();
        private static readonly Dictionary<string, HistoryFile> Files = new Dictionary<string, HistoryFile>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> TagsLogged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Joueurs croisés depuis le dernier changement d'instance (numéro -> ami ?)
        private static readonly Dictionary<long, bool> InstanceContacts = new Dictionary<long, bool>();

        private static Window _instanceWindow = new Window();
        private static Window _wingWindow;
        private static readonly List<Window> ClosingWindows = new List<Window>();
        private static readonly HashSet<string> WingRoster = new HashSet<string>();

        private static RadarConfig _config = new RadarConfig();
        private static HashSet<string> _gameFriendKeys = new HashSet<string>();
        private static bool _dirty;

        private static FileSystemWatcher _watcher;
        private static Timer _pollTimer;
        private static Timer _debounceTimer;
        private static int _scanning;
        private static bool _started;

        private static DateTime _lastSoundUtc = DateTime.MinValue;
        private static bool _lastSoundFriendly;

        // Joueurs de la dernière alerte (pour la corriger si l'un d'eux est reconnu comme ami ensuite)
        private static readonly HashSet<long> LastAlertIds = new HashSet<long>();

        // Le jeu écrit aussi l'historique au moment où l'on quitte une instance, juste avant ou juste après
        // l'événement du journal : l'alerte attend un court instant et est annulée si l'instance change entre-temps,
        // et les joueurs de l'instance quittée sont ignorés quelques secondes après le changement.
        private static readonly TimeSpan AlertDelay = TimeSpan.FromSeconds(2.5);
        private static readonly TimeSpan LeftInstanceGrace = TimeSpan.FromSeconds(5);
        private static readonly List<Meeting> PendingAlert = new List<Meeting>();
        private static DateTime _pendingDueUtc;
        private static Timer _alertTimer;
        private static readonly HashSet<long> LeftInstanceIds = new HashSet<long>();
        private static DateTime _leftInstanceUntilUtc = DateTime.MinValue;

        // Joueurs de l'instance quittée dont l'entrée a été réécrite juste après : ni son ni affichage jusqu'au prochain changement d'instance
        private static readonly HashSet<long> SilencedIds = new HashSet<long>();

        public static string HistoryDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Frontier Developments\Elite Dangerous\CommanderHistory");

        // Hors du dossier du plugin pour que la liste d'amis survive aux réinstallations
        public static string ConfigPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"ED-DECKLINK\Beeper.json");

        // Réglages des versions précédentes (reprise automatique au premier lancement)
        private static string OldConfigPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"EliteStreamDock\Beeper.json");

        // ---- État lu par les touches ----

        /// <summary>Incrémenté à chaque nouvelle alerte (les touches clignotent quand il change).</summary>
        public static long AlertSerial { get; private set; }

        public static bool LastAlertFriendly { get; private set; }

        /// <summary>Nom(s) du ou des joueurs de la dernière alerte (ami, nom appris, sinon CMDR #id).</summary>
        public static string LastAlertLabel { get; private set; } = "";

        /// <summary>Faux tant que le dossier CommanderHistory n'existe pas (Elite jamais lancé sur ce compte Windows).</summary>
        public static bool HistoryAvailable { get; private set; }

        public static bool Enabled
        {
            get { lock (Sync) return _config.Enabled; }
        }

        public static void GetCounts(out int hostiles, out int friends, out string singleFriendName)
        {
            lock (Sync)
            {
                hostiles = InstanceContacts.Count(c => !c.Value);
                friends = InstanceContacts.Count(c => c.Value);
                singleFriendName = friends == 1 ? NameOf(InstanceContacts.First(c => c.Value).Key) : "";
            }
        }

        public static RadarConfig GetConfigCopy()
        {
            lock (Sync)
            {
                return JsonConvert.DeserializeObject<RadarConfig>(JsonConvert.SerializeObject(_config));
            }
        }

        /// <summary>Liste lisible des amis du jeu et de leur numéro appris, pour l'inspecteur de propriétés.</summary>
        public static string GameFriendsReport()
        {
            lock (Sync)
            {
                if (_config.GameFriends.Count == 0) return "(none yet: friends appear when they are online while you play)";

                var lines = _config.GameFriends.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Select(name =>
                {
                    var key = Key(name);
                    var id = _config.KnownNames.Where(k => Key(k.Value) == key).Select(k => (long?) k.Key).FirstOrDefault();
                    if (id != null) return name + " = " + id + "  ✓";

                    List<long> candidates;
                    return _config.NameCandidates.TryGetValue(key, out candidates) && candidates.Count > 0
                        ? name + "  (" + candidates.Count + " possible)"
                        : name + "  (not linked yet)";
                });

                var linked = _config.GameFriends.Count(n => _config.KnownNames.Values.Any(v => Key(v) == Key(n)));
                return linked + " / " + _config.GameFriends.Count + " linked\n" + string.Join("\n", lines);
            }
        }

        // ---- Démarrage ----

        public static void Start()
        {
            lock (Sync)
            {
                if (_started) return;
                _started = true;

                LoadConfig();
            }

            try
            {
                // Premier passage : on mémorise l'historique existant sans aucune alerte
                Scan();

                _debounceTimer = new Timer(_ => Scan(), null, Timeout.Infinite, Timeout.Infinite);
                _pollTimer = new Timer(_ => Poll(), null, 1000, 1000);

                // La liste d'amis du jeu est reconstruite depuis les journaux récents, sans attendre la prochaine connexion
                Task.Run(() => BootstrapGameFriends());

                Logger.Instance.LogMessage(TracingLevel.INFO, $"Beeper : démarré, dossier {HistoryDirectory}, {Files.Count} fichier(s) d'historique, actif={Enabled}");
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.FATAL, "Beeper Start " + ex);
            }
        }

        private static void Poll()
        {
            Scan();

            try
            {
                lock (Sync)
                {
                    ResolveClosedWindows(false);

                    if (_dirty)
                    {
                        _dirty = false;
                        SaveConfig();
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.ERROR, "Beeper Poll " + ex);
            }
        }

        private static void EnsureWatcher()
        {
            if (_watcher != null || !Directory.Exists(HistoryDirectory)) return;

            try
            {
                _watcher = new FileSystemWatcher(HistoryDirectory, "*.cmdrHistory")
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime
                };

                FileSystemEventHandler onChange = (s, e) => _debounceTimer?.Change(250, Timeout.Infinite);
                _watcher.Changed += onChange;
                _watcher.Created += onChange;
                _watcher.Renamed += (s, e) => _debounceTimer?.Change(250, Timeout.Infinite);
                _watcher.Error += (s, e) => Logger.Instance.LogMessage(TracingLevel.WARN, "Beeper watcher : " + e.GetException()?.Message);
                _watcher.EnableRaisingEvents = true;
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.WARN, "Beeper : surveillance impossible, contrôle par minuterie seulement : " + ex.Message);
                _watcher = null;
            }
        }

        // ---- Journal ----

        public static void HandleJournalEvents(object sender, JournalEventArgs e)
        {
            try
            {
                var j = e?.OriginalEvent;
                var evt = j?.Value<string>("event");
                if (evt == null) return;

                // Les événements rejoués au démarrage (vieux de plus de 3 min) ne servent qu'à la liste d'amis
                var ts = DateTime.UtcNow;
                var rawTs = j["timestamp"];
                if (rawTs?.Type == JTokenType.Date) ts = rawTs.Value<DateTime>().ToUniversalTime();
                else if (rawTs != null && DateTime.TryParse(rawTs.ToString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var parsed)) ts = parsed;
                var live = (DateTime.UtcNow - ts).TotalMinutes < 3;

                lock (Sync)
                {
                    switch (evt)
                    {
                        case "Friends":
                            ApplyFriendStatus(j.Value<string>("Name"), j.Value<string>("Status"));
                            return;

                        case "ShipTargeted":
                            // Cible verrouillée sur un joueur : il est forcément dans l'instance
                            if (!live || j.Value<bool?>("TargetLocked") != true) return;
                            var pilot = j.Value<string>("PilotName") ?? "";
                            if (!pilot.StartsWith("$cmdr_decorate", StringComparison.OrdinalIgnoreCase)) return;
                            var m = CmdrDecorate.Match(pilot);
                            if (m.Success) ObserveInInstance(m.Groups["name"].Value);
                            return;

                        case "ReceiveText":
                            // Chat local d'un joueur (les PNJ ont un nom en $...)
                            if (!live || !string.Equals(j.Value<string>("Channel"), "local", StringComparison.OrdinalIgnoreCase)) return;
                            var from = j.Value<string>("From") ?? "";
                            if (from.Length > 0 && !from.StartsWith("$")) ObserveInInstance(from);
                            return;

                        case "WingJoin":
                            if (!live)
                            {
                                // Rejoué au démarrage : on reconstitue seulement la liste de l'escadrille
                                WingRoster.Clear();
                                if (j["Others"] is JArray oldOthers) foreach (var o in oldOthers) WingRoster.Add(Key(o.ToString()));
                                return;
                            }
                            CloseWing();
                            _wingWindow = new Window { Wing = true };
                            WingRoster.Clear();
                            if (j["Others"] is JArray others)
                            {
                                foreach (var o in others) AddWingMate(o.ToString());
                            }
                            return;

                        case "WingAdd":
                            if (!live)
                            {
                                var added = j.Value<string>("Name");
                                if (!string.IsNullOrWhiteSpace(added)) WingRoster.Add(Key(added));
                                return;
                            }
                            if (_wingWindow == null) _wingWindow = new Window { Wing = true };
                            AddWingMate(j.Value<string>("Name"));
                            return;

                        case "WingLeave":
                            if (live) CloseWing();
                            else WingRoster.Clear();
                            return;
                    }

                    if (!InstanceChangeEvents.Contains(evt)) return;

                    // Nouvelle session de jeu : plus d'escadrille
                    if (!live && (evt == "LoadGame" || evt == "Shutdown")) WingRoster.Clear();
                    if (!live) return;

                    if (InstanceContacts.Count > 0)
                    {
                        Logger.Instance.LogMessage(TracingLevel.INFO, $"Beeper : changement d'instance ({evt}), {InstanceContacts.Count} contact(s) oublié(s)");
                    }

                    // Alerte en attente : elle venait de l'écriture de sortie de l'instance quittée, on l'annule
                    if (PendingAlert.Count > 0)
                    {
                        Logger.Instance.LogMessage(TracingLevel.INFO, "Beeper : alerte annulée (sortie d'instance) : " + string.Join(", ", PendingAlert.Select(p => NameOf(p.Id))));
                        PendingAlert.Clear();
                    }

                    LeftInstanceIds.Clear();
                    foreach (var leftId in InstanceContacts.Keys) LeftInstanceIds.Add(leftId);
                    _leftInstanceUntilUtc = DateTime.UtcNow + LeftInstanceGrace;

                    InstanceContacts.Clear();
                    SilencedIds.Clear();

                    // La fenêtre de l'instance quittée reste ouverte quelques minutes aux numéros écrits en retard
                    _instanceWindow.ClosedUtc = DateTime.UtcNow;
                    ClosingWindows.Add(_instanceWindow);
                    _instanceWindow = new Window();

                    if (evt == "Shutdown") CloseWing();
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.ERROR, "Beeper journal " + ex);
            }
        }

        private static string Key(string name)
        {
            return (name ?? "").Trim().ToUpperInvariant();
        }

        private static void ApplyFriendStatus(string name, string status)
        {
            if (string.IsNullOrWhiteSpace(name)) return;

            var key = Key(name);

            // Ami déconnecté : il n'est plus dans l'instance (affichage et alerte en attente)
            if (status == "Offline") RemoveFromInstance(key, "déconnecté");

            switch (status)
            {
                case "Online":
                case "Offline":
                case "Added":
                    if (_gameFriendKeys.Add(key))
                    {
                        _config.GameFriends.Add(name.Trim());
                        _dirty = true;
                        Logger.Instance.LogMessage(TracingLevel.INFO, "Beeper : ami du jeu détecté : " + name);
                        RefreshFriendFlags();
                    }
                    break;

                case "Lost":
                case "Declined":
                    if (_gameFriendKeys.Remove(key))
                    {
                        _config.GameFriends.RemoveAll(n => Key(n) == key);
                        _dirty = true;
                        Logger.Instance.LogMessage(TracingLevel.INFO, "Beeper : n'est plus ami : " + name);
                        RefreshFriendFlags();
                    }
                    break;
            }
        }

        private static void RemoveFromInstance(string key, string why)
        {
            var ids = _config.KnownNames.Where(k => Key(k.Value) == key).Select(k => k.Key).ToList();
            foreach (var id in ids)
            {
                var wasThere = InstanceContacts.Remove(id);
                wasThere |= PendingAlert.RemoveAll(p => p.Id == id) > 0;
                if (wasThere)
                {
                    LastAlertIds.Remove(id);
                    AlertSerial++;
                    Logger.Instance.LogMessage(TracingLevel.INFO, $"Beeper : {NameOf(id)} retiré de l'instance ({why})");
                }
            }
        }

        private static void AddWingMate(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || _wingWindow == null) return;
            WingRoster.Add(Key(name));
            _wingWindow.Names.Add(Key(name));
            if (!_displayNames.ContainsKey(Key(name))) _displayNames[Key(name)] = name.Trim();
            TryQuickLink(_wingWindow, "escadrille");
        }

        private static void CloseWing()
        {
            if (_wingWindow == null) return;
            _wingWindow.ClosedUtc = DateTime.UtcNow;
            ClosingWindows.Add(_wingWindow);
            _wingWindow = null;
            WingRoster.Clear();
        }

        private static void ObserveInInstance(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;

            var key = Key(name);
            if (!_instanceWindow.Names.Add(key)) return; // déjà noté pour cette instance

            // Nom pas encore relié : on apprendra à la fermeture de l'instance
            if (!_config.KnownNames.Values.Any(v => Key(v) == key))
            {
                Logger.Instance.LogMessage(TracingLevel.INFO, "Beeper : joueur vu dans l'instance, à relier : " + name.Trim());
            }

            // On garde le nom tel qu'il est écrit dans le jeu
            if (!_displayNames.ContainsKey(key)) _displayNames[key] = name.Trim();

            TryQuickLink(_instanceWindow, "instance");
        }

        /// <summary>
        /// Lien immédiat, sans attendre la fermeture de la fenêtre : un seul nom pas encore relié
        /// et un seul numéro pas encore relié dans la même fenêtre (ex. un ami ciblé seul dans l'instance,
        /// ou un ami qui rejoint l'escadrille). Le recoupement à la fermeture reste en place pour les autres cas.
        /// </summary>
        private static void TryQuickLink(Window w, string where)
        {
            if (w == null) return;

            var names = w.Names.Where(n => !_config.KnownNames.Values.Any(v => Key(v) == n)).ToList();
            if (names.Count != 1) return;

            var ids = w.Ids.Where(id => !_config.KnownNames.ContainsKey(id)).ToList();
            if (ids.Count != 1) return;

            // Doit rester cohérent avec les observations précédentes de ce nom
            List<long> previous;
            if (_config.NameCandidates.TryGetValue(names[0], out previous) && previous.Count > 0 && !previous.Contains(ids[0])) return;

            Logger.Instance.LogMessage(TracingLevel.INFO, $"Beeper : lien immédiat ({where})");
            Learn(names[0], ids[0]);
        }

        private static readonly Dictionary<string, string> _displayNames = new Dictionary<string, string>();

        // ---- Apprentissage nom <-> numéro ----

        private static void ResolveClosedWindows(bool all)
        {
            var now = DateTime.UtcNow;

            foreach (var w in ClosingWindows.ToList())
            {
                var grace = w.Wing ? WingGrace : InstanceGrace;
                if (!all && now - w.ClosedUtc < grace) continue;

                ClosingWindows.Remove(w);

                if (w.Names.Count == 0 || w.Ids.Count == 0) continue;

                foreach (var name in w.Names) Observe(name, w.Ids);
            }
        }

        /// <summary>Le joueur "name" est l'un des numéros "ids" : on recoupe avec les observations précédentes.</summary>
        private static void Observe(string key, HashSet<long> ids)
        {
            // Déjà relié : rien à apprendre
            if (_config.KnownNames.Values.Any(v => Key(v) == key)) return;

            // Les numéros déjà reliés à un autre nom sont exclus
            var possible = new HashSet<long>(ids.Where(id => !_config.KnownNames.ContainsKey(id)));
            if (possible.Count == 0) return;

            List<long> previous;
            if (_config.NameCandidates.TryGetValue(key, out previous) && previous.Count > 0)
            {
                var both = previous.Where(possible.Contains).ToList();

                // Aucun numéro commun : une observation était fausse (historique écrit trop tard), on repart de la nouvelle
                _config.NameCandidates[key] = both.Count > 0 ? both : possible.ToList();
            }
            else
            {
                _config.NameCandidates[key] = possible.ToList();
            }

            _dirty = true;

            if (_config.NameCandidates[key].Count == 1) Learn(key, _config.NameCandidates[key][0]);
        }

        private static void Learn(string key, long id)
        {
            string display;
            if (!_displayNames.TryGetValue(key, out display))
            {
                display = _config.GameFriends.FirstOrDefault(n => Key(n) == key) ?? key;
            }

            _config.KnownNames[id] = display;
            _config.NameCandidates.Remove(key);
            _dirty = true;

            Logger.Instance.LogMessage(TracingLevel.INFO, $"Beeper : relié {display} = {id}" + (_gameFriendKeys.Contains(key) ? " (ami du jeu)" : ""));

            // Ce numéro n'est plus possible pour les autres noms : d'autres liens peuvent se déduire en cascade
            foreach (var other in _config.NameCandidates.Keys.ToList())
            {
                List<long> list;
                if (!_config.NameCandidates.TryGetValue(other, out list)) continue; // déjà relié pendant la cascade
                if (list.Remove(id) && list.Count == 1) Learn(other, list[0]);
            }

            RefreshFriendFlags();
            OnLinkedInInstance(id);
        }

        /// <summary>Un joueur présent dans l'instance vient d'être reconnu comme ami : l'alerte passe en mode ami.</summary>
        private static void OnLinkedInInstance(long id)
        {
            if (!InstanceContacts.ContainsKey(id) || !IsFriend(id)) return;

            if (LastAlertIds.Contains(id))
            {
                LastAlertFriendly = LastAlertIds.All(IsFriend);
                LastAlertLabel = string.Join(", ", LastAlertIds.Select(NameOf));
                AlertSerial++;
            }

            Logger.Instance.LogMessage(TracingLevel.INFO, "Beeper : ami reconnu dans l'instance : " + NameOf(id));

            // Confirmation sonore : le son ami (sauf Beeper éteint ou alerte ami muette)
            if (_config.Enabled && !_config.FriendMuted)
            {
                _lastSoundUtc = DateTime.UtcNow;
                _lastSoundFriendly = true;
                PlaySound(SoundPath(_config.FriendSound, DefaultFriendSound), _config.FriendVolume);
            }
        }

        private static void RefreshFriendFlags()
        {
            foreach (var id in InstanceContacts.Keys.ToList()) InstanceContacts[id] = IsFriend(id);
        }

        // ---- Lecture des fichiers d'historique ----

        private static void Scan()
        {
            // Une seule lecture à la fois (minuterie et surveillance peuvent se chevaucher)
            if (Interlocked.Exchange(ref _scanning, 1) == 1) return;

            try
            {
                var dir = HistoryDirectory;
                HistoryAvailable = Directory.Exists(dir);
                if (!HistoryAvailable) return;

                EnsureWatcher();

                foreach (var path in Directory.GetFiles(dir, "Commander*.cmdrHistory"))
                {
                    DateTime lastWrite;
                    try { lastWrite = File.GetLastWriteTimeUtc(path); }
                    catch { continue; }

                    HistoryFile known;
                    lock (Sync) Files.TryGetValue(path, out known);

                    if (known != null && known.LastWrite == lastWrite) continue;

                    var meetings = ReadHistory(path);
                    if (meetings == null) continue; // fichier en cours d'écriture : on réessaiera au prochain passage

                    if (known == null)
                    {
                        // Nouveau fichier (démarrage, autre compte) : simple mémorisation, pas d'alerte sur l'historique
                        var file = new HistoryFile { LastWrite = lastWrite };
                        foreach (var m in meetings) Remember(file, m);
                        lock (Sync) Files[path] = file;
                        continue;
                    }

                    var fresh = new List<Meeting>();

                    lock (Sync)
                    {
                        var previousMax = known.MaxTime;
                        var now = DateTime.UtcNow;

                        foreach (var m in meetings)
                        {
                            DateTime old;
                            var isNew = !known.Seen.TryGetValue(m.Id, out old) || m.Time > old;

                            // Seules les entrées au moins aussi récentes que la plus récente déjà vue comptent :
                            // une réécriture de vieilles entrées par le jeu ne déclenche rien
                            if (isNew && m.Time >= previousMax)
                            {
                                if (HasTag(m, "Met")) fresh.Add(m);

                                // Numéros apparus : pour l'apprentissage, dans l'instance en cours et celles qui viennent de se fermer
                                if (HasTag(m, "Met"))
                                {
                                    _instanceWindow.Ids.Add(m.Id);
                                    foreach (var w in ClosingWindows.Where(w => !w.Wing && now - w.ClosedUtc < InstanceGrace)) w.Ids.Add(m.Id);
                                }

                                if (HasTag(m, "WingMember"))
                                {
                                    _wingWindow?.Ids.Add(m.Id);
                                    foreach (var w in ClosingWindows.Where(w => w.Wing && now - w.ClosedUtc < WingGrace)) w.Ids.Add(m.Id);
                                }
                            }

                            Remember(known, m);
                        }

                        known.LastWrite = lastWrite;

                        // Nouveaux numéros : un lien immédiat est peut-être possible (avant l'alerte, qui sonnera alors en mode ami)
                        TryQuickLink(_instanceWindow, "instance");
                        TryQuickLink(_wingWindow, "escadrille");
                    }

                    if (fresh.Count > 0) OnNewContacts(fresh);
                }
            }
            catch (Exception ex)
            {
                // Jamais d'arrêt du service : on journalise et on continue au prochain passage
                Logger.Instance.LogMessage(TracingLevel.ERROR, "Beeper Scan " + ex);
            }
            finally
            {
                Interlocked.Exchange(ref _scanning, 0);
            }
        }

        private static bool HasTag(Meeting m, string tag)
        {
            return m.Tags.Any(t => t.Equals(tag, StringComparison.OrdinalIgnoreCase));
        }

        private static void Remember(HistoryFile file, Meeting m)
        {
            DateTime old;
            if (!file.Seen.TryGetValue(m.Id, out old) || m.Time > old) file.Seen[m.Id] = m.Time;
            if (m.Time > file.MaxTime) file.MaxTime = m.Time;
        }

        private static List<Meeting> ReadHistory(string path)
        {
            try
            {
                string text;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(fs, Encoding.UTF8))
                {
                    text = reader.ReadToEnd();
                }

                if (string.IsNullOrWhiteSpace(text)) return new List<Meeting>();

                var root = JObject.Parse(text);
                var list = new List<Meeting>();

                if (!(root["Interactions"] is JArray items)) return list;

                foreach (var item in items.OfType<JObject>())
                {
                    var id = item.Value<long?>("CommanderID");
                    var epoch = item.Value<long?>("Epoch");
                    if (id == null || epoch == null) continue;

                    var tags = (item["Interactions"] as JArray)?.Select(t => t.ToString()).ToList() ?? new List<string>();

                    foreach (var tag in tags)
                    {
                        if (TagsLogged.Add(tag)) Logger.Instance.LogMessage(TracingLevel.INFO, "Beeper : étiquette d'historique rencontrée : " + tag);
                    }

                    // Epoch = secondes UTC depuis le 01/01/1601
                    DateTime time;
                    try { time = new DateTime(1601, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(epoch.Value); }
                    catch { continue; }

                    list.Add(new Meeting { Id = id.Value, Time = time, Tags = tags });
                }

                return list;
            }
            catch (IOException)
            {
                return null; // verrouillé par le jeu
            }
            catch (JsonException)
            {
                return null; // écriture incomplète
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.WARN, $"Beeper : lecture impossible de {Path.GetFileName(path)} : {ex.Message}");
                return null;
            }
        }

        // ---- Alerte ----

        private static bool IsFriend(long id)
        {
            string name;
            return _config.UseGameFriends && _config.KnownNames.TryGetValue(id, out name) && _gameFriendKeys.Contains(Key(name));
        }

        private static string NameOf(long id)
        {
            string name;
            if (_config.KnownNames.TryGetValue(id, out name) && !string.IsNullOrWhiteSpace(name)) return name;
            return "CMDR #" + id;
        }

        private static bool IsWingMate(long id)
        {
            string name;
            return WingRoster.Count > 0 && _config.KnownNames.TryGetValue(id, out name) && WingRoster.Contains(Key(name));
        }

        /// <summary>Nouvelles entrées "Met" de l'historique : tri, puis alerte après un court délai.</summary>
        private static void OnNewContacts(List<Meeting> fresh)
        {
            lock (Sync)
            {
                var now = DateTime.UtcNow;
                var keep = new List<Meeting>();

                foreach (var m in fresh)
                {
                    // Déjà signalé dans cette instance : le jeu réécrit simplement son entrée
                    if (InstanceContacts.ContainsKey(m.Id) || SilencedIds.Contains(m.Id) || PendingAlert.Any(p => p.Id == m.Id)) continue;

                    // Joueur de l'instance qu'on vient de quitter : écriture de sortie, pas une arrivée
                    if (now < _leftInstanceUntilUtc && LeftInstanceIds.Contains(m.Id))
                    {
                        // Pas affiché (il n'est peut-être plus là, ex. déconnecté), et ses réécritures suivantes ne sonnent pas non plus
                        SilencedIds.Add(m.Id);
                        Logger.Instance.LogMessage(TracingLevel.INFO, "Beeper : ignoré (instance quittée) : " + NameOf(m.Id));
                        continue;
                    }

                    InstanceContacts[m.Id] = IsFriend(m.Id);

                    // Membre de l'escadrille : présent mais pas d'alerte
                    if (_config.IgnoreWingMates && IsWingMate(m.Id))
                    {
                        Logger.Instance.LogMessage(TracingLevel.INFO, "Beeper : membre de l'escadrille dans l'instance, pas d'alerte : " + NameOf(m.Id));
                        continue;
                    }

                    keep.Add(m);
                }

                if (keep.Count == 0) return;

                PendingAlert.AddRange(keep);
                _pendingDueUtc = now + AlertDelay;

                if (_alertTimer == null) _alertTimer = new Timer(_ => FirePendingAlert(), null, Timeout.Infinite, Timeout.Infinite);
                _alertTimer.Change(AlertDelay, Timeout.InfiniteTimeSpan);
            }
        }

        private static void FirePendingAlert()
        {
            bool allFriendly, playSound = false;
            string label, sound = null;
            int volume = 0;

            lock (Sync)
            {
                if (PendingAlert.Count == 0) return;

                // Un joueur ajouté entre-temps repousse l'alerte
                if (DateTime.UtcNow < _pendingDueUtc - TimeSpan.FromMilliseconds(50))
                {
                    _alertTimer.Change(_pendingDueUtc - DateTime.UtcNow, Timeout.InfiniteTimeSpan);
                    return;
                }

                var fresh = PendingAlert.ToList();
                PendingAlert.Clear();

                // Un seul son pour tous les joueurs arrivés ensemble (entrée dans une instance déjà peuplée)
                allFriendly = fresh.All(m => IsFriend(m.Id));
                label = string.Join(", ", fresh.Select(m => NameOf(m.Id)));

                Logger.Instance.LogMessage(TracingLevel.INFO, $"Beeper : {(allFriendly ? "ami(s)" : "CMDR")} dans l'instance : {label}" +
                                                              $" [{string.Join(" | ", fresh.Select(m => m.Id + ":" + string.Join(",", m.Tags)))}]" +
                                                              (_config.Enabled ? "" : " (Beeper éteint)"));

                LastAlertFriendly = allFriendly;
                LastAlertLabel = label;
                LastAlertIds.Clear();
                foreach (var m in fresh) LastAlertIds.Add(m.Id);
                AlertSerial++;

                if (_config.Enabled)
                {
                    // 5 s minimum entre deux sons, sauf un CMDR qui arrive juste après le son d'un ami : joué tout de suite
                    var now = DateTime.UtcNow;
                    var inCooldown = (now - _lastSoundUtc).TotalSeconds < CooldownSeconds;
                    playSound = !inCooldown || (!allFriendly && _lastSoundFriendly);

                    // Alerte ami muette : rien n'est joué (et le délai entre deux sons n'est pas consommé)
                    if (allFriendly && _config.FriendMuted) playSound = false;

                    if (playSound)
                    {
                        _lastSoundUtc = now;
                        _lastSoundFriendly = allFriendly;
                    }

                    sound = SoundPath(allFriendly ? _config.FriendSound : _config.CmdrSound, allFriendly ? DefaultFriendSound : DefaultCmdrSound);
                    volume = allFriendly ? _config.FriendVolume : _config.CmdrVolume;
                }
            }

            if (playSound) PlaySound(sound, volume);
        }

        // ---- Sons ----

        public static string SoundDirectory => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Sounds", "Beeper");

        /// <summary>Sons disponibles : tous les .wav et .mp3 de Sounds\Beeper, par ordre alphabétique.</summary>
        public static List<string> AvailableSounds()
        {
            try
            {
                if (!Directory.Exists(SoundDirectory)) return new List<string>();

                return Directory.GetFiles(SoundDirectory)
                    .Where(f => f.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                    .Select(Path.GetFileName)
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.WARN, "Beeper : liste des sons illisible : " + ex.Message);
                return new List<string>();
            }
        }

        private static string SoundPath(string fileName, string defaultName)
        {
            var path = Path.Combine(SoundDirectory, fileName ?? "");
            if (!string.IsNullOrWhiteSpace(fileName) && File.Exists(path)) return path;

            Logger.Instance.LogMessage(TracingLevel.WARN, "Beeper : son introuvable (" + fileName + "), son par défaut utilisé");
            return Path.Combine(SoundDirectory, defaultName);
        }

        /// <summary>Nom affiché d'un son : le nom du fichier sans extension, en majuscules.</summary>
        public static string DisplayName(string fileName)
        {
            return Path.GetFileNameWithoutExtension(fileName ?? "").ToUpperInvariant();
        }

        public static void GetSoundSettings(bool friend, out string fileName, out int volume)
        {
            lock (Sync)
            {
                fileName = friend ? _config.FriendSound : _config.CmdrSound;
                volume = friend ? _config.FriendVolume : _config.CmdrVolume;
            }
        }

        /// <summary>Passe au son suivant de la liste pour l'alerte CMDR ou ami, le joue et l'enregistre.</summary>
        public static string NextSound(bool friend)
        {
            if (friend && FriendMuted)
            {
                ToggleFriendMute();
                lock (Sync) return _config.FriendSound;
            }

            var list = AvailableSounds();
            string chosen;
            int volume;

            lock (Sync)
            {
                var current = friend ? _config.FriendSound : _config.CmdrSound;
                if (list.Count == 0) return current;

                var index = list.FindIndex(f => f.Equals(current, StringComparison.OrdinalIgnoreCase));
                chosen = list[(index + 1) % list.Count];

                if (friend) _config.FriendSound = chosen;
                else _config.CmdrSound = chosen;

                volume = friend ? _config.FriendVolume : _config.CmdrVolume;
                SaveConfig();
            }

            Logger.Instance.LogMessage(TracingLevel.INFO, "Beeper : son " + (friend ? "ami" : "CMDR") + " = " + chosen);
            PlaySound(Path.Combine(SoundDirectory, chosen), volume);
            return chosen;
        }

        /// <summary>Volume de l'alerte CMDR ou ami par pas de 10 %, joue le son au nouveau volume et l'enregistre.</summary>
        public static int ChangeVolume(bool friend, int delta)
        {
            string sound;
            int volume;

            lock (Sync)
            {
                volume = Math.Max(0, Math.Min(100, (friend ? _config.FriendVolume : _config.CmdrVolume) + delta));
                volume = (int) Math.Round(volume / 10.0) * 10;

                if (friend) _config.FriendVolume = volume;
                else _config.CmdrVolume = volume;

                sound = SoundPath(friend ? _config.FriendSound : _config.CmdrSound, friend ? DefaultFriendSound : DefaultCmdrSound);
                SaveConfig();
            }

            PlaySound(sound, volume);
            return volume;
        }

        /// <summary>Lecture indépendante du mixeur du plugin : accepte .wav et .mp3 (fréquence, mono/stéréo) avec réglage du volume.</summary>
        public static void PlaySound(string path, int volume)
        {
            Task.Run(() =>
            {
                AudioFileReader reader = null;
                WaveOutEvent output = null;

                try
                {
                    reader = new AudioFileReader(path) { Volume = Math.Max(0, Math.Min(100, volume)) / 100f };
                    output = new WaveOutEvent();
                    output.Init(reader);

                    var o = output;
                    var r = reader;
                    output.PlaybackStopped += (s, a) =>
                    {
                        o.Dispose();
                        r.Dispose();
                    };

                    output.Play();
                }
                catch (Exception ex)
                {
                    Logger.Instance.LogMessage(TracingLevel.ERROR, "Beeper : lecture du son impossible " + path + " : " + ex.Message);
                    output?.Dispose();
                    reader?.Dispose();
                }
            });
        }

        // ---- Commandes des touches ----

        /// <summary>Alerte ami muette (aucun son quand il n'y a que des amis dans l'instance).</summary>
        public static bool FriendMuted
        {
            get { lock (Sync) return _config.FriendMuted; }
        }

        /// <summary>Appui long sur la touche Beeper Sound ami : coupe ou rétablit le son de l'alerte ami.</summary>
        public static bool ToggleFriendMute()
        {
            string sound;
            int volume;
            bool muted;

            lock (Sync)
            {
                _config.FriendMuted = !_config.FriendMuted;
                muted = _config.FriendMuted;
                sound = SoundPath(_config.FriendSound, DefaultFriendSound);
                volume = _config.FriendVolume;
                SaveConfig();
            }

            Logger.Instance.LogMessage(TracingLevel.INFO, "Beeper : alerte ami " + (muted ? "muette" : "sonore"));

            // Son rétabli : on le fait entendre, comme à chaque réglage
            if (!muted) PlaySound(sound, volume);
            return muted;
        }

        public static bool Toggle()
        {
            lock (Sync)
            {
                _config.Enabled = !_config.Enabled;
                SaveConfig();
                Logger.Instance.LogMessage(TracingLevel.INFO, "Beeper : " + (_config.Enabled ? "activé" : "désactivé"));
                return _config.Enabled;
            }
        }

        /// <summary>Réglage de l'inspecteur de propriétés de la touche BEEPER.</summary>
        public static void SetUseGameFriends(bool useGameFriends)
        {
            lock (Sync)
            {
                if (_config.UseGameFriends == useGameFriends) return;

                _config.UseGameFriends = useGameFriends;
                RefreshFriendFlags();
                SaveConfig();
            }
        }

        // ---- Liste d'amis du jeu depuis les journaux récents ----

        private static void BootstrapGameFriends()
        {
            try
            {
                var dir = Program.StandardDirectory.FullName;
                if (!Directory.Exists(dir)) return;

                var since = DateTime.Now.AddDays(-60);
                var files = new DirectoryInfo(dir).GetFiles("Journal.*.log").Where(f => f.LastWriteTime >= since).OrderBy(f => f.LastWriteTime).ToList();
                var count = 0;

                foreach (var file in files)
                {
                    using (var fs = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(fs, Encoding.UTF8))
                    {
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            if (line.IndexOf("\"Friends\"", StringComparison.Ordinal) < 0) continue;

                            try
                            {
                                var j = JObject.Parse(line);
                                if (j.Value<string>("event") != "Friends") continue;

                                lock (Sync) ApplyFriendStatus(j.Value<string>("Name"), j.Value<string>("Status"));
                                count++;
                            }
                            catch (JsonException)
                            {
                            }
                        }
                    }
                }

                lock (Sync)
                {
                    Logger.Instance.LogMessage(TracingLevel.INFO, $"Beeper : {files.Count} journaux lus, {count} événements d'amis, {_config.GameFriends.Count} amis du jeu connus, {_config.KnownNames.Count} joueurs reliés");
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.WARN, "Beeper : lecture des journaux impossible : " + ex.Message);
            }
        }

        // ---- Fichier de réglages partagé (toutes les touches, toutes les scènes) ----

        private static void LoadConfig()
        {
            try
            {
                if (!File.Exists(ConfigPath) && File.Exists(OldConfigPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                    File.Copy(OldConfigPath, ConfigPath);
                    Logger.Instance.LogMessage(TracingLevel.INFO, "Beeper : réglages repris de " + OldConfigPath);
                }

                if (File.Exists(ConfigPath))
                {
                    _config = JsonConvert.DeserializeObject<RadarConfig>(File.ReadAllText(ConfigPath, Encoding.UTF8)) ?? new RadarConfig();
                }
                else
                {
                    _config = new RadarConfig();
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.ERROR, "Beeper : réglages illisibles, valeurs par défaut : " + ex.Message);
                _config = new RadarConfig();
            }

            if (_config.GameFriends == null) _config.GameFriends = new List<string>();
            if (_config.KnownNames == null) _config.KnownNames = new Dictionary<long, string>();
            if (_config.NameCandidates == null) _config.NameCandidates = new Dictionary<string, List<long>>();
            if (string.IsNullOrWhiteSpace(_config.CmdrSound)) _config.CmdrSound = DefaultCmdrSound;
            if (string.IsNullOrWhiteSpace(_config.FriendSound)) _config.FriendSound = DefaultFriendSound;

            _gameFriendKeys = new HashSet<string>(_config.GameFriends.Select(Key));

            SaveConfig();
        }

        private static void SaveConfig()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                var tmp = ConfigPath + ".tmp";
                File.WriteAllText(tmp, JsonConvert.SerializeObject(_config, Formatting.Indented), Encoding.UTF8);
                if (File.Exists(ConfigPath)) File.Replace(tmp, ConfigPath, null);
                else File.Move(tmp, ConfigPath);
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.ERROR, "Beeper : enregistrement des réglages impossible : " + ex.Message);
            }
        }
    }
}
