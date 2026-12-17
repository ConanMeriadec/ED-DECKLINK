# ED-DECKLINK — CHANGELOG

## ED-DECKLINK v1.1.1 (2026-12-17)
- Install.ps1 : liste `$fullModels` des modèles qui reçoivent les scènes complètes (`20GBA9901`, Streonor S15 ; VSD 293 V3 (VSD Craft) : même code 20GBA9901 que le S15), utilisée pour le choix full / base, le clavier principal et le repli par les scènes.
- Clavier de modèle non reconnu (aucune scène existante, cas d'un VSD 293 sous VSD Craft) : il n'est plus ignoré ; il reçoit les scènes complètes avec le modèle S15 supposé (`20GBA9901`), un message FR / EN conseille de créer une scène vide sur ce clavier puis de relancer si elles n'apparaissent pas ; ligne `##WARN unknown-model <uuid>` en mode -NoPrompt.
- Aucun clavier détecté : l'avertissement indique le chemin de StreamDockConfig.ini lu et conseille de créer une scène vide sur le clavier, de quitter le logiciel du deck puis de relancer ; ligne `##WARN no-keyboard`.
- Message final : si aucune scène n'est installée, il le dit clairement avec la cause (aucun clavier, ou modèles de scènes introuvables) au lieu de « TERMINE … 0 scenes ».
- Aucune scène installée : Install.ps1 émet `##DONE 0` puis sort avec le code 4 (au lieu de 0) ; l'installeur graphique affiche alors en jaune « Plugin installé, mais aucune scène installée : voir le journal » au lieu de « Installation terminée » en vert.
- Installeur graphique : liste `FullModels` identique ; un clavier sans modèle connu est annoncé « modèle non reconnu, scènes complètes » ; les lignes `##WARN` s'affichent dans le journal (FR / EN).
- Claviers VSD Craft reconnus (section VSD_… de StreamDockConfig.ini, et [StreamDockCurrentDevice]).

## ED-DECKLINK v1.1.0 (2026-12-16)
- Nomad reconnu grâce à l'événement de journal LaunchVessel (VesselType « lander… ») et distingué d'un vrai SRV : il reçoit les touches du vaisseau (cartes, panneaux, phares, caméra, groupes de tir, répartition d'énergie) au lieu des touches SRV.
- Nouvelle scène automatique Elite InNomad (choisie avant Elite InSRV) : scène complète pour le Streonor S15 et scène de base pour les autres claviers ; l'installeur annonce 7 scènes Elite.
- Nouveau bouton générique Sequence Button : rejoue une séquence de commandes du vaisseau au relâchement, même syntaxe que Docking Request ; utilisé pour les touches SHIP, DOCK et DISEMBARK de la scène Elite InNomad. Docking Request garde son comportement (séquences regroupées dans un code commun).
- Info Display en Nomad : NOMAD FUEL, NOMAD HEADING, NOMAD SHIELD et NOMAD ALTITUDE ; carburant du Nomad rapporté à la plus forte valeur vue depuis son lancement (capacité inconnue).
- Limite connue : jeu relancé alors que l'on est dans le Nomad, pas de LaunchVessel dans la session, scène Elite InSRV.
- Touche DROP utilisable dans tout SRV : point de largage enregistré au lancement de n'importe quel SRV ; distance et flèche affichées dès qu'on est en SRV, « NO SRV » hors SRV. EFFICIENCY, TOTAL et CARGO (soute) restent réservés au Rhino (« NO RHINO »).
- Inspecteur du Rhino Button : libellé « Distance from drop (any SRV, arrow to the drop point) ».
- Scènes du Streonor S15 (scènes du 16/12) : Elite InSRV, DROP remplace OBS et l'Info Display (altitude) remplace DRIVE ASSIST ; Elite InRhino, TURRET et EFFICIENCY permutés (TURRET au même emplacement qu'en InSRV).
- Source des scènes du paquet désormais versionnée dans scenes/ (full et base).
- Manuels FR / EN (source HTML) mis en accord : annexes InSRV et InRhino, § 5.9, limites connues (OBS ne figure plus en InSRV).
- Touche DISCORD des scènes S15 remplacée par une touche HOME (icône maison et titre HOME, retour à la scène du propriétaire) ; touche RETOUR du Beeper avec l'icône de retour des pages OnFoot ; manuels en version 1.1.0.
- SHIP et DOCK du Nomad passent en cyan après l'appui (vaisseau renvoyé / appontage demandé), retour à l'orange géré par le jeu ; Sequence Button : état facultatif ; icône DISEMBARK.
- Pack d'icônes intégré à l'installeur : copié dans %APPDATA%\HotSpot\StreamDock\icons\ (StreamDock et compatibles), retiré par la désinstallation ; fichier .streamDeckIconPack pour Elgato, signalé par l'assistant Elgato.
- Plugin Elgato v1.1.0 (avec Sequence Button) généré par Build-Package.ps1 depuis la sortie Release et manifest.elgato.json ; l'ancien plugin Elgato v1.0.1 n'est plus versionné.
- Paquet de publication complet assemblé par Build-Package.ps1 : manuels PDF, plugin Elgato, pack d'icônes, sources (fichiers suivis par git) et zip.
- Manuels FR / EN : 7 scènes (chapitres 2 et 3.1), pack d'icônes (3.1), nouvelle section 5.13 Sequence Button ; README, ARCHITECTURE, lisez-moi et inspecteur du Sequence Button (en anglais) mis à jour.

## ED-DECKLINK v1.0.1 (2026-12-15)
- Mentions et textes des licences tierces complétés (LICENSE, THIRD-PARTY-NOTICES, licenses/).
- Retrait des images héritées inutilisées et de 3 extraits sonores protégés du Beeper.
- Manuels FR / EN : source HTML modifiable (docs/manuels), mention des sons corrigée.
- Compatibilité mise à jour : Stream Controller, VSD Craft et Ulanzi D200 (via Taurilanzi) testés ; Ulanzi D200H / D200X pas compatibles pour le moment.

## ED-DECKLINK v1.0 — édition universelle (2026-12-12)
- Paquet unique StreamDock / Mirabox + Elgato (assistant de profils), installeur graphique Setup.exe, liste des touches du jeu à assigner.
- Notoriété retirée de SYSTEM MAP.

## Historique (paquet Streonor S15, base mhwlng)
- **v3 « Beeper »** (2026-12-12) : alerte d'instance BEEPER, page Elite Beeper, renommage des scènes ; puis identité ED-DECKLINK (v3.0).
- **v2.6** (2026-12-11) : SYSTEM MAP alterne notoriété / état criminel.
- **v2.5** (2026-12-11) : flèche DROP relative au cap du Rhino.
- **v2.4** (2026-12-11) : états de la touche Docking ; HOTAS validé par un testeur.
- **v2.3** (2026-12-11) : compteurs, état premium, mode Opération.
- **v2.2** (2026-12-11) : détection des appuis HOTAS.
- **v2** (2026-12-11) : icônes harmonisées, CAMERA 2 états, scène Rhino.
- **v1.2** (2026-12-10) : wait 120 ms, manuels signés.
- **v1.1** : correctif Docking Request (Fleet Carrier) ; version VSD M18.
- **v1** : première version partageable (4 scènes, .bat, manuels FR / EN).
