using System.Collections.Generic;
using UnityEngine;

// Anything dropped on the floor that the hero picks up by walking over it.
// Each kind of loot is a child class that says what happens in OnTouch.
public abstract class Loot : MonoBehaviour
{
    public float touchRange = 0.8f;                     // how close the hero must get to pick it up
    static readonly List<Loot> live = new List<Loot>(); // every loot in the world (so a new stage can clear them)

    // ---- enemy drop table: chance (0-1) and what to spawn. Add a line to add a new drop. ----
    // one drop: a random chance per kill, optionally counted in blocks of kills with a guaranteed minimum and a cap
    class DropEntry     // (a class, not a struct, so the counters stick)
    {
        public float chance;                    // random chance per kill
        public System.Action<Vector2> spawn;
        public int window;                      // 0 = plain chance; N = counted in blocks of N kills
        public int min, max;                    // per block: at least min (forced near the end), at most max
        int kills, dropped;

        public bool Check()
        {
            bool drop = Random.value < chance;
            if (window <= 0) return drop;
            kills++;
            if (dropped >= max) drop = false;                       // already hit the cap this block
            else if (min - dropped > window - kills) drop = true;   // last chance to meet the guarantee
            if (drop) dropped++;
            if (kills >= window) { kills = 0; dropped = 0; }        // next block
            return drop;
        }
    }
    static readonly DropEntry[] EnemyDrops =
    {
        new DropEntry { chance = 0.10f, spawn = p => HealthOrb.Spawn(p, 10f) },                       // about 1 in 10
        new DropEntry { chance = 0.05f, window = 20, min = 1, max = 2,
                        spawn = p => Chest.Spawn(p, Tier.Buff, Tier.Buff) },                           // ring chest: 1-2 per 20 kills
    };

    // strong enemies roll these too (on top of EnemyDrops): weapon functions come from them
    static readonly FoeType[] StrongFoes = { FoeType.Shielder, FoeType.Necromancer, FoeType.Warchief, FoeType.Charger };
    static readonly DropEntry[] StrongDrops =
    {
        new DropEntry { chance = 0.25f, spawn = p => Chest.Spawn(p, Tier.Function, Tier.Function) },
    };

    // an enemy of this type died at pos: roll every entry on its own (one enemy can drop more than one thing)
    public static void Drop(Vector2 pos, FoeType type)
    {
        Roll(EnemyDrops, pos);
        if (System.Array.IndexOf(StrongFoes, type) >= 0) Roll(StrongDrops, pos);
    }

    static void Roll(DropEntry[] table, Vector2 pos)
    {
        foreach (DropEntry d in table)
            if (d.Check()) d.spawn(pos + Random.insideUnitCircle * 0.4f);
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
