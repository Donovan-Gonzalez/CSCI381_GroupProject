using UnityEngine;

// Walk over it to get health back.
public class HealthOrb : Loot
{
    public float amount = 10f;

    public static HealthOrb Spawn(Vector2 pos, float amount)
    {
        HealthOrb o = Create<HealthOrb>("HealthOrb", pos, SpriteFactory.Circle, new Color(0.4f, 1f, 0.5f), 0.45f);
        o.amount = amount;
        return o;
    }

    protected override void OnTouch(HeroController hero)
    {
        hero.Heal(amount);      // Heal already shows the "+10 HP" text
    }
}
