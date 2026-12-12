// Rewards that come from the run's design data (CombatData): weapon functions and elements.
// RewardPool adds one entry for every learnable action and every element.

// Function tier: teaches a weapon you own a new action. The player can apply it or skip it.
public class FunctionReward : Reward
{
    readonly int weaponId, action;
    public int WeaponId { get { return weaponId; } }

    public FunctionReward(int weaponId, int action)
    {
        this.weaponId = weaponId;
        this.action = action;
        WeaponDef wd = CombatData.Weapons[weaponId];
        FunctionDef f = wd.actions[action];
        tier = Tier.Function;
        icon = wd.name;         // show the weapon this function is for
        title = wd.name + ": " + f.name;
        desc = f.desc + "\n" + CombatData.StatLine(f);
    }

    public override bool AskFirst => true;

    // only for a weapon you own, and not the action it already uses
    public override bool CanGive(HeroController hero)
    {
        int slot = Slot(hero);
        return slot >= 0 && hero.Weapons[slot].action != action;
    }

    public override void Give(HeroController hero)
    {
        int slot = Slot(hero);
        if (slot >= 0) hero.SetAction(slot, action);
    }

    int Slot(HeroController hero)
    {
        for (int i = 0; i < hero.Weapons.Count; i++)
            if (hero.Weapons[i].id == weaponId) return i;
        return -1;
    }
}

// Element tier: a new element, shared by all of your weapons
public class ElementReward : Reward
{
    readonly int element;

    public ElementReward(int element)
    {
        this.element = element;
        tier = Tier.Element;
        title = CombatData.ElementNames[element];
        desc = "Adds " + CombatData.ElementEffect[element];
    }

    public override bool CanGive(HeroController hero)
    {
        return hero.Weapons.Count > 0 && !hero.Weapons[0].elements.Contains(element);
    }

    public override void Give(HeroController hero)
    {
        hero.AddElement(hero.WeaponSlot, element);
    }
}

// Weapon tier: one of your class's weapons you don't have yet (boss reward)
public class WeaponReward : Reward
{
    readonly int weaponId;

    public WeaponReward(int weaponId)
    {
        this.weaponId = weaponId;
        WeaponDef wd = CombatData.Weapons[weaponId];
        tier = Tier.Weapon;
        icon = wd.name;
        title = wd.name;
        desc = wd.blurb;
    }

    public override bool CanGive(HeroController hero)
    {
        return System.Array.IndexOf(hero.Character.weapons, weaponId) >= 0 && !hero.HasWeapon(weaponId);
    }

    public override void Give(HeroController hero)
    {
        hero.AddWeapon(weaponId);
    }
}
