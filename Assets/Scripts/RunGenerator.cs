using System.Collections.Generic;
using UnityEngine;

// Builds the room list for ONE run, from a seed (the same seed always gives the same dungeon).
//
//   stage 1, room 0   fixed tutorial room
//   main path         2-3 combat rooms, then the boss. It wanders in a random direction each run.
//                     (stages 2+ have no tutorial: they start in a normal combat room and are a bit bigger + harder)
//   side rooms        1-3 optional rooms that branch off the combat rooms (each one drops a chest)
//   enemies           every enemy type has a point COST; a room gets a BUDGET that grows with depth,
//                     and enemies are picked until the budget is spent (see Pool + PickFoes)
//   names + tips      random names from the lists below; the tip text is built from the enemies in the room
//
// RoomDirector calls Generate() every time a run starts and builds the map from the result.
//
// ADDING A NEW ENEMY TYPE:  add it to the FoeType enum (FoeController.cs), then add ONE line to Pool below.
// That is all - it will start showing up in rooms by itself.
public static class RunGenerator
{
    // ================================================================ THE ENEMY POOL  (edit me!)
    public class EnemyEntry
    {
        public FoeType type;
        public int cost;           // points it uses up from the room's budget
        public bool ranged;        // counts toward the "max 2 ranged enemies per room" limit
        public int minDepth;       // first room (0 = tutorial, 1 = first combat room, ...) where it can show up
        public int minStage;       // first stage where it can show up
        public string tip;         // one-line hint shown the first time the player meets it (null = no hint)

        public EnemyEntry(FoeType type, int cost, bool ranged, int minDepth, string tip, int minStage = 1)
        {
            this.type = type; this.cost = cost; this.ranged = ranged;
            this.minDepth = minDepth; this.tip = tip; this.minStage = minStage;
        }
    }

    public static readonly EnemyEntry[] Pool =
    {
        //              type            cost  ranged  minDepth  tip
        new EnemyEntry(FoeType.Brute,    2,   false,  1, "BRUTES resist SLASH but are weak to PUNCTURE."),
        new EnemyEntry(FoeType.Archer,   3,   true,   1, "ARCHERS shrug off PUNCTURE but burn easily. A yellow line shows where the next arrow flies - step out of it!"),
        new EnemyEntry(FoeType.Mage,     4,   true,   2, "MAGES resist FIRE but crumple to SLASH. A glowing circle = a big orb is coming: hit them UP CLOSE to interrupt it! Press {elementKeys} to switch element."),
        new EnemyEntry(FoeType.SkeletonSwarm, 4, false, 1, "SKELETON SWARMS resist PUNCTURE and are weak to IMPACT. Hit the group with a hammer!"),
        new EnemyEntry(FoeType.Charger,  4,   false,  2, "CHARGERS resist IMPACT and are weak to FROZEN. Dodge the flashing charge and attack while they're stunned against a wall!"),
        //              type            cost  ranged  minDepth  tip                                                                                 minStage
        new EnemyEntry(FoeType.Slime,    3,   false,  1, "SLIMES split in two when they die - unless they're FROZEN: then they shatter. They shrug off IMPACT."),
        new EnemyEntry(FoeType.Imp,      3,   true,   2, "IMPS throw fireballs and blink away when hit. A VOID hit pins them in place. They resist FIRE."),
        new EnemyEntry(FoeType.Shielder, 4,   false,  1, "SHIELD ORCS block SLASH and PUNCTURE from the front. Get behind them, stun them, or use POISON - it seeps past the shield.", 2),
        new EnemyEntry(FoeType.Necromancer, 5, true,  2, "NECROMANCERS raise skeletons. A SHOCK hit breaks the spell. They resist VOID.", 2),
        new EnemyEntry(FoeType.Goblin,   3,   true,   1, "BOMB GOBLINS lob bombs at where you stand - get out of the red circle before it blows! A FROZEN hit puts out the fuse. They resist FIRE.", 2),
    };

