# Changelog de Loucetios

## 0.6.3 (29 décembre 2026)

Corrections trouvées par une grande série de tests :

- Un preset partagé et mal formé pouvait écrire une valeur que DCS ne sait pas lire. Il est maintenant refusé.
- autoexec.cfg : des lignes ajoutées après le bloc de Loucetios pouvaient se coller aux précédentes et devenir illisibles.
- Restaurer une sauvegarde abîmée ne remplace plus une partie des fichiers seulement.
- Recherche guidée : elle restait bloquée si le réglage en cours d'essai avait été changé dans DCS.
- Mode vol : après une coupure, un nouveau vol pouvait faire oublier le mode d'alimentation d'origine.
- « Régler Windows pour le jeu » et le mode vol ne remplacent plus les plans « Performances élevées » et « Performances optimales ».
- La mesure des scripts pouvait rester impossible à arrêter après la désinstallation des autres logiciels d'export.
- Un fichier de mesure, un état d'auto-test ou une copie d'options abîmés par une coupure ne bloquent plus Loucetios.
- « Réparer DCS » affichait une erreur avec la version Steam alors que la réparation était lancée.
- Processeurs Intel portables de 12e et 13e génération (i7-1260P, i7-1355U...) et Ryzen AI mieux évalués.
- Mémoire vive : plus de fausse alerte pour un écart d'arrondi (2666 et 2667), et un seul conseil XMP au lieu de deux.
- En VR, l'accueil n'annonce plus de réglage « à fort impact » quand tout est déjà appliqué.

## 0.6.2 (28 décembre 2026)

- Correction : avec une carte graphique de 12 Go ou moins, le profil Performances laissait les textures au maximum. Il propose maintenant « Textures » sur Moyen et « Textures du terrain » sur Bas, pour ne pas remplir la mémoire.

## 0.6.1 (28 décembre 2026)

- Correction : en profil Qualité ou Équilibré, l'auto-test court relevait des réglages d'après une scène calme, qui ne montre pas leur coût en multijoueur. Il ne relève plus rien.
- La batterie complète ne relève un réglage que si son coût est mesuré avec 361 unités et si l'objectif tient encore avec 811.
- Si vous avez lancé l'auto-test 0.5 ou 0.6 dans l'un de ces profils, vérifiez vos options : « Annuler la dernière application » les remet, ou relancez le profil Performances.

## 0.6 (28 décembre 2026)

- Batterie complète dans la page « Auto-test » : DCS est mesuré dans une scène calme, puis avec 131, 361 et 811 unités (véhicules au combat, navires et avions).
- Les options sont choisies avec 361 unités, puis chaque charge est mesurée de nouveau pour montrer l'avant et l'après.
- Loucetios signale quand aucune option graphique ne fait gagner d'images en forte charge.
- Si DCS ne tient pas 811 unités, la batterie continue sans ce niveau.
- Description complète en anglais et en espagnol sur GitHub.

## 0.5 (28 décembre 2026)

- Nouvelle page « Auto-test ». En un clic, Loucetios lance DCS, essaie jusqu'à 15 réglages graphiques sur une courte scène, garde ceux qui comptent, ferme DCS et applique le résultat.
- Un réglage qui ne fait rien gagner sur votre PC n'est pas baissé.
- Le profil et l'objectif de l'accueil guident la recherche. Qualité et Équilibré peuvent aussi relever des réglages si votre PC a de la marge.
- Le bouton « Arrêter l'auto-test » et une coupure remettent vos options d'origine.
- Limites : écran seulement, pas de VR. Les textures, la définition et les réglages du cockpit ne sont pas testés.

## 0.4 (28 décembre 2026)

- Cinq langues en plus du français : anglais, chinois simplifié, hindi, espagnol et arabe. Le choix se fait en bas à gauche.
- Au premier lancement, Loucetios prend la langue de Windows, ou l'anglais si elle n'est pas proposée.
- En arabe, l'interface se lit de droite à gauche.
- Correction : le texte des boutons inactifs était presque illisible.
- Correction : les colonnes Priorité, Impact et Actuel coupaient certains mots.

## 0.3.1 (28 décembre 2026)

- Le numéro de version est affiché en haut à gauche, sous le nom et dans la barre de titre.
- Correction : le bouton « Optimiser DCS » manquait sur l'accueil à l'ouverture.

## 0.3 (28 décembre 2026)

- Mesure des images par seconde et des saccades, avec historique, graphique et comparaison entre vols.
- Diagnostic du composant qui limite, avec conseil d'achat.
- Recherche guidée des réglages, un seul changement par vol.
- Coût de chaque script d'export, et mise en pause en un clic.
- Mode vol : ferme les logiciels choisis, lance DCS, puis remet tout en place.
- Réglages Windows en un clic, avec annulation et sans droits administrateur.
- Objectif d'images par seconde au choix.
- Presets Solo, Multijoueur, VR et Carte lourde, et partage par code.
- Analyse du journal de DCS et des mods.
- Nettoyage vers la Corbeille, sauvegarde des commandes, réparation officielle de DCS.
- Alerte après une mise à jour de DCS.
- VR : Quad Views et couches OpenXR.
- Correction : avec plusieurs écrans, Loucetios retient celui réglé dans DCS.
- Correction : le numéro de version est le même partout dans l'exécutable.

## 0.2 (28 décembre 2026)

- Presets : nombre illimité, à enregistrer, appliquer, renommer, supprimer et partager.
- Réglages hors du menu de DCS, décochés par défaut : objets affichés jusqu'à 60 km au lieu de 80, arrêt des replays.
- Tacview : mode d'enregistrement plus léger proposé.
- Conseils PC : scripts d'export et Resizable BAR.
- Nouveau logo.
- Nouvelle interface : Accueil, Réglages DCS, PC et Windows, Mes presets.

## 0.1 (27 décembre 2026)

- Première version : analyse du PC et de DCS, trois profils (Performances, Équilibré, Qualité), écran ou VR.
- Application des réglages avec sauvegarde et annulation.
- Export d'un rapport.
