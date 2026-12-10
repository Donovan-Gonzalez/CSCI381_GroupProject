using System.Collections.Generic;
using UnityEngine;

// Every reward in the game, and how to roll one.
public static class RewardPool
{
    // weight of each tier (index = tier, 0 unused). Bigger = more common when a roll covers several tiers.
    public static readonly int[] TierWeight = { 0, 70, 30, 60, 40, 100 };

    // add a reward = add a line here
    static readonly List<Reward> all = new List<Reward>
    {
        new HealReward(25f),
        new MaxHpReward(20f),
        new DamageBuffReward(20f),
    };

    // one reward from tiers minTier..maxTier, or null if there is nothing left to give
    public static Reward Roll(int minTier, int maxTier, HeroController hero)
    {
        List<int> tiers = new List<int>();
        for (int t = minTier; t <= maxTier; t++)
            if (Options(t, hero).Count > 0) tiers.Add(t);
        if (tiers.Count == 0) return null;

        int tier = Pick(tiers, t => TierWeight[t]);
        return Pick(Options(tier, hero), r => r.weight);
    }

    // every reward in this tier the hero can still get
    static List<Reward> Options(int tier, HeroController hero)
    {
        List<Reward> list = new List<Reward>();
        foreach (Reward r in all)
            if (r.tier == tier && r.CanGive(hero)) list.Add(r);
        return list;
    }

    // picks one item; a bigger weight comes up more often
    static T Pick<T>(List<T> items, System.Func<T, int> weightOf)
    {
        int total = 0;
        foreach (T i in items) total += weightOf(i);
        int roll = Random.Range(0, total);
        foreach (T i in items)
        {
            roll -= weightOf(i);
            if (roll < 0) return i;
        }
        return items[items.Count - 1];
    }
}
