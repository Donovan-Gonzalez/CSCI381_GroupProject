using System.Collections.Generic;
using UnityEngine;

// Balance tier: a big buff with a drawback, worn in hero.BalanceSlots slots (per class in CombatData).
// Every % adds into one shared bonus on the hero (speedBonus, damageMul, ...), so they all add up and apply once.
public abstract class BalanceItem : Wearable
{
    public string drawback;     // the bad part of desc (the reward card shows it in red); null = none
    protected BalanceItem() { tier = Tier.Balance; }
    public override List<Wearable> Worn(HeroController hero) { return hero.Balance; }
    public override int SlotCount(HeroController hero) { return hero.BalanceSlots; }
    public override bool CanGive(HeroController hero) { return !hero.Balance.Contains(this); }     // unique: never one you already wear
}

public class ThornsChestplate : BalanceItem
{
    public ThornsChestplate()
    {
        color = new Color(0.55f, 0.75f, 0.35f); pic = "thorns_chestplate"; title = "Thorns Chestplate";
        desc = "Enemies take 25% of the melee damage they deal you. -25% move speed.";
        drawback = "-25% move speed.";
    }
    protected override void OnEquip(HeroController h) { h.thorns += 0.25f; h.speedBonus -= 0.25f; }
    protected override void OnUnequip(HeroController h) { h.thorns -= 0.25f; h.speedBonus += 0.25f; }
}

public class HeavyWeapons : BalanceItem
{
    public HeavyWeapons()
    {
        color = new Color(0.6f, 0.6f, 0.68f); pic = "heavy_weapons"; title = "Heavy Weapons";
        desc = "+30% damage. +30% attack interval (slower attacks).";
        drawback = "+30% attack interval (slower attacks).";
    }
    protected override void OnEquip(HeroController h) { h.damageMul += 0.3f; h.intervalBonus += 0.3f; }
    protected override void OnUnequip(HeroController h) { h.damageMul -= 0.3f; h.intervalBonus -= 0.3f; }
}

public class DemonicPact : BalanceItem
{
    public DemonicPact()
    {
        color = new Color(0.8f, 0.2f, 0.25f); pic = "demonic_pact"; title = "Demonic Pact";
        desc = "+50% damage. Lose 1 health per second.";
        drawback = "Lose 1 health per second.";
    }
    protected override void OnEquip(HeroController h) { h.damageMul += 0.5f; h.hpDrain += 1f; }
    protected override void OnUnequip(HeroController h) { h.damageMul -= 0.5f; h.hpDrain -= 1f; }
}

public class LuckySocks : BalanceItem
{
    public LuckySocks()
    {
        color = new Color(0.95f, 0.8f, 0.3f); pic = "lucky_socks"; title = "Lucky Socks";
        desc = "All enemy drops +10% (1 in 10 becomes 1 in 9).";
    }
    protected override void OnEquip(HeroController h) { h.dropBonus += 0.1f; }
    protected override void OnUnequip(HeroController h) { h.dropBonus -= 0.1f; }
}