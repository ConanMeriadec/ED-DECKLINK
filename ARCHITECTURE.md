# ED-DECKLINK — ARCHITECTURE

> Document initial à compléter (arborescence exacte du code, versions SDK, cible .NET).

## Plugin
- Exécutable compilé par l'utilisateur (configuration Release), copié dans le dossier du plugin.
- Fichiers notables : `CommandTools.cs` (bindings, dont `GetBindingLayout` pour les presets manette sans fichier), `StreamDeckCommon.cs`, `EliteKeys.cs`.
- Sources de données du jeu : `Status.json` (flags, état légal, carburant…), journaux Elite (événements), fichiers de bindings.
- Délais « wait » par défaut : 120 ms dans les séquences de touches.

## Scènes (S15)
7 scènes, dans l’ordre : Elite Main, Elite Main Combat, Elite InSRV, Elite InRhino, Elite InNomad, Elite OnFoot, Elite Beeper (+ pages Options et Émotes à pied).
Changement automatique selon : vaisseau / combat ↔ analyse / SRV / Rhino / Nomad / à pied.
Nomad : reconnu par l’événement de journal LaunchVessel (VesselType lander01) et distingué d’un vrai SRV ; il reçoit les touches du vaisseau (et non les touches SRV).

## Fonctions principales
Info Display, Fire Group Cycle, Supercruise Assist, Docking Request (états DEACTIVATED / SEND / GRANTED / DENIED), compteurs paillettes / dissipateurs / cellules (état PREMIUM, détection HOTAS), CAMERA 2 états, Sequence Button (séquence de commandes du vaisseau rejouée au relâchement, état facultatif : vaisseau renvoyé / appontage demandé), BEEPER (alerte d'instance, sons et volumes par type), touches à pied (TOOL, BACKPACK, MEDIC, pile = cellules d'énergie, clear authority).

## Logiciels compatibles (même dossier de données)
`%APPDATA%\HotSpot\StreamDock` : StreamDock, VSD Craft, Soomfon Stream Controller, Mars Gaming MSD Software.
Ulanzi D200 : via Taurilanzi (testé), OpenDeck possible (non testé) ; D200H / D200X : pas compatibles pour le moment.
Elgato : assistant qui déclare les profils exportés par l'utilisateur.

## Distribution
Installeur graphique `ED-DECKLINK Setup.exe`, manuels FR / EN.
`package/` : scripts du paquet (Install, Uninstall, Check-Binds, assistant Elgato, lisez-moi).
`package/Build-Package.ps1` : assemble `dist/ED-DECKLINK_v1.1.1/` et `dist/ED-DECKLINK_v1.1.1.zip` (installeur, plugin StreamDock, plugin Elgato généré depuis la sortie Release avec `manifest.elgato.json`, pack d’icônes et `.streamDeckIconPack`, scènes, manuels PDF, sources suivies par git) ; il n’écrit que sous `dist/` (et `docs/manuels/out/` par `build-manuels.ps1`).
