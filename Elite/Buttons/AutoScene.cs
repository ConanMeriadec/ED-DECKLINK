using BarRaider.SdTools;

namespace Elite.Buttons
{
    /// <summary>
    /// Bouton qui renvoie vers la scène Elite correspondant à l'état actuel
    /// (vaisseau, SRV ou à pied). À placer dans n'importe quelle autre scène.
    /// L'image et le titre se règlent dans StreamDock, comme pour un bouton Static.
    /// </summary>
    [PluginActionId("com.conandecklink.elite.autoscene")]
    public class AutoScene : EliteKeypadBase
    {
        public AutoScene(SDConnection connection, InitialPayload payload) : base(connection, payload)
        {
        }

        public override void KeyPressed(KeyPayload payload)
        {
        }

        // Changement de scène au RELÂCHEMENT : sinon le relâchement tombe sur la touche placée au même endroit
        // dans la nouvelle scène, et StreamDock déclenche cette touche (ex. Scene Shift vers une autre scène).
        public override void KeyReleased(KeyPayload payload)
        {
            StreamDeckCommon.ForceProfileResync(Connection);
        }

        public override void ReceivedSettings(ReceivedSettingsPayload payload)
        {
        }
    }
}
