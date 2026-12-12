# Warden's Keep — Design Doc (CSCI 381)

Living doc. **Paste this at the start of every new AI chat**, and update it when a decision changes.
Last updated: 2026-12-12.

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

## 4. Status (Dec 12)

| Area | Status |
|---|---|
| Sword / Axe × element specials | Done (PR #11) |
| Hammer / Sorcerer element effects | Done; Arcane Barrage elements + wall fix, Staff Beam fire cone + poison venom stacks (PR #14) |
| Skeleton Swarm, Charger (Patricio) | Done (PR #10). Charger uses minotaur art |
| Slime, Imp, Necromancer, Shield Orc | Done (PR #13) |
| Bosses: Orc Warchief (stage 2), Lich (stage 3) | Done (PR #13, #14) |
| Ember weapon × element specials (Bow, Dagger, Firearms) | Done (PR #14) — tuning from play tests |
| Title screen, hero select, mouse (Donovan) | Done (PR #12) |
| Rewards: chests, drops, rings/wearables, items, health orbs (devaun) | PR #15 open — merges cleanly with main |
| A different map + door for each of the 4 stages (Daniel) | In progress — art being reviewed |
| Sounds (Patricio / xRarex) | Waiting on Patricio — ETA asked Dec 12 |
| README credits, feedback write-up | Not started — see §8 |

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
| Bomb Goblin (stage 2+) | Fire | Frozen | keeps 5–8 away, lobs a bomb at where you stand; a Frozen hit while it holds the bomb puts the fuse out |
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

## 8. Remaining work — priority (due Tue Dec 15)

**Freeze**: no new features after Sun Dec 13; bug fixes, balance, sounds and docs until Dec 14.

1. **Must**
   - Merge #15 (rewards) and the map/door branch; full play test of all 4 stages after both are in.
   - Fixes from devaun's play-test notes (Dec 11):
     - Boss loot is lost because the boss room jumps to the next stage at once → pull drops to the hero and wait ~2–3 s, or add a portal (**devaun**).
     - Switching weapon/element mid-attack changes the damage type → the switch applies after the attack finishes (**Daniel**).
     - Enemies die too fast → per-stage HP multiplier, e.g. +20% per stage (**Daniel**).
   - README credits (§9) · feedback write-up (5 pts).
2. **Should**: sounds · an element glow on the hero/weapon when idle (devaun's note) · lifesteal tuning (devaun).
3. **Could** (Dec 10 ideas, only if time): Necromancer summoning circle fx · goblin bomber / ice elemental enemies · elite variants.

Feedback write-up material: keep a log of play-test feedback → what we changed (devaun's Dec 11 notes are the first entries).

## 9. Assets & licenses (for README)

- VFX: **PixelFX** by Patch — https://github.com/patch-gg/pixelfx — MIT (parts adapted from Hugo Duprez and Hollow Crown, both MIT; the Patch Pixel font is excluded, not used).
- 16px enemy sprites (slime, imp/demon, minotaur, necromancer, shield orc, orc chieftain, skeleton king, goblin-537519, poison-bomb-945041 for the goblin's bomb): **Pixel Art Atlas** by Angais (Hugging Face, `Angais/pixel-art-atlas-1.4m`), **CC0**, found via pixfang.online. The dataset is **AI-generated** (Krea 2 Turbo + pixel-art LoRA) — say so in the README.
- Heroes, Brute/Archer/Mage, floors, walls: **Pixel Crawler – Free Pack** by Anokolisa (already credited in README). Weapon icons / chest: **Kenney 1-Bit Pack** (CC0).
- Sounds: planned **Kenney / Ninja Adventure** (CC0) — credit anyway.
- Effects drawn by Claude for this project (sword wave, void rift, recolors): original.

## 10. Team & open questions

Who does what:
- **Daniel (+ Claude)**: enemies, bosses, all weapon × element effects, stage maps/doors, design doc, devaun's combat fixes.
- **Donovan**: title screen, dungeon/map generation, README.
- **devaun**: rewards (PR #15) + boss-loot fix + lifesteal tuning.
- **Patricio (xRarex)**: sounds (one `Sfx.cs`, clips in `Assets/Resources/Audio/`, CC0 sources noted).
- Hot files (say so in Discord before editing): `FoeController.cs`, `RoomDirector.cs`, `RunGenerator.cs`, `HeroController.cs`, `HudView.cs`.
- Keep `ProjectSettings/` and `Packages/` out of commits.

Open:
- Who writes the feedback write-up and the README credits.
- Sources/licenses for the new stage map/door art and devaun's item pictures (`pic_*.bytes`).
