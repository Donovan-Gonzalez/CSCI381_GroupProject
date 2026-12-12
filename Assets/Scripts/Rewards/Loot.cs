using System.Collections.Generic;
using UnityEngine;

// Anything dropped on the floor that the hero picks up by walking over it.
// Each kind of loot is a child class that says what happens in OnTouch.
public abstract class Loot : MonoBehaviour
{
    public float touchRange = 0.8f;                     // how close the hero must get to pick it up
    static readonly List<Loot> live = new List<Loot>(); // every loot in the world (so a new stage can clear them)

    // ---- enemy drop table: chance (0-1) and what to spawn. Add a line to add a new drop. ----
    // a chance is a lower bound: 0.1 = at least 1 drop in every 10 kills (0.2 = at least 1 in every 5).
    // Each kill also rolls the chance, so a block can give more, up to max (0 = no cap).
    // Lucky Socks (hero.dropBonus) raise every chance, which shortens the block and raises the roll.
    class DropEntry     // (a class, not a struct, so the counters stick)
    {
        public float chance;
        public int max;                         // most drops per block (0 = no cap)
        public System.Action<Vector2> spawn;
        int window, kills, dropped;

        public bool Check(float luck)
        {
            float c = chance * luck;
            if (kills == 0) window = Mathf.Max(1, Mathf.RoundToInt(1f / c));     // new block: its length from the current chance
            kills++;
            bool drop = Random.value < c;
            if (max > 0 && dropped >= max) drop = false;            // hit the cap this block
            else if (dropped == 0 && kills >= window) drop = true;  // last kill of the block: meet the guarantee
            if (drop) dropped++;
            if (kills >= window) { kills = 0; dropped = 0; }        // next block
            return drop;
        }
    }
    static readonly DropEntry[] EnemyDrops =
    {
        new DropEntry { chance = 0.10f, spawn = p => HealthOrb.Spawn(p, 10f) },                        // at least 1 per 10 kills, no cap
        new DropEntry { chance = 0.05f, max = 2, spawn = p => Chest.Spawn(p, Tier.Buff, Tier.Buff) },  // ring chest: 1-2 per 20 kills
    };

    // strong enemies roll these too (on top of EnemyDrops): weapon functions come from them
    static readonly FoeType[] StrongFoes = { FoeType.Shielder, FoeType.Necromancer, FoeType.Warchief, FoeType.Charger };
    static readonly DropEntry[] StrongDrops =
    {
        new DropEntry { chance = 0.25f, max = 2, spawn = p => Chest.Spawn(p, Tier.Function, Tier.Function) },   // function chest: 1-2 per 4 strong kills
    };

    // strong enemies killed in a side room roll these INSTEAD of StrongDrops (own counters, side-room kills only)
    static readonly DropEntry[] SideStrongDrops =
    {
        new DropEntry { chance = 1f / 4f, max = 1, spawn = p => Chest.Spawn(p, Tier.Balance, Tier.Balance) },     // balance chest: 1 in every 4
        new DropEntry { chance = 1f / 3f, max = 1, spawn = p => Chest.Spawn(p, Tier.Function, Tier.Function) },   // function chest: 1 in every 3
    };

    const float SideRoomLuck = 1.25f;     // enemy drops (potions, ring chests) are this much likelier in side rooms

    // an enemy of this type died at pos: check every entry on its own (one enemy can drop more than one thing)
    public static void Drop(Vector2 pos, FoeType type)
    {
        HeroController hero = RoomDirector.Instance != null ? RoomDirector.Instance.Hero : null;
        float luck = 1f + (hero != null ? hero.dropBonus : 0f);
        bool strong = System.Array.IndexOf(StrongFoes, type) >= 0;
        RoomDirector rd = RoomDirector.Instance;
        bool side = rd != null && rd.Rooms != null && rd.Rooms[rd.RoomIndex].side;
        Roll(EnemyDrops, pos, side ? luck * SideRoomLuck : luck);       // side rooms: potions / ring chests a bit more often
        if (strong) Roll(side ? SideStrongDrops : StrongDrops, pos, luck);     // TEST (Devaun 12-11): side rooms use their own table
    }

    static void Roll(DropEntry[] table, Vector2 pos, float luck)
    {
        foreach (DropEntry d in table)
            if (d.Check(luck)) d.spawn(pos + Random.insideUnitCircle * 0.4f);
    }

    // removes every loot in the world (new stage / new run)
    public static void ClearAll()
    {
        foreach (Loot l in live.ToArray()) if (l != null) Destroy(l.gameObject);
        live.Clear();
    }

    // builds the sprite object and adds the loot script; children call this from their Spawn
    protected static T Create<T>(string name, Vector2 pos, Sprite sprite, Color color, float size) where T : Loot
    {
        GameObject go = SpriteFactory.Make(name, sprite, color, Vector2.one * size, 8, null);
        go.transform.position = pos;
        return go.AddComponent<T>();
    }

    void OnEnable() { live.Add(this); }
    void OnDisable() { live.Remove(this); }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        HeroController hero = RoomDirector.Instance != null ? RoomDirector.Instance.Hero : null;
        if (hero == null) return;
        if (Vector2.Distance(hero.transform.position, transform.position) > touchRange) return;

        OnTouch(hero);
        Destroy(gameObject);
    }

    // what happens when the hero walks over it
    protected abstract void OnTouch(HeroController hero);
}
