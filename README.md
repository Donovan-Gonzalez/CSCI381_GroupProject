# Warden's Keep

A 2D top-down dungeon roguelike built in Unity for **CSCI 381 (Fall 2026)**. *(Working title - the name may still change.)*
Pick a hero, fight through a random dungeon of connected rooms, learn new actions and elements, and beat the boss of each of the **4 stages**.

## How to play

Your attacks fire **automatically** at the nearest enemy in range - you just move and use your abilities.

| Key | What it does |
|---|---|
| **W / A / S / D** | Move |
| *(automatic)* | Attacks fire on their own at the nearest enemy in range |
| **Left / Right** | Switch weapon (primary / secondary) |
| **Up / Down** | Switch element (none / the ones you have earned) |
| **Space** | Character ability (Vanguard: Dash, Ember: Roll, Sorcerer: Blink) |
| **E** | Special (Ember: Rapid Fire, Soul Banner: Soul Burst, Hammer's Homerun: charge the bat) |
| **P / Esc** | Pause |

The menus work with the **mouse** too (click a hero or weapon, click again to confirm). **K** opens the keybinds menu, where you can rebind every key.

### Heroes and weapons

| Hero | Ability | Weapons |
|---|---|---|
| **Vanguard** | Dash | Sword, Axe, Hammer |
| **Ember** | Roll (and Rapid Fire on E) | Bow, Dagger, Firearms |
| **Sorcerer** | Blink | Staff, Tome, Soul Banner |

Every weapon starts with one action and learns more by clearing rooms. Elements you earn are shared by all of your weapons, including ones you pick up later. Attacks have **attributes** (Slash, Puncture, Impact, Arcane) and can be given an **element**. Enemies are weak to some attributes and tough against others, so switch weapons and elements to hit their weaknesses.

### Elements

Elements are earned by clearing rooms and change what an attack does. The table below is the basic effect; most weapon actions also have their **own special effect for each element** (for example, the Sword's shock Thrust becomes a lightning lance, the Bow's fire Arrow Rain becomes a meteor shower, and the Revolver's poison 6th shot plants a plague that spreads):

| Element | Effect |
|---|---|
| **Ignite** | Burns the enemy for 3s |
| **Chill** | Slows (and can freeze) the enemy |
| **Shock** | Lightning jumps to the nearest other enemy |
| **Venom** | Leaves a toxic pool that damages and slows |
| **Black Hole** | Opens a small black hole that pulls enemies together |

### Enemies

Every enemy resists one attribute and is weak to another (the labels over their heads tell you which):

| Enemy | Resists | Weak to |
|---|---|---|
| **Brute** | Slash | Puncture |
| **Archer** | Puncture | Fire |
| **Mage** | Fire | Slash |
| **Skeleton Swarm** | Puncture | Impact |
| **Charger** (minotaur) | Impact | Frozen |
| **Slime** - splits in two when it dies | Impact | Frozen |
| **Imp** - throws fireballs, blinks away when hit | Fire | Void |
| **Necromancer** - raises skeletons; Shock breaks the spell | Void | Shock |
| **Shield Orc** - blocks Slash / Puncture from the front, turns slowly | - | Poison |
| **Bomb Goblin** - keeps its distance and lobs bombs at where you stand (get out of the red circle!); a Frozen hit puts out its fuse | Fire | Frozen |

Every stage ends with a boss. A boss has **3 phases** and its weakness changes each phase (the color of its aura shows the current one):

| Stage | Boss | Weakness by phase |
|---|---|---|
| 1 | **The Warden** | Slash -> Fire -> Puncture |
| 2 | **Orc Warchief** - charges, jump slams, calls Brutes | Puncture -> Frozen -> Shock |
| 3 | **Lich** - shadow spike lines, raises skeletons, graves open under you | Impact -> Fire -> Void |
| 4 | **The Warden** (stronger) | Slash -> Fire -> Puncture |

Each room gets a **point budget** that grows with depth and stage, and enemies are picked until the budget is spent (never more than 2 ranged enemies in a room). To add a new enemy type, add it to the `FoeType` enum and add one line to the `Pool` table at the top of `RunGenerator.cs`.

### The dungeon

- **Every run is a new random dungeon.** A run has **4 stages**; beat a stage's boss, pick a reward, and the next stage starts with a new map. You keep your hero, weapons, elements and health. Beat the stage 4 boss to win.
- Stage 1 starts in a fixed **tutorial room**, then 2-3 combat rooms, then the boss. The main path grows in a random direction. Later stages skip the tutorial and are bigger and harder.
- The whole stage is one connected dungeon: walk through the halls and **go back to any room you already cleared**.
- Doors lock when you enter a room with enemies and unlock for good once you clear it. Follow the green arrows to the next room.
- 1-3 doors lead to **optional side rooms**. Clear one and a **chest** appears in the middle of the room.
- The mini-map in the top-right shows where you are and which rooms are linked. Under it you can see the stage and the **seed** (the same seed gives the same run).

**Testing / demo keys** (only in the Unity editor and development builds; they are off in a normal build): **F6** new run, **F7** replay the same run, **F8** skip to the next stage (handy for seeing the later stages and bosses), **F9** get every element, **F10** switch the current weapon to its next action.

## Running the project

1. Install **Unity 6** (this project was made with `6000.6.0f1`) with the 2D / URP template.
2. Clone the repo and open the folder in Unity Hub.
3. Open `Assets/Scenes/SampleScene` and press **Play**.

Everything in the game is created from code, so there are no prefabs to set up.

## Project layout

```
Assets/
  Resources/
    Pixel/            pixel_atlas.bytes (characters, floors, walls) and pixel_fx.bytes (weapons, effects)
    Sprites/          Kenney 1-Bit tiles (weapon icons, chest, a few props)
  Scenes/             SampleScene
  Scripts/
    GameBootstrap     builds the camera and starts the game
    RunGenerator      builds a random dungeon for each stage (layout, side rooms, enemies, names); has the enemy Pool and the stage bosses
    RoomDirector      builds the map, doors, chests, stages, camera follow, rewards
    HeroController    the hero: movement, abilities, every weapon action
    FoeController     enemies and the boss
    CombatData        all weapons, actions, elements and numbers
    HudView           HUD, title / hero select, weapon select, reward and pause screens, mini-map
    KeyBinds          every key is registered here, so it can be rebound in the keybinds menu
    PixelArt          loads the character / floor / wall pixel art
    PixelFx           loads weapon and effect art, particles, beams
    PixelDraw         weapon icons (sword, axe, dagger, hammer)
    SpriteFactory     the old placeholder shapes and the Kenney tiles
    ElementFx         what each element does (burn, freeze, lightning, venom pools, black holes)
    KnightFx          Sword and Axe attacks for each element
    BoltProjectile    arrows, daggers, orbs, bullets and other shots
    SwingFx, ShockRing, Fissure, RockPillar, AreaStrike, Blast, BombThrow,
    HomerunBall, HomerunSpecial, RevolverDrum, BomberShadow, SpiritGhost, SoulPickup, ...   individual attack effects
```

### How the pixel art works

The art is loaded from two picture files stored as `.bytes` so Unity needs no import settings.
If a file is missing, the game falls back to simple shapes instead of crashing.

- `pixel_atlas.bytes` - heroes, enemies, floor and wall tiles
- `pixel_fx.bytes` - thrown weapons, held weapons, fire / ice / magic effects, rocks, rings and particles

If you change `PixelFx.cs`, make sure `pixel_fx.bytes` is the matching version - they go together.

## Playtesting

What we learned from playtesting, the feedback we got and what we changed because of it: see [FEEDBACK.md](FEEDBACK.md).

## Team

| Name | Part |
|---|---|
| Donovan Gonzalez | Seamless branching map, side rooms and chest, random dungeon generation and 4 stages, title / hero select screen, pixel art and attack effects, reward screen icons (including the element, Thorns Chestplate and Demonic Pact pixel art), HUD hero portrait |
| Devaun Huff | Keybinds and keybinds menu, room rewards, healing after rooms, chest rewards, items (rings, balance items, single-use items), reward pool and balancing |
| Daniel Liu | Sorcerer class, Hammer / Firearms / Soul Banner weapons, elements and every weapon x element special effect (Vanguard, Ember and Sorcerer weapons), Ember's Roll and Rapid Fire, Slime / Imp / Necromancer / Shield Orc enemies, Orc Warchief and Lich bosses, stage maps and doors, playtest fixes, pause menu, design doc (`DESIGN.md`) |
| Patricio Landeta | Skeleton Swarm and Charger enemies, sound effects |

## Credits

- **Pixel Crawler - Free Pack** by **Anokolisa** - characters, enemies, floors, walls, weapons, rocks and fire. Used under the pack's terms (free to use in projects; not for resale). https://www.patreon.com/Anokolisa
- **1-Bit Pack** by **Kenney** (CC0, https://kenney.nl) - weapon icons, chest and a few small sprites.
- **PixelFX** by **Patch** (MIT License, https://github.com/patch-gg/pixelfx) - most element and attack effects: slashes, thrusts, explosions, beams, lightning, ice, poison, shadow and holy effects, tornadoes, meteors, vines and thorns. Includes effects adapted from Hugo Duprez and Hollow Crown (both MIT). Found via pixfang.online.
- **Pixel Art Atlas** by **Angais** (CC0, Hugging Face `Angais/pixel-art-atlas-1.4m`, found via pixfang.online) - 16x16 sprites: Slime, Imp, Minotaur (Charger), Necromancer, Shield Orc, Orc Warchief, Lich, the Arcane Barrage element icons, landmine, seed pouch and airship, and the item pictures (Rings of Vitality, Swiftness, Sharpness and Life Steal, Heavy Weapons, Lucky Socks, Bomb, Health Potion). *This dataset is AI-generated.*
- **Stage maps and doors** - generated for this project with **PixelLab** (https://www.pixellab.ai), an AI pixel-art tool.
- Some effects and icons (the five element icons on the reward screen - Ignite, Chill, Shock, Venom and Black Hole - the Thorns Chestplate and Demonic Pact pictures, shock rings, rune circles, slash arcs, the sword wave, the void rift, the fire-slash recolor, ghosts, soul wisps, beams, bullets, the revolver and particles) were drawn for this project in the same pixel style, with AI assistance (Claude).
- **Sound effects** (`Assets/Resources/Sfx`) - made for this project by Patricio Landeta.
