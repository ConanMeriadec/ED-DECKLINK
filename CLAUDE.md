# ED-DECKLINK

Plugin Elite Dangerous pour stream decks (StreamDock / Mirabox, Elgato), C# / .NET Framework 4.8, Windows.
Auteur : CMDR Conan Meriadec. Répondre en français.

## À lire selon le besoin
- `PROJECT.md` : objectifs, matériel, état. `ARCHITECTURE.md` : code, scènes, distribution.
- `DECISIONS.md` : décisions validées par l'utilisateur uniquement. `TODO.md` : reste à faire. `CHANGELOG.md` : historique.

## Commandes
- Compiler : `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build.ps1`
- Paquet de publication (`dist/`, manuels PDF compris) : même commande avec `-Package`
- Aucun test automatisé pour le plugin : la validation se fait en jeu, par l'utilisateur. Décrire le test à faire.

## Structure
- `Elite/` : plugin (`Buttons/`, `PropertyInspector/`, `manifest.json` pour StreamDock, `manifest.elgato.json` pour Elgato).
- `EliteJournalReader/`, `InputSimulatorPlus/` : bibliothèques tierces modifiées ou embarquées.
- `EDDeckLinkSetup/` : installeur graphique. `package/` : scripts du paquet.
- `scenes/` (full = Streonor S15, base = autres), `iconpack/`, `docs/manuels/` (source HTML FR / EN).

## Règles
- Ne pas installer le plugin, modifier `%APPDATA%\HotSpot\StreamDock` ou envoyer une commande au matériel sans demande explicite.
- Garder synchronisés : `manifest.json` et `manifest.elgato.json` ; `$fullModels` (`package/Install.ps1`) et `FullModels` (`EDDeckLinkSetup/Detect.cs`) ; manuels FR et EN.
- Elite.csproj est à l'ancien format : tout nouveau fichier `.cs`, image ou son doit y être déclaré.
- Changement de version : chercher l'ancien numéro avec `git grep` (AssemblyInfo, manifests, Texts.cs, package/, manuels, README, ARCHITECTURE) et compléter `CHANGELOG.md`.
- Dépôt public : aucun e-mail, chemin personnel, nom de testeur non crédité ni fichier de jeu personnel. Sons et images : uniquement libres de droits, à créditer dans `THIRD-PARTY-NOTICES.txt`.
- Commits en français, sans ligne Co-Authored-By. `push`, tag et release GitHub seulement sur demande.
