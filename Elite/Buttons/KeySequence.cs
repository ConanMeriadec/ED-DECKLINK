using System;
using System.Threading;
using BarRaider.SdTools;

// ReSharper disable StringLiteralTypo

namespace Elite.Buttons
{
    /// <summary>
    /// Séquence de commandes Elite (touches du vaisseau) : "Commande", "Commande N" (répétée N fois),
    /// "A+B" (A maintenue pendant l'appui sur B) et "wait N" (millisecondes), séparées par ";".
    /// Utilisée par Docking Request et Sequence Button.
    /// </summary>
    public static class KeySequence
    {
        private const int MaxStepWait = 5000;

        private static StandardBindingInfo GetInfo(UserBindings bindings, string name)
        {
            return typeof(UserBindings).GetProperty(name)?.GetValue(bindings) as StandardBindingInfo;
        }

        /// <summary>
        /// Vérifie que chaque commande existe et a une touche clavier dans Elite. Renvoie le problème, ou null.
        /// </summary>
        public static string Check(string sequence)
        {
            var bindings = Program.Binding[BindingType.Ship];

            foreach (var raw in (sequence ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || parts[0].Equals("wait", StringComparison.OrdinalIgnoreCase)) continue;

                foreach (var name in parts[0].Split('+'))
                {
                    if (typeof(UserBindings).GetProperty(name) == null) return "commande inconnue : " + name;

                    var info = GetInfo(bindings, name);
                    if (info == null || string.IsNullOrEmpty(CommandTools.BuildInputText(info)))
                    {
                        return "aucune touche clavier n'est assignée à " + name + " dans les commandes Elite";
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Exécute la séquence. shouldStop (facultatif) est testé avant chaque étape : s'il renvoie true, la séquence
        /// s'arrête et Run renvoie false. logName préfixe les messages du journal du plugin.
        /// </summary>
        public static bool Run(string sequence, Func<bool> shouldStop, string logName)
        {
            var bindings = Program.Binding[BindingType.Ship];

            foreach (var raw in (sequence ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;

                if (shouldStop != null && shouldStop()) return false;

                if (parts[0].Equals("wait", StringComparison.OrdinalIgnoreCase))
                {
                    if (parts.Length > 1 && int.TryParse(parts[1], out var ms))
                    {
                        Thread.Sleep(Math.Max(0, Math.Min(MaxStepWait, ms)));
                    }
                    continue;
                }

                // Combinaison "A+B" : on maintient A, on appuie sur B, on relâche A (ex. UIFocus+UI_Left)
                var chord = parts[0].Split('+');

                if (chord.Length == 2)
                {
                    var hold = GetInfo(bindings, chord[0]);
                    var press = GetInfo(bindings, chord[1]);

                    if (hold == null || press == null)
                    {
                        Logger.Instance.LogMessage(TracingLevel.WARN, logName + " : commande inconnue " + parts[0]);
                        continue;
                    }

                    StreamDeckCommon.SendKeypressDown(hold);
                    Thread.Sleep(50);
                    StreamDeckCommon.SendKeypress(press);
                    Thread.Sleep(50);
                    StreamDeckCommon.SendKeypressUp(hold);
                    Thread.Sleep(40);
                    continue;
                }

                var info = GetInfo(bindings, parts[0]);

                if (info == null)
                {
                    Logger.Instance.LogMessage(TracingLevel.WARN, logName + " : commande inconnue " + parts[0]);
                    continue;
                }

                var repeat = 1;
                if (parts.Length > 1 && int.TryParse(parts[1], out var n)) repeat = Math.Max(1, Math.Min(20, n));

                for (var i = 0; i < repeat; i++)
                {
                    StreamDeckCommon.SendKeypress(info);
                    Thread.Sleep(40);
                }
            }

            return true;
        }
    }
}
