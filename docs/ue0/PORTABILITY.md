# Coût de réutilisation

Les chemins sont relatifs à la racine. S correspond à une vérification de contrat,
M à un adaptateur local et L à une réécriture ou à une intégration multi-outils.

| Composant et source | Dépendance et adaptation | Preuve à conserver | Risque, effort |
| --- | --- | --- | --- |
| Domaine, src/IronDominion.Domain | C# pur, conserver les types et projeter les identifiants | tests de valeurs et de configuration | faible, S |
| Commandes, src/IronDominion.Application/CommandScheduler.cs | horloge C#, convertir sélection et séquences depuis UE | refus et ordre au même tick | moyen, M |
| Simulation, src/IronDominion.Simulation/GameSimulation.cs | boucle 20 Hz pilotée par GameSession, synchroniser deux runtimes | digest historique et temps de tick | élevé, L |
| Navigation, game/Scripts/BattlefieldNavigation.cs | NavMesh et requêtes Godot, réimplémenter les interfaces de passage et les mises à jour | couloirs et itinéraires après construction | élevé, L, trajets divergents |
| Économie, src/IronDominion.Simulation/LogisticsSystem.cs | règles C# réutilisables, exposer files et cargaison | conservation et reprise | moyen, M |
| Combat, src/IronDominion.Simulation/WeaponSystem.cs | garder armes et impacts, adapter game/Scripts/BattlefieldSight.cs et la visibilité | tir bloqué et cibles aériennes | élevé, L |
| IA, src/IronDominion.AI/EnemyCommander.cs | observations C#, raccorder la cadence et les commandes | duel économique et absence de fuite | moyen, M |
| Sauvegardes, src/IronDominion.Infrastructure/Persistence/MatchSaveFile.cs | JSON C#, adapter chemins, restauration nav et empreintes | formats 7–12 et reprise | moyen, M |
| Rendu, game/Scripts/DesertPresentation.cs et game/Shaders | matériaux, brouillard, ombres et LOD Godot à traduire | triplets PNG et masques | élevé, L |
| Caméra, game/Scripts/RtsCamera.cs | caméra ortho et picking, reconstruire le repère | cadrages et bords | moyen, M |
| Interface, game/Scripts/Battlefield.TacticalHud.cs | Control et entrées, recréer en UMG | sélection, minimap, focus et 960×540 | élevé, L |
| Audio, game/Scripts/BattlefieldAudio.cs | bus et sources Godot, adapter le filtrage des événements | spatialisation, brouillard et nettoyage | moyen, M |
| Assets, game/Assets et scripts/author-desert-structures.py | OBJ réutilisés, atlas, rig et matériaux procéduraux à adapter | échelle, pivots, provenance et LOD | élevé, L |

## Options pour une décision ultérieure

| Voie | Packaging, licence et maintenance | Copies, déterminisme et diagnostic | Preuve manquante |
| --- | --- | --- | --- |
| Héberger CoreCLR via nethost/hostfxr et interface C | empaqueter runtime win-x64, notices .NET et dépendances, versionner ABI et initialisation | tableaux contigus copiés par tick, garder l'horloge C#, tracer IDs et erreurs des deux côtés | paquet vierge Windows, latence p95, allocations, arrêt propre et débogage mixte |
| Intégration maintenue telle qu’UnrealSharp | vérifier activité, licence du tag, redistribution, compatibilité UE et .NET 10, régénérer bindings à chaque montée | surveiller marshalling par acteur et GC, conserver GameSession, corréler piles natives et gérées | démontrer build Shipping du plugin épinglé et reprise du même replay |
| Port C++ progressif | un runtime final, frais de double maintenance pendant le port, vérifier droits Epic et dépendances | limiter conversions à la frontière restante, tester flottants, ordonnancement et erreurs avec deux traces | comparaison tick par tick des corpus C# et C++, budget de correction des divergences |

Aucune liaison n'est retenue. L'hébergement natif est une hypothèse testable
si la direction approuve la suite. La licence Epic applicable au projet final
et les licences des versions retenues restent à examiner avant distribution.
Les sources utilisées ici proviennent du [manifeste](../../assets/ASSET_MANIFEST.md).
Le rocher Namaqualand Rocks 01 est CC0 1.0. Les autres maillages viennent du
projet. Le module procédural et le matériau BasicShapeMaterial sont référencés
depuis l'installation UE autorisée. Aucun contenu Epic n'est copié dans Git.
