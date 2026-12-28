# Loucetios

Loucetios analyse votre PC et votre installation de DCS World, puis propose les réglages adaptés. Rien n'est modifié tant que vous ne cliquez pas sur « Optimiser DCS ».

Il fonctionne sous Windows 10 et 11 (64 bits), sans installation et sans connexion Internet.

## Utilisation

1. Fermez DCS.
2. Lancez `Loucetios.exe`. Le programme n'est pas signé : Windows peut afficher « Windows a protégé votre ordinateur ».
3. Sur l'accueil, choisissez Performances, Équilibré ou Qualité, puis écran ou VR.
4. Cliquez sur « Optimiser DCS ». La page « Réglages DCS » permet de décocher ce que vous voulez garder.
5. « Annuler la dernière application » remet les valeurs précédentes.

Le profil Performances ne propose jamais une valeur plus coûteuse que la vôtre.

## Presets

La page « Mes presets » enregistre vos options graphiques, de cockpit et de VR sous un nom, sans limite de nombre. Vous pouvez les appliquer, les renommer, les supprimer et les partager. Un preset importé ne change pas votre définition d'écran. Les réglages hors menu et ceux de Tacview n'en font pas partie.

## Mesurer un vol

1. Sur la page « Mesures », cliquez sur « Activer la mesure ».
2. Laissez Loucetios ouvert et volez au moins une minute.
3. Revenez sur la page et cliquez sur « Actualiser ».

Loucetios affiche les images par seconde, les 1 % les plus bas, les saccades et le composant qui limite. La recherche guidée change un seul réglage entre deux vols et le garde s'il fait gagner au moins 3 %.

La page « Scripts et mods » mesure le coût de chaque script d'export et permet de le mettre en pause.

## Mode vol

Loucetios demande aux logiciels que vous cochez de se fermer, passe Windows en « Meilleures performances », lance DCS, puis remet tout en place. Aucun logiciel n'est arrêté de force.

## Réglages hors du menu de DCS

Le profil Performances en propose deux, écrits dans `autoexec.cfg`. Ils ne sont jamais cochés d'office, car leur gain n'est pas mesuré :

- objets affichés jusqu'à 60 km au lieu de 80 ;
- plus d'enregistrement de replay.

## Vérification d'intégrité

Loucetios n'écrit jamais dans le dossier d'installation de DCS. Il ne modifie que ces éléments de `Saved Games\DCS` :

- `Config\options.lua`, le fichier que le menu Options de DCS écrit lui-même ;
- `Config\autoexec.cfg`, seulement si vous cochez un réglage hors menu. Vos propres lignes sont conservées ;
- `Scripts\Hooks\loucetios_mesure.lua`, seulement pendant que la mesure est active ;
- `Scripts\Loucetios` et un bloc de trois lignes en tête de `Scripts\Export.lua`, seulement si vous mesurez ou mettez en pause des scripts. Les autres lignes ne changent pas ;
- `Config\Input`, `Config\View` et `Scripts\Export.lua`, seulement quand vous restaurez une sauvegarde ;
- d'anciens journaux, replays et mesures, envoyés à la Corbeille si vous les cochez ;
- `fxo` et `metashaders2`, les caches de shaders, seulement si vous demandez de les vider. DCS les recrée.

Les valeurs proposées sont comparées à celles que votre version de DCS accepte (`optionsDb.lua`, en lecture seule).

La réparation de DCS lance l'outil officiel d'Eagle Dynamics, ou celui de Steam. C'est lui qui modifie alors l'installation.

## Réglages Windows

Loucetios ne demande jamais les droits administrateur. Après confirmation, il peut changer le mode d'alimentation, le mode Jeu, l'enregistrement permanent et la carte graphique de DCS. Le bouton « Annuler les réglages Windows » remet les anciennes valeurs.

## Limites

- Les niveaux de carte graphique et de processeur de l'accueil sont estimés d'après leur nom. Seule la page « Mesures » contient des mesures.
- La température du processeur n'est pas lue : cela demande un pilote système.
- Loucetios ne change pas les cœurs utilisés par DCS, qui les répartit déjà lui-même.
- La définition du casque VR n'est pas détectée.

## Confidentialité

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

Loucetios ne se connecte pas à Internet. Les mesures restent sur votre PC.

## Code signing policy

La signature n'est pas encore active. La demande est prévue auprès de SignPath Foundation. Une fois acceptée, cette section portera leur mention obligatoire et la liste des rôles.

## Fichiers

- Sauvegardes : `%LOCALAPPDATA%\Loucetios\sauvegardes`
- Presets : `%LOCALAPPDATA%\Loucetios\presets`
- Autres données de Loucetios : `%LOCALAPPDATA%\Loucetios`
- Rapport sans fenêtre : `Loucetios.exe --rapport rapport.txt`

## Désinstaller

1. Désactivez la mesure et réactivez les scripts en pause.
2. Annulez les réglages Windows si vous le souhaitez.
3. Supprimez `Loucetios.exe` et le dossier `%LOCALAPPDATA%\Loucetios`.

## Compiler

Avec le SDK .NET 8 ou plus récent :

    dotnet build Loucetios.csproj -c Release

Tests, avec une copie de vos fichiers DCS :

    dotnet run --project tests -- options.lua optionsDb.lua
    lua5.1 tests/sonde.lua

## Licence

MIT. Loucetios est un projet indépendant, sans lien avec Eagle Dynamics.