    // ================================================================ TUNING
    const int MinCombatRooms = 2;      // combat rooms between the tutorial and the boss (2 or 3)
    const int MaxCombatRooms = 3;
    const int MinSideRooms = 1;
    const int MaxSideRooms = 3;
    const int MaxFoesPerRoom = 5;      // (6 from stage StageExtraFoesFrom on)
    const int MaxSameType = 3;         // no more than this many of one type in a room
    const int MaxRanged = 2;           // no more than this many ranged enemies in a room
    const int BudgetBase = 6;          // budget of a room at depth d = BudgetBase + BudgetPerDepth * d (+0 or +1)
    const int BudgetPerDepth = 2;
    const int SideRoomBonus = 4;       // side rooms get this much MORE budget than the room they branch off (was 1 less; Devaun 12-11)
    const int SideRoomExtraFoes = 2;   // and may hold this many more enemies than a main room
    const double SideStrongWeight = 1.5;   // in side rooms, strong enemies (they drop balance / function chests) are picked this much more often
    public static readonly FoeType[] StrongFoes = { FoeType.Shielder, FoeType.Necromancer, FoeType.Charger };
    const int StageBudgetBonus = 2;    // every later stage adds this much to every room's budget
    const int StageExtraFoesFrom = 3;  // from this stage on, rooms may hold one more enemy

    // ================================================================ STAGE BOSSES  (edit me too!)
    // One entry per stage (the last entry is reused if there are more stages than entries).
    // They are all the Warden for now. To give a stage its own boss: add the FoeType, then change that stage's line.
    public class BossEntry
    {
        public string name;        // shown in the top bar
        public FoeType type;
        public string tip;
        public BossEntry(string name, FoeType type, string tip) { this.name = name; this.type = type; this.tip = tip; }
    }

    const string WardenTip = "The Warden's weakness CHANGES each phase. Watch his glowing aura and the WEAK label, then switch element with {elementKeys}!";
    const string LichTip = "The Lich is weak to IMPACT, then FIRE, then VOID. Step off the purple strips before the spikes rise, and out of the red circles when the graves open!";
    const string WarchiefTip = "The Orc Warchief is weak to PUNCTURE, then FROZEN, then SHOCK. Sidestep his charge - a wall stuns him. Leave the red circle before he lands!";

    public static readonly BossEntry[] StageBosses =
    {
        new BossEntry("BOSS  The Warden",             FoeType.Boss, WardenTip),    // stage 1
        new BossEntry("BOSS  The Orc Warchief",       FoeType.Warchief, WarchiefTip), // stage 2
        new BossEntry("BOSS  The Lich",               FoeType.Lich, LichTip),       // stage 3
        new BossEntry("BOSS  The Warden Returns",     FoeType.Boss, WardenTip),    // stage 4  (harder: see FoeController.HardWardenHp)
    };

    // ================================================================ NAMES
    static readonly string[] RoomNames =
    {
        "Crypt", "Ossuary", "Flooded Cellar", "Bone Hall", "Torch Gallery", "Collapsed Mine", "Ember Forge",
        "Frozen Vault", "Moss Chamber", "Sunken Library", "Rat Warren", "Chapel of Ash", "Broken Armory", "Witch's Kitchen"
    };

    static readonly string[] SideNames =
    {
        "Armory Vault", "Apothecary", "Treasury", "Hidden Shrine", "Smuggler's Stash", "Alchemy Lab", "Forgotten Pantry"
    };

    static readonly string[] GenericTips =
    {
        "Keep moving - standing still gets you hit. Switch element to hit weaknesses!",
        "Read the labels over the enemies: every one has a strength and a weakness.",
        "Switch weapon and element to match the enemies in the room."
    };

    // grid directions: East, North, West, South
    static readonly Vector2Int[] Dir = { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(0, -1) };

