using System;
using System.Collections.Generic;
using System.Linq;
using BarRaider.SdTools;
using EliteJournalReader;
using EliteJournalReader.Events;


namespace Elite
{
    public class EliteData
    {

        public static bool UnderAttack = false;
        public static DateTime LastUnderAttackEvent = DateTime.Now;
        public static string FsdTargetName { get; set; }
        public static int RemainingJumpsInRoute { get; set; }
        public static string StarClass { get; set; }
        public static string StarSystem { get; set; }

        // Proximité d'une station (déduite du journal : le jeu ne donne pas la distance) et état de la demande d'appontage
        public static volatile bool NearStation;
        public static string NearStationName = "";
        public static string DockingState = "";
        public static long DockingDeniedTicks = 0;
        public static readonly System.Collections.Generic.HashSet<long> CarrierSystems = new System.Collections.Generic.HashSet<long>();   // systèmes où un Fleet Carrier est présent (FSSSignalDiscovered, CarrierJump, CarrierLocation)
        // Rhino (SRV de minage) : détecté par le journal (LaunchSRV, SRVType "mev_rhino")
        public static volatile bool RhinoLaunched;
        // Nomad (lander01) : détecté par le journal (LaunchVessel). Status.json le signale comme un SRV (bit InSRV),
        // mais le jeu attend les touches du vaisseau
        public static volatile bool NomadLaunched;
        // Touches SHIP / DOCK du Nomad (Sequence Button à état) : le jeu ne journalise ni le renvoi / rappel du vaisseau,
        // ni l'acceptation de l'appontage. L'état suit l'appui et revient à false sur LaunchVessel, DockSRV, SRVDestroyed, Died, LoadGame.
        public static volatile bool NomadShipDismissed;
        public static volatile bool NomadDockRequested;
        public static void ResetNomadKeys() { NomadShipDismissed = false; NomadDockRequested = false; }
        public static double NomadFuelMax;                    // plus forte valeur de carburant vue depuis le LaunchVessel (capacité inconnue)
        // Touches SRV (_Buggy) seulement dans un vrai SRV ; le Nomad reçoit les touches du vaisseau
        public static bool UseSrvBindings { get { return StatusData.InSRV && !StatusData.InNomad; } }
        public static string SrvName = "";                   // SCARAB / SCORPION / RHINO (vide si inconnu)
        public static int SrvCargoCapacity;                   // tonnes (0 = inconnu)
        // Point de largage (position du vaisseau à la sortie de tout SRV)
        public static bool DropValid;
        public static double DropLat, DropLon, DropRadius;

        // Distance (m) et relèvement (degrés) de la position actuelle vers le point de largage ; false si inconnu
        public static bool TryGetDrop(out double distanceM, out double bearingDeg)
        {
            distanceM = 0; bearingDeg = 0;

            var s = StatusData;
            if (!DropValid || !s.HasLatLong || DropRadius <= 0) return false;

            var p1 = s.Latitude * Math.PI / 180.0; var p2 = DropLat * Math.PI / 180.0;
            var dl = (DropLon - s.Longitude) * Math.PI / 180.0;
            var dp = p2 - p1;

            var a = Math.Sin(dp / 2) * Math.Sin(dp / 2) + Math.Cos(p1) * Math.Cos(p2) * Math.Sin(dl / 2) * Math.Sin(dl / 2);
            distanceM = 2 * DropRadius * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));

