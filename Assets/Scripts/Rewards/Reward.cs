// One thing the player can receive. Each kind of reward is a small subclass.
public abstract class Reward
{
    public int tier;            // 1 health refill, 2 buff, 3 weapon function, 4 element, 5 weapon
    public string title;
    public string desc;
    public int weight = 1;      // how often this one comes up inside its tier

    public virtual bool AskFirst => false;                       // true = the screen shows Apply / Skip
    public virtual bool CanGive(HeroController hero) => true;    // false = don't offer it (e.g. already owned)
    public abstract void Give(HeroController hero);
}
