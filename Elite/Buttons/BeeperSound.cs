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
    /// Sélecteur de son du BEEPER (alerte CMDR ou alerte ami) : chaque appui passe au son suivant
    /// de Sounds\Beeper, le joue et l'enregistre. Rouge pour CMDR, cyan pour ami.
    /// Alerte ami : un appui long (1,5 s) coupe le son de l'alerte (MUTED) ; un nouvel appui long, ou un appui court, le rétablit.
    /// </summary>
    [PluginActionId("com.conandecklink.elite.beepersound")]
    public class BeeperSound : EliteKeypadBase
    {
        protected class PluginSettings
        {
            // "cmdr" ou "friend"
            [JsonProperty(PropertyName = "target")] public string Target { get; set; } = "cmdr";
        }

        private const int ForceResendTicks = 15;

        private PluginSettings settings;
        private string _lastKey;
        private int _ticksSinceSend;

        public BeeperSound(SDConnection connection, InitialPayload payload) : base(connection, payload)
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

        private const int LongPressMs = 1500;
        private int _pressId;
        private bool _pressHandled;

        public override void KeyPressed(KeyPayload payload)
        {
            if (!Friend)
            {
                Beeper.NextSound(false);
                _lastKey = null;
                AsyncHelper.RunSync(HandleDisplay);
                return;
            }

            // Alerte ami : on attend de savoir si c'est un appui long (son coupé / rétabli) ou court (son suivant)
            var id = ++_pressId;
            _pressHandled = false;

            Task.Run(async () =>
            {
                await Task.Delay(LongPressMs);
                if (id != _pressId || _pressHandled) return;

                _pressHandled = true;
                Beeper.ToggleFriendMute();
                _lastKey = null;
                await HandleDisplay();
            });
        }

        public override void KeyReleased(KeyPayload payload)
        {
            if (!Friend || _pressHandled) return;

            _pressHandled = true;
            _pressId++;
            Beeper.NextSound(true);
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
                Beeper.GetSoundSettings(Friend, out var fileName, out _);

                var accent = Friend ? BeeperDraw.Cyan : BeeperDraw.Red;
                var top = Friend ? "FRIEND" : "CMDR";
                var name = Beeper.DisplayName(fileName);

                // Alerte ami muette : touche orange "MUTED"
                if (Friend && Beeper.FriendMuted)
                {
                    accent = BeeperDraw.Orange;
                    name = "MUTED";
                }

                var key = top + "|" + name;

                if (key == _lastKey && _ticksSinceSend < ForceResendTicks)
                {
                    _ticksSinceSend++;
                    return;
                }

                using (var bitmap = BeeperDraw.Render(accent, top, name, false))
                {
                    await Connection.SetImageAsync(BarRaider.SdTools.Tools.ImageToBase64(bitmap, true));
                }

                _lastKey = key;
                _ticksSinceSend = 0;
            }
            catch (Exception ex)
            {
                Logger.Instance.LogMessage(TracingLevel.FATAL, "BeeperSound HandleDisplay " + ex);
            }
        }
    }
}