            var y = Math.Sin(dl) * Math.Cos(p2);
            var x = Math.Cos(p1) * Math.Sin(p2) - Math.Sin(p1) * Math.Cos(p2) * Math.Cos(dl);
            bearingDeg = (Math.Atan2(y, x) * 180.0 / Math.PI + 360.0) % 360.0;
            return true;
        }

        public static int RhinoBurstSerial;                   // numéro de la rafale en cours
        public static int RhinoFullSerial = -1;               // rafale pendant laquelle la soute du Rhino s'est remplie
        // Une rafale qui s'arrête parce que la soute est pleine est tronquée : elle ne compte ni pour la qualité ni pour la couleur
        public static bool CurrentBurstTruncated { get { return RhinoFullSerial == RhinoBurstSerial && RhinoBurst < 12; } }
        public static int RhinoBurstSum;                      // tonnes des rafales terminées de la session
        public static int RhinoBurstCount;                    // nombre de rafales terminées de la session
        public static int RhinoPrevBurst;                     // taille de la dernière rafale terminée (0 = aucune)
        public static int RhinoBurst;                         // tonnes de la rafale en cours (une rafale = tonnes séparées de moins de 8 s)
        public static DateTime RhinoLastRefinedUtc = DateTime.MinValue;
        public static int RhinoRefined;                       // tonnes raffinées depuis la sortie du Rhino (MiningRefined)
        public const int RhinoCargoCapacity = 72;             // tonnes (fiche Frontier du Rhino)
        public const double RhinoFuelCapacity = 0.60;         // tonnes (mesuré : 0,5998 t = 99 % en jeu)
        public const int RhinoRefineryCapacity = 3;           // tonnes (indiqué par le joueur)
        public static long CarrierSystemAddress = -1;   // système où un Fleet Carrier a été signalé (journal : FSSSignalDiscovered)
        public static long SettlementBodyId = -1;
        public static string SettlementName = "";

        public static List<RouteItem> RouteList = new List<RouteItem>();


        public static int LimpetCount { get; set; } 

        // À pied : consommables du sac à dos (journal), grenade choisie, bouclier de combinaison
        public static readonly Dictionary<string, int> BackpackConsumables = new Dictionary<string, int>();
        public static volatile bool BackpackKnown;
        public static volatile string GrenadeType = "frag";   // frag, emp, shield
        public static volatile bool ToolIllegal;              // mode illégal de l'outil en main (suivi par le plugin, non fourni par le jeu)
        public static volatile string ToolWeapon = "";        // dernier outil vu, pour repasser en légal au changement d'outil
        public static volatile int SuitShieldState = -1;      // -1 inconnu, 0 coupé, 1 actif

        // Objets volés (illicites) portés dans le sac à dos : suivis d'après le journal (CollectItems avec Stolen = true)
        public static readonly Dictionary<string, int> StolenItems = new Dictionary<string, int>();

        public static bool HasStolenItems
        {
            get
            {
                lock (StolenItems)
                {
                    foreach (var n in StolenItems.Values) if (n > 0) return true;
                    return false;
                }
            }
        }

        public static void AddStolen(string name, int count)
        {
            if (string.IsNullOrEmpty(name) || count <= 0) return;

            lock (StolenItems)
            {
                var k = name.ToLowerInvariant();
                StolenItems[k] = (StolenItems.TryGetValue(k, out var n) ? n : 0) + count;
            }
        }

        public static void RemoveStolen(string name, int count)
        {
            if (string.IsNullOrEmpty(name) || count <= 0) return;

            lock (StolenItems)
            {
                var k = name.ToLowerInvariant();

                if (StolenItems.TryGetValue(k, out var n))
                {
                    if (n - count > 0) StolenItems[k] = n - count; else StolenItems.Remove(k);
                }
            }
        }

        public static int BackpackCount(string name)
        {
            lock (BackpackConsumables)
            {
                return BackpackConsumables.TryGetValue(name, out var n) ? n : 0;
            }
        }

        // Valeurs lues dans le journal (utilisées par le bouton "Info Display")
        public static double HullHealth { get; set; } = 1.0;      // 0.0 à 1.0 (vaisseau)
        public static double FuelMainCapacity { get; set; }       // tonnes
        public static double FuelReserveCapacity { get; set; }    // tonnes
        public static int CargoCapacity { get; set; }             // tonnes

        public class Status
        {
            public bool Docked { get; set; }
            public bool Landed { get; set; }
            public bool LandingGearDown { get; set; }
            public bool ShieldsUp { get; set; }
            public bool Supercruise { get; set; }
            public bool FlightAssistOff { get; set; }
            public bool HardpointsDeployed { get; set; }
            public bool InWing { get; set; }
            public bool LightsOn { get; set; }
            public bool CargoScoopDeployed { get; set; }
            public bool SilentRunning { get; set; }
            public bool ScoopingFuel { get; set; }
            public bool SrvHandbrake { get; set; }
            public bool SrvTurret { get; set; }
            public bool SrvUnderShip { get; set; }
            public bool SrvDriveAssist { get; set; }
            public bool FsdMassLocked { get; set; }
            public bool FsdCharging { get; set; }
            public bool FsdCooldown { get; set; }
            public bool LowFuel { get; set; }
            public bool Overheating { get; set; }
            public bool HasLatLong { get; set; }
            public bool IsInDanger { get; set; }
            public bool BeingInterdicted { get; set; }
            public bool InMainShip { get; set; }
            public bool InFighter { get; set; }
            public bool InSRV { get; set; }
            public bool InRhino { get; set; }
            public bool InNomad { get; set; }
            public bool RhinoRigsDeployed { get; set; }
            public bool HudInAnalysisMode { get; set; }
            public bool NightVision { get; set; }
            public bool AltitudeFromAverageRadius { get; set; }
            public bool FsdJump { get; set; }
            public bool SrvHighBeam { get; set; }

            public StatusFuel Fuel { get; set; } = new StatusFuel();
            // Dernier carburant connu du vaisseau (Status.json n'en donne pas en SRV / à pied)
            public StatusFuel ShipFuel { get; set; } = new StatusFuel();

            public double FuelCapacity { get; set; }

            public double Cargo { get; set; }
            public string LegalState { get; set; }
            public double JumpRange { get; set; }

            public int Firegroup { get; set; }
            public string DestinationName { get; set; } = "";
            public double Latitude { get; set; }
            public double Longitude { get; set; }
            public double Altitude { get; set; }
            public double Heading { get; set; }
            public string BodyName { get; set; }
            public double PlanetRadius { get; set; }
            public StatusGuiFocus GuiFocus { get; set; }

            public int[] Pips { get; set; } = new int[3];

            public bool OnFoot { get; set; }
            public bool InTaxi { get; set; }
            public bool InMulticrew { get; set; }
            public bool OnFootInStation { get; set; }
            public bool OnFootOnPlanet { get; set; }
            public bool AimDownSight { get; set; }
            public bool LowOxygen { get; set; }
            public bool LowHealth { get; set; }

            // À pied (Status.json) : 0.0 à 1.0, arme ou outil en main
            public double Health { get; set; }
            public double Oxygen { get; set; }
            public double Temperature { get; set; }          // Kelvin (Status.json, à pied)
            public bool TempHot { get; set; }                // chaud (Flags2 bit 9)
            public bool TempVeryHot { get; set; }            // très chaud (Flags2 bit 11)
            public bool TempCold { get; set; }               // froid (Flags2 bit 8)
            public bool TempVeryCold { get; set; }           // très froid (Flags2 bit 10)
            public string SelectedWeapon { get; set; } = "";
            public bool Cold { get; set; }
            public bool Hot { get; set; }
            public bool VeryCold { get; set; }
            public bool VeryHot { get; set; }
            public bool GlideMode { get; set; }
            public bool OnFootInHangar { get; set; }
            public bool OnFootSocialSpace { get; set; }
            public bool OnFootExterior { get; set; }
            public bool BreathableAtmosphere { get; set; }
            public bool TelepresenceMulticrew { get; set; }
            public bool PhysicalMulticrew { get; set; }
            public bool Fsdhyperdrivecharging { get; set; }
        }

        public static Status StatusData = new Status();

        // ------------------------------------------------------------------ Law & Disorder
        // Notoriété du vaisseau : le jeu l'affiche dans le cockpit mais ne la publie pas (ni journal, ni Status.json).
        // Le plugin marque le vaisseau actif comme notoire quand un crime avec prime est confirmé (CrimeConfirm),
        // par commandant (FID) et par vaisseau (ShipID), dans ship_notoriety.txt (dossier du plugin).
        public static string CommanderFid = "";
        public static string CurrentShipId = "";   // ShipID du dernier Loadout ("" = inconnu)
        private static HashSet<string> _notoriousShips;
        private static readonly object NotorietyLock = new object();

        private static string NotorietyFile => System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ship_notoriety.txt");

        private static void LoadNotoriety()
        {
            if (_notoriousShips != null) return;
            _notoriousShips = new HashSet<string>();
            try
            {
                if (System.IO.File.Exists(NotorietyFile))
                {
                    foreach (var line in System.IO.File.ReadAllLines(NotorietyFile))
                    {
                        if (!string.IsNullOrWhiteSpace(line)) _notoriousShips.Add(line.Trim());
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.ERROR, "LoadNotoriety " + ex.Message);
            }
        }

        private static void SaveNotoriety()
        {
            try
            {
                System.IO.File.WriteAllLines(NotorietyFile, _notoriousShips);
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.ERROR, "SaveNotoriety " + ex.Message);
            }
        }

        private static string ShipKey => CommanderFid + "|" + CurrentShipId;

        // Notoriété désactivée pour la 1.0 Alpha (mécanique du jeu récemment modifiée, pas assez testée) :
        // touche SYSTEM MAP sans icône de notoriété ni appui long, aucun fichier ship_notoriety.txt écrit.
        // Mettre à true pour la réactiver.
        public static readonly bool NotorietyEnabled = false;

        public static bool ShipNotorious
        {
            get
            {
                if (!NotorietyEnabled) return false;
                if (string.IsNullOrEmpty(CurrentShipId)) return false;
                lock (NotorietyLock)
                {
                    LoadNotoriety();
                    return _notoriousShips.Contains(ShipKey);
                }
            }
        }

        public static void SetShipNotorious(bool notorious)
        {
            if (!NotorietyEnabled) return;
            if (string.IsNullOrEmpty(CurrentShipId)) return;
            lock (NotorietyLock)
            {
                LoadNotoriety();
                var changed = notorious ? _notoriousShips.Add(ShipKey) : _notoriousShips.Remove(ShipKey);
                if (changed) SaveNotoriety();
            }
        }

        // Nettoyage chez un Record Cleaner : le jeu n'écrit AUCUN événement, seuls les crédits baissent (Status.json : Balance).
        // Docké à une station qui a un contact de la pègre (service UnderworldContact), avec un vaisseau notoire,
        // une baisse de crédits sans aucune dépense journalisée autour = nettoyage -> notoriété effacée.
        public static volatile bool DockedUnderworld;
        private static long _lastBalance = -1;
        private static DateTime _lastMoneyEventUtc = DateTime.MinValue;
        private static DateTime _pendingDropUtc = DateTime.MinValue;

        public static void NoteMoneyEvent()
        {
            _lastMoneyEventUtc = DateTime.UtcNow;
        }

        public static void OnBalance(long balance)
        {
            if (balance <= 0) return;   // solde absent du Status.json
            if (_lastBalance >= 0 && balance < _lastBalance && DockedUnderworld && ShipNotorious)
            {
                _pendingDropUtc = DateTime.UtcNow;   // à confirmer : aucune dépense journalisée dans les 3 s autour
            }
            _lastBalance = balance;
        }

        // Appelé toutes les secondes (touche SYSTEM MAP)
        public static void ProcessRecordCleaning()
        {
            if (_pendingDropUtc == DateTime.MinValue) return;
            if ((DateTime.UtcNow - _pendingDropUtc).TotalSeconds < 3) return;

            var explained = Math.Abs((_lastMoneyEventUtc - _pendingDropUtc).TotalSeconds) <= 3;
            _pendingDropUtc = DateTime.MinValue;

            if (!explained && DockedUnderworld)
            {
                Logger.Instance.LogMessage(TracingLevel.INFO, "Notoriété effacée : baisse de crédits non journalisée chez un contact de la pègre (Record Cleaner)");
                SetShipNotorious(false);
            }
        }

        private static bool HasUnderworld(Newtonsoft.Json.Linq.JToken services)
        {
            if (!(services is Newtonsoft.Json.Linq.JArray a)) return false;
            foreach (var x in a)
            {
                if (string.Equals((string) x, "UnderworldContact", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // Crime non confirmé (UCB) commis dans le système actuel : CommitCrime "Confirmed": false.
        // Effacé à la confirmation (le commandant devient Wanted), en quittant le système ou à la mort.
        public static volatile bool UnconfirmedCrime;

        public static void HandleNavRouteEvents(object sender, NavRouteEvent.NavRouteEventArgs info)
        {
            if (info?.Route == null || info.Route.Length < 2)
            {
                RouteList = new List<RouteItem>();
            }
            else
            {
                RouteList = info.Route.Select(
                    x => new RouteItem
                    {
                        StarClass = x.StarClass,
                        StarPos = x.StarPos,
                        StarSystem = x.StarSystem,
                        SystemAddress = x.SystemAddress,
                    }).Skip(1).ToList();

            }
        }

        public static void HandleCargoEvents(object sender, CargoEvent.CargoEventArgs evt)
        {
            if (evt?.Inventory != null && evt?.Vessel == "Ship")
            {
                EliteData.LimpetCount =
                  evt.Inventory.Where(x => x.Name.ToLower().Contains("drones")).Sum(x => x.Count);
            }
        }

        public static void HandleStatusEvents(object sender, StatusFileEvent evt)
        {
            StatusData.ShieldsUp = (evt.Flags & StatusFlags.ShieldsUp) != 0;
            StatusData.FlightAssistOff = (evt.Flags & StatusFlags.FlightAssistOff) != 0;
            StatusData.InWing = (evt.Flags & StatusFlags.InWing) != 0;
            StatusData.LightsOn = (evt.Flags & StatusFlags.LightsOn) != 0;
            StatusData.NightVision = (evt.Flags & StatusFlags.NightVision) != 0;
            StatusData.AltitudeFromAverageRadius = (evt.Flags & StatusFlags.AltitudeFromAverageRadius) != 0;
            StatusData.LowFuel = (evt.Flags & StatusFlags.LowFuel) != 0;
            StatusData.Overheating = (evt.Flags & StatusFlags.Overheating) != 0;
            StatusData.HasLatLong = (evt.Flags & StatusFlags.HasLatLong) != 0;
            StatusData.InMainShip = (evt.Flags & StatusFlags.InMainShip) != 0;
            StatusData.InFighter = (evt.Flags & StatusFlags.InFighter) != 0;
            StatusData.InSRV = (evt.Flags & StatusFlags.InSRV) != 0;
            StatusData.SrvDriveAssist = (evt.Flags & StatusFlags.SrvDriveAssist) != 0 && StatusData.InSRV;
            StatusData.SrvUnderShip = (evt.Flags & StatusFlags.SrvUnderShip) != 0 && StatusData.InSRV;
            StatusData.SrvTurret = (evt.Flags & StatusFlags.SrvTurret) != 0 && StatusData.InSRV;
            StatusData.SrvHandbrake = (evt.Flags & StatusFlags.SrvHandbrake) != 0 && StatusData.InSRV;
            StatusData.SrvHighBeam = (evt.Flags & StatusFlags.SrvHighBeam) != 0 && StatusData.InSRV;

            StatusData.Docked = (evt.Flags & StatusFlags.Docked) != 0;
            StatusData.Landed = (evt.Flags & StatusFlags.Landed) != 0;
            StatusData.LandingGearDown = (evt.Flags & StatusFlags.LandingGearDown) != 0;
            StatusData.CargoScoopDeployed = (evt.Flags & StatusFlags.CargoScoopDeployed) != 0;
            StatusData.SilentRunning = (evt.Flags & StatusFlags.SilentRunning) != 0;
            StatusData.ScoopingFuel = (evt.Flags & StatusFlags.ScoopingFuel) != 0;
            StatusData.IsInDanger = (evt.Flags & StatusFlags.IsInDanger) != 0;
            StatusData.BeingInterdicted = (evt.Flags & StatusFlags.BeingInterdicted) != 0;
            StatusData.HudInAnalysisMode = (evt.Flags & StatusFlags.HudInAnalysisMode) != 0;

            StatusData.FsdMassLocked = (evt.Flags & StatusFlags.FsdMassLocked) != 0;
            StatusData.FsdCharging = (evt.Flags & StatusFlags.FsdCharging) != 0;
            StatusData.FsdCooldown = (evt.Flags & StatusFlags.FsdCooldown) != 0;

            StatusData.Supercruise = (evt.Flags & StatusFlags.Supercruise) != 0;
            StatusData.FsdJump = (evt.Flags & StatusFlags.FsdJump) != 0;
            StatusData.HardpointsDeployed = (evt.Flags & StatusFlags.HardpointsDeployed) != 0 && !StatusData.Supercruise && !StatusData.FsdJump;

            StatusData.Fuel = evt.Fuel ?? new StatusFuel();

            var offShip = (evt.Flags & StatusFlags.InSRV) != 0 || (evt.Flags2 & MoreStatusFlags.OnFoot) != 0;

            if (evt.Fuel != null && !offShip)
            {
                StatusData.ShipFuel = evt.Fuel;
            }

            StatusData.Cargo = evt.Cargo;

            // Rhino : en SRV, le bit « cargo scoop » du Status.json signale les foreuses déployées
            StatusData.InRhino = StatusData.InSRV && RhinoLaunched;
            StatusData.InNomad = StatusData.InSRV && NomadLaunched;
            if (StatusData.InNomad && evt.Fuel != null)
            {
                var nomadFuel = evt.Fuel.FuelReservoir > 0 ? evt.Fuel.FuelReservoir : evt.Fuel.FuelMain;
                if (nomadFuel > NomadFuelMax) NomadFuelMax = nomadFuel;
            }
            if (StatusData.InRhino && evt.Cargo >= RhinoCargoCapacity - 0.5) RhinoFullSerial = RhinoBurstSerial;
            StatusData.RhinoRigsDeployed = StatusData.InRhino && (evt.Flags & StatusFlags.CargoScoopDeployed) != 0;

            StatusData.LegalState = evt.LegalState;
            OnBalance(evt.Balance);

            StatusData.Firegroup = evt.Firegroup;
            StatusData.DestinationName = evt.Destination.Name ?? "";
            StatusData.GuiFocus = evt.GuiFocus;

            StatusData.Latitude = evt.Latitude;
            StatusData.Longitude = evt.Longitude;
            StatusData.Altitude = evt.Altitude;
            StatusData.Heading = evt.Heading;
            StatusData.BodyName = evt.BodyName;
            StatusData.PlanetRadius = evt.PlanetRadius;

            StatusData.Pips[0] = evt.Pips.System;
            StatusData.Pips[1] = evt.Pips.Engine;
            StatusData.Pips[2] = evt.Pips.Weapons;

            StatusData.OnFoot = (evt.Flags2 & MoreStatusFlags.OnFoot) != 0;
            StatusData.InTaxi = (evt.Flags2 & MoreStatusFlags.InTaxi) != 0;
            StatusData.InMulticrew = (evt.Flags2 & MoreStatusFlags.InMulticrew) != 0;
            StatusData.OnFootInStation = (evt.Flags2 & MoreStatusFlags.OnFootInStation) != 0;
            StatusData.OnFootOnPlanet = (evt.Flags2 & MoreStatusFlags.OnFootOnPlanet) != 0;
            StatusData.AimDownSight = (evt.Flags2 & MoreStatusFlags.AimDownSight) != 0;
            StatusData.LowOxygen = (evt.Flags2 & MoreStatusFlags.LowOxygen) != 0;
            StatusData.LowHealth = (evt.Flags2 & MoreStatusFlags.LowHealth) != 0;

            StatusData.Health = evt.Health;
            StatusData.Oxygen = evt.Oxygen;
            StatusData.Temperature = evt.Temperature;
            StatusData.TempCold = (((long) evt.Flags2) & (1L << 8)) != 0;
            StatusData.TempVeryCold = (((long) evt.Flags2) & (1L << 10)) != 0;
            StatusData.TempHot = (((long) evt.Flags2) & (1L << 9)) != 0;
            StatusData.TempVeryHot = (((long) evt.Flags2) & (1L << 11)) != 0;

            var weapon = evt.SelectedWeapon ?? "";

            if (StatusData.OnFoot && weapon != StatusData.SelectedWeapon)
            {
                // Aide au réglage : on garde la trace des noms d'armes / d'outils renvoyés par le jeu
                Logger.Instance.LogMessage(TracingLevel.INFO,
                    "OnFoot SelectedWeapon=[" + weapon + "] Flags=0x" + ((long) evt.Flags).ToString("X") + " Flags2=0x" + ((long) evt.Flags2).ToString("X") +
                    " Health=" + evt.Health.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            }

            StatusData.SelectedWeapon = weapon;

            if (StatusData.OnFoot && StatusData.ShieldsUp) SuitShieldState = 1;
            StatusData.Cold = (evt.Flags2 & MoreStatusFlags.Cold) != 0;
            StatusData.Hot = (evt.Flags2 & MoreStatusFlags.Hot) != 0;
            StatusData.VeryCold = (evt.Flags2 & MoreStatusFlags.VeryCold) != 0;
            StatusData.VeryHot = (evt.Flags2 & MoreStatusFlags.VeryHot) != 0;

            StatusData.GlideMode = (evt.Flags2 & MoreStatusFlags.GlideMode) != 0;
            StatusData.OnFootInHangar = (evt.Flags2 & MoreStatusFlags.OnFootInHangar) != 0;
            StatusData.OnFootSocialSpace = (evt.Flags2 & MoreStatusFlags.OnFootSocialSpace) != 0;
            StatusData.OnFootExterior = (evt.Flags2 & MoreStatusFlags.OnFootExterior) != 0;
            StatusData.BreathableAtmosphere = (evt.Flags2 & MoreStatusFlags.BreathableAtmosphere) != 0;

            StatusData.TelepresenceMulticrew = (evt.Flags2 & MoreStatusFlags.TelepresenceMulticrew) != 0;
            StatusData.PhysicalMulticrew = (evt.Flags2 & MoreStatusFlags.PhysicalMulticrew) != 0;

            StatusData.Fsdhyperdrivecharging = (evt.Flags2 & MoreStatusFlags.Fsdhyperdrivecharging) != 0;
        }


        public static bool IsCarrierSystem(long systemAddress)
        {
            lock (CarrierSystems) return CarrierSystems.Contains(systemAddress);
        }

        public static void HandleEliteEvents(object sender, JournalEventArgs e)
        {
            var evt = ((JournalEventArgs) e).OriginalEvent.Value<string>("event");

            if (string.IsNullOrWhiteSpace(evt))
            {
                return;
            }

            // Toute dépense journalisée (Cost, Price, Bounty, Fine...) : sert à distinguer le nettoyage, qui n'en écrit aucune
            foreach (var prop in ((JournalEventArgs) e).OriginalEvent.Properties())
            {
                var propName = prop.Name;
                if (propName.IndexOf("Cost", StringComparison.OrdinalIgnoreCase) >= 0 || propName.IndexOf("Price", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    propName == "Bounty" || propName == "Fine" || propName == "Amount" || propName == "Deposit" || propName == "Jurisdictions")
                {
                    EliteData.NoteMoneyEvent();
                    break;
                }
            }

            switch (evt)
            {
                case "Location":
                    //When written: at startup, or when being resurrected at a station

                    var locationInfo = (LocationEvent.LocationEventArgs) e;
                    EliteData.DockedUnderworld = locationInfo.Docked && HasUnderworld(((JournalEventArgs) e).OriginalEvent["StationServices"]);

                    EliteData.StarSystem = locationInfo.StarSystem;

                    EliteData.NearStation = !locationInfo.Docked && locationInfo.BodyType == BodyType.Station;
                    EliteData.NearStationName = EliteData.NearStation ? locationInfo.Body : "";
                    EliteData.DockingState = "";
                    break;

                case "ApproachBody":
                    //    When written: when in Supercruise, and distance from planet drops to within the 'Orbital Cruise' zone
                    var approachBodyInfo = (ApproachBodyEvent.ApproachBodyEventArgs)e;

                    EliteData.StarSystem = approachBodyInfo.StarSystem;
                    break;

                case "LeaveBody":
                    //When written: when flying away from a planet, and distance increases above the 'Orbital Cruise' altitude
                    var leaveBodyInfo = (LeaveBodyEvent.LeaveBodyEventArgs)e;

                    EliteData.StarSystem = leaveBodyInfo.StarSystem;

                    EliteData.SettlementBodyId = -1;
                    EliteData.SettlementName = "";
                    EliteData.NearStation = false;
                    break;

                case "FSSSignalDiscovered":
                    var signalType = ((JournalEventArgs) e).OriginalEvent.Value<string>("SignalType") ?? "";
                    if (signalType.IndexOf("Carrier", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var carrierSignalSystem = ((JournalEventArgs) e).OriginalEvent.Value<long?>("SystemAddress") ?? -1;
                        if (carrierSignalSystem >= 0) lock (EliteData.CarrierSystems) EliteData.CarrierSystems.Add(carrierSignalSystem);
                        EliteData.CarrierSystemAddress = carrierSignalSystem;
                    }
                    break;

                case "ApproachSettlement":
                    // Colonie de surface : la demande d'appontage passe aussi par le panneau Contacts
                    var settlementInfo = (ApproachSettlementEvent.ApproachSettlementEventArgs)e;

                    EliteData.SettlementBodyId = settlementInfo.BodyID;
                    EliteData.SettlementName = settlementInfo.Name ?? "";
                    EliteData.NearStation = true;
                    EliteData.NearStationName = EliteData.SettlementName;
                    break;

                case "Backpack":
                    var backpackInfo = (BackPackEvent.BackPackEventArgs)e;

                    lock (EliteData.BackpackConsumables)
                    {
                        EliteData.BackpackConsumables.Clear();

                        foreach (var c in backpackInfo.Consumables ?? new BackPackEvent.BackPackEventArgs.Consumable[0])
                        {
                            if (!string.IsNullOrEmpty(c.Name)) EliteData.BackpackConsumables[c.Name.ToLowerInvariant()] = c.Count;
                        }
                    }

                    EliteData.BackpackKnown = true;
                    break;

                case "CollectItems":
                    // Objet ramassé : "Stolen": true quand il appartient à quelqu'un d'autre
                    if (((JournalEventArgs) e).OriginalEvent.Value<bool?>("Stolen") == true)
                    {
                        EliteData.AddStolen(((JournalEventArgs) e).OriginalEvent.Value<string>("Name"), ((JournalEventArgs) e).OriginalEvent.Value<int?>("Count") ?? 1);
                    }
                    break;

                case "DropItems":
                    EliteData.RemoveStolen(((JournalEventArgs) e).OriginalEvent.Value<string>("Name"), ((JournalEventArgs) e).OriginalEvent.Value<int?>("Count") ?? 1);
                    break;

                case "BackpackChange":
                    var backpackChange = (BackPackChangeEvent.BackPackChangeEventArgs)e;

                    // Objets retirés du sac (rangés, vendus, utilisés) : ils ne sont plus volés sur nous
                    if (((JournalEventArgs) e).OriginalEvent["Removed"] is Newtonsoft.Json.Linq.JArray removedItems)
                    {
                        foreach (var r in removedItems)
                        {
                            var removedItem = r as Newtonsoft.Json.Linq.JObject;
                            if (removedItem != null) EliteData.RemoveStolen(removedItem.Value<string>("Name"), removedItem.Value<int?>("Count") ?? 1);
                        }
                    }

                    lock (EliteData.BackpackConsumables)
                    {
                        foreach (var it in backpackChange.Added ?? new BackPackChangeEvent.BackPackChangeEventArgs.Item[0])
                        {
                            if (!string.Equals(it.Type, "Consumable", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(it.Name)) continue;
                            var k = it.Name.ToLowerInvariant();
                            EliteData.BackpackConsumables[k] = (EliteData.BackpackConsumables.TryGetValue(k, out var n) ? n : 0) + it.Count;
                        }

                        foreach (var it in backpackChange.Removed ?? new BackPackChangeEvent.BackPackChangeEventArgs.Item[0])
                        {
                            if (!string.Equals(it.Type, "Consumable", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(it.Name)) continue;
                            var k = it.Name.ToLowerInvariant();
                            EliteData.BackpackConsumables[k] = Math.Max(0, (EliteData.BackpackConsumables.TryGetValue(k, out var n) ? n : 0) - it.Count);

                            // Une grenade lancée : on retient son type pour le bouton "grenade"
                            if (k == "amm_grenade_frag") EliteData.GrenadeType = "frag";
                            else if (k == "amm_grenade_emp") EliteData.GrenadeType = "emp";
                            else if (k == "amm_grenade_shield") EliteData.GrenadeType = "shield";
                        }
                    }
                    break;

                case "ShieldState":
                    EliteData.SuitShieldState = ((ShieldStateEvent.ShieldStateEventArgs)e).ShieldsUp ? 1 : 0;
                    break;

                case "LaunchVessel":
                    EliteData.ResetNomadKeys();
                    // Nomad (VesselType "lander01") : SRV pour Status.json, mais piloté avec les touches du vaisseau
                    var vesselType = ((JournalEventArgs) e).OriginalEvent.Value<string>("VesselType") ?? "";
                    if (vesselType.StartsWith("lander", StringComparison.OrdinalIgnoreCase))
                    {
                        EliteData.NomadLaunched = true;
                        EliteData.RhinoLaunched = false;
                        EliteData.SrvName = "NOMAD";
                        EliteData.SrvCargoCapacity = 0;
                        EliteData.DropValid = false;
                        EliteData.NomadFuelMax = 0;
                        StatusData.InNomad = StatusData.InSRV;
                    }
                    break;

                case "LaunchSRV":
                    EliteData.NomadLaunched = false;
                    StatusData.InNomad = false;
                    var srvType = ((JournalEventArgs) e).OriginalEvent.Value<string>("SRVType") ?? "";
                    EliteData.RhinoLaunched = srvType.IndexOf("rhino", StringComparison.OrdinalIgnoreCase) >= 0;

                    var srvLower = srvType.ToLowerInvariant();
                    if (srvLower.Contains("rhino")) { EliteData.SrvName = "RHINO"; EliteData.SrvCargoCapacity = RhinoCargoCapacity; }
                    else if (srvLower.Contains("testbuggy")) { EliteData.SrvName = "SCARAB"; EliteData.SrvCargoCapacity = 2; }
                    else if (srvLower.Contains("combat_multicrew")) { EliteData.SrvName = "SCORPION"; EliteData.SrvCargoCapacity = 4; }
                    else { EliteData.SrvName = ""; EliteData.SrvCargoCapacity = 0; }
                    // Point de largage enregistré pour tout SRV (touche DROP utilisable dans n'importe quel SRV)
                    EliteData.DropValid = StatusData.HasLatLong;
                    EliteData.DropLat = StatusData.Latitude;
                    EliteData.DropLon = StatusData.Longitude;
                    EliteData.DropRadius = StatusData.PlanetRadius;

                    if (EliteData.RhinoLaunched) { EliteData.RhinoBurst = 0; EliteData.RhinoPrevBurst = 0; EliteData.RhinoBurstSum = 0; EliteData.RhinoBurstCount = 0; EliteData.RhinoBurstSerial = 0; EliteData.RhinoFullSerial = -1; EliteData.RhinoLastRefinedUtc = DateTime.MinValue; }
                    break;

                case "DockSRV":
                case "SRVDestroyed":
                    EliteData.ResetNomadKeys();
                    EliteData.RhinoLaunched = false;
                    EliteData.NomadLaunched = false;
                    StatusData.InNomad = false;
                    EliteData.DropValid = false;
                    break;

                case "MiningRefined":
                    if (EliteData.RhinoLaunched)
                    {
                        var now = DateTime.UtcNow;
                        // Une rafale s'arrête après une pause de plus de 4 s, ou dès qu'elle atteint 12 t (maximum)
                        if ((now - EliteData.RhinoLastRefinedUtc).TotalSeconds > 4 || EliteData.RhinoBurst >= 12)
                        {
                            if (EliteData.RhinoBurst > 0 && !EliteData.CurrentBurstTruncated)
                            {
                                EliteData.RhinoPrevBurst = EliteData.RhinoBurst;
                                EliteData.RhinoBurstSum += EliteData.RhinoBurst;
                                EliteData.RhinoBurstCount++;
                            }

                            EliteData.RhinoBurstSerial++;
                            EliteData.RhinoBurst = 1;
                        }
                        else
                        {
                            EliteData.RhinoBurst++;
                        }
                        EliteData.RhinoLastRefinedUtc = now;
                        EliteData.RhinoRefined++;
                    }
                    break;

                case "Docked":
                    //    When written: when landing at landing pad in a space station, outpost, or surface settlement
                    var dockedInfo = (DockedEvent.DockedEventArgs)e;

                    EliteData.StarSystem = dockedInfo.StarSystem;
                    EliteData.DockedUnderworld = HasUnderworld(((JournalEventArgs) e).OriginalEvent["StationServices"]);

                    EliteData.NearStation = false;
                    EliteData.DockingState = "";
                    break;

                case "Undocked":
                    EliteData.DockedUnderworld = false;
                    EliteData.NearStation = true;
                    EliteData.NearStationName = ((UndockedEvent.UndockedEventArgs)e).StationName ?? "";
                    EliteData.DockingState = "";
                    break;

                case "DockingRequested":
                    EliteData.NearStationName = ((DockingRequestedEvent.DockingRequestedEventArgs)e).StationName ?? EliteData.NearStationName;
                    EliteData.DockingState = "REQ";
                    break;

                case "DockingGranted":
                    EliteData.DockingState = "OK";
                    break;

                case "DockingDenied":
                    EliteData.DockingState = "";
                    EliteData.DockingDeniedTicks = DateTime.Now.Ticks;
                    break;

                case "DockingCancelled":
                case "DockingTimeout":
                    EliteData.DockingState = "";
                    break;

                case "FSDJump":
                    //When written: when jumping from one star system to another
                    var fsdJumpInfo = (FSDJumpEvent.FSDJumpEventArgs)e;

                    EliteData.StarSystem = fsdJumpInfo.StarSystem;
                    EliteData.UnconfirmedCrime = false;   // l'UCB reste dans le système quitté

                    EliteData.NearStation = false;
                    EliteData.SettlementBodyId = -1;
                    EliteData.DockingState = "";
                    break;

                case "CarrierJump":

                    var carrierJumpInfo = (CarrierJumpEvent.CarrierJumpEventArgs)e;

                    EliteData.StarSystem = carrierJumpInfo.StarSystem;

                    // Le carrier vient d'arriver ici : on le retient pour ce système
                    var carrierJumpSystem = ((JournalEventArgs) e).OriginalEvent.Value<long?>("SystemAddress") ?? -1;
                    if (carrierJumpSystem >= 0) lock (EliteData.CarrierSystems) EliteData.CarrierSystems.Add(carrierJumpSystem);
                    break;

                case "CarrierLocation":
                    var carrierLocationSystem = ((JournalEventArgs) e).OriginalEvent.Value<long?>("SystemAddress") ?? -1;
                    if (carrierLocationSystem >= 0) lock (EliteData.CarrierSystems) EliteData.CarrierSystems.Add(carrierLocationSystem);
                    break;

                case "SupercruiseExit":
                    //When written: leaving supercruise for normal space
                    var supercruiseExitInfo = (SupercruiseExitEvent.SupercruiseExitEventArgs)e;

                    EliteData.StarSystem = supercruiseExitInfo.StarSystem;

                    if (supercruiseExitInfo.BodyType == BodyType.Station)
                    {
                        EliteData.NearStation = true;
                        EliteData.NearStationName = supercruiseExitInfo.Body;
                    }
                    else if (EliteData.SettlementBodyId >= 0 && supercruiseExitInfo.BodyID == EliteData.SettlementBodyId)
                    {
                        EliteData.NearStation = true;
                        EliteData.NearStationName = EliteData.SettlementName;
                    }
                    else if (supercruiseExitInfo.BodyType != BodyType.Station && EliteData.IsCarrierSystem(supercruiseExitInfo.SystemAddress))
                    {
                        // Un Fleet Carrier est signalé comme orbitant un corps (planète, lune ou étoile) : le journal donne ce corps et non une station
                        EliteData.NearStation = true;
                        EliteData.NearStationName = "CARRIER";
                    }
                    else
                    {
                        EliteData.NearStation = false;
                        EliteData.NearStationName = "";
                    }
                    EliteData.DockingState = "";
                    break;

                case "FSDTarget":
                    //When written: when selecting a star system to jump to
                    var fsdTargetInfo = (FSDTargetEvent.FSDTargetEventArgs)e;

                    EliteData.FsdTargetName = fsdTargetInfo.Name;

                    EliteData.RemainingJumpsInRoute = fsdTargetInfo.RemainingJumpsInRoute;

                    EliteData.StarClass = fsdTargetInfo.StarClass;

                    break;

                case "UnderAttack":
                    //    When written: when under fire(same time as the Under Attack voice message)

                    var underAttackInfo = (UnderAttackEvent.UnderAttackEventArgs)e;

                    if (underAttackInfo.Target == "You")
                    {
                        EliteData.UnderAttack = true;
                        EliteData.LastUnderAttackEvent = DateTime.Now;
                    }

                    break;

                case "Cargo":

                    //var cargoInfo = (CargoEvent.CargoEventArgs)e;
                    /*
                    if (cargoInfo.Vessel == "Ship")
                    {
                        if (cargoInfo.Inventory == null)
                        {
                            cargoInfo = Program.JournalWatcher.ReadCargoJson();
                        }

                        if (cargoInfo.Inventory != null)
                        {
                            EliteData.LimpetCount =
                              cargoInfo.Inventory.Where(x => x.Name.ToLower().Contains("drones")).Sum(x => x.Count);
                        }
                    }
                    */
                    break;

                case "Loadout":
                    //When written: at startup, when loading from main menu, or when switching ships, or after changing the ship's modules in Outfitting
                    var loadoutInfo = (LoadoutEvent.LoadoutEventArgs)e;

                    EliteData.CurrentShipId = Convert.ToString(loadoutInfo.ShipID, System.Globalization.CultureInfo.InvariantCulture);
                    EliteData.HullHealth = loadoutInfo.HullHealth;
                    EliteData.FuelMainCapacity = loadoutInfo.FuelCapacity.Main;
                    EliteData.FuelReserveCapacity = loadoutInfo.FuelCapacity.Reserve;
                    EliteData.CargoCapacity = loadoutInfo.CargoCapacity;
                    Countermeasures.OnLoadout(loadoutInfo.ShipID, loadoutInfo.Modules);
                    break;

                case "HullDamage":
                    //When written: when the hull health of the player ship (or of the fighter) changes
                    var hullDamageInfo = (HullDamageEvent.HullDamageEventArgs)e;

                    if (hullDamageInfo.PlayerPilot && !hullDamageInfo.Fighter)
                    {
                        // En SRV, le jeu n'écrit pas de HullDamage : seule la coque du vaisseau est suivie
                        EliteData.HullHealth = hullDamageInfo.Health;
                    }
                    break;

                case "BuyAmmo":
                    //Réapprovisionnement en munitions : un événement par module rechargé (le coût seul, sans le nom)
                    Countermeasures.OnRestock(e.Timestamp);
                    break;

                case "GameModeChange":
                    //Passage jeu normal <-> mode Opération : le vaisseau d'opération a son propre état premium
                    var gameModeInfo = (GameModeChangeEvent.GameModeChangeEventArgs)e;
                    Countermeasures.OnGameMode(gameModeInfo.GameMode);
                    break;

                case "Synthesis":
                    //Synthèse de munitions ("Chaff Basic", "Heat Sink Basic"...) : le stock concerné repasse au plein
                    var synthesisInfo = (SynthesisEvent.SynthesisEventArgs)e;
                    Countermeasures.OnSynthesis(synthesisInfo.Name);
                    break;

                case "RepairAll":
                    //When written: when repairing everything on the ship (hull included)
                    EliteData.HullHealth = 1.0;
                    break;

                case "LoadGame":
                case "Commander":
                    if (evt == "LoadGame")
                    {
                        // Nouvelle session de jeu : un Nomad lancé avant n'est plus connu (pas de LaunchVessel rejoué)
                        EliteData.NomadLaunched = false;
                        StatusData.InNomad = false;
                        EliteData.ResetNomadKeys();
                    }

                    // Commandant actif (plusieurs comptes peuvent jouer sur le même PC)
                    var fid = ((JournalEventArgs) e).OriginalEvent.Value<string>("FID");
                    if (!string.IsNullOrEmpty(fid) && fid != EliteData.CommanderFid)
                    {
                        EliteData.CommanderFid = fid;
                        EliteData.UnconfirmedCrime = false;
                    }
                    break;

                case "CommitCrime":
                    // Law & Disorder : un crime commis est d'abord non confirmé (UCB)
                    if (((JournalEventArgs) e).OriginalEvent["Jurisdictions"] is Newtonsoft.Json.Linq.JArray crimeJurisdictions)
                    {
                        foreach (var j in crimeJurisdictions)
                        {
                            if (j is Newtonsoft.Json.Linq.JObject jo && jo.Value<bool?>("Confirmed") == false) EliteData.UnconfirmedCrime = true;
                        }
                    }
                    break;

                case "CrimeConfirm":
                    // Crime confirmé par les autorités : le commandant est recherché (Status.json : Wanted)
                    // et le vaisseau prend de la notoriété si une prime a été confirmée
                    EliteData.UnconfirmedCrime = false;
                    if (((JournalEventArgs) e).OriginalEvent["Jurisdictions"] is Newtonsoft.Json.Linq.JArray confirmJurisdictions)
                    {
                        foreach (var j in confirmJurisdictions)
                        {
                            if (j is Newtonsoft.Json.Linq.JObject jo && (jo.Value<long?>("ConfirmedBounty") ?? 0) > 0)
                            {
                                EliteData.SetShipNotorious(true);
                                break;
                            }
                        }
                    }
                    break;

                case "Died":
                    EliteData.UnconfirmedCrime = false;
                    EliteData.ResetNomadKeys();

                    //var diedInfo = (DiedEvent.DiedEventArgs)e;

                    EliteData.LimpetCount = 0;
                    EliteData.RhinoLaunched = false;
                    EliteData.NomadLaunched = false;
                    StatusData.InNomad = false;

                    lock (EliteData.StolenItems) EliteData.StolenItems.Clear();   // le sac à dos est perdu à la mort

                    break;

                case "NavRouteClear":

                    EliteData.RouteList = new List<RouteItem>();
                    EliteData.RemainingJumpsInRoute = 0;

                    break;

            }

        }
    }

}