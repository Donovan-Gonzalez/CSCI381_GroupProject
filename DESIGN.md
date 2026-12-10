# Warden's Keep — Design Doc (CSCI 381)

Living doc. **Paste this at the start of every new AI chat**, and update it when a decision changes.
Last updated: 2026-12-09 (evening).

---

## 1. Goal & deadline

- Unity 6, 2D top-down roguelike. **Due Dec 15.**
- Grading: Design 15 · Scope 15 · Feedback write-up 5 · Polish 5.
- **Feature freeze: Dec 13** (after that only bug fixes, balance, sounds, README, write-up).

## 2. Working rules

- **Discuss before building**: a new feature or change gets a short proposal first; build only after OK. Pure bug fixes can go in directly (then explain).
- **Art I (Claude) draw → show a draft first**, integrate only after OK. Downloaded assets can go in directly.
- **Every visual effect: reference image first**, then a simulated preview, then integrate. Max **2 revision rounds** per effect; after that park it and move on.
- **Numbers, not adjectives**: every feature lists range / damage / cooldown / duration.
- **Git**: Daniel runs all git commands. Never commit `ProjectSettings/`, `Packages/`, `ProjectVersion.txt`, URP settings, or `ArtInbox/`. Usual add: `git add Assets/Scripts Assets/Resources/Pixel/Extra`.
- Branch: `feature/elements` → PR into `main`.

## 3. Core systems (decided)

- **Classes**: Vanguard (Sword / Axe / Hammer, Dash) · Ember (Bow / Dagger / Firearms, Roll + Rapid Fire) · Sorcerer (Staff / Tome / Soul Banner, Blink). Each weapon has 3 actions.
- **Attributes**: Slash, Puncture, Impact (physical) + Fire, Frozen, Shock, Poison, Void (elements).
- **Generic element procs** (any hit): Shock chains, Poison leaves a pool, Void opens a small black hole.
- **Rule: a weapon's own element special REPLACES the generic procs** (no duplicate pools / black holes). Any new special must follow this.
- **Effects pipeline**: sheets in `Assets/Resources/Pixel/Extra/fx_<name>.bytes` + `fx_<name>_meta.txt`, played with `ExtraFx.Play`. Knight specials live in `KnightFx.cs`.

## 4. Status

| Area | Status |
|---|---|
| Sword / Axe × element specials | Done (PR #11 merged) |
| Hammer / Sorcerer element effects | Done (earlier PRs) |
| Skeleton Swarm, Charger (Patricio) | Done (PR #10 merged). Charger now uses minotaur art (`foe_minotaur.bytes`, falls back to the atlas orc) |
| Slime, Imp, Necromancer, Shield Orc | Code + art in (`foe_<name>.bytes`; Imp = winged red demon). **Needs a Unity compile/play test** |
| 2 bosses | Next — numbers proposal first, see §6 |
| Ember weapon element specials | **Not decided** — see §7 |
| Sounds, README credits, feedback write-up | Not started |

## 5. Enemy weakness table

Every element should be the weakness of at least one enemy.

| Enemy | Resists | Weak to | Gimmick |
|---|---|---|---|
| Brute | Slash | Puncture | tank |
| Archer | Puncture | Fire | ranged |
| Mage | Fire | Slash | ranged |
| Skeleton Swarm | Puncture | Impact | spawns as a ring of 4+ |
| Charger (minotaur) | Impact | Frozen | telegraphed charge (white ↔ red-orange flash), stunned by walls |
| Slime | Impact | Frozen | splits on death (shatters if chilled) |
| Imp | Fire | Void | fireballs, blinks when hit; Void pins it |
| Necromancer | Void | Shock | summons skeletons; Shock breaks the spell |
| Shield Orc | Slash/Puncture from the front (20%) | Poison | turns slowly — get behind it |
| The Warden (boss) | most | changes per phase (Slash → Fire → Puncture) | — |

Art note: only Brute still uses the atlas `OrcWarrior`. The Shield Orc uses the red orc picture (Daniel's choice).

## 6. Bosses (agreed: 3 phases, the weakness changes each phase — like the Warden)

| Stage | Boss | Weakness by phase | Moves (draft) |
|---|---|---|---|
| 1 | The Warden | Slash → Fire → Puncture | (existing) |
| 2 | Orc Warchief | Puncture → Frozen → Shock | charge + jump slam; calls adds in a later phase |
| 3 | Skeleton King | Impact → Fire → Void | bone spikes from the ground + summons; enrages in the last phase |
| 4+ | Warden (harder) | per phase | reuse |

Still to decide (proposal with numbers before building): HP, damage, cooldowns, ranges, phase thresholds. Art: `orc-chieftain`, `skeleton-king` (16px, ArtInbox).

## 7. Ember weapons × elements (NOT DECIDED)

Current actions: **Bow** Piercing Shot / Triple Shot / Arrow Rain · **Dagger** Swing / Stab / Knife Throw · **Firearms** Revolver / Explode / Bomber.

Options:
- **A. One rule per element for the whole class** (cheapest): e.g. arrows/knives/bullets leave the element on hit — Fire ignites, Frozen chills → 3 hits freeze, Shock chains once, Poison stacks, Void slows + pulls a little. Arrow Rain / Bomber become elemental areas.
- **B. One special per weapon** (medium): pick the single most iconic action per weapon (e.g. Arrow Rain, Stab, Explode) and give it 5 element versions.
- **C. Like the knight — every action × every element** (expensive, 45 effects; not realistic before Dec 13).

Recommendation: **A, plus B for Arrow Rain only** if time allows. Decide before starting.

## 8. Remaining work — priority

1. **Must**: finish 4 enemies (art + test) · 2 bosses · README credits · feedback write-up.
2. **Should**: Ember element specials (option A) · sounds.
3. **Could**: more polish, balance passes.

## 9. Assets & licenses (for README)

- VFX: **PixelFX** by Patch — https://github.com/patch-gg/pixelfx — MIT (parts adapted from Hugo Duprez and Hollow Crown, both MIT; the Patch Pixel font is excluded, not used).
- 16px characters (slime, necromancer, demon-341712, minotaur-786015, orc-chieftain, skeleton-king, …): **source + license to confirm** (Pixel Art Atlas, CC0?).
- Atlas sprites already in the project: source + license to confirm.
- Sounds: planned **Kenney / Ninja Adventure** (CC0) — credit anyway.
- Effects drawn by Claude for this project (sword wave, void rift, recolors): original.

## 10. Team & open questions

Who does what:
- **Daniel (+ Claude)**: new enemies, 2 bosses, Ember element effects, design doc.
- **devaun**: rewards — chests, enemy drops, boss rewards, room rewards. Branch done by **Fri Dec 11**. Build on the existing stage action reward in `RoomDirector`.
- **xRarex**: sounds (proposed: one `Sfx.cs`, clips in `Assets/Resources/Audio/`, CC0 sources noted) + README credits or the write-up — **to confirm**.
- Hot files (coordinate before editing): `FoeController.cs`, `RoomDirector.cs`, `RunGenerator.cs`, `HeroController.cs`.

Open:
- Ember element approach (§7).
- Boss numbers (§6).
- Feature-freeze date (proposed Sat Dec 13) — team to agree.
