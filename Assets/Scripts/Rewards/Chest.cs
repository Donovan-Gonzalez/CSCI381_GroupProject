using UnityEngine;

// Walk over it to open it: gives ONE reward rolled from tiers minTier..maxTier.
public class Chest : Loot
{
    const int ChestTile = 301;          // same Kenney chest tile RoomDirector uses
    public Tier minTier = Tier.Heal, maxTier = Tier.Buff;
    public bool perItem;      // true = every reward in the range equally likely (ignores tier weights)

    public static Chest Spawn(Vector2 pos, Tier minTier, Tier maxTier, bool perItem = false)
    {
        Sprite tile = SpriteFactory.Tile(ChestTile);
        Chest c = Create<Chest>("Chest", pos, tile != null ? tile : SpriteFactory.Square,
                                tile != null ? Color.white : new Color(0.9f, 0.7f, 0.2f), 1.2f);
        c.minTier = minTier;
        c.maxTier = maxTier;
        c.perItem = perItem;
        c.touchRange = 1.1f;
        HudView.Float(pos + Vector2.up * 1.2f, "CHEST!", new Color(1f, 0.85f, 0.3f));
        return c;
    }

    protected override void OnTouch(HeroController hero)
    {
        FadeSprite.Spawn(transform.position, Vector2.one * 1.8f, new Color(1f, 0.85f, 0.3f, 0.7f), 0.4f, true);
        Reward r = RewardPool.Roll(minTier, maxTier, hero, perItem);
        if (r == null)
        {
            HudView.Float(transform.position + Vector3.up, "EMPTY", Color.gray);
            return;
        }
        RoomDirector.Instance.ShowReward(r);       // Heal is given quietly, the rest open the reward screen
    }
}
