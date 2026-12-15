# ED-DECKLINK — ARCHITECTURE

> Document initial à compléter (arborescence exacte du code, versions SDK, cible .NET).

## Plugin
- Exécutable compilé par l'utilisateur (configuration Release), copié dans le dossier du plugin.
- Fichiers notables : `CommandTools.cs` (bindings, dont `GetBindingLayout` pour les presets manette sans fichier), `StreamDeckCommon.cs`, `EliteKeys.cs`.
- Sources de données du jeu : `Status.json` (flags, état légal, carburant…), journaux Elite (événements), fichiers de bindings.
- Délais « wait » par défaut : 120 ms dans les séquences de touches.

## Scènes (S15)
Ordre : Elite Main, Elite Main Combat, Elite InSRV, Elite InRhino, Elite OnFoot, Elite Beeper (+ pages Options et Émotes à pied).
Changement automatique selon : vaisseau / combat ↔ analyse / SRV / Rhino / à pied.

## Fonctions principales
Info Display, Fire Group Cycle, Supercruise Assist, Docking Request (états DEACTIVATED / SEND / GRANTED / DENIED), compteurs paillettes / dissipateurs / cellules (état PREMIUM, détection HOTAS), CAMERA 2 états, BEEPER (alerte d'instance, sons et volumes par type), touches à pied (TOOL, BACKPACK, MEDIC, pile = cellules d'énergie, clear authority).

## Logiciels compatibles (même dossier de données)
`%APPDATA%\HotSpot\StreamDock` : StreamDock, VSD Craft, Soomfon Stream Controller, Mars Gaming MSD Software.
Ulanzi D200 : via Taurilanzi (testé), OpenDeck possible (non testé) ; D200H / D200X : pas compatibles pour le moment.
Elgato : assistant qui déclare les profils exportés par l'utilisateur.

## Distribution
Installeur graphique `ED-DECKLINK Setup.exe`, manuels FR / EN.