    // ================================================================ ENTRY POINT
    public static RoomDirector.RoomDef[] Generate(int seed, int stage = 1)
    {
        System.Random rng = new System.Random(seed);

        // Stage 1 starts with the fixed tutorial room (room 0) and then has 2-3 combat rooms.
        // Later stages have no tutorial: room 0 is already a combat room, and they get one more room.
        bool tutorial = stage <= 1;
        int firstCombat = tutorial ? 1 : 0;                 // index of the first combat room
        int combat = tutorial ? rng.Next(MinCombatRooms, MaxCombatRooms + 1) : rng.Next(MinCombatRooms + 1, MaxCombatRooms + 2);
        int mainRooms = firstCombat + combat;               // every main-path room except the boss
        int last = mainRooms - 1;                           // the room right before the boss
        int depthShift = tutorial ? 0 : 1;                  // so room 0 of a later stage counts like the first combat room of stage 1
        int stageBonus = StageBudgetBonus * (stage - 1);
        int maxFoes = MaxFoesPerRoom + (stage >= StageExtraFoesFrom ? 1 : 0);

        // ---------------- 1. the main path: (tutorial ->) combat rooms -> boss
        int mainLength = mainRooms + 1;
        List<Vector2Int> main = null;
        for (int attempt = 0; attempt < 200 && main == null; attempt++) main = TryMainPath(rng, mainLength);
        if (main == null)                                   // (never happens in practice) fall back to a straight line
        {
            main = new List<Vector2Int>();
            for (int i = 0; i < mainLength; i++) main.Add(new Vector2Int(i, 0));
        }

        // ---------------- 2. side rooms: 1-3 of them, each touching only the room it branches off
        List<Vector2Int> sideCells = new List<Vector2Int>();
        List<int> sideParents = new List<int>();
        List<Vector2Int> occupied = new List<Vector2Int>(main);
        int sideWanted = rng.Next(MinSideRooms, MaxSideRooms + 1);
        for (int s = 0; s < sideWanted; s++)
        {
            Vector2Int cell = Vector2Int.zero;
            int parent = -1;
            // prefer a combat room that has no side room yet, then any combat room, then (last resort) the tutorial room
            for (int mode = 0; mode < 3 && parent < 0; mode++)
            {
                List<KeyValuePair<int, Vector2Int>> options = new List<KeyValuePair<int, Vector2Int>>();
                for (int p = (mode == 2 ? 0 : firstCombat); p <= last; p++)
                {
                    if (mode == 0 && sideParents.Contains(p)) continue;
                    for (int d = 0; d < 4; d++)
                    {
                        Vector2Int c = main[p] + Dir[d];
                        if (IsFreeLeaf(occupied, c, main[p])) options.Add(new KeyValuePair<int, Vector2Int>(p, c));
                    }
                }
                if (options.Count == 0) continue;
                KeyValuePair<int, Vector2Int> pick = options[rng.Next(options.Count)];
                parent = pick.Key;
                cell = pick.Value;
            }
            if (parent < 0) break;                          // no room left on the grid for another one
            sideCells.Add(cell);
            sideParents.Add(parent);
            occupied.Add(cell);
        }

        // ---------------- 3. fill in the rooms (boss goes LAST in the list - RoomDirector relies on that)
        int total = mainRooms + sideCells.Count + 1;
        int bossIdx = total - 1;
        RoomDirector.RoomDef[] rooms = new RoomDirector.RoomDef[total];
        List<int>[] links = new List<int>[total];
        for (int i = 0; i < total; i++) links[i] = new List<int>();

        List<string> names = Shuffled(rng, RoomNames);
        List<string> sideNames = Shuffled(rng, SideNames);

        // the enemy types the player has already met: the hint for a type only shows up the first time
        HashSet<FoeType> introduced = new HashSet<FoeType>();
        Dictionary<FoeType, int> firstSeen = new Dictionary<FoeType, int>();
        if (tutorial)
        {
            // room 0: the fixed tutorial room
            rooms[0] = new RoomDirector.RoomDef
            {
                name = stage + "-1  Training Hall",
                tip = "Your attacks fire AUTOMATICALLY at the nearest enemy - just move! BRUTES resist SLASH but are weak to PUNCTURE. Clear the room to learn a new ACTION.",
                foes = new[] { FoeType.Brute, FoeType.Brute },
                gx = main[0].x,
                gy = main[0].y
            };
            introduced.Add(FoeType.Brute);
            firstSeen[FoeType.Brute] = 0;
        }
        else
        {
            foreach (EnemyEntry e in Pool) if (e.minStage < stage) introduced.Add(e.type);   // met in an earlier stage
            foreach (FoeType t in introduced) firstSeen[t] = -1;
        }

        for (int i = firstCombat; i <= last; i++)
        {
            int depth = i + depthShift;
            FoeType[] foes = PickFoes(rng, stage, depth, BudgetFor(rng, depth) + stageBonus, maxFoes);
            foreach (FoeType t in foes) if (!firstSeen.ContainsKey(t)) firstSeen[t] = i;
            rooms[i] = new RoomDirector.RoomDef
            {
                name = stage + "-" + (i + 1) + "  " + names[i - firstCombat],
                tip = TipFor(rng, foes, introduced, true),
                foes = foes,
                gx = main[i].x,
                gy = main[i].y
            };
            if (i > 0) links[i - 1].Add(i);
        }

        for (int s = 0; s < sideCells.Count; s++)
        {
            int idx = mainRooms + s;
            int parent = sideParents[s];
            int depth = Mathf.Max(1, parent + depthShift);  // (a side room off the tutorial room counts as depth 1)
            FoeType[] foes = PickFoes(rng, stage, depth, BudgetFor(rng, depth) + stageBonus + SideRoomBonus, maxFoes + SideRoomExtraFoes, true);
            // (every side room starts with one strong enemy, see PickFoes.) Stage 1's first side room: it also always drops a balance item.
            bool guaranteed = stage == 1 && s == 0;

            // hint only for enemy types the player hasn't met yet by the time they reach the room it branches off
            HashSet<FoeType> met = new HashSet<FoeType>();
            foreach (KeyValuePair<FoeType, int> kv in firstSeen) if (kv.Value <= parent) met.Add(kv.Key);

            rooms[idx] = new RoomDirector.RoomDef
            {
                name = "Side  " + sideNames[s],
                tip = "OPTIONAL ROOM: clear it and a CHEST appears. " + TipFor(rng, foes, met, false),
                foes = foes,
                gx = sideCells[s].x,
                gy = sideCells[s].y,
                side = true,
                guaranteedBalance = guaranteed
            };
            links[parent].Add(idx);
        }

        // the boss: at the end of the main path
        BossEntry boss = StageBosses[Mathf.Clamp(stage - 1, 0, StageBosses.Length - 1)];
        rooms[bossIdx] = new RoomDirector.RoomDef
        {
            name = boss.name,
            tip = boss.tip,
            foes = new[] { boss.type },
            gx = main[mainRooms].x,
            gy = main[mainRooms].y
        };
        links[last].Add(bossIdx);

        for (int i = 0; i < total; i++) rooms[i].links = links[i].ToArray();

        Debug.Log(Describe(seed, stage, rooms));
        return rooms;
    }

