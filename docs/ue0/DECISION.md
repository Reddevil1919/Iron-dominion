# Décision proposée — HOLD

Le noyau C# produit une trajectoire reproductible de dix secondes et ses
308 tests passent avec le lanceur portable. Le coût d'une migration et
le gain perceptible restent inconnus. Les différences de terrain, d'interface,
d'animation et de visibilité limitent déjà l'attribution d'un éventuel gain.

Le premier contrôle à relancer est [Verify sous Windows](README.md). Il doit
compiler le module, charger 201 trames, vérifier 13 acteurs aux trois points
de contrôle et produire UE0_VERIFIED. Ensuite utiliser Play pour contrôler
le déplacement devant le QG, la sélection et les touches. Conserver les
neuf images et les 18 séries avant tout avis de qualité. Sur RTX 4060,
demander une médiane des trois passages à 200 entités d'au moins 60 FPS
moyens et un p95 médian au plus égal à 20 ms, sans plantage. Examiner les
pics à 400. Le propriétaire évalue le zoom tactique. Si B seul convainc,
réessayer ses choix artistiques sous Godot.

Le coût récurrent pour Codex comprend une machine Windows équipée et
autorisée, l'entretien des versions UE/MSVC/SDK, la compilation des shaders,
la collecte manuelle des preuves GPU et le maintien de deux représentations.
La matrice complète demande au minimum 27 minutes de mesure et stabilisation,
hors lancement et compilation. Le cloud actuel permet de contrôler le
contrat et les tests du noyau. Il ne permet pas de valider le module UE.

Un éventuel UE1 nécessiterait une décision explicite du propriétaire.
Premier essai proposé après accord : transmettre une commande via hostfxr,
comparer 200 ticks avec l'exécution C# de référence et mesurer la latence
p95, les allocations et les copies dans une petite escarmouche. La
[matrice de portabilité](PORTABILITY.md) détaille les risques. Pour
abandonner UE0, revenir au client Godot sur main. Aucun état de production
ne dépend du lecteur.
