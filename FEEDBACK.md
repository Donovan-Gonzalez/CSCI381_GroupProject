# Warden's Keep - Playtesting and Response to Feedback

This file explains how we playtested the game, what feedback we got, what we changed because of it, and why. It also lists the feedback we decided **not** to act on, and what we learned about our own process.

## How we playtested

| Round | When | Who played | How |
|---|---|---|---|
| 1 | Dec 1 | Classmates (in-class playtest) | Played the playtest build (2 classes, 4 weapons, 3 enemy types + 1 boss, 4 rooms). We wrote down every comment, plus our own notes from watching them play. 18 points in total. |
| 2 | Dec 2 - Dec 10 | Our own team | Every new weapon, element and enemy was played right after it was built, and we changed it in small steps until it felt right. |
| 3 | Dec 11 | devaun (team member), full run | Played a full run of the new build with the rewards system and wrote a list of problems. |

## What we learned

- **Players find problems we can't see ourselves.** We thought the Bow was balanced because its damage per second was lower than the melee weapons. Players showed us the real problem: with range 10 and auto-aim, enemies never reached them, so its damage didn't matter.
- **Choices only matter if the game asks for them.** Elements and weaknesses were already in the playtest build, but every room had the same few enemies, so players picked one element and never switched. Switching became important only after we added enemies with different weaknesses and mixed them in the same room.
- **Players need to be told where to go and what is coming.** Players got lost looking for the door, and ranged enemies hit them with no warning. Small signals (flashing arrows to the door, an aim line, a magic circle under a charging Mage) fixed most of this.
- **Visual feedback is part of the gameplay.** "The effects look too simple" was not only about looks: without clear hits, players couldn't tell which attack or element was doing what. Hit-stop, screen shake, damage numbers and a different effect for every element made the combat easier to read.
- **We did not plan ahead enough.** See [Our process](#our-process-what-we-would-do-differently) at the end.

## Round 1: in-class playtest (Dec 1)

We sorted the 18 points into batches: small fixes first, then game feel, then big features. Most of batch 1 was done the next day (commit `580ebed`, PR #4).

| # | Feedback | What we changed | Why |
|---|---|---|---|
| 1 | Picking a reward should work with A/D + Space | A/D and Space now work on the reward screen. The Space press that confirms a reward is ignored by the ability for that frame. | Space was left out at first because it is also the ability key, and the same press fired a dash. Ignoring it for one frame fixes both. |
| 2 | The Bow is too strong | Shot: damage 16 -> 12, cooldown 0.6 -> 0.75 s, range 10 -> 8. Triple Shot: 7x3 -> 6x3, cooldown 0.7 -> 0.85 s. Surge attack speed x1.7 -> x1.5. | The problem was safety, not damage: range 10 + auto-aim meant enemies (for example the Brute, which is weak to Puncture) died before they got close. We cut range as well as damage. |
| 3 | Effects look too simple | New pixel art for heroes, enemies and the map (PR #7). Hit-stop, screen shake and damage numbers. Every element got its own effect, and later every weapon action got its own effect for every element (PRs #9, #11, #14). | Players couldn't tell which attack or element was doing what. Clear effects make the combat readable, not just nicer to look at. |
| 4 | Combine two elements with E | Not done. | Low priority compared to more content. Every weapon action having its own effect per element gave elements more depth without a new key. |
| 5 | More than one path | Branching dungeon with optional side rooms and a chest, then random dungeons with 4 stages (PR #7 and later). You can walk back to any cleared room. | Players wanted to explore. Side rooms give a real choice: extra fight for a reward, or go straight to the boss. |
| 6 | More elements | From 2 to 5 elements: Ignite, Chill, Shock (chains to other enemies), Venom (poison pool), Black Hole (pulls enemies together). | Elements work on every weapon, so each new element adds variety to the whole game at once. We picked Black Hole over a Wind/knockback element because heavy weapons already knock back. |
| 7 | Add a mage class | New Sorcerer class with Staff, Tome and Soul Banner, and Blink as its ability (PRs #5, #6). | It was in our proposal, and players asked for it too. |
| 8 | More enemy types, mixed in the same room | 6 new enemies: Skeleton Swarm and Charger (PR #10), Slime, Imp, Necromancer and Shield Orc (PR #13). Every room now has a point budget and picks a mix of enemies. | Each new enemy is weak to something different, and some counter a play style (the Shield Orc blocks arrows from the front). This is what makes switching weapons and elements matter. |
| 9 | The Dagger's range is too short | Range 1.35 -> 1.7 (damage 7 -> 6.5). | At 1.35 you had to stand inside enemies to hit them. A little less damage keeps it balanced. |
| 10 | Add knockback | Only heavy hits knock back (Axe Swing and Spin). The boss doesn't move and Brutes move half as far. | Knockback on every hit would make melee too safe and push enemies out of the Dagger's short range. |
| 11 | Hard to find the door | Flashing green arrows to the open door, a "DOOR UNLOCKED" message, and a mini-map. | A cheap fix for a problem every tester had. |
| 12 | Add a defense upgrade | Not done. | Max HP rewards and healing after rooms already cover this. Another stat would make the reward list longer without changing how you play. |
| 13 | Bigger rooms, smaller characters | The new map has bigger rooms joined by halls. The camera zoom was not changed. | The bigger rooms already gave players more space. Changing the zoom this late would have meant re-checking every room and every attack range. |
| 14 | The game is too easy | Rooms get a bigger enemy budget the deeper you go and on every later stage. Each stage has its own boss, and the stage 4 Warden is stronger. The Bow nerf (#2) and enemy telegraphs (#15) also help. | Rewards add up over a run, so enemies have to get stronger too, or the second half of a run gets easy. |
| 15 | Ranged enemies back into corners, and their shots come with no warning | Archers circle the player and slide along walls, and flash + show an aim line before shooting. Mages stay at range 9-11 and charge for about 0.9 s with a magic circle under their feet. Only a melee hit interrupts the charge. | Players should lose HP because they made a mistake, not because a shot came out of nowhere. Letting only melee interrupt the Mage gives melee an advantage the Bow doesn't have. |
| 16 | Enemies push the player into corners | Enemies no longer push the player. They still deal contact damage. | Getting stuck in a corner by a Brute felt unfair, and it isn't something the player can play around. |
| 17 | Faster pace | Mostly through #13 and the faster enemies; no global speed change. | A global speed-up would have changed every attack and enemy timing we had already balanced. |
| 18 | Endless mode | Not done. The game has a clear ending instead: beat the stage 4 boss to win. | An endless mode is close to a second game. A run with 4 stages and a final boss fits the time we had and gives the game a defined ending. |

## Round 2: our own playtesting while building (Dec 2 - Dec 10)

After the playtest we added a lot of content quickly, and we played each part right after building it. These are the biggest problems we found that way:

| Problem we found | What we changed | Why |
|---|---|---|
| With Venom, fast weapons (Dagger, Staff Beam) covered the floor in poison pools. | The Staff Beam builds up venom stacks on the target instead (up to 10, they fall off 2 s after the beam leaves). Weapons that have their own element effect don't also spawn the basic pool or black hole. | Too many pools made the screen unreadable and made Venom stronger than the other elements on fast weapons. |
| The same effect could appear twice (the basic black hole and the weapon's own void effect). | Rule: if a weapon action has its own effect for an element, it replaces the basic one. | Two effects for one hit was confusing and doubled the damage. |
| Some element effects needed too many hits before anything happened (ice and poison on the Sword thrust). | Every thrust now shows a small effect, and the big effect comes after a few hits. | If nothing visible happens, players think the element isn't working. |
| Some effects were too big or too busy (for example the ice fan on the Sword swing). | We made them smaller, or left them as they are when there was no time. | A busy screen hides enemy attacks. |
| Next to a wall, Arcane Barrage orbs and Soul Burst flames vanished. | Orbs that start inside a wall are moved back out on the hero's side. Orbs whose target is behind them leave sideways, toward the target, instead of flying the wrong way first. | The orbs looked like they did nothing, which reads as a broken attack. We found the real cause with debug logs: the orbs were not dying where they spawned, but after flying 2-3 units the wrong way. |
| Blink could not go through an open door. | Blink now stops only at walls, pillars and locked doors, so you can blink through an open doorway. | It used to be limited to the current room. Players expected an open door to be open for Blink too. |
| The Arcane Barrage void effect was hard to read (orbs flew back to the first hit point, then burst). | The last orb that hits now sets off a bigger shadow explosion where it struck, dealing damage. More hits make a bigger explosion. | One clear, big hit at the end of the volley is easier to see and feels better than orbs drifting around. |
| Soul Burst (Soul Banner, E) flames carried the banner's element, so one burst set off up to 10 element effects at once. | Soul Burst flames now do plain soul damage. | The screen got too busy, and Soul Burst should be about souls, not elements. |
| Every stage boss was the Warden, so stages 2 and 3 felt the same. | New bosses: Orc Warchief (stage 2) and Lich (stage 3), each with 3 phases and a different weakness in each phase. | The boss is the goal of each stage; a new one with new attacks makes every stage feel like progress. |
| The playtest build had no reason to use some elements. | Each new enemy is weak to a different element (Slime: Frozen, Imp: Void, Necromancer: Shock, Shield Orc: Poison). | Every element should be the best answer for at least one enemy. |

## Round 3: full-run playtest by devaun (Dec 11)

| Feedback | What we changed | Status |
|---|---|---|
| Side rooms are easier than main rooms, but give rewards too | Side rooms are harder now, and their drops are better (PR #15). | Done |
| Stages feel short | Not changed. With 4 stages and a boss on each, a full run already has a clear arc. | Kept |
| The bomb can only be used once | Kept on purpose: the bomb is a single-use item, a strong one-time panic button. | Kept |
| Loot from the boss room is lost when the next stage starts | The next stage still starts right after the boss. The team decided not to add a portal this late in the project. | Kept |
| Enemies die too fast later in the run | Not done (see below). | Not done |
| Switching weapon or element in the middle of an attack breaks the attack | Not done (see below). | Not done |
| Hard to see which element is active when not attacking | Not done. The HUD already shows the equipped element. | Not done |
| Lifesteal heals too little | Kept the current value: the rest of the team tested it and found it balanced. | Kept |

## Feedback we did not act on, and why

- **Combine elements with E (#4):** low priority. Weapon x element effects already make each element feel different.
- **Defense upgrade (#12):** max HP rewards and healing already cover it.
- **Endless mode (#18):** too much work for the time we had. We chose a defined ending (4 stages and a final boss).
- **A Wind (knockback) element:** replaced by Black Hole, since heavy weapons already knock back.
- **Per-stage enemy HP scaling, and switching only after an attack finishes (round 3):** this feedback came on Dec 11, close to our feature freeze. Both changes touch every enemy or every weapon, and we did not have time to re-balance and re-test the whole game after them, so we chose a stable build.
- **Weapons usable by every class:** we kept weapons tied to their class so every class plays differently. Elements are what everyone shares.

## Our process: what we would do differently

We did not plan ahead enough. After the Dec 1 playtest we wrote a plan, but a lot of the game was still decided while building it: new weapons, elements and bosses came up one at a time, and many problems were found only after playing a feature. This cost us time:

- **Rework.** Effects were drawn, tested, and redrawn several times. Some features had to change after they were already built, like the poison pools and the double black hole.
- **Merge conflicts.** Several people changed the same big files (`RoomDirector.cs`, `FoeController.cs`, `HudView.cs`) at the same time.
- **A late design doc.** Our design doc (`DESIGN.md`) was only started on Dec 9. Before that, decisions were spread across Discord messages.

Next time we would:

1. Write the design doc at the start, with the full list of classes, weapons, elements and enemies, and which element each enemy is weak to.
2. Pick the art packs and style before building features, so effects are made once.
3. Playtest smaller parts earlier and more often, instead of waiting for a big build.
4. Split work by file, not only by feature, so two people don't change the same file at the same time.
5. Set a feature freeze date early and keep the last days for bug fixes, balance and polish.
