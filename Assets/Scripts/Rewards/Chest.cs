using System.Collections.Generic;
using UnityEngine;

// Walk over it to open it. A chest holds one reward roll per chest that went into it: chests that drop
// close together merge into one, and opening it shows each reward in turn.
public class Chest : Loot
{
    const int ChestTile = 301;          // same Kenney chest tile RoomDirector uses
    public const float MergeRadius = 8f;    // a new chest (or health potion) this close to a chest joins it

    class Roll { public Tier min, max; public bool perItem; public float heal; public Tier? fallback; }     // heal > 0 = a health potion inside; fallback = tier to roll if min..max has nothing left
    readonly List<Roll> contents = new List<Roll>();

    public static Chest Spawn(Vector2 pos, Tier minTier, Tier maxTier, bool perItem = false, Tier? fallback = null)
    {
        Roll roll = new Roll { min = minTier, max = maxTier, perItem = perItem, fallback = fallback };
        foreach (Chest other in FindObjectsByType<Chest>())        // merge into a chest that is already close by
        {
            if (Vector2.Distance(other.transform.position, pos) > MergeRadius) continue;
            other.contents.Add(roll);
            other.transform.localScale = Vector3.one * Mathf.Min(1.2f + 0.15f * (other.contents.Count - 1), 1.8f);   // a bit bigger per chest inside
            HudView.Float((Vector2)other.transform.position + Vector2.up * 1.2f, "CHEST x" + other.contents.Count, new Color(1f, 0.85f, 0.3f));
            other.TakePotions();
            return other;
        }

        Sprite tile = SpriteFactory.Tile(ChestTile);
        Chest c = Create<Chest>("Chest", pos, tile != null ? tile : SpriteFactory.Square,
                                tile != null ? Color.white : new Color(0.9f, 0.7f, 0.2f), 1.2f);
        c.contents.Add(roll);
        c.touchRange = 1.1f;
        HudView.Float(pos + Vector2.up * 1.2f, "CHEST!", new Color(1f, 0.85f, 0.3f));
        c.TakePotions();
        return c;
    }

    // the closest chest within MergeRadius of pos, or null
    public static Chest Near(Vector2 pos)
    {
        Chest best = null;
        float bd = MergeRadius;
        foreach (Chest c in FindObjectsByType<Chest>())
        {
            float d = Vector2.Distance(c.transform.position, pos);
            if (d <= bd) { bd = d; best = c; }
        }
        return best;
    }

    // a health potion goes into this chest: it heals you when the chest is opened
    public void AddPotion(float amount)
    {
        contents.Insert(0, new Roll { heal = amount });     // potions first, then the rewards
        HudView.Float((Vector2)transform.position + Vector2.up * 1.2f, "+" + Mathf.RoundToInt(amount) + " HP in chest", new Color(0.5f, 1f, 0.6f));
    }

    // potions already lying close by go into the chest
    void TakePotions()
    {
        foreach (HealthOrb o in FindObjectsByType<HealthOrb>())
        {
            if (Vector2.Distance(o.transform.position, transform.position) > MergeRadius) continue;
            AddPotion(o.amount);
            Destroy(o.gameObject);
        }
    }

    protected override void OnTouch(HeroController hero)
    {
        FadeSprite.Spawn(transform.position, Vector2.one * 1.8f, new Color(1f, 0.85f, 0.3f, 0.7f), 0.4f, true);
        Vector2 at = transform.position;
        foreach (Roll roll in contents)
        {
            Roll c = roll;
            if (c.heal > 0f) { hero.Heal(c.heal); continue; }
            RoomDirector.Instance.QueueReward(() =>      // rolled when its turn comes; Heal is given quietly, the rest open the reward screen
            {
                Reward r = RewardPool.Roll(c.min, c.max, hero, c.perItem);
                if (r == null && c.fallback.HasValue) r = RewardPool.Roll(c.fallback.Value, c.fallback.Value, hero);
                if (r == null) HudView.Float(at + Vector2.up, "EMPTY", Color.gray);
                return r;
            });
        }
    }
}
