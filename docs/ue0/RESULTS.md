# UE0 — Référence et résultats

Inventaire initial du 21 décembre 2026 UTC selon l'horloge du conteneur.
Clone neuf de main, propre, à `429d20c988339b5aa8fd9b46e81e49ce3f15deb5`
(PR 65). Branche `experiment/ue0-desert-supply`. Sources de l'essai
`3d0c83d58d530260e92503d882bc1d36f4024bb2`. Le diff de game, src, tests
et scripts de production est vide. Les instructions applicables viennent
de AGENTS.md à la racine.

Debian 13 x64, AMD EPYC 9V74, quota de deux CPU, 8 Gio de limite cgroup,
environ 9,2 Gio disponibles côté hôte et 7,5 Gio libres sur le volume au
départ. Aucun /dev/dri, ICD Vulkan ou pilote GPU exploitable détecté.
Git 2.56.1, Blender 4.3.2, Python 3 et g++ disponibles. Les OBJ sont lus
directement. La cible Windows i5-11400 / RTX 4060 / 16 Go reste à confirmer.

| Vérification | État et résultat |
| --- | --- |
| Solution standard | BLOCKED. `dotnet build IronDominion.sln -c Release` et `dotnet test IronDominion.sln -c Release --no-build` se sont arrêtés sur la commande dotnet absente du PATH. SDK 10.0.404 absent. |
| Compilation C# de contrôle | PASS. Runtime Microsoft .NET 10.0.15 temporaire, Roslyn Toolset 5.0.0 en C# 14 optimisé, générateur Regex du pack de référence et ressources JSON incorporées suivant les csproj. Cinq bibliothèques, exporteur et quatre assemblies de test compilés directement. Avertissements CS1701 de versions d'assemblies xUnit et information SYSLIB1044 pour une regex. |
| xUnit | PASS. Exécuteur xUnit 2.9.3 XunitTestFrameworkExecutor.RunAll sur les quatre assemblies. Application 21, Domain 76, Integration 103, Simulation 108. Deux exécutions de 308 tests, aucun échec ni cas ignoré. La seconde réutilise les assemblies dans un checkout propre. |
| Golden Match historique | PASS. Le test du dépôt vérifie le tick 855 et le digest `9E9B435E33DA9A41E2506F26CD8D0325A135B2BF0771F849B13E916BD95092C4`. Les tests de sauvegarde existants sont inclus. |
| Référence Godot | BLOCKED. `scripts/validate-godot.sh` refuse 4.7.2.stable.official.ed1daf0bf sans .NET. Les 33 scénarios réussis en 7.3 et son rendu Compatibility llvmpipe sont historiques. Zéro scénario exécuté ici. Capture 1080p et Forward+ NOT RUN. |
| Export Desert Supply | PASS. Deux invocations indépendantes du programme sur le runtime portable, puis reproduction avec le même binaire depuis un checkout propre. Octets identiques. Une première compilation manuelle avait omis le préfixe Scenarios des ressources. La correction du lanceur temporaire reprend le LogicalName du csproj. |
| Contrat | PASS. `python -m unittest discover -s experiments/ue0` avec export présent, cinq tests dont version, troncature, doublon, visibilité, rotation et vie des acteurs. Validation JSON Schema par jsonschema. `g++ -std=c++20 -Wall -Wextra -Werror experiments/ue0/Tests/Coordinates.cpp -o /tmp/ue0-space` puis exécution réussie sur les deux axes et 25 601 points. |
| Art | PASS pour la génération Python en deux répertoires. 13 modèles texte et deux terrains identiques entre exécutions. A 51 218 triangles de terrain, B 57 506. QG 2 192, char 6 264, camion 3 056 et escouade provisoire 240. |
| Windows | PASS pour analyse syntaxique de run.ps1 par Parser.ParseFile de System.Management.Automation 7.6.0. BLOCKED pour exécution Windows, pwsh, MSVC, Windows SDK, UE5, UnrealBuildTool et UnrealEditor absents. |
| UE | NOT RUN pour génération UHT, compilation du module, Verify, lancement autonome, commandes, sélection, rendu et capture. Aucune vidéo. |

## Contrat local

Le [schéma](../../experiments/ue0/replay.schema.json) décrit une séquence v1.
L'[exemple](../../experiments/ue0/example-frame.json) illustre une seule
trame réduite. Le profil utilise le scénario desert_supply du registre
économique sans tirage de graine. Les 201 trames contiennent les ticks
0 à 200 à 20 Hz. Seuls les alliés de la perspective 1 issus de Observe
sont exportés. Les contacts adverses sont omis. Les seuls événements
projetés sont les mouvements locaux acceptés aux ticks 1 et 101.
Identifiants croissants, format numérique JSON System.Text.Json, sans date ni
chemin. SHA-256 des octets UTF-8 de l'export complet :

    ca627667b05ec3a606eac1818d704669d7102d72b94143e087c26b438507ef72

