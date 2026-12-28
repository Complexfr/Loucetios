<p align="center"><img src="assets/logo.png" width="140" alt="Logo de Loucetios"></p>

<p align="center"><b>Français</b> · <a href="README.en.md">English</a> · <a href="README.es.md">Español</a></p>

# Loucetios

Loucetios est un programme Windows gratuit qui cherche les meilleurs réglages de DCS World pour votre PC. Il analyse le matériel, les options du jeu et les fichiers installés, puis propose une configuration adaptée. Rien n'est modifié tant que vous ne l'avez pas demandé.

Il n'écrit jamais dans le dossier d'installation de DCS, pour rester compatible avec la vérification d'intégrité.

![Accueil de Loucetios](docs/accueil.png)

*Captures réalisées avec un PC et des vols d'exemple. Les chiffres affichés ne sont pas un gain annoncé.*

## Sommaire

- [État du projet](#état-du-projet)
- [Ce que Loucetios analyse](#ce-que-loucetios-analyse)
- [Fonctions](#fonctions)
- [Utilisation](#utilisation)
- [Auto-test](#auto-test)
- [Vérification d'intégrité](#vérification-dintégrité)
- [Limites](#limites)
- [Confidentialité](#confidentialité)
- [Questions fréquentes](#questions-fréquentes)
- [Compiler](#compiler)

## État du projet

La version actuelle est la 0.6.1. Le [changelog](CHANGELOG.md) liste les changements de chaque version.

Loucetios est encore en test. Le gain réel n'a pas été mesuré sur un ensemble de PC, et le passage de la vérification d'intégrité n'a pas encore été testé sur un serveur qui l'impose. Aucun exécutable n'est publié ici pour l'instant : il faut [compiler le programme](#compiler).

| Configuration | Prise en charge |
|---|---|
| Système | Windows 10 et 11, 64 bits |
| DCS World | Version Eagle Dynamics ou Steam |
| Affichage | Écran ou VR |
| Langues | Français, anglais, chinois simplifié, hindi, espagnol et arabe |
| Installation | Aucune, un seul exécutable |
| Droits administrateur | Jamais demandés |

## Ce que Loucetios analyse

- **Le PC :** processeur, carte graphique et son pilote, mémoire vive et vidéo, écrans, disque de DCS, alimentation, fichier d'échange et OpenXR.
- **DCS :** emplacement, version, options actuelles, `autoexec.cfg`, caches de shaders et journal du jeu.
- **Les ajouts :** mods et scripts d'export, comme ceux de Tacview ou de SRS.

Il en déduit un niveau de carte graphique et de processeur, puis choisit les réglages selon votre définition d'écran et votre objectif d'images par seconde. Chaque proposition affiche la valeur actuelle, la valeur conseillée, l'impact attendu et la raison. Les sources des règles sont dans [SOURCES.md](SOURCES.md).

![Réglages proposés](docs/reglages.png)

## Fonctions

| Page | Ce qu'elle permet |
|---|---|
| Accueil | Choisir un profil (Performances, Équilibré ou Qualité), l'écran ou la VR, et un objectif d'images par seconde |
| Réglages DCS | Voir chaque réglage proposé et décocher ceux que vous voulez garder |
| Auto-test | Chercher automatiquement les meilleures options dans DCS |
| Mesures | Mesurer les vols, les comparer et trouver le composant qui limite |
| Mode vol | Fermer les logiciels choisis, lancer DCS, puis tout remettre en place |
| Mes presets | Enregistrer, appliquer et partager autant de configurations que voulu |
| Scripts et mods | Mesurer le coût des scripts d'export, les mettre en pause et lire l'analyse du journal |
| PC et Windows | Voir les conseils pour le PC, régler Windows et exporter un rapport |
| Entretien | Nettoyer, sauvegarder les commandes et lancer la réparation officielle de DCS |

## Utilisation

1. Fermez DCS.
2. Lancez `Loucetios.exe`. Le programme n'est pas signé : Windows peut afficher « Windows a protégé votre ordinateur ».
3. Sur l'accueil, choisissez Performances, Équilibré ou Qualité, puis écran ou VR.
4. Cliquez sur « Optimiser DCS ». La page « Réglages DCS » permet de décocher ce que vous voulez garder.
5. « Annuler la dernière application » remet les valeurs précédentes.

Le profil Performances ne propose jamais une valeur plus coûteuse que la vôtre.

### Auto-test

La page « Auto-test » fait tout seule la recherche des meilleures options graphiques. Comptez environ 20 à 40 minutes, sans toucher au PC.

1. Loucetios lance DCS et ouvre une courte scène sur la carte gratuite Caucasus : une ville, un aérodrome et des nuages.
2. Il mesure vos options actuelles, puis change un réglage à la fois. La scène est rechargée entre deux essais, DCS reste ouvert.
3. Il garde les réglages dont l'effet dépasse 2 % et la variation normale des mesures, puis vérifie l'ensemble.
4. Il ferme DCS, remet vos options d'origine et applique le résultat. « Annuler la dernière application » l'annule.

![Fin d'une batterie complète, ici avec un DCS simulé](docs/autotest.png)

La **batterie complète** fait la même recherche en forte charge. Comptez 1 h à 1 h 30.

| Charge | Contenu |
|---|---|
| Scène calme | La scène de l'auto-test |
| 131 unités | 96 véhicules, 4 navires et 31 avions |
| 361 unités | 288 véhicules, 10 navires et 63 avions. Les options sont choisies ici |
| 811 unités | 680 véhicules, 20 navires et 111 avions |

Les véhicules des deux camps se tirent dessus sur l'aérodrome de Senaki. Toutes les unités sont immortelles, pour que la charge reste la même d'un essai à l'autre. Chaque charge est mesurée avant et après. Si DCS ne tient pas 811 unités, la batterie continue sans ce niveau.

Conditions : DCS fermé au départ, carte Caucasus installée et connexion automatique à DCS. Le test se fait sur écran, pas en VR. Il ne couvre ni les réglages lus seulement au démarrage de DCS, comme la définition ou les textures, ni ceux du cockpit.

L'auto-test court ne relève jamais un réglage : une scène calme ne montre pas ce qu'il coûte en multijoueur. La batterie complète peut le faire en profil Qualité ou Équilibré, si le coût est mesuré avec 361 unités et si l'objectif tient encore avec 811.

L'auto-test court a tourné dans DCS sur un seul PC. La batterie complète n'a été vérifiée qu'avec un DCS simulé.

### Presets

La page « Mes presets » enregistre vos options graphiques, de cockpit et de VR sous un nom, sans limite de nombre. Vous pouvez les appliquer, les renommer, les supprimer et les partager. Un preset importé ne change pas votre définition d'écran. Les réglages hors menu et ceux de Tacview n'en font pas partie.

### Mesurer un vol

1. Sur la page « Mesures », cliquez sur « Activer la mesure ».
2. Laissez Loucetios ouvert et volez au moins une minute.
3. Revenez sur la page et cliquez sur « Actualiser ».

Loucetios affiche les images par seconde, les 1 % les plus bas, les saccades et le composant qui limite. La recherche guidée change un seul réglage entre deux vols et le garde s'il fait gagner au moins 3 %.

![Mesures d'un vol](docs/mesures.png)

La page « Scripts et mods » mesure le coût de chaque script d'export et permet de le mettre en pause.

### Mode vol

Loucetios demande aux logiciels que vous cochez de se fermer, passe Windows en « Meilleures performances », lance DCS, puis remet tout en place. Aucun logiciel n'est arrêté de force.

### Réglages hors du menu de DCS

Le profil Performances en propose deux, écrits dans `autoexec.cfg`. Ils ne sont jamais cochés d'office, car leur gain n'est pas mesuré :

- objets affichés jusqu'à 60 km au lieu de 80 ;
- plus d'enregistrement de replay.

## Vérification d'intégrité

Loucetios n'écrit jamais dans le dossier d'installation de DCS. Il ne modifie que ces éléments de `Saved Games\DCS` :

- `Config\options.lua`, le fichier que le menu Options de DCS écrit lui-même ;
- `Config\autoexec.cfg`, seulement si vous cochez un réglage hors menu. Vos propres lignes sont conservées ;
- `Scripts\Hooks\loucetios_mesure.lua`, seulement pendant que la mesure est active ;
- `Scripts\Hooks\loucetios_autotest.lua`, les missions `Missions\loucetios_autotest*.miz` et deux fichiers dans `Logs`, seulement pendant l'auto-test ;
- `Scripts\Loucetios` et un bloc de trois lignes en tête de `Scripts\Export.lua`, seulement si vous mesurez ou mettez en pause des scripts. Les autres lignes ne changent pas ;
- `Config\Input`, `Config\View` et `Scripts\Export.lua`, seulement quand vous restaurez une sauvegarde ;
- d'anciens journaux, replays et mesures, envoyés à la Corbeille si vous les cochez ;
- `fxo` et `metashaders2`, les caches de shaders, seulement si vous demandez de les vider. DCS les recrée.

Les valeurs proposées sont comparées à celles que votre version de DCS accepte (`optionsDb.lua`, en lecture seule).

La réparation de DCS lance l'outil officiel d'Eagle Dynamics, ou celui de Steam. C'est lui qui modifie alors l'installation.

## Réglages Windows

Loucetios ne demande jamais les droits administrateur. Après confirmation, il peut changer le mode d'alimentation, le mode Jeu, l'enregistrement permanent et la carte graphique de DCS. Le bouton « Annuler les réglages Windows » remet les anciennes valeurs.

## Limites

- Les niveaux de carte graphique et de processeur de l'accueil sont estimés d'après leur nom. Seules les pages « Mesures » et « Auto-test » contiennent des mesures.
- La température du processeur n'est pas lue : cela demande un pilote système.
- Loucetios ne change pas les cœurs utilisés par DCS, qui les répartit déjà lui-même.
- La définition du casque VR n'est pas détectée.

## Confidentialité

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

Loucetios ne se connecte pas à Internet. Les mesures restent sur votre PC.

## Code signing policy

La signature n'est pas encore active. La demande est prévue auprès de SignPath Foundation. Une fois acceptée, cette section portera leur mention obligatoire et la liste des rôles.

## Questions fréquentes

**Combien d'images par seconde vais-je gagner ?**
Cela dépend du PC, de la mission et des réglages de départ. La page « Mesures » compare vos propres vols, avant et après.

**Puis-je revenir en arrière ?**
Oui. Loucetios sauvegarde vos options avant chaque application, et « Annuler la dernière application » les remet.

**Pourquoi Windows ou mon antivirus affiche-t-il une alerte ?**
Le programme n'est pas encore signé. Un antivirus peut donc le signaler à tort. En cas de doute, ne l'ouvrez pas : lisez le code, puis compilez-le vous-même.

**Faut-il fermer DCS ?**
Oui, pour appliquer des réglages. DCS réécrit ses options en se fermant et effacerait les changements.

**Le lanceur de DCS garde-t-il les réglages ?**
Oui. Il réécrit `options.lua` à son ouverture, mais relit d'abord vos valeurs. Appliquez vos réglages quand il est fermé.

**Comment signaler un problème ?**
Ouvrez une [issue](https://github.com/Complexfr/Loucetios/issues). Vous pouvez y joindre le rapport de la page « PC et Windows », après l'avoir relu.

## Fichiers

- Sauvegardes : `%LOCALAPPDATA%\Loucetios\sauvegardes`
- Presets : `%LOCALAPPDATA%\Loucetios\presets`
- Langue choisie : `%LOCALAPPDATA%\Loucetios\langue.txt`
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
    lua5.1 tests/autotest.lua

Sans fichier de DCS :

    python3 tests/langues.py
    dotnet run --project captures -- images

## Traduire

Chaque langue est un fichier du dossier `langues` : une ligne de français, sa traduction en dessous, puis une ligne vide. `tests/langues.py` signale les textes oubliés. Les traductions n'ont pas encore été relues par des joueurs de chaque langue : les corrections sont bienvenues.

## Licence

MIT. La scène de l'auto-test vient de [DCS Graphics Optimizer](https://github.com/Fox3Luck/DCS-Graphics-Optimizer), aussi sous licence MIT ; les scènes chargées en sont dérivées par `missions/generer.py` : voir [missions/LICENCE.txt](missions/LICENCE.txt). Loucetios est un projet indépendant, sans lien avec Eagle Dynamics.
