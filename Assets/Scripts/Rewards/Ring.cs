using System.Collections.Generic;
using UnityEngine;

// A ring is a buff you wear (Buff tier). You can wear hero.RingSlots rings at once (set per class in CombatData).
// Slots, Accept / Refuse and swapping are shared with balance items (Wearable.cs).
public abstract class Ring : Wearable
{
    protected Ring() { tier = Tier.Buff; }
    public override List<Wearable> Worn(HeroController hero) { return hero.Rings; }
    public override int SlotCount(HeroController hero) { return hero.RingSlots; }
}

public class VitalityRing : Ring
{
    readonly float amount;
    public VitalityRing(float amount)
    {
        this.amount = amount;
        color = new Color(0.95f, 0.35f, 0.35f); pic = "ring_vitality"; title = "Ring of Vitality"; desc = "+" + amount + " max health.";
    }
    protected override void OnEquip(HeroController hero) { hero.maxHp += amount; hero.Heal(amount); }
    protected override void OnUnequip(HeroController hero) { hero.maxHp -= amount; hero.hp = Mathf.Min(hero.hp, hero.maxHp); }
}

public class SwiftnessRing : Ring
{
    readonly float percent;
    public SwiftnessRing(float percent)
    {
        this.percent = percent;
        color = new Color(0.4f, 0.95f, 0.7f); pic = "ring_swiftness"; title = "Ring of Swiftness"; desc = "+" + percent + "% move speed.";
    }
    // adds into the shared speed bonus (all speed % add up, then apply once)
    protected override void OnEquip(HeroController hero) { hero.speedBonus += percent / 100f; }
    protected override void OnUnequip(HeroController hero) { hero.speedBonus -= percent / 100f; }
}

public class LifeStealRing : Ring
{
    readonly float percent;
    public LifeStealRing(float percent)
    {
        this.percent = percent;
        color = new Color(0.8f, 0.3f, 0.65f); pic = "ring_lifesteal"; title = "Ring of Life Steal"; desc = "Heal " + percent + "% of the damage you deal.";
    }
    protected override void OnEquip(HeroController hero) { hero.lifeSteal += percent / 100f; }
    protected override void OnUnequip(HeroController hero) { hero.lifeSteal -= percent / 100f; }
}

public class SharpnessRing : Ring
{
    readonly float percent;
    public SharpnessRing(float percent)
    {
        this.percent = percent;
        color = new Color(0.8f, 0.85f, 1f); pic = "ring_sharpness"; title = "Ring of Sharpness"; desc = "+" + percent + "% damage.";
    }
    protected override void OnEquip(HeroController hero) { hero.damageMul += percent / 100f; }
    protected override void OnUnequip(HeroController hero) { hero.damageMul -= percent / 100f; }
}
