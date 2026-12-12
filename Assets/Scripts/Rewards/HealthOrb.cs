using UnityEngine;

// Walk over it to get health back.
public class HealthOrb : Loot
{
    public float amount = 10f;

    public static HealthOrb Spawn(Vector2 pos, float amount)
    {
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
