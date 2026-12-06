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
| **Up / Down** | Switch element (none / Ignite / Chill) |
| **Space** | Character ability (Vanguard: Dash, Ember: Surge, Sorcerer: Blink) |
| **E** | Special (Soul Banner: Soul Burst - release your souls) |
| **P / Esc** | Pause |

### Heroes and weapons

| Hero | Ability | Weapons |
|---|---|---|
| **Vanguard** | Dash | Sword, Axe, Hammer |
| **Ember** | Surge | Bow, Dagger, Firearms |
| **Sorcerer** | Blink | Staff, Tome, Soul Banner |

Every weapon starts with one action and learns more by clearing rooms. Elements you earn are shared by all of your weapons, including ones you pick up later. Attacks have **attributes** (Slash, Puncture, Impact, Arcane) and can be given an **element** (Ignite / Chill). Enemies are weak to some attributes and tough against others, so switch weapons and elements to hit their weaknesses.

### Enemies

Brute, Archer and Mage appear in the rooms. **The Warden** is the boss (each stage has its own boss entry; they are all the Warden for now).

Each room gets a **point budget** that grows with depth and stage, and enemies are picked until the budget is spent (never more than 2 ranged enemies in a room). To add a new enemy type, add it to the `FoeType` enum and add one line to the `Pool` table at the top of `RunGenerator.cs`.

### The dungeon

- **Every run is a new random dungeon.** A run has **4 stages**; beat a stage's boss, pick a reward, and the next stage starts with a new map. You keep your hero, weapons, elements and health. Beat the stage 4 boss to win.
- Stage 1 starts in a fixed **tutorial room**, then 2-3 combat rooms, then the boss. The main path grows in a random direction. Later stages skip the tutorial and are bigger and harder.
- The whole stage is one connected dungeon: walk through the halls and **go back to any room you already cleared**.
- Doors lock when you enter a room with enemies and unlock for good once you clear it. Follow the green arrows to the next room.
- 1-3 doors lead to **optional side rooms**. Clear one and a **chest** appears in the middle of the room.
- The mini-map in the top-right shows where you are and which rooms are linked. Under it you can see the stage and the **seed** (the same seed gives the same run).

**Testing keys** (Unity editor / development builds only): **F6** new run, **F7** replay the same run, **F8** skip to the next stage.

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
    HudView           HUD, menus, weapon pick screen, mini-map
    PixelArt          loads the character / floor / wall pixel art
    PixelFx           loads weapon and effect art, particles, beams
    BoltProjectile    arrows, daggers, orbs, bullets and other shots
    SwingFx, ShockRing, Fissure, RockPillar, AreaStrike, Blast, BombThrow,
    HomerunBall, SpiritGhost, SoulPickup, ...   individual attack effects
```

### How the pixel art works

The art is loaded from two picture files stored as `.bytes` so Unity needs no import settings.
If a file is missing, the game falls back to simple shapes instead of crashing.

- `pixel_atlas.bytes` - heroes, enemies, floor and wall tiles
- `pixel_fx.bytes` - thrown weapons, held weapons, fire / ice / magic effects, rocks, rings and particles

If you change `PixelFx.cs`, make sure `pixel_fx.bytes` is the matching version - they go together.

## Team

| Name | Part |
|---|---|
| Donovan Gonzalez | Seamless branching map, side rooms and chest, random dungeon generation and 4 stages, pixel art and attack effects |
| Devaun Huff | Keybinds and keybinds menu, room rewards, healing after rooms, chest rewards |
| Daniel Liu | Sorcerer class, Hammer / Firearms / Soul Banner weapons, playtest fixes and pause menu |

*(Teammates: please fix your own row so it matches what you actually did. Add any new person as a new row.)*

## Credits

- **Pixel Crawler - Free Pack** by **Anokolisa** - characters, enemies, floors, walls, weapons, rocks and fire. Used under the pack's terms (free to use in projects; not for resale). https://www.patreon.com/Anokolisa
- **1-Bit Pack** by **Kenney** (CC0, https://kenney.nl) - weapon icons, chest and a few small sprites.
- Some effects (shock rings, rune circles, slash arcs, ghosts, soul wisps, beams, bullets, the revolver and particles) were drawn for this project in the same pixel style.
