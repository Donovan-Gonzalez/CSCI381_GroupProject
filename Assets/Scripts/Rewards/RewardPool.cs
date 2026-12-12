using System.Collections.Generic;
using UnityEngine;

// Every reward in the game, and how to roll one.
public static class RewardPool
{
    // weight of each tier. Bigger = more common when a roll covers several tiers.
    public static readonly Dictionary<Tier, int> TierWeight = new Dictionary<Tier, int>
    {
        { Tier.Heal, 70 },
        { Tier.Buff, 30 },
        { Tier.Function, 60 },
        { Tier.Balance, 60 },      // side-room chests roll Balance or Element: balance is more common
        { Tier.Element, 40 },
        { Tier.Weapon, 100 },
    };

    // add a reward = add a line here
    static readonly List<Reward> all = Build();

    static List<Reward> Build()
    {
        List<Reward> list = new List<Reward>
        {
            new VitalityRing(20f),          // tier 2 buffs are rings (Ring.cs)
            new SharpnessRing(20f),
            new SwiftnessRing(20f),
            new LifeStealRing(3f),
            new ThornsChestplate(),         // balance items (BalanceItems.cs)
            new HeavyWeapons(),
            new DemonicPact(),
            new LuckySocks(),
            new BombItem(),                 // single-use items (Items.cs), from Buff chests
        };
        // Function: every learnable action of every weapon (action 0 is the default, so start at 1)
        for (int w = 0; w < CombatData.Weapons.Length; w++)
            for (int a = 1; a < CombatData.Weapons[w].actions.Length; a++)
                list.Add(new FunctionReward(w, a));
        // Element: every element
        for (int e = 0; e < CombatData.ElementNames.Length; e++)
            list.Add(new ElementReward(e));
        // Weapon: every weapon (CanGive keeps it to your class's weapons you don't own)
        for (int w = 0; w < CombatData.Weapons.Length; w++)
            list.Add(new WeaponReward(w));
        return list;
    }

    // one reward from tiers minTier..maxTier, or null if there is nothing left to give.
    // perItem = true: skip the tier weights, every reward in the range is equally likely (by its own weight)
    public static Reward Roll(Tier minTier, Tier maxTier, HeroController hero, bool perItem = false)
    {
        if (perItem)
        {
            List<Reward> any = new List<Reward>();
            for (Tier t = minTier; t <= maxTier; t++) any.AddRange(Options(t, hero));
            return any.Count > 0 ? Pick(any, r => r.weight) : null;
        }
        List<Tier> tiers = new List<Tier>();
        for (Tier t = minTier; t <= maxTier; t++)
            if (Options(t, hero).Count > 0) tiers.Add(t);
        if (tiers.Count == 0) return null;

        Tier tier = Pick(tiers, t => TierWeight[t]);
        List<Reward> opts = Options(tier, hero);
        if (tier == Tier.Function) opts = LeastOffered(opts, hero);
        Reward pick = Pick(opts, r => r.weight);
        if (pick is FunctionReward fr)      // count it, so the next function goes to another weapon
        {
            int n;
            hero.FunctionOffers.TryGetValue(fr.WeaponId, out n);
            hero.FunctionOffers[fr.WeaponId] = n + 1;
        }
        return pick;
    }

    // function chests cycle through your weapons: keep only the functions for the weapon offered the fewest so far
    static List<Reward> LeastOffered(List<Reward> opts, HeroController hero)
    {
        int best = int.MaxValue;
        foreach (Reward r in opts)
        {
            int n;
            hero.FunctionOffers.TryGetValue(((FunctionReward)r).WeaponId, out n);
            best = Mathf.Min(best, n);
        }
        return opts.FindAll(r =>
        {
            int n;
            hero.FunctionOffers.TryGetValue(((FunctionReward)r).WeaponId, out n);
            return n == best;
        });
    }

    // every reward in this tier the hero can still get
    static List<Reward> Options(Tier tier, HeroController hero)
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
