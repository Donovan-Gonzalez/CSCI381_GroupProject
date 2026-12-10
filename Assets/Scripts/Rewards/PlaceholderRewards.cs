// Placeholder rewards so the pool has something to roll. Swap for the real ones later.

public class HealReward : Reward          // tier 1
{
    readonly float amount;
    public HealReward(float amount)
    {
        this.amount = amount;
        tier = 1; title = "Health Orb"; desc = "Restores " + amount + " health.";
    }
    public override void Give(HeroController hero) { hero.Heal(amount); }
}

public class MaxHpReward : Reward         // tier 2 (buff)
{
    readonly float amount;
    public MaxHpReward(float amount)
    {
        this.amount = amount;
        tier = 2; title = "Vitality Charm"; desc = "+" + amount + " max health for the rest of the run.";
    }
    public override void Give(HeroController hero) { hero.maxHp += amount; hero.Heal(amount); }
}

public class DamageBuffReward : Reward    // tier 2 (buff) - test
{
    readonly float percent;
    public DamageBuffReward(float percent)
    {
        this.percent = percent;
        tier = 2; title = "Sharpened Edge"; desc = "+" + percent + "% damage for the rest of the run.";
    }
    public override void Give(HeroController hero) { hero.damageMul += percent / 100f; }
}