    // ================================================================ LAYOUT HELPERS
    // one try at a wandering path of `length` rooms starting at (0,0). null = it walked into a dead end (try again).
    static List<Vector2Int> TryMainPath(System.Random rng, int length)
    {
        List<Vector2Int> cells = new List<Vector2Int> { Vector2Int.zero };
        int heading = rng.Next(4);                          // the general direction this run grows in
        while (cells.Count < length)
        {
            Vector2Int from = cells[cells.Count - 1];
            int turnA = (heading + 1) % 4, turnB = (heading + 3) % 4;
            if (rng.Next(2) == 0) { int tmp = turnA; turnA = turnB; turnB = tmp; }

            // usually keep going the same way, sometimes turn
            int[] order = rng.NextDouble() < 0.6 ? new[] { heading, turnA, turnB } : new[] { turnA, heading, turnB };
            bool placed = false;
            foreach (int d in order)
            {
                Vector2Int c = from + Dir[d];
                if (!IsFreeLeaf(cells, c, from)) continue;
                cells.Add(c);
                heading = d;
                placed = true;
                break;
            }
            if (!placed) return null;
        }
        return cells;
    }

    // a cell is OK for a new room if it's empty and touches no room except its parent (so rooms never end up side by side without a door)
    static bool IsFreeLeaf(List<Vector2Int> occupied, Vector2Int cell, Vector2Int parent)
    {
        if (occupied.Contains(cell)) return false;
        for (int d = 0; d < 4; d++)
        {
            Vector2Int n = cell + Dir[d];
            if (n != parent && occupied.Contains(n)) return false;
        }
        return true;
    }

