using UnityEngine;

// Walk over it to get health back.
public class HealthOrb : Loot
{
    public float amount = 10f;

    public const float MergeRadius = 4f;      // potions this close together become one bigger potion

    public static HealthOrb Spawn(Vector2 pos, float amount)
    {
        // next to a chest: the potion goes into the chest (it heals when the chest is opened)
        Chest chest = Chest.Near(pos);
        if (chest != null) { chest.AddPotion(amount); return null; }
        // next to another potion: they merge (amounts add up)
        foreach (HealthOrb other in FindObjectsByType<HealthOrb>())
        {
            if (Vector2.Distance(other.transform.position, pos) > MergeRadius) continue;
            other.amount += amount;
            other.transform.localScale = Vector3.one * Mathf.Min(0.7f + 0.08f * (other.amount / amount - 1f), 1.1f);   // a bit bigger
            HudView.Float((Vector2)other.transform.position + Vector2.up * 0.8f, "+" + Mathf.RoundToInt(other.amount) + " HP", new Color(0.5f, 1f, 0.6f));
            return other;
        }
        // potion bottle picture (Resources/Pixel/Extra/pic_potion.bytes); falls back to the old green circle if it's missing
        Sprite bottle = EmberFx.Pic("potion");
        if (bottle != null) bottle.texture.filterMode = FilterMode.Bilinear;     // a big 512px picture shown small: smooth, not pixelated
        HealthOrb o = bottle != null ? Create<HealthOrb>("HealthOrb", pos, bottle, Color.white, 0.7f)
                                     : Create<HealthOrb>("HealthOrb", pos, SpriteFactory.Circle, new Color(0.4f, 1f, 0.5f), 0.45f);
        o.amount = amount;
        return o;
    }

    protected override void OnTouch(HeroController hero)
    {
        hero.Heal(amount);      // Heal already shows the "+10 HP" text
    }
}
