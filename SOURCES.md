# Sources des règles

Consultées le 27 décembre 2026.

## Fichiers officiels de DCS (version 2.9.34.31370)

| Fichier | Ce qu'il établit |
|---|---|
| `MissionEditor\modules\Options\optionsDb.lua` | Valeurs admises et préréglages Bas, Moyen, Haut et VR |
| `MissionEditor\modules\Options\TabViewGraphics.lua` | DLSS impose DLAA, FSR et NIS imposent TAA, ombres plates ou coupées désactivent SSS |
| `Config\terrain\*.lua` | Bâtiments affichés jusqu'à 10, 15, 20, 25 ou 30 km selon la distance de visibilité |
| `Config\Effects\shadows.lua` | Ombres de 1024 à 8192 selon le niveau |
| `Config\graphics_readme.txt` | `autoexec.cfg` passe avant le menu Options |

## Sources publiques

| Source | Nature | Utilisée pour |
|---|---|---|
| [FAQ Eagle Dynamics](https://www.digitalcombatsimulator.com/en/support/faq/custom_settings/) | Officielle | Modifier `options.lua` dans Saved Games |
| [Guide de dépannage des performances](https://forum.dcs.world/topic/393369-performance-troubleshooting-guide/) | Communauté, épinglé sur le forum officiel | Caches, espace libre, fichier d'échange, compatibilité, alimentation, scripts |
| [Guide du 8492nd](https://www.8492sqdn.net/guides/dcs/performance/) | Communauté | Préchargement (2 km par Go), 32 Go de mémoire, SSD |
| [DCS Graphics Optimizer](https://github.com/Fox3Luck/DCS-Graphics-Optimizer/blob/main/docs/USER-GUIDE.md) | Banc d'essai d'un outil tiers | SSAO 14,7 %, nuages 9,9 %, eau 8,2 %, sur 9800X3D + RTX 4080 en 4K |
| [Fly Away Simulation](https://flyawaysimulation.com/ask/answers/best-graphics-settings-dcs-world/) | Presse spécialisée | Répartition processeur, carte graphique, mémoire |
| [Performances sur la carte Irak](https://forum.dcs.world/topic/372074-performance-on-iraq-map-or-dcs-world-29148394-performance-testing) | Retour de joueur | Ombres du terrain « Plates » |
| [Distance des objets](https://forum.dcs.world/topic/320212-theres-a-lua-settings-tweak-to-increase-performance-if-youre-currently-cpu-bottlenecked/) | Retours de joueurs, 2023, sans mesure | Objets à 60 km dans `autoexec.cfg` |
| [disable_write_track](https://forum.dcs.world/topic/178239-disable-track-file-recording-in-mp/) | Forum, avec réponse d'Eagle Dynamics : peu de différence | Replays coupés |
| [Tacview, options d'export](https://raia-software-inc.gitbook.io/tacview/flight-simulator/dcs-world/dcs-exporter-options) | Éditeur | Mode Rapide |
| [Tacview et FPS](https://forum.dcs.world/topic/322640-turn-off-tac-view-recording-in-dcs-options-if-you-have-fps-problems-on-big-servers-and-have-tac-view) | Retours de joueurs, de moins de 1 à 50 images/s | Coût des scripts d'export |
| [Smart Access Memory](https://www.techspot.com/article/2178-amd-smart-access-memory) | Banc d'essai, 36 jeux, sans DCS | Resizable BAR : 3 % en moyenne |
| [Intégrité de la mémoire](https://www.tomshardware.com/news/windows-vbs-harms-performance-rtx-4090) | Banc d'essai, sans DCS | 5 % en moyenne, 10 % dans Flight Simulator |
| [AMD Fluid Motion Frames](https://www.tomshardware.com/news/amd-adds-fluid-motion-frames-support-for-rx-6000-gpus) | Presse | Génération d'images par le pilote, cartes RX 6000 et suivantes |
| [NVIDIA Smooth Motion](https://www.nvidia.com/en-eu/geforce/news/nvidia-app-global-dlss-overrides-rtx-40-series-smooth-motion/) | Éditeur | Génération d'images par le pilote, cartes RTX 40 et 50 |
| [Quad Views](https://forum.dcs.world/topic/333666-dynamic-foveated-rendering-everything-in-one-page/page/9) | Retours de joueurs | Gain côté carte graphique, coût côté processeur |
| [Réparation de DCS](https://www.digitalcombatsimulator.com/en/support/faq/repair/) | Eagle Dynamics | `DCS_updater.exe repair` |
| [Hooks de DCS](https://wiki.hoggitworld.com/view/DCS_server_gameGUI) | Wiki Hoggit | Mesure depuis `Saved Games\DCS\Scripts\Hooks` |

## Pistes écartées

| Piste | Raison |
|---|---|
| Modifier `graphics.lua` ou `terrainoptions41.lua` | Fichiers de l'installation de DCS |
| [Lignes « render_..._in_mirrors »](https://forum.dcs.world/topic/389462-improved-performance-by-changing-just-a-couple-of-settings-in-autoexeccfg/) | Sans effet chez les joueurs qui les ont testées |
| `stereo_mode_use_shared_parser` | Eagle Dynamics l'a déclaré non terminé |
| [Couper SMT ou Hyper-Threading](https://forum.dcs.world/topic/320787-hyper-threading-should-be-off-for-dcs-mtmultithreading) | Résultats contradictoires |

## Ce qui reste une estimation

- L'indice de puissance des cartes graphiques et les niveaux de processeur (`Hardware.cs`).
- Les seuils qui associent un niveau de matériel à un réglage (`Engine.cs`).
- La charge en VR, comptée comme 8 millions de pixels quel que soit le casque.

Des mesures sur de vrais PC sont nécessaires pour les ajuster.

## Auto-test

| Source | Ce qu'elle établit |
|---|---|
| `MissionEditor\modules\Options\Data.lua` (DCS 2.9.34) | Le menu et le lanceur relisent `options.lua` avant de le réécrire |
| [DCS Graphics Optimizer](https://github.com/Fox3Luck/DCS-Graphics-Optimizer) | `optionsEditor.setOption` dans DCS, effet au chargement de la scène suivante, distance de visibilité comprise, options `--no-launcher` et `--force_disable_VR`, scène et caméra |
| [dcsctl](https://github.com/Rolln-dev/dcsctl-public) | `DCS.startMission` et `DCS.stopMission` depuis le menu, `UpdateManager` |
| [OpsDCS](https://github.com/pschiel/opsdcs) | Briefing affiché au départ d'une mission solo, vue libre |
