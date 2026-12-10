// Placeholder rewards so the pool has something to roll. Swap for the real ones later.

public class HealReward : Reward          // Heal
{
    readonly float amount;
    public HealReward(float amount)
    {
        this.amount = amount;
        tier = Tier.Heal; title = "Health Orb"; desc = "Restores " + amount + " health.";
    }
    public override void Give(HeroController hero) { hero.Heal(amount); }
}

public class MaxHpReward : Reward         // Buff
{
    readonly float amount;
    public MaxHpReward(float amount)
    {
        this.amount = amount;
        tier = Tier.Buff; title = "Vitality Charm"; desc = "+" + amount + " max health for the rest of the run.";
    }
    public override void Give(HeroController hero) { hero.maxHp += amount; hero.Heal(amount); }
}

public class DamageBuffReward : Reward    // Buff - test
{
    readonly float percent;
    public DamageBuffReward(float percent)
    {
        this.percent = percent;
        tier = Tier.Buff; title = "Sharpened Edge"; desc = "+" + percent + "% damage for the rest of the run.";
    }
    public override void Give(HeroController hero) { hero.damageMul += percent / 100f; }
}
