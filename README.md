# Craft Me Up

## Table of contents

- [Français](#français)
  - [Configuration requise](#configuration-requise)
  - [Compiler et lancer](#compiler-et-lancer)
  - [Comment jouer](#comment-jouer)
  - [Aide-mémoire des fonctionnalités](#aide-mémoire-des-fonctionnalités)
  - [Notes sur l'implémentation actuelle](#notes-sur-limplémentation-actuelle)
- [English](#english)
  - [Requirements](#requirements)
  - [Build and run](#build-and-run)
  - [How to play](#how-to-play)
  - [Feature cheatsheet](#feature-cheatsheet)
  - [Current implementation notes](#current-implementation-notes)

## Français

Craft Me Up est un jeu de tir en vue de dessus dans lequel le joueur doit survivre à des vagues de monstres dans un monde de style cubique généré aléatoirement. Ce dépôt contient le jeu WinForms original dans `ShootMeUp` et sa version portée sur Godot en C# dans `craft-me-up`. Les instructions de compilation ci-dessous concernent le projet Godot.

### Configuration requise

- Godot Engine 4.7.2, édition .NET
- SDK .NET 8

L'édition standard de Godot ne peut pas compiler ce projet C#.

### Compiler et lancer

Depuis la racine du dépôt, compilez le projet Godot avec PowerShell :

```powershell
Set-Location .\craft-me-up
dotnet build ".\Craft Me Up.csproj"
```

Pour lancer le jeu, ouvrez `craft-me-up\project.godot` avec Godot 4.7.2 .NET, laissez l'éditeur importer le projet, puis appuyez sur F5. Le menu principal est la scène principale du projet.

Pour exporter une version Windows, installez les modèles d'export .NET correspondants de Godot, ouvrez Project > Export, sélectionnez le profil Windows Desktop existant, puis exportez. Le chemin de sortie du profil est `craft-me-up\builds\CraftMeUp.exe`.

### Comment jouer

Déplacez-vous avec les touches W, A, S, D ou les flèches. Visez avec la souris. Cliquez avec le bouton gauche pour tirer des flèches et avec le bouton droit pour lancer des boules de feu. Utilisez la molette de la souris pour zoomer avec la caméra. Appuyez sur Échap pour mettre le jeu en pause ou reprendre.

Le jeu génère un biome choisi selon des poids, place des obstacles destructibles et lance la première vague après une période de grâce de 3 secondes. Les ennemis apparaissent à une seconde d'intervalle. Éliminez la vague en cours pour passer à la suivante ; le budget d'ennemis augmente à chaque vague et peut inclure des ennemis plus rares. Une vague de boss apparaît toutes les cinq vagues.

L'interface affiche la santé, la vague et le score. Les boss ont une barre de santé. Vaincre un boss restaure un point de santé si le joueur en a perdu. À la mort du joueur, l'écran affiche le score de la partie et propose les options Respawn ou Title screen. Respawn restaure la santé maximale au point d'apparition initial, conserve le même monde, la même vague et le même score, et supprime les projectiles existants.

### Aide-mémoire des fonctionnalités

| Fonctionnalité        | Fonctionnement                                                                                                                                                                                                                                                                                              |
| --------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Vitesse du jeu        | Le curseur des paramètres règle la vitesse du jeu de 50 % à 200 %, par incréments de 10 %. La valeur est enregistrée et agit sur le rythme et les déplacements du jeu.                                                                                                                                      |
| Visée automatique     | Lorsqu'elle est activée dans les paramètres, les tirs ciblent l'ennemi le plus proche. Lorsqu'elle est désactivée, les tirs suivent le curseur de la souris.                                                                                                                                                |
| Sélection du biome    | Un biome est sélectionné lors de la génération de la carte. Les poids actuels sont Plaines 50, Jungle 30, Désert 15 et Montagne 5.                                                                                                                                                                          |
| Taille de la carte    | `WorldGenerator.MapSizeInTiles` est exposé dans l'Inspecteur et accepte de 16 à 512 tuiles. La valeur par défaut du script est 256 ; la scène principale actuelle la règle à 96.                                                                                                                            |
| Densité des obstacles | Le générateur utilise un budget d'obstacles plus faible pour les secteurs proches du centre de la carte et plus élevé près de ses limites. Les obstacles peuvent être détruits ou contournés.                                                                                                               |
| Poids des ennemis     | Les ennemis ordinaires ont les poids suivants : Zombie 1, Skeleton 3, Baby Zombie 5, Zombie Pigman 10 et Blaze 20. Le poids influe à la fois sur les chances de sélection et sur la part du budget de vague consommée par l'ennemi. Les ennemis de poids élevé deviennent plus probables au fil des vagues. |
| Vagues de boss        | Aux vagues divisibles par 50, des Dragons apparaissent. Sinon, les vagues divisibles par 25 font apparaître des Withers ; celles divisibles par 10 font apparaître des Wither Skeletons ; les autres multiples de cinq font apparaître des Spider Jockeys.                                                  |
| Score                 | Les ennemis vaincus rapportent les points suivants : Zombie 1, Skeleton 3, Baby Zombie 4, Zombie Pigman 5, Blaze 6, Spider Jockey 20, Wither Skeleton 50, Wither 100 et Dragon 250.                                                                                                                         |
| Soin après un boss    | Vaincre un boss restaure un point de santé si le joueur en a perdu. La santé ne peut pas dépasser son maximum et cette récompense ne ressuscite pas un joueur mort.                                                                                                                                         |

### Notes sur l'implémentation actuelle

La carte générée est finie et n'est pas pseudo-infinie. Le biome sélectionné reste le même pendant toute la partie ; il ne change pas après les combats contre les boss.

## English

Craft Me Up is a top-down shooter where the player survives waves of monsters in a randomly generated, block-style world. This repository contains the original WinForms game in `ShootMeUp` and its Godot C# conversion in `craft-me-up`. The build instructions below apply to the Godot project.

### Requirements

- Godot Engine 4.7.2 .NET edition
- .NET 8 SDK

The standard Godot edition cannot build this C# project.

### Build and run

From the repository root, build the Godot project with PowerShell:

```powershell
Set-Location .\craft-me-up
dotnet build ".\Craft Me Up.csproj"
```

To run the game, open `craft-me-up\project.godot` with Godot 4.7.2 .NET edition, let the editor import the project, and press F5. The main menu is the project's main scene.

To export a Windows build, install the matching Godot .NET export templates, open Project > Export, select the existing Windows Desktop preset, and export. The preset's output path is `craft-me-up\builds\CraftMeUp.exe`.

### How to play

Move with W, A, S, D or the arrow keys. Aim with the mouse. Left-click to shoot arrows and right-click to shoot fireballs. Use the mouse wheel to zoom the camera. Press Escape to pause or resume.

The game generates one weighted-random biome, places breakable obstacles, and starts the first wave after a 3-second grace period. Enemies spawn one second apart. Clear the current wave to advance; each new wave increases the enemy budget and can include rarer enemies. Boss waves occur every fifth wave.

The HUD shows health, wave, and score. Bosses have health bars. Defeating a boss restores one health point if the player is missing health. On death, the screen shows the run's score and offers Respawn or Title screen. Respawn restores full health at the original spawn point, keeps the same world, wave, and score, and clears existing projectiles.

### Feature cheatsheet

| Feature          | How it works                                                                                                                                                                                                                                                                      |
| ---------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Game speed       | The Settings slider changes game time from 50% to 200% in 10% steps. The value is saved and affects gameplay timing and movement.                                                                                                                                                 |
| Auto aim         | When enabled in Settings, shots target the closest enemy. When disabled, shots follow the mouse cursor.                                                                                                                                                                           |
| Biome selection  | One biome is selected when a map is generated. Current weights are Plains 50, Jungle 30, Desert 15, and Mountain 5.                                                                                                                                                               |
| Map size         | `WorldGenerator.MapSizeInTiles` is exported for the Inspector and accepts 16 to 512 tiles. Its script default is 256; the current main scene sets it to 96.                                                                                                                       |
| Obstacle density | The generator uses a lower obstacle budget for chunks near the map center and a higher budget near the map border. Obstacles can be broken or avoided.                                                                                                                            |
| Enemy weights    | Normal enemies have weights of 1 for Zombie, 3 for Skeleton, 5 for Baby Zombie, 10 for Zombie Pigman, and 20 for Blaze. The weight affects both selection chance and how much of the wave budget that enemy consumes. Higher-weight enemies become more likely as waves progress. |
| Boss waves       | On waves divisible by 50, Dragons spawn. Otherwise, waves divisible by 25 spawn Withers; waves divisible by 10 spawn Wither Skeletons; other fifth waves spawn Spider Jockeys.                                                                                                    |
| Score            | Defeated enemies award their score value: Zombie 1, Skeleton 3, Baby Zombie 4, Zombie Pigman 5, Blaze 6, Spider Jockey 20, Wither Skeleton 50, Wither 100, and Dragon 250.                                                                                                        |
| Boss healing     | Defeating a boss restores one health point if the player has lost health. Health cannot exceed its maximum, and a dead player is not revived by the reward.                                                                                                                       |

### Current implementation notes

The generated map is finite, not pseudo-infinite. The selected biome remains the same for the duration of a run; it does not change after boss encounters.