    static List<string> Shuffled(System.Random rng, string[] source)
    {
        List<string> list = new List<string>(source);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            string tmp = list[i]; list[i] = list[j]; list[j] = tmp;
        }
        return list;
    }

    // ================================================================ ENEMIES
    // the point budget of a room: grows with depth (0 = tutorial, 1 = first combat room, ...)
    static int BudgetFor(System.Random rng, int depth)
    {
        return BudgetBase + BudgetPerDepth * depth + rng.Next(2);
    }

    // Picks encounters until the budget is spent. A swarm uses one slot and expands after selection.
    static FoeType[] PickFoes(System.Random rng, int stage, int depth, int budget, int maxFoes, bool side = false)
    {
        List<EnemyEntry> eligible = new List<EnemyEntry>();
        foreach (EnemyEntry e in Pool) if (e.minDepth <= depth && e.minStage <= stage) eligible.Add(e);
        if (eligible.Count == 0) return new[] { FoeType.Brute, FoeType.Brute };

        // side rooms: one random strong enemy this stage allows is picked first (even below its usual depth),
        // paid from the budget; the rest of the budget is then filled as usual
        List<EnemyEntry> strongPool = new List<EnemyEntry>();
        if (side)
            foreach (EnemyEntry e in Pool)
                if (e.minStage <= stage && System.Array.IndexOf(StrongFoes, e.type) >= 0) strongPool.Add(e);

        List<FoeType> best = null;
        for (int attempt = 0; attempt < 10; attempt++)
        {
            List<FoeType> picked = new List<FoeType>();
            int left = budget, ranged = 0;
            if (strongPool.Count > 0)
            {
                EnemyEntry first = strongPool[rng.Next(strongPool.Count)];
                picked.Add(first.type);
                left -= first.cost;
                if (first.ranged) ranged++;
            }
            while (picked.Count < maxFoes)
            {
                List<EnemyEntry> options = new List<EnemyEntry>();
                List<double> weights = new List<double>();
                foreach (EnemyEntry e in eligible)
                {
                    if (e.cost > left) continue;
                    if (e.ranged && ranged >= MaxRanged) continue;
                    int already = picked.FindAll(t => t == e.type).Count;
                    if (already >= (e.type == FoeType.SkeletonSwarm || e.type == FoeType.Necromancer ? 1 : MaxSameType)) continue;   // one swarm / one necromancer per room
                    options.Add(e);
                    double w = 1.0 / (1 + already);       // the more of a type already in the room, the less likely another one is
                    if (side && System.Array.IndexOf(StrongFoes, e.type) >= 0) w *= SideStrongWeight;
                    weights.Add(w);
                }
                if (options.Count == 0) break;

                double roll = rng.NextDouble() * Sum(weights), acc = 0;
                EnemyEntry chosen = options[options.Count - 1];
                for (int i = 0; i < options.Count; i++)
                {
                    acc += weights[i];
                    if (roll < acc) { chosen = options[i]; break; }
                }
                picked.Add(chosen.type);
                left -= chosen.cost;
                if (chosen.ranged) ranged++;
            }

            best = picked;
            if (picked.Count >= 2 && Distinct(picked) >= Mathf.Min(2, eligible.Count)) break;   // good: mixed types
        }
        if (best.Count == 0) best.Add(eligible[0].type);
        if (best.Contains(FoeType.SkeletonSwarm))
        {
            int extraSkeletons = rng.Next(3, 6); // four to six total, including the original entry
            int swarmIndex = best.IndexOf(FoeType.SkeletonSwarm);
            for (int i = 0; i < extraSkeletons; i++) best.Insert(swarmIndex, FoeType.SkeletonSwarm);
        }
        return best.ToArray();
    }

    static double Sum(List<double> v) { double s = 0; foreach (double d in v) s += d; return s; }

    static int Distinct(List<FoeType> list) { return new HashSet<FoeType>(list).Count; }

    // ================================================================ TIPS + DEBUG TEXT
    // hint text for a room: one line for every enemy type in it that the player hasn't met yet
    static string TipFor(System.Random rng, FoeType[] foes, HashSet<FoeType> met, bool markAsMet)
    {
        List<string> parts = new List<string>();
        HashSet<FoeType> seenHere = new HashSet<FoeType>();
        foreach (EnemyEntry e in Pool)
        {
            if (System.Array.IndexOf(foes, e.type) < 0 || met.Contains(e.type) || !seenHere.Add(e.type)) continue;
            if (!string.IsNullOrEmpty(e.tip)) parts.Add(e.tip);
        }
        if (markAsMet) foreach (FoeType t in seenHere) met.Add(t);
        if (parts.Count == 0) return GenericTips[rng.Next(GenericTips.Length)];
        return string.Join(" ", parts.ToArray());
    }

    // one console line per room, so a seed can be checked in the Console window
    static string Describe(int seed, int stage, RoomDirector.RoomDef[] rooms)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder("[RunGenerator] stage " + stage + ", seed " + seed + ":");
        for (int i = 0; i < rooms.Length; i++)
        {
            RoomDirector.RoomDef r = rooms[i];
            sb.Append("\n  ").Append(i).Append(" (").Append(r.gx).Append(',').Append(r.gy).Append(") ").Append(r.name);
            sb.Append(r.side ? " [side]" : "").Append("  foes: ").Append(string.Join(", ", System.Array.ConvertAll(r.foes, f => f.ToString())));
        }
        return sb.ToString();
    }
}
