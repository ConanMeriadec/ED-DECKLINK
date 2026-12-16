using System;
using System.Threading.Tasks;
using BarRaider.SdTools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// ReSharper disable StringLiteralTypo

namespace Elite.Buttons
{
    /// <summary>
    /// Sequence Button : touche sans état qui rejoue une séquence de commandes Elite (touches du vaisseau) au relâchement,
    /// sans condition d'arrêt (ex. panneaux du Nomad : recall / dismiss, appontage au vaisseau, débarquement).
    /// Même syntaxe que Docking Request. L'icône et le titre viennent de la scène.
    /// État facultatif (réglage state) : shipDismiss (SHIP du Nomad) ou dockRequest (DOCK du Nomad).
    /// Le jeu ne journalise ni le renvoi du vaisseau ni l'acceptation de l'appontage : l'état suit l'appui
    /// (EliteData.NomadShipDismissed / NomadDockRequested) et le jeu le remet à zéro (LaunchVessel, DockSRV,
    /// SRVDestroyed, Died, LoadGame). primaryImage = état normal (orange), secondaryImage = action faite (cyan).
    /// </summary>
    [PluginActionId("com.conandecklink.elite.sequence")]
    public class SequenceButton : EliteKeypadBase
    {
        protected class PluginSettings
        {
            public static PluginSettings CreateDefaultSettings()
            {
                return new PluginSettings
                {
                    Sequence = string.Empty,
                    State = StateNone,
                    PrimaryImageFilename = string.Empty,
                    SecondaryImageFilename = string.Empty
                };
            }

            [JsonProperty(PropertyName = "sequence")]
            public string Sequence { get; set; }

            // none (défaut, sans état) / shipDismiss / dockRequest
            [JsonProperty(PropertyName = "state")]
            public string State { get; set; }

            [FilenameProperty]
            [JsonProperty(PropertyName = "primaryImage")]
            public string PrimaryImageFilename { get; set; }

            [FilenameProperty]
            [JsonProperty(PropertyName = "secondaryImage")]
            public string SecondaryImageFilename { get; set; }
        }

        private const string StateNone = "none";
        private const string StateShipDismiss = "shipDismiss";
        private const string StateDockRequest = "dockRequest";

        // Une seule séquence à la fois, toutes touches Sequence Button confondues
        private static volatile bool _running;

        private PluginSettings settings;
        private string _primaryFile;
        private string _secondaryFile;

        public SequenceButton(SDConnection connection, InitialPayload payload) : base(connection, payload)
        {
            if (payload.Settings == null || payload.Settings.Count == 0)
            {
                settings = PluginSettings.CreateDefaultSettings();
                Connection.SetSettingsAsync(JObject.FromObject(settings)).Wait();
            }
            else
            {
                settings = payload.Settings.ToObject<PluginSettings>();
                HandleFileNames();
                AsyncHelper.RunSync(HandleDisplay);
            }
        }

        private bool HasState
        {
            get { return settings.State == StateShipDismiss || settings.State == StateDockRequest; }
        }

        private void HandleFileNames()
        {
            _primaryFile = null;
            _secondaryFile = null;

            if (!HasState) return;

            _primaryFile = Tools.FileToBase64(settings.PrimaryImageFilename, true);
            _secondaryFile = Tools.FileToBase64(settings.SecondaryImageFilename, true);
        }

        // Séquence exécutée jusqu'au bout : mise à jour de l'état de la touche
        private void ApplyState()
        {
            switch (settings.State)
            {
                case StateShipDismiss:
                    EliteData.NomadShipDismissed = !EliteData.NomadShipDismissed;
                    break;

                case StateDockRequest:
                    EliteData.NomadDockRequested = true;
                    EliteData.NomadShipDismissed = false; // l'appontage fait revenir le vaisseau
                    break;
            }
        }

        private async Task HandleDisplay()
        {
            if (!HasState) return; // touche sans état : icône de la scène

            var done = settings.State == StateShipDismiss ? EliteData.NomadShipDismissed : EliteData.NomadDockRequested;
            var image = done ? _secondaryFile : _primaryFile;

            if (!string.IsNullOrWhiteSpace(image))
            {
                await Connection.SetImageAsync(image);
            }
        }

        public override async void OnTick()
        {
            base.OnTick();

            await HandleDisplay();
        }

        public override void KeyPressed(KeyPayload payload) { }

        public override void KeyReleased(KeyPayload payload)
        {
            if (Program.Binding == null || _running || StreamDeckCommon.InputRunning)
            {
                return;
            }

            var sequence = settings.Sequence;

            if (string.IsNullOrWhiteSpace(sequence))
            {
                AsyncHelper.RunSync(() => Connection.ShowAlert());
                return;
            }

            // Toutes les commandes de la séquence doivent avoir une touche clavier dans Elite
            var problem = KeySequence.Check(sequence);

            if (problem != null)
            {
                Logger.Instance.LogMessage(TracingLevel.WARN, "SequenceButton : " + problem);
                AsyncHelper.RunSync(() => Connection.ShowAlert());
                return;
            }

            _running = true;

            Task.Run(() =>
            {
                try
                {
                    if (KeySequence.Run(sequence, null, "SequenceButton"))
                    {
                        ApplyState();
                    }
                }
                catch (Exception ex)
                {
                    Logger.Instance.LogMessage(TracingLevel.FATAL, "SequenceButton " + ex);
                }
                finally
                {
                    _running = false;
                }
            });
        }

        public override void ReceivedSettings(ReceivedSettingsPayload payload)
        {
            BarRaider.SdTools.Tools.AutoPopulateSettings(settings, payload.Settings);
            HandleFileNames();

            AsyncHelper.RunSync(HandleDisplay);
        }
    }
}
