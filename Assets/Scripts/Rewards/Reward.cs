// Reward tiers, weakest first. Chests roll a range (e.g. Heal..Buff), so keep them in order.
public enum Tier { Heal = 1, Buff, Function, Balance, Element, Weapon }

// One thing the player can receive. Each kind of reward is a small subclass.
public abstract class Reward
{
    public Tier tier;
    public string title;
    public string desc;
    public string icon;         // weapon name whose icon the reward screen shows (null = no icon)
    public int weight = 1;      // how often this one comes up inside its tier

    public virtual bool AskFirst => false;                       // true = the screen shows Apply / Skip
    public virtual bool CanGive(HeroController hero) => true;    // false = don't offer it (e.g. already owned)
    public abstract void Give(HeroController hero);
}
