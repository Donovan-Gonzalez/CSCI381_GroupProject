using UnityEngine;

// A ring is a buff you wear (Buff tier). You can wear HeroController.RingSlots rings at once.
// Getting one asks Accept / Refuse; if every slot is full, you pick a worn ring to take off (RoomDirector.RingPick).
public abstract class Ring : Reward
{
    protected Ring() { tier = Tier.Buff; }

    public override bool AskFirst => true;

    // puts the ring on (RoomDirector only calls this when there is a free slot)
    public override void Give(HeroController hero)
    {
        hero.Rings.Add(this);
        OnEquip(hero);
    }

    // takes off the ring in this slot
    public static void TakeOff(HeroController hero, int slot)
    {
        Ring r = hero.Rings[slot];
        hero.Rings.RemoveAt(slot);
        r.OnUnequip(hero);
    }

    protected abstract void OnEquip(HeroController hero);
    protected abstract void OnUnequip(HeroController hero);
}

public class VitalityRing : Ring
{
    readonly float amount;
    public VitalityRing(float amount)
    {
        this.amount = amount;
        title = "Ring of Vitality"; desc = "+" + amount + " max health.";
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
        title = "Ring of Swiftness"; desc = "+" + percent + "% move speed.";
    }
    // multiply / divide, so it undoes cleanly whatever order rings come off in
    protected override void OnEquip(HeroController hero) { hero.moveSpeed *= 1f + percent / 100f; }
    protected override void OnUnequip(HeroController hero) { hero.moveSpeed /= 1f + percent / 100f; }
}

public class LifeStealRing : Ring
{
    readonly float percent;
    public LifeStealRing(float percent)
    {
        this.percent = percent;
        title = "Ring of Life Steal"; desc = "Heal " + percent + "% of the damage you deal.";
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
        title = "Ring of Sharpness"; desc = "+" + percent + "% damage.";
    }
    protected override void OnEquip(HeroController hero) { hero.damageMul += percent / 100f; }
    protected override void OnUnequip(HeroController hero) { hero.damageMul -= percent / 100f; }
}
