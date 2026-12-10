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

// (the tier 2 buffs are rings now - see Ring.cs)
