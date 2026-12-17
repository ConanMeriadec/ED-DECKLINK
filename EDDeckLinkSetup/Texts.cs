using System.Collections.Generic;

namespace EDDeckLinkSetup
{
    /// <summary>Textes de l'installeur, en français et en anglais.</summary>
    internal static class Texts
    {
        public static bool French = true;

        private static readonly Dictionary<string, string[]> T = new Dictionary<string, string[]>
        {
            // barre latérale
            { "side.welcome", new[] { "Accueil", "Welcome" } },
            { "side.install", new[] { "Installation", "Installation" } },
            { "side.keys", new[] { "Touches du jeu", "Game keys" } },
            { "side.done", new[] { "Terminé", "Done" } },
            { "side.lang", new[] { "English", "Français" } },

            // accueil
            { "w.title", new[] { "Bienvenue dans l’installation d’ED-DECKLINK", "Welcome to the ED-DECKLINK setup" } },
            { "w.text", new[] {
                "ED-DECKLINK pilote Elite Dangerous depuis votre deck de touches : commandes du jeu, état du vaisseau, du SRV et du commandant à pied, changement automatique de scène et alerte BEEPER à l’arrivée d’un joueur.\nChoisissez le logiciel qui pilote votre deck :",
                "ED-DECKLINK drives Elite Dangerous from your button deck: game commands, ship, SRV and on-foot status, automatic scene switching and a BEEPER alert when a player arrives.\nPick the software that runs your deck:" } },
            { "w.choose", new[] { "Choisissez le logiciel qui pilote votre deck :", "Pick the software that runs your deck:" } },
            { "w.sd.title", new[] { "StreamDock", "StreamDock" } },
            { "w.sd.i1", new[] { "Stream Controller", "Stream Controller" } },
            { "w.sd.s1", new[] { "MiraBox, AJAZZ, TreasLin, Streonor et génériques", "MiraBox, AJAZZ, TreasLin, Streonor and generic decks" } },
            { "w.sd.i2", new[] { "VSD Craft", "VSD Craft" } },
            { "w.sd.s2", new[] { "VSDinside", "VSDinside" } },
            { "w.sd.i3", new[] { "Soomfon Stream Controller", "Soomfon Stream Controller" } },
            { "w.sd.s3", new[] { "Soomfon", "Soomfon" } },
            { "w.sd.i4", new[] { "Mars Gaming MSD Software", "Mars Gaming MSD Software" } },
            { "w.sd.s4", new[] { "Mars Gaming", "Mars Gaming" } },
            { "w.el.title", new[] { "Elgato Stream Deck", "Elgato Stream Deck" } },
            { "w.el.i1", new[] { "Stream Deck", "Stream Deck" } },
            { "w.el.s1", new[] { "Logiciel officiel Elgato", "Official Elgato software" } },
            { "w.el.i2", new[] { "Modèles compatibles", "Compatible models" } },
            { "w.el.s2", new[] { "Stream Deck MK.2, Mini, XL, Stream Deck +, Neo, Pedal, Mobile", "Stream Deck MK.2, Mini, XL, Stream Deck +, Neo, Pedal, Mobile" } },
            { "w.ul.title", new[] { "Ulanzi Studio", "Ulanzi Studio" } },
            { "w.ul.i1", new[] { "Produits compatibles", "Compatible products" } },
            { "w.ul.s1", new[] { "D200 (D200H, D200X : pas encore)", "D200 (D200H, D200X: not yet)" } },
            { "w.ul.i2", new[] { "Logiciels à utiliser", "Software to use" } },
            { "w.ul.s2", new[] { "Taurilanzi (testé) ou OpenDeck (non testé)\nUlanzi Studio n’accepte pas le plugin", "Taurilanzi (tested) or OpenDeck (untested)\nUlanzi Studio does not accept the plugin" } },
            { "w.ul.i3", new[] { "Ulanzi Studio", "Ulanzi Studio" } },
            { "w.ul.s3", new[] { "N’accepte pas le plugin", "Does not accept the plugin" } },
            { "w.manualinstall", new[] { "○ Installation manuelle", "○ Manual installation" } },
            { "w.detected", new[] { "● Détecté sur ce PC", "● Found on this PC" } },
            { "w.notdetected", new[] { "○ Non détecté", "○ Not found" } },
            { "w.installed", new[] { "● ED-DECKLINK déjà installé", "● ED-DECKLINK already installed" } },
            { "w.manual", new[] { "Manuel", "Manual" } },
            { "w.uninstall", new[] { "Désinstaller", "Uninstall" } },
            { "w.keys", new[] { "Vérifier les touches", "Check game keys" } },
            { "w.alpha", new[] { "Version 1.1.0 · CMDR Conan Meriadec", "Version 1.1.0 · CMDR Conan Meriadec" } },

            // StreamDock
            { "sd.title", new[] { "Installation StreamDock et compatibles", "StreamDock and compatible installation" } },
            { "sd.text", new[] {
                "Pour Stream Controller (StreamDock), VSD Craft, Soomfon Stream Controller et Mars Gaming MSD Software. Le plugin et les 7 scènes Elite sont installés pour chaque clavier connu du logiciel : scènes complètes pour le Streonor S15, scènes de base (Auto Scene et BEEPER) pour les autres. Les scènes remplacées sont sauvegardées dans un dossier elite-backup-….",
                "For Stream Controller (StreamDock), VSD Craft, Soomfon Stream Controller and Mars Gaming MSD Software. The plugin and the 7 Elite scenes are installed for every keyboard known to the software: full scenes for the Streonor S15, basic scenes (Auto Scene and BEEPER) for the others. Replaced scenes are backed up in an elite-backup-… folder." } },
            { "sd.keyboards", new[] { "Claviers trouvés", "Keyboards found" } },
            { "sd.none", new[] { "Aucun clavier trouvé : branchez-le et ouvrez une fois le logiciel du deck, puis revenez ici.", "No keyboard found: plug it in and open the deck software once, then come back." } },
            { "sd.full", new[] { "scènes complètes", "full scenes" } },
            { "sd.base", new[] { "scènes de base", "basic scenes" } },
            { "sd.unknown", new[] { "modèle non reconnu, scènes complètes", "model not recognised, full scenes" } },
            { "sd.warn.unknown", new[] { "Clavier {0} : modèle non reconnu, scènes complètes installées (modèle S15 supposé). Si elles n’apparaissent pas, créez une scène vide sur ce clavier puis relancez l’installation.", "Keyboard {0}: model not recognised, full scenes installed (S15 model assumed). If they do not appear, create an empty scene on this keyboard then run the installation again." } },
            { "sd.warn.nokb", new[] { "Aucun clavier détecté : créez une scène vide sur votre clavier dans le logiciel du deck, quittez-le, puis relancez l’installation.", "No keyboard found: create an empty scene on your keyboard in the deck software, quit it, then run the installation again." } },
            { "sd.running", new[] { "Le logiciel du deck est ouvert : il doit être fermé pendant l’installation.", "The deck software is running: it must be closed during the installation." } },
            { "sd.closed", new[] { "Le logiciel du deck est fermé.", "The deck software is closed." } },
            { "sd.close", new[] { "Fermer le logiciel", "Close the software" } },
            { "sd.closeask", new[] { "Fermer le logiciel du deck maintenant ? Les touches de votre clavier s’éteindront jusqu’à sa relance.", "Close the deck software now? Your keyboard keys go dark until it is started again." } },
            { "sd.install", new[] { "Installer", "Install" } },
            { "sd.working", new[] { "Installation en cours…", "Installing…" } },
            { "sd.ok", new[] { "Installation terminée.", "Installation complete." } },
            { "sd.noscene", new[] { "Plugin installé, mais aucune scène installée : voir le journal.", "Plugin installed, but no scene installed: see the log." } },
            { "sd.fail", new[] { "L’installation s’est arrêtée sur une erreur (voir le journal ci-dessous).", "The installation stopped on an error (see the log below)." } },
            { "sd.next", new[] { "Touches du jeu  ›", "Game keys  ›" } },
            { "step1", new[] { "Fermeture du logiciel du deck", "Closing the deck software" } },
            { "step2", new[] { "Copie du plugin", "Copying the plugin" } },
            { "step3", new[] { "Recherche des claviers", "Finding keyboards" } },
            { "step4", new[] { "Installation des scènes", "Installing scenes" } },
            { "step5", new[] { "Mise à jour de vos scènes", "Updating your scenes" } },
            { "step6", new[] { "Ordre des scènes", "Scene order" } },
            { "step7", new[] { "Terminé", "Done" } },

            // touches
            { "k.title", new[] { "Touches du jeu à associer", "Game keys to bind" } },
            { "k.text", new[] {
                "Le plugin appuie à votre place sur des touches CLAVIER. Chaque commande ci-dessous doit avoir une touche clavier dans les contrôles d’Elite Dangerous (Options > Contrôles). Une commande liée seulement à un HOTAS ne peut pas être déclenchée par le plugin.",
                "The plugin presses KEYBOARD keys for you. Every command below needs a keyboard key in Elite Dangerous’ controls (Options > Controls). A command bound only to a HOTAS cannot be triggered by the plugin." } },
            { "k.checking", new[] { "Lecture de vos contrôles du jeu…", "Reading your game controls…" } },
            { "k.allok", new[] { "Tout est prêt : toutes les commandes ont une touche clavier.", "All set: every command has a keyboard key." } },
            { "k.missing", new[] { "{0} commande(s) sans touche clavier : ajoutez-les dans le jeu, le plugin les prend en compte aussitôt.", "{0} command(s) without a keyboard key: bind them in the game, the plugin picks them up at once." } },
            { "k.unknown", new[] { "Contrôles du jeu introuvables : lancez le jeu une fois, ou vérifiez la liste à la main.", "Game controls not found: start the game once, or check the list by hand." } },
            { "k.preset", new[] { "Preset du jeu : ", "Game preset: " } },
            { "k.recheck", new[] { "Revérifier", "Check again" } },
            { "k.report", new[] { "Ouvrir le rapport", "Open the report" } },
            { "k.finish", new[] { "Terminer  ›", "Finish  ›" } },
            { "k.col.state", new[] { "État", "Status" } },
            { "k.col.fn", new[] { "Fonction", "Function" } },
            { "k.col.key", new[] { "Touche trouvée", "Key found" } },
            { "k.st.ok", new[] { "OK", "OK" } },
            { "k.st.missing", new[] { "MANQUANTE", "MISSING" } },
            { "k.st.nokb", new[] { "PAS CLAVIER", "NO KEYBOARD" } },
            { "k.st.advised", new[] { "CONSEILLÉE", "ADVISED" } },
            { "k.st.unknown", new[] { "À VÉRIFIER", "CHECK" } },
            { "k.g.ship", new[] { "VAISSEAU", "SHIP" } },
            { "k.g.general", new[] { "INTERFACE ET CAMÉRA", "INTERFACE AND CAMERA" } },
            { "k.g.srv", new[] { "SRV", "SRV" } },
            { "k.g.onfoot", new[] { "À PIED", "ON FOOT" } },
            { "k.g.counters", new[] { "COMPTEURS (clavier OU HOTAS)", "COUNTERS (keyboard OR HOTAS)" } },

            // Elgato
            { "el.title", new[] { "Installation pour Elgato Stream Deck", "Elgato Stream Deck installation" } },
            { "el.text", new[] {
                "Le logiciel Elgato ne laisse un plugin changer de profil que vers des profils installés par le plugin. Vous créez vos profils Elite, puis l’installeur les confie au plugin.",
                "The Elgato software only lets a plugin switch to profiles it installed itself. You build your Elite profiles, then the setup hands them over to the plugin." } },
            { "el.s1", new[] { "1. Installer le plugin dans le logiciel Stream Deck", "1. Install the plugin in the Stream Deck software" } },
            { "el.s1b", new[] { "Installer le plugin", "Install the plugin" } },
            { "el.s2", new[] { "2. Créer vos profils avec exactement ces noms (Elite Main obligatoire), avec une touche Auto Scene (Elite) dans chacun :",
                               "2. Create your profiles with exactly these names (Elite Main required), with an Auto Scene (Elite) key on each:" } },
            { "el.s3", new[] { "3. Les exporter (Préférences > Profils > clic droit > Exporter) dans le dossier d’export :",
                               "3. Export them (Preferences > Profiles > right-click > Export) into the export folder:" } },
            { "el.s3b", new[] { "Ouvrir le dossier", "Open the folder" } },
            { "el.s4", new[] { "4. Choisir le modèle de Stream Deck et déclarer les profils dans le plugin :", "4. Pick the Stream Deck model and declare the profiles in the plugin:" } },
            { "el.s4b", new[] { "Déclarer les profils", "Declare the profiles" } },
            { "el.s5", new[] {
                "5. Dans le logiciel Stream Deck, supprimez les profils exportés, quittez-le complètement, relancez-le et acceptez l’installation des profils ED-DECKLINK.",
                "5. In the Stream Deck software, delete the exported profiles, quit it completely, start it again and accept the installation of the ED-DECKLINK profiles." } },
            { "el.found", new[] { "{0} profil(s) dans le dossier", "{0} profile(s) in the folder" } },
            { "el.plugin.ok", new[] { "● Plugin installé", "● Plugin installed" } },
            { "el.plugin.no", new[] { "○ Plugin pas encore installé", "○ Plugin not installed yet" } },
            { "el.refresh", new[] { "Actualiser", "Refresh" } },
            { "el.done", new[] { "{0} profil(s) déclaré(s). Passez à l’étape 5.", "{0} profile(s) declared. Go on to step 5." } },
            { "el.err.plugin", new[] { "Installez d’abord le plugin (étape 1), puis réessayez.", "Install the plugin first (step 1), then try again." } },
            { "el.err.none", new[] { "Aucun profil .streamDeckProfile dans le dossier d’export.", "No .streamDeckProfile file in the export folder." } },

            // Ulanzi
            { "ul.title", new[] { "Ulanzi Studio (D200 ; D200H, D200X : pas encore)", "Ulanzi Studio (D200; D200H, D200X: not yet)" } },
            { "ul.text", new[] {
                "Ulanzi Studio n’accepte pas les plugins Stream Deck ou StreamDock. Installez l’un de ces deux logiciels gratuits, qui remplacent Ulanzi Studio (quittez Ulanzi Studio avant de les lancer), puis ajoutez-y le plugin comme indiqué. Ce sont des projets indépendants, ni d’Ulanzi ni de l’auteur. Taurilanzi a été testé avec le D200 ; OpenDeck ne l’a pas encore été.",
                "Ulanzi Studio does not accept Stream Deck or StreamDock plugins. Install one of these two free programs, which replace Ulanzi Studio (quit Ulanzi Studio before starting them), then add the plugin as shown. They are independent projects, made neither by Ulanzi nor by the author. Taurilanzi has been tested with the D200; OpenDeck has not been yet." } },
            { "ul.tau", new[] {
                "1.  Installez Taurilanzi (bouton Télécharger) et lancez-le, deck branché.\n" +
                "2.  Dans ses plugins, choisissez l’installation depuis un dossier.\n" +
                "3.  Sélectionnez le dossier com.conandecklink.elite.sdPlugin (bouton Dossier du plugin).\n" +
                "4.  Placez les boutons ED-DECKLINK sur vos touches.",
                "1.  Install Taurilanzi (Download button) and start it, deck plugged in.\n" +
                "2.  In its plugins, choose to install from a folder.\n" +
                "3.  Select the com.conandecklink.elite.sdPlugin folder (Plugin folder button).\n" +
                "4.  Put the ED-DECKLINK buttons on your keys." } },
            { "ul.od", new[] {
                "1.  Installez OpenDeck (.exe ou .msi) et son plugin de prise en charge Ulanzi.\n" +
                "2.  Cliquez sur Plugins, puis sur Install from file.\n" +
                "3.  Choisissez com.conandecklink.elite.streamDeckPlugin (bouton Dossier du plugin).\n" +
                "4.  Placez les boutons ED-DECKLINK sur vos touches.",
                "1.  Install OpenDeck (.exe or .msi) and its Ulanzi support plugin.\n" +
                "2.  Click Plugins, then Install from file.\n" +
                "3.  Pick com.conandecklink.elite.streamDeckPlugin (Plugin folder button).\n" +
                "4.  Put the ED-DECKLINK buttons on your keys." } },
            { "ul.dl", new[] { "Télécharger", "Download" } },
            { "ul.folder", new[] { "Dossier du plugin", "Plugin folder" } },

            // désinstallation
            { "un.title", new[] { "Désinstaller ED-DECKLINK (StreamDock)", "Uninstall ED-DECKLINK (StreamDock)" } },
            { "un.text", new[] {
                "Supprime le plugin, ses scènes Elite (tous les claviers) et les réglages du BEEPER. Sous Elgato, supprimez le plugin depuis le logiciel Stream Deck.",
                "Removes the plugin, its Elite scenes (all keyboards) and the BEEPER settings. With Elgato, remove the plugin from the Stream Deck software." } },
            { "un.ask", new[] { "Supprimer ED-DECKLINK, ses scènes Elite et les réglages du BEEPER ?", "Remove ED-DECKLINK, its Elite scenes and the BEEPER settings?" } },
            { "un.go", new[] { "Désinstaller", "Uninstall" } },
            { "un.ok", new[] { "ED-DECKLINK a été désinstallé.", "ED-DECKLINK has been uninstalled." } },

            // fin
            { "f.title", new[] { "ED-DECKLINK est prêt", "ED-DECKLINK is ready" } },
            { "f.text", new[] {
                "Lancez votre logiciel de deck, puis Elite Dangerous : le plugin se connecte tout seul et change de scène selon la situation. Bon vol, Commandant.",
                "Start your deck software, then Elite Dangerous: the plugin connects by itself and switches scenes as the situation changes. Fly safe, Commander." } },
            { "f.thanks", new[] { "Remerciements spéciaux à CMDR McDust, testeur d’ED-DECKLINK", "Special thanks to CMDR McDust, ED-DECKLINK tester" } },
            { "f.launch", new[] { "Relancer le logiciel", "Restart the software" } },
            { "f.quit", new[] { "Quitter", "Quit" } },
            { "back", new[] { "‹  Retour", "‹  Back" } },
            { "error", new[] { "Erreur", "Error" } },
        };

        public static string S(string key)
        {
            string[] v;
            if (!T.TryGetValue(key, out v)) return key;
            return French ? v[0] : v[1];
        }
    }
}
