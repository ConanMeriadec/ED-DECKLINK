<p align="center"><img src="docs/manuels/img/logo.png" alt="ED-DECKLINK" width="420"></p>

# ED-DECKLINK

Elite Dangerous plugin for stream decks (StreamDock / Mirabox and compatible, Elgato), by **CMDR Conan Meriadec**.

*[Version française plus bas](#français)*

- Version: 1.1.1
- Plugin ID: `com.conandecklink.elite`
- Live buttons driven by the game's status and journal files: docking request, supercruise assist, fire groups, route,
  chaff / heatsink / shield cell counters, on-foot keys, SRV and Nomad, BEEPER instance alert...
- 7 ready-made scenes that switch with the game context: Elite Main, Elite Main Combat, Elite InSRV, Elite InRhino,
  Elite InNomad, Elite OnFoot, Elite Beeper
- Graphical installer, icon pack, FR / EN manuals

## Compatibility

| Deck software | Status |
|---|---|
| StreamDock, Stream Controller, VSD Craft, Soomfon Stream Controller, Mars Gaming MSD Software | Full plugin, tested (full scenes on the Streonor S15) |
| Elgato Stream Deck | Full plugin, untested |
| Ulanzi D200 | Through Taurilanzi, tested (OpenDeck: possible, untested) |
| Ulanzi D200H, D200X | Not compatible for now |

## Install

1. Download the zip from the repository's **Releases** page and extract all of it.
2. Run `ED-DECKLINK Setup.exe`, pick your deck software and follow the steps.
3. Give a **keyboard** key in the game to every command shown in red.

## Build

Windows, with Visual Studio or its Build Tools (".NET desktop development") and the .NET Framework 4.8 targeting pack.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1            # restore + Release build
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1 -Package   # + release package in dist\
```

The plugin is produced in `Elite\bin\Release\com.conandecklink.elite.sdPlugin\`. `-Package` also needs Chrome or Edge (PDF manuals).

## Licence

Code: MIT (see `LICENSE`). Parts of it are based on [streamdeck-elite](https://github.com/mhwlng/streamdeck-elite) by mhwlng (MIT).
The icon pack in `iconpack/` is **not** under MIT: © 2026 CMDR Conan Meriadec, all rights reserved (see its `license.txt`).
Third-party components: `THIRD-PARTY-NOTICES.txt`.

Elite Dangerous is a trademark of Frontier Developments plc. Independent project, not affiliated with or endorsed by
Frontier Developments, HotSpot, Streonor, Elgato or Ulanzi.

---

## Français

Plugin Elite Dangerous pour stream decks (StreamDock / Mirabox et compatibles, Elgato), par **CMDR Conan Meriadec**.
Boutons animés selon l'état du jeu, 7 scènes prêtes à l'emploi à changement automatique, installeur graphique,
pack d'icônes et manuels FR / EN. Compatibilité : voir le tableau ci-dessus.

**Installation** : téléchargez le zip depuis la page **Releases** du dépôt, décompressez-le entièrement, lancez
`ED-DECKLINK Setup.exe`, puis associez une touche **clavier** dans le jeu à chaque commande affichée en rouge.

**Compilation** : `scripts\build.ps1` (option `-Package` pour assembler le paquet dans `dist\`).

**Licence** : code sous MIT (voir `LICENSE`), en partie issu de streamdeck-elite de mhwlng. Le pack d'icônes `iconpack/`
n'est **pas** sous MIT : © 2026 CMDR Conan Meriadec, tous droits réservés.
