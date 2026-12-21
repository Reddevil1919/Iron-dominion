# UE0 — Lecture hors ligne de Desert Supply

La branche expérimentale est indépendante de la solution de production.
La première vérification attendue sous Windows est le passage du char 24 devant
le QG 7, puis son retour. Le lecteur ne transmet aucune commande au jeu.

## Préparer Windows x64

La cible de référence est un i5-11400 avec RTX 4060 et 16 Go. Prévoir Git,
PowerShell 7, Python 3.10 ou ultérieur, SDK .NET 10.0.404 (global.json) et
l'éditeur Godot 4.6.3 .NET avec sa console pour les images de référence.
Utiliser une installation UE5 autorisée avec le module intégré ProceduralMeshComponent.
La configuration proposée cible UE 5.5. Epic indique VS 2022 17.8 minimum,
17.10 recommandé, MSVC 14.38.33130 et Windows SDK 10.0.19041 minimum,
10.0.22621 ou supérieur recommandé. Installer la charge C++ pour le jeu
si elle manque sur la machine de test. Pour une autre version déjà disponible,
vérifier ses exigences et fournir son répertoire à -UE.
[Documentation Epic 5.5](https://dev.epicgames.com/documentation/en-us/unreal-engine/setting-up-visual-studio-development-environment-for-cplusplus-projects-in-unreal-engine?application_version=5.5)

Depuis PowerShell 7, adapter les chemins des deux éditeurs.

~~~powershell
git clone --branch experiment/ue0-desert-supply https://github.com/Reddevil1919/Iron-dominion.git Iron-UE0
Set-Location Iron-UE0
git checkout --detach 3d0c83d58d530260e92503d882bc1d36f4024bb2
$ue = 'C:\Program Files\Epic Games\UE_5.5'
$godot = 'C:\Tools\Godot\Godot_v4.6.3-stable_mono_win64_console.exe'
$script = '.\experiments\ue0\run.ps1'
pwsh -File $script -Mode Doctor -UE $ue -Godot $godot
pwsh -File $script -Mode Verify -UE $ue
pwsh -File $script -Mode Play -UE $ue
pwsh -File $script -Mode Play -UE $ue -Enhanced
pwsh -File $script -Mode All -UE $ue -Godot $godot
~~~

Le SHA épingle les sources du prototype. Les rapports sont sur la tête de branche.
Le diagnostic inventorie matériel et outils détectables. Confirmer dans le journal
RHI le GPU actif et son pilote. Chaque lancement écrit dans
`experiments/ue0/Local/run.log`. Le code de sortie 0 indique la fin des étapes
demandées, une erreur interrompt le script avec un code non nul.
`Export` fonctionne sans UE. Il reconstruit le programme C#, compare replay.json
et repeat.json, exécute les tests Python et génère les triangles texte depuis
les OBJ du dépôt. Vérifier le SHA dans RESULTS.md si la machine diffère.

`Verify` compile UE0Editor Win64 Development, démarre Entry en mode jeu
avec NullRHI et exige UE0_VERIFIED dans Local/verify.log après contrôle
des positions des 13 acteurs aux ticks 0, 100 et 200. `Play` lance ensuite
le rendu autonome via UnrealEditor -game. Pour un fichier différent,
après Verify, exécuter depuis la racine du clone :

~~~powershell
& "$ue\Engine\Binaries\Win64\UnrealEditor.exe" "$PWD\experiments\ue0\UE0.uproject" -game -windowed -ResX=1920 -ResY=1080 "-ReplayFile=$PWD\experiments\ue0\Local\repeat.json"
~~~

Déplacer la caméra avec W A S D et zoomer avec la molette. Les touches
1, 2 et 3 rappellent tactique, base et périphérie. Home revient à la
première vue. Espace suspend ou reprend, R revient au début et point avance
d'un tick. Cliquer près du centre projeté d'une unité affiche son ID.
Tester le char en pause, à mi-course, après retour au début et au zoom maximum.

`Capture` produit les trois PNG Godot et six PNG UE dans Local avec images.json.
Le script instrumente une copie du harnais pour enregistrer GetValidationTick
et utilise une copie du projet à profil unique. Vérifier la console en cas
d'échec de chargement du profil. Le rendu Godot se fait à débit imposé,
avec boucle de rendu interrompue entre les prises. Pour Forward+ reproduire
séparément le protocole 7.3 avec `--rendering-method forward_plus --rendering-driver vulkan`
et relever le moteur réellement annoncé. Garder les originaux hors Git.

`Bench` exécute 18 processus. `All` enchaîne export, référence, vérification,
captures et mesures. Attendre la fin de compilation des shaders avant les mesures.
Vérifier VSync, résolution interne 100 %, absence de limite et de génération de
trames dans le pilote. Les CSV et frames.json sont sous Local. Rejeter toute
série incomplète ou dont la charge visible est insuffisante. Les fichiers
sont remplacés à chaque reprise, les archiver localement avant une autre session.

## Régression et retrait

~~~powershell
dotnet build IronDominion.sln -c Release
dotnet test IronDominion.sln -c Release --no-build
~~~

Depuis le clone Linux doté du SDK et de Godot .NET, exécuter aussi
`GODOT_BIN=/chemin/vers/godot scripts/validate-godot.sh`. Les outils ne
nécessitent aucune conversion binaire versionnée. Pour retirer l'expérience,
fermer UE et revenir à main ou supprimer le clone isolé après conservation
des preuves. Godot démarre avec la procédure habituelle.
