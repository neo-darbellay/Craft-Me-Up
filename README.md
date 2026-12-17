# Craft Me Up

## Table of contents

- [Craft Me Up](#craft-me-up)
  - [Table of contents](#table-of-contents)
  - [English](#english)
    - [Overview](#overview)
    - [Requirements](#requirements)
    - [Build and run](#build-and-run)
    - [Controls](#controls)
    - [Gameplay](#gameplay)
    - [World and biomes](#world-and-biomes)
    - [Enemies and bosses](#enemies-and-bosses)
    - [Combat and player](#combat-and-player)
    - [Menus, HUD, and settings](#menus-hud-and-settings)
    - [Project structure](#project-structure)
    - [Implementation notes](#implementation-notes)
    - [Asset ownership notice](#asset-ownership-notice)
  - [Français](#français)
    - [Présentation](#présentation)
    - [Configuration requise](#configuration-requise)
    - [Compiler et lancer](#compiler-et-lancer)
    - [Comment jouer](#comment-jouer)
    - [Carte et biomes](#carte-et-biomes)
    - [Ennemis et boss](#ennemis-et-boss)
    - [Combat et interface](#combat-et-interface)
    - [Paramètres](#paramètres)
    - [Respawn](#respawn)
    - [Architecture](#architecture)
    - [Avis sur la propriété des ressources](#avis-sur-la-propriété-des-ressources)

## English

### Overview

**Craft Me Up** is a top-down 2D survival shooter built with Godot 4.7 and C#. It uses a finite, procedurally generated block world, escalating enemy waves, ranged and melee combat, breakable obstacles, bosses, health, coins, score, and persistent settings.

The repository also documents the original WinForms project in the surrounding repository context, but the currently supplied workspace contains the Godot conversion in `craft-me-up/`. `main_menu.tscn` is the entry scene.

### Requirements

- Godot Engine 4.7.2, **.NET edition**
- .NET 8 SDK for normal builds
- Godot Android builds use the project's Android `net9.0` target override
- Windows export: matching Godot 4.7.2 .NET export templates

The standard Godot edition cannot compile the C# scripts.

### Build and run

From the repository root, build the Godot project with PowerShell:

```powershell
Set-Location .\craft-me-up
dotnet build ".\Craft Me Up.csproj"
```

To run the game, open `craft-me-up\project.godot` with Godot 4.7.2 .NET edition, let the editor import the project, and press F5. The main menu is the project's main scene.

To export a Windows build, install the matching Godot .NET export templates, open Project > Export, select the existing Windows Desktop preset, and export. The preset's output path is `craft-me-up\builds\CraftMeUp.exe`.

### Controls

| Action          | Control                                              |
| --------------- | ---------------------------------------------------- |
| Move            | W/A/S/D or arrow keys                                |
| Shoot arrows    | Left mouse button                                    |
| Shoot fireballs | Right mouse button                                   |
| Aim             | Mouse cursor, or nearest enemy with auto aim enabled |
| Zoom camera     | Mouse wheel                                          |
| Pause/resume    | Escape                                               |
| Navigate menus  | Arrow keys, Enter/Space                              |
| Close settings  | Escape                                               |

The mouse can also use the menu buttons and pause/death screen controls. Q/E are mentioned in an old player source comment, but they are not configured input actions; the implemented shooting controls are left and right mouse buttons.

### Gameplay

1. The title screen shows an animated combat demo.
2. **Play** starts `maps/main.tscn`.
3. `WorldGenerator` creates a 128×128-tile map at the scene override, although the script supports 16–512 tiles.
4. The player starts in the center of the map.
5. A real-time three-second grace period starts before wave 1.
6. Enemies spawn in valid areas around the player with configurable delays.
7. Clearing a wave restores one health point if the player is damaged, advances to the next wave, and starts a real-time three-second grace period.
8. Boss waves regenerate the biome/map behind a loading screen and then begin the next-wave grace period.
9. Dying pauses the game and opens the death screen.
10. Respawn generates a completely new map, restores ten health, resets the wave to 1, score to 0, and coins to 0, and removes existing enemies and projectiles.

#### Wave generation

The normal wave budget is:

```text
3 + random(wave, wave × 3 - 1)
```

Normal enemy budget weights are:

| Enemy         | Budget weight | Selection probability changes              |
| ------------- | ------------: | ------------------------------------------ |
| Zombie        |             1 | Common in early waves, less dominant later |
| Skeleton      |             3 | Weight rises with wave progression         |
| Baby Zombie   |             5 | Fast, low-health melee enemy               |
| Zombie Pigman |            10 | Slow, high-health melee enemy              |
| Blaze         |            20 | Ranged fireball enemy                      |

Selection is weighted and also becomes stronger for higher-tier enemies as the wave number increases.

The main scene overrides the spawn cooldown settings to:

- starting cooldown: `1.0` second
- reduction per wave: `0.01` second
- minimum cooldown: `0.1` second
- random extra delay: `0.1–0.5` second

Grace periods, enemy spawn intervals, loading, and world regeneration timing are real-time and are not affected by `Engine.TimeScale`. Gameplay movement and combat still use Godot's game-speed time scaling.

### World and biomes

The generated map is finite and enclosed by a bedrock border. The player receives a reserved 3×3 area around the center.

| Biome    | Selection weight | Ground       | Foliage | Obstacles   |
| -------- | ---------------: | ------------ | ------- | ----------- |
| Plains   |               50 | Plains grass | 4%      | Wood        |
| Jungle   |               30 | Jungle grass | 12%     | Wood, dirt  |
| Desert   |               15 | Sand         | 0%      | Dirt        |
| Mountain |                5 | Stone        | 0%      | Cobblestone |

A random biome is selected when the map is generated. It remains active for that map and a new biome is selected when a boss wave regenerates the world.

World generation is separated into ground, foliage, obstacles, and border passes. Obstacle budget is lower near the map center and twice as dense near the border:

| Obstacle    |     Health |
| ----------- | ---------: |
| Cobblestone |         25 |
| Dirt        |          5 |
| Wood        |         10 |
| Spawner     | Invincible |

Enemies and projectiles can damage or destroy obstacles. Damage to the obstacle layer invalidates pathfinding caches so ground enemies recompute routes.

Ground enemies use a shared `PathField` flow field with a 40-tile search radius. It refreshes every 0.2 seconds, supports diagonal movement around open corners, allows costly paths through destructible obstacles, and treats bedrock/invincible obstacles as walls.

### Enemies and bosses

#### Normal enemies

| Enemy         | Health | Speed vs. player | Attack         | Preferred distance | Score |
| ------------- | -----: | ---------------: | -------------- | ------------------ | ----: |
| Zombie        |     10 |              40% | Melee          | Rush target        |     1 |
| Skeleton      |      5 |              50% | Arrow          | 6 tiles            |     3 |
| Baby Zombie   |      3 |             150% | Melee          | Rush target        |     4 |
| Blaze         |     10 |              25% | Small fireball | 9 tiles            |     6 |
| Zombie Pigman |     20 |              20% | Melee          | Rush target        |     5 |

Enemies move toward the player, path around obstacles when applicable, break obstacles if ranged and blocked, and attack the player or obstacles on collision.

#### Bosses

Bosses begin on wave 10 and replace or escalate by interval:

| Boss            | Health | Appears          | Number of bosses | Score | Bar color |
| --------------- | -----: | ---------------- | ---------------: | ----: | --------- |
| Spider Jockey   |     25 | Every 10th wave  |      `wave / 10` |    20 | Green     |
| Wither Skeleton |     35 | Every 20th wave  |      `wave / 20` |    50 | White     |
| Wither          |     50 | Every 50th wave  |      `wave / 50` |   100 | Red       |
| Ender Dragon    |    100 | Every 100th wave |     `wave / 100` |   250 | Purple    |

Boss count and type are chosen by the largest applicable wave interval. Bosses use flying/collision behavior and register named health bars with `BossBarManager`. Defeating a boss restores one health point.

### Combat and player

The player has 10 maximum health by default, 200 px/s base movement, 0.5-second hurt flash, and 0.3-second invincibility in the main scene. Hurting or invincibility timers use normal Godot processing and are affected by game speed.

Footprints are generated every 12 pixels of movement. They can fade over two seconds or be removed by timer depending on exported appearance settings.

#### Weapons

| Weapon   | Damage |            Relative speed |  Lifetime | Player cooldown |
| -------- | -----: | ------------------------: | --------: | --------------: |
| Arrow    |      2 | 3× reference player speed | 6 seconds |   0.351 seconds |
| Fireball |      5 | 1× reference player speed | 6 seconds |   1.054 seconds |

Enemies fire slower versions of arrows and fireballs, and enemy projectiles use 50% of the normal projectile speed. The Dragon's fireball ignores obstacles.

Projectiles stop at the first collision, damage enemies or the player according to shooter type, damage obstacles when allowed, and are removed after their lifetime.

#### Aiming and scoring

- Auto aim off: shots follow the mouse cursor.
- Auto aim on: shots target the closest node in the `enemies` group.
- Menu demo bots always use nearest-enemy aim assist.
- Defeated enemies award score and sometimes coins.
- Coins are stored on the run's `PlayerCharacter` and reset on respawn.
- `TrySpend` exists for future shops/upgrades, but no shop UI is implemented.

### Menus, HUD, and settings

#### Main menu

The menu contains a generated jungle tile background, a moving enemy/player demonstration, Play, Settings, Auto Aim, Game Speed, and Done controls. Menu navigation supports keyboard focus.

#### Pause and loading

- Escape pauses or resumes normal gameplay.
- The pause overlay provides Resume and Quit.
- The death overlay provides Respawn and Title screen.
- The loading screen pauses gameplay while the world is regenerated.
- The loading screen ignores Game Speed for dots and its minimum duration.
- Pause and death preserve `Engine.TimeScale`; paused nodes do not advance gameplay timers.

#### HUD

The bottom-left health panel uses full/empty heart textures. The top-right status panel shows:

- current wave
- score
- coins
- enemies remaining

Boss bars are stacked in the top-center. Off-screen indicators mark regular enemies and bosses, avoid HUD regions, and fade/scale regular arrows by distance.

#### Persistent settings

Settings are stored in `user://settings.cfg`:

- `game.auto_aim`
- `game.game_speed`

| Setting    | Range               | Default |
| ---------- | ------------------- | ------: |
| Auto aim   | On/off              |     Off |
| Game speed | 20%–300%, 10% steps |    100% |

`GameSpeed` sets `Engine.TimeScale`. It scales movement, physics, projectile movement/lifetime, attack timers, hurt/invincibility timers, menu demo timers, path refresh timing, and other normally processed timers. Loading and wave timers are real-time exceptions.

### Project structure

```text
craft-me-up/
├── project.godot
├── Craft Me Up.csproj
├── Craft Me Up.sln
├── main_menu.tscn
├── maps/main.tscn
├── assets/
│   ├── Enemy.tscn
│   ├── Projectile.tscn
│   ├── player_character.tscn
│   ├── footstep.tscn
│   └── tilesets/
├── scripts/
│   ├── Biomes.cs
│   ├── BossBarManager.cs
│   ├── Enemy.cs
│   ├── FollowCamera.cs
│   ├── Footstep.cs
│   ├── GameHud.cs
│   ├── GameSettings.cs
│   ├── LoadingScreen.cs
│   ├── MainMenu.cs
│   ├── MenuDemo.cs
│   ├── ObstacleLayer.cs
│   ├── OffscreenIndicators.cs
│   ├── PathField.cs
│   ├── PauseMenu.cs
│   ├── PlayerCharacter.cs
│   ├── Projectile.cs
│   ├── WaveManager.cs
│   └── WorldGenerator.cs
├── EditorScripts/
├── sprites/
└── assets/tilesets/
```

Important scene relationships:

- `WorldGenerator` creates ground, foliage, obstacles, and the player position.
- `WaveManager` owns wave state and enemy spawning.
- `Enemy` finds the player through the `player` group.
- `PlayerCharacter` finds enemies through the `enemies` group for auto aim.
- `PauseMenu` owns pause and respawn UI.
- `FollowCamera` reads ground and obstacle bounds and follows the player.
- `BossBarManager`, `GameHud`, `OffscreenIndicators`, and `LoadingScreen` use sibling nodes or groups to synchronize with gameplay.

### Implementation notes

- The map is finite and not pseudo-infinite.
- `WorldGenerator.MapSizeInTiles` is 128 in `maps/main.tscn`; the script default is 256.
- `Engine.TimeScale` ranges from 0.2 to 3.0.
- Loading-screen dot animation and minimum duration use wall-clock time.
- Wave grace periods and spawn intervals use wall-clock elapsed time while the tree is not paused.
- The main menu is independent of the selected in-game biome.
- Respawn creates a new world and resets run progress; it does not preserve the old map, wave, score, or coins.
- No shop, upgrade, campaign, save-slot, or multiplayer system is currently implemented.

### Asset ownership notice

This is an unofficial, non-commercial fan project and is not affiliated with, endorsed by, or sponsored by Mojang Studios or Microsoft. Minecraft and its related names, characters, designs, and assets belong to Mojang Studios, Microsoft, and/or their respective rights holders. I do not claim ownership of any Minecraft assets or Minecraft-derived content used in this project; all such rights remain with their respective owners.

## Français

### Présentation

**Craft Me Up** est un jeu de survie en vue de dessus, développé avec Godot 4.7 et C#. Le joueur survit à des vagues d'ennemis dans une carte cubique procédurale composée de tuiles, avec deux armes, des obstacles destructibles, des boss, des pièces, un score et des paramètres persistants.

### Configuration requise

- Godot Engine 4.7.2, édition **.NET**
- SDK .NET 8
- Modèles d'export .NET Godot 4.7.2 pour les exports Windows

L'édition standard de Godot ne peut pas compiler les scripts C#.

### Compiler et lancer

Depuis la racine du dépôt, compilez le projet Godot avec PowerShell :

```powershell
Set-Location .\craft-me-up
dotnet build ".\Craft Me Up.csproj"
```

Pour lancer le jeu, ouvrez `craft-me-up\project.godot` avec Godot 4.7.2 .NET, laissez l'éditeur importer le projet, puis appuyez sur F5. Le menu principal est la scène de démarrage.

Le profil **Windows Desktop** exporte vers `craft-me-up/builds/CraftMeUp.exe`.

### Comment jouer

- Déplacement : W, A, S, D ou les flèches.
- Flèches : bouton gauche de la souris.
- Boules de feu : bouton droit de la souris.
- Visée : souris ou ennemi le plus proche si la visée automatique est activée.
- Zoom : molette de la souris.
- Pause/reprise : Échap.
- Navigation des menus : touches fléchées, Entrée/Espace.

La partie commence avec une période de grâce réelle de trois secondes. Les ennemis apparaissent progressivement selon le budget de la vague. Une vague terminée restaure un point de santé, puis un délai de trois secondes précède la vague suivante.

### Carte et biomes

La carte fait 128×128 tuiles dans la scène principale, mais `WorldGenerator` accepte une taille de 16 à 512 tuiles. Elle est finie et entourée d'une bordure de bedrock.

| Biome    | Poids | Sol    | Foliage | Obstacles      |
| -------- | ----: | ------ | ------- | -------------- |
| Plaines  |    50 | Herbe  | 4 %     | Bois           |
| Jungle   |    30 | Herbe  | 12 %    | Bois, terre    |
| Désert   |    15 | Sable  | 0 %     | Terre          |
| Montagne |     5 | Pierre | 0 %     | Pierre taillée |

Un biome est choisi au hasard à chaque génération de carte. Les obstacles sont moins nombreux près du centre et plus nombreux près des bords.

### Ennemis et boss

Les ennemis ordinaires sont Zombie, Skeleton, Baby Zombie, Blaze et Zombie Pigman. Ils peuvent être au corps à corps ou tirer des projectiles. Les boss commencent à la vague 10 : Spider Jockey à partir de la vague 10, Wither Skeleton à 20, Wither à 50 et Ender Dragon à 100.

Les boss possèdent une barre de santé propre. Vaincre un boss restaure un point de santé.

### Combat et interface

Le joueur possède 10 points de santé maximum, peut tirer des flèches et des boules de feu, laisse des empreintes et bénéficie temporairement d'invulnérabilité après un dégât.

L'interface affiche les cœurs, la vague, le score, les pièces et les ennemis restants. Les ennemis hors écran sont indiqués par des flèches, tandis que les boss utilisent des barres dédiées en haut de l'écran.

### Paramètres

Les paramètres sont enregistrés dans `user://settings.cfg` :

- visée automatique : activée/désactivée
- vitesse du jeu : de 20 % à 300 %, par incréments de 10 %, avec 100 % par défaut

La vitesse du jeu agit sur `Engine.TimeScale` : mouvements, attaques, projectiles, timers de dégâts, rafraîchissement du champ de déplacement et démo du menu. Les périodes de vague, intervalles d'apparition et écrans de chargement utilisent un temps réel indépendant de cette vitesse.

### Respawn

Après la mort, **Respawn** supprime les acteurs, génère une nouvelle carte, remet la santé à son maximum, remet la vague et le score à zéro et efface les pièces ainsi que les projectiles. Le monde précédent n'est donc pas conservé.

### Architecture

Les principaux scripts se trouvent dans `craft-me-up/scripts/` : génération du monde, biomes, vagues, ennemis, joueur, projectiles, obstacles, champ de déplacement, caméras, interface, menus, paramètres et barre de boss. Les scènes principales sont `main_menu.tscn` et `maps/main.tscn`; les scènes d'unités sont dans `craft-me-up/assets/`.

### Avis sur la propriété des ressources

Ce projet de fans non officiel et non commercial n'est ni affilié à Mojang Studios ou Microsoft, ni approuvé ou commandité par ces sociétés. Minecraft, ses noms, personnages, designs et ressources associés appartiennent à Mojang Studios, Microsoft et/ou à leurs ayants droit respectifs. Je ne revendique aucun droit de propriété sur les ressources Minecraft ni sur le contenu dérivé de Minecraft utilisé dans ce projet; ces droits restent ceux de leurs propriétaires respectifs.
