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
| 2 | Orc Warchief | Puncture → Frozen → Shock | charge (a wall stuns him), jump slam, calls Brutes — **done** |
| 3 | Lich (replaces the Skeleton King: the Warden is already a giant skeleton) | Impact → Fire → Void | see below — **code in, needs a play test** |
| 4+ | Warden (harder) | per phase | reuse |

**Lich numbers** (agreed): HP 580 · speed 1.6 (×1.3 in phase 3) · radius 1.25 · contact 16 · phases at 66% / 33% · weakness ×2.2.
Keeps ~4 units from the hero. Moves (wind-up blink + 0.6 s gap like the other bosses):
- Shadow spike lines (all phases): purple warning strip 7 × 0.8, wind-up 0.7 / 0.7 / 0.5 s, spikes 18 dmg, cooldown 4 / 3.5 / 3 s; 1 line → fan of 2 (±10°) → 3 (±20°).
- Raise the dead (phase 2+): wind-up 1.0 s, 4 skeletons, max 6 alive, cooldown 12 s.
- Graves (phase 3): 5 red circles (r 0.9) around the hero, spikes after 0.9–1.3 s, 18 dmg, cooldown 7 s.
- Phase change: 12 shadow bolts (8 dmg) + dark burst.
Art: `foe_lich.bytes` (lich-713916, Pixel Art Atlas), spikes = `icespk` tinted purple.

## 7. Ember weapons × elements (AGREED 12/9 — build in batches: Bow → Firearms → Dagger)

**Rule first: Ember weapons (Bow, Dagger, Firearms) never spawn the generic poison pool or black hole** — their specials replace them. Other weapons keep the generic procs unless Daniel says otherwise.
Numbers below are first-pass; tune in play. All items are confirmed by Daniel (12/9), including the ones that started as Claude's proposals.

### Bow
| Action | Fire | Ice | Shock | Poison | Void |
|---|---|---|---|---|---|
| Piercing Shot | burning line on the ground along the arrow's path (2 s, 6 dps) | last enemy pierced is frozen 1 s | like the sword's shock thrust but faster & longer: thin white streak (0.08 s) the arrow's full range, then lightning down the line; each pierced enemy chains once | arrow bursts into a toxic cloud at the end (r 1.4, 3 s) | pierced enemies are skewered and carried 2.5 units along the arrow, then dropped |
| Triple Shot | each arrow ignites and pops a small blast on hit (r 0.9, 40% dmg) | an ice arrow shatters on hit into 3 shards that fly on in a small cone (40% dmg each, chill) | lightning links between the 3 arrows while they fly; an enemy touching a link takes 6 per 0.25 s | each arrow adds venom stacks (the poison beam's stacks, +2 per arrow) | like the void Arcane Barrage: arrows that hit drift to the first hit point and burst there (`darkboom`) |
| Arrow Rain | meteor rain (`fire_meteor`) | hail (existing `Hail`) | a storm cloud over the area that keeps striking (existing `StormCloud`, 3 s) | acid rain, venom stacks | smaller, focused area: `holy_holy-pillar_shadow` pillar, high damage |

### Dagger (all Claude's suggestions, accepted)
| Action | Fire | Ice | Shock | Poison | Void |
|---|---|---|---|---|---|
| Swing | sword's two-tone fire slash + flames | hit on a frozen enemy = crit + shatter | every 5th swing releases a chain | each hit +1 venom stack | enemies hit are pulled in front of you |
| Stab | ×1.5 vs burning enemies | ice-block shatter crit (sword thrust rules) | blink stab: dash behind the target, leave a lightning line | injection: +3 venom stacks | mark the enemy; at 3 marks the marked enemies are yanked together |
| Knife Throw | knife explodes where it lands | knife breaks into 3 ice shards | ricochets between 3 enemies | leaves a toxic cloud | opens a small rift that pulls; the knife flies back to you |

### Firearms
| Action | Fire | Ice | Shock | Poison | Void |
|---|---|---|---|---|---|
| Revolver | shots 1–5 ignite; 6th shot explodes (small blast r 1.0) | shots 1–5 slow; 6th freezes 1 s | 6th shot = railgun: a piercing line across the room | **plague round** (option b below) | shots 1–5 normal; 6th sticks `holy_sunburst_shadow` on the enemy hit: area DoT around it (r 1.5, 3 s) |
| Explode | becomes a landmine (`landmine-696012`): stepped on → `explosions_big-explosion_fire` + `fire_flame-pillar` | freeze grenade (area freeze 1.2 s) | the shock chant circle + stun 0.8 s | gas grenade (toxic cloud) | singularity: pulls 1.2 s, then bursts |
| Bomber | fire bombs leave a burning line | ice carpet | one big storm cloud travels along the line, striking as it goes | drops a seed pouch (`seed-pouch-1076884`) → poison thorns (`nature_thorns_poison` + flip) that poison what they hit | a black hole opens (`shadow_dark-explosion` art, pulls); it closes early, so the airship (`airship-7978`) fails to cross, crashes and explodes |

Revolver poison — **chosen: (b) Plague round** (we had no poison that spreads yet):
- (b) **Plague round**: the 6th shot plants a plague; 2 s later (or on death) the enemy bursts into a toxic cloud and the plague jumps to the nearest enemy.

## 8. Remaining work — priority

1. **Must**: finish 4 enemies (art + test) · 2 bosses · README credits · feedback write-up.
2. **Should**: Ember element specials (option A) · sounds.
3. **Could**: more polish, balance passes.

## 9. Assets & licenses (for README)

- VFX: **PixelFX** by Patch — https://github.com/patch-gg/pixelfx — MIT (parts adapted from Hugo Duprez and Hollow Crown, both MIT; the Patch Pixel font is excluded, not used).
- 16px enemy sprites (slime, imp/demon, minotaur, necromancer, shield orc, orc chieftain, skeleton king): **Pixel Art Atlas** by Angais (Hugging Face, `Angais/pixel-art-atlas-1.4m`), **CC0**, found via pixfang.online. The dataset is **AI-generated** (Krea 2 Turbo + pixel-art LoRA) — say so in the README.
- Heroes, Brute/Archer/Mage, floors, walls: **Pixel Crawler – Free Pack** by Anokolisa (already credited in README). Weapon icons / chest: **Kenney 1-Bit Pack** (CC0).
- Sounds: planned **Kenney / Ninja Adventure** (CC0) — credit anyway.
- Effects drawn by Claude for this project (sword wave, void rift, recolors): original.

## 10. Team & open questions

Who does what:
- **Daniel (+ Claude)**: new enemies, Orc Warchief + Lich bosses, Ember element effects, design doc.
- **devaun**: rewards — chests, enemy drops, boss rewards, room rewards. Branch done by **Fri Dec 11**. Build on the existing stage action reward in `RoomDirector`.
- **xRarex**: sounds (proposed: one `Sfx.cs`, clips in `Assets/Resources/Audio/`, CC0 sources noted) + README credits or the write-up — **to confirm**.
- Hot files (coordinate before editing): `FoeController.cs`, `RoomDirector.cs`, `RunGenerator.cs`, `HeroController.cs`.

Open:
- Ember element approach (§7).
- Boss numbers (§6).
- Feature-freeze date (proposed Sat Dec 13) — team to agree.
