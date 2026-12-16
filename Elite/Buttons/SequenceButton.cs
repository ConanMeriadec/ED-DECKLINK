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
    /// </summary>
    [PluginActionId("com.conandecklink.elite.sequence")]
    public class SequenceButton : EliteKeypadBase
    {
        protected class PluginSettings
        {
            public static PluginSettings CreateDefaultSettings()
            {
                return new PluginSettings { Sequence = string.Empty };
            }

            [JsonProperty(PropertyName = "sequence")]
            public string Sequence { get; set; }
        }

        // Une seule séquence à la fois, toutes touches Sequence Button confondues
        private static volatile bool _running;

        private PluginSettings settings;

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
            }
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
                    KeySequence.Run(sequence, null, "SequenceButton");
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
        }
    }
}