Le repère part du centre de carte. X est l'est, Z le sud, Y la hauteur en
mètres. UE reçoit (-100 Z, 100 X, 100 Y) en cm. Le cap 0 pointe au nord,
+90° à l'est. Les bâtiments utilisent −90° par quart de tour Godot.
Le cap mobile provient du dernier déplacement observé et vaut zéro au repos
initial. L'interpolation des positions s'arrête aux changements de présence.

Les IDs aux trois contrôles sont 1, 2, 7 et 18 à 27. Le QG reste à
(-92,48). Le char 24 traverse le secteur devant lui avec les positions
suivantes. Les valeurs UE sont des conversions contrôlées hors moteur.

| Tick | X,Z en m | Nord,est en cm |
| ---: | --- | --- |
| 0 | -80,52 | -5200,-8000 |
| 100 | -80,37 | -3700,-8000 |
| 200 | -80,52 | -5200,-8000 |

La base reprend les placements du harnais 7.3 dans WorldFactory, sans
coût d'ouverture. La navigation directe et les lignes de vue ouvertes
sont les adaptations du test économique. Aucun adversaire autonome.
Le trajet, les états de vol et le tick de départ sont propres à l'essai.
Le replay ne constitue ni une sauvegarde ni une interface .NET en direct.

## Manifeste prévu et différences

Les trois vues reprennent la projection orthographique verticale du script
7.3 à 16:9. Les décalages vont de la cible vers la caméra. L'emprise
approximative au sol est largeur × hauteur divisée par le sinus de
l'inclinaison pour la profondeur. Les triplets restent à produire.
`Local/images.json` consignera les empreintes des PNG et les ticks mesurés.

| Vue et fichiers PNG attendus | Cible XYZ, décalage XYZ en m | Hauteur écran et sol en m | État |
| --- | --- | --- | --- |
| tactical, A1, B1 | (-76,0,52), (26,36,25) | 53, 94,2 × 75,0 | Godot après sélection mixte, UE tick 0 |
| developed, A2, B2 | (-80,1,47), (43,59,43) | 60, 106,7 × 86,2 | Godot après reprise, UE tick 0 |
| boundary, A3, B3 | (-124,0,-74), (296,212,296) | 156, 277,3 × 345,3 | même base, vue vers la périphérie |

A utilise les OBJ 7.3, un soleil incliné de 35°, les pivots du char,
les emprises et le tracé occidental de la route. B ajoute plateformes,
bandes de chaussée, traces, rochers CC0, contraste et teinte d'équipe.
Comparaison partielle. Les finitions par palette remplacent les matériaux
Godot et les atlas du char. Les chenilles, le rotor et l'infanterie sont
provisoires. Le terrain est simplifié. Relief, lumière et ombres demandent
une vérification visuelle. HUD, masque de brouillard, secteurs, stocks,
poussière animée et décors complets manquent côté UE. Le vol commence
au sol au tick 0. L'écart avec la prise Godot doit être relevé pour chaque vue.

| Vue | Reconnaissance | Camps | Bâtiments | Paysage | Mouvement |
| --- | --- | --- | --- | --- | --- |
| Tactique | ND | ND | ND | ND | ND |
| Base | ND | ND | ND | ND | ND |
| Périphérie | ND | ND | ND | ND | ND |

ND signifie non évalué. Remplir séparément pour Godot, A et B après
inspection, de 1 gênant à 5 immédiat, 3 lisible. La distinction des camps
exige un autre cas avec ennemis visibles. La stabilité exige une séquence.

## Mesure autonome

| Charge | Godot | UE A | UE B |
| --- | --- | --- | --- |
| Référence | BLOCKED | BLOCKED | BLOCKED |
| 200 mobiles | BLOCKED | BLOCKED | BLOCKED |
| 400 mobiles | BLOCKED | BLOCKED | BLOCKED |

Aucune valeur FPS, CPU, GPU ou mémoire graphique mesurée. Les rapports
du script Windows couvrent uniquement le lecteur UE Development en mode
jeu autonome, à 1080p et 100 %, VSync, limite et résolution dynamique
désactivées sur demande. Vérifier ces réglages dans le pilote et le journal.
Le lecteur boucle les dix secondes sans recharger. Zoom sinusoïdal de
période 10 s, stabilisation 30 s, trois séries de 60 s par variante et
charge. Le mode synthétique ajoute 200 ou 400 copies mobiles du groupe
d'infanterie aux 13 acteurs. Le compteur vérifie la projection des centres
dans le viewport, sans preuve d'absence d'occlusion. Le CSV mesure
l'intervalle mural entre deux Tick et la mémoire physique du processus.
Le rapport calcule FPS moyen, médiane, p95/p99 en ms puis médiane et
étendue inter-séries. Examiner les trames lentes avec Unreal Insights et
relever séparément temps CPU/GPU, VRAM et présentation écran. Un profil
Godot complet inclut simulation et navigation. Aucune comparaison de
gain moteur global n'est possible depuis ces charges.
