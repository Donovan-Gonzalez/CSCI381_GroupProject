using UnityEngine;

// Walk over it to open it: gives ONE reward rolled from tiers minTier..maxTier.
public class Chest : Loot
{
    const int ChestTile = 301;          // same Kenney chest tile RoomDirector uses
    public int minTier = 1, maxTier = 2;

    public static Chest Spawn(Vector2 pos, int minTier, int maxTier)
    {
        Sprite tile = SpriteFactory.Tile(ChestTile);
        Chest c = Create<Chest>("Chest", pos, tile != null ? tile : SpriteFactory.Square,
                                tile != null ? Color.white : new Color(0.9f, 0.7f, 0.2f), 1.2f);
        c.minTier = minTier;
        c.maxTier = maxTier;
        c.touchRange = 1.1f;
        HudView.Float(pos + Vector2.up * 1.2f, "CHEST!", new Color(1f, 0.85f, 0.3f));
        return c;
    }

    protected override void OnTouch(HeroController hero)
    {
        FadeSprite.Spawn(transform.position, Vector2.one * 1.8f, new Color(1f, 0.85f, 0.3f, 0.7f), 0.4f, true);
        Reward r = RewardPool.Roll(minTier, maxTier, hero);
        if (r == null)
        {
            HudView.Float(transform.position + Vector3.up, "EMPTY", Color.gray);
            return;
        }
        // TEMP until step 3 (reward screen): give it right away and show its name
        r.Give(hero);
        HudView.Float(transform.position + Vector3.up * 1.2f, r.title, new Color(1f, 0.85f, 0.3f));
    }
}
