using System;
using System.Drawing;
using System.Threading.Tasks;
using BarRaider.SdTools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// ReSharper disable StringLiteralTypo

namespace Elite.Buttons
{
    /// <summary>
    /// Volume du BEEPER (alerte CMDR ou alerte ami, + ou -) : pas de 10 %, affiche le niveau,
    /// joue le son au nouveau volume et l'enregistre. Rouge pour CMDR, cyan pour ami.
    /// </summary>
    [PluginActionId("com.conandecklink.elite.beepervolume")]
    public class BeeperVolume : EliteKeypadBase
    {
        protected class PluginSettings
        {
            // "cmdr" ou "friend"
            [JsonProperty(PropertyName = "target")] public string Target { get; set; } = "cmdr";

            // "up" ou "down"
            [JsonProperty(PropertyName = "direction")] public string Direction { get; set; } = "up";
        }

        private const int Step = 10;
        private const int ForceResendTicks = 15;

        private PluginSettings settings;
        private string _lastKey;
        private int _ticksSinceSend;

        public BeeperVolume(SDConnection connection, InitialPayload payload) : base(connection, payload)
        {
            if (payload.Settings == null || payload.Settings.Count == 0)
            {
                settings = new PluginSettings();
                Connection.SetSettingsAsync(JObject.FromObject(settings)).Wait();
            }
            else
            {
                settings = payload.Settings.ToObject<PluginSettings>();
            }

            AsyncHelper.RunSync(HandleDisplay);
        }

        private bool Friend => string.Equals(settings.Target, "friend", StringComparison.OrdinalIgnoreCase);

        private bool Down => string.Equals(settings.Direction, "down", StringComparison.OrdinalIgnoreCase);

        public override void KeyPressed(KeyPayload payload)
        {
            Beeper.ChangeVolume(Friend, Down ? -Step : Step);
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
            _lastKey = null;
            AsyncHelper.RunSync(HandleDisplay);
        }

        private async Task HandleDisplay()
        {
            try
            {
                Beeper.GetSoundSettings(Friend, out _, out var volume);

                var accent = Friend ? BeeperDraw.Cyan : BeeperDraw.Red;
                var top = (Friend ? "FRIEND " : "CMDR ") + (Down ? "−" : "+");
                var center = volume + "%";
                var key = top + "|" + center;

                if (key == _lastKey && _ticksSinceSend < ForceResendTicks)
                {
                    _ticksSinceSend++;
                    return;
                }

                using (var bitmap = BeeperDraw.Render(accent, top, center, false))
                {
                    await Connection.SetImageAsync(BarRaider.SdTools.Tools.ImageToBase64(bitmap, true));
                }

                _lastKey = key;
                _ticksSinceSend = 0;
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.FATAL, "BeeperVolume HandleDisplay " + ex);
            }
        }
    }
}
