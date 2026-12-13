// Rewards that come from the run's design data (CombatData): weapon functions and elements.
// RewardPool adds one entry for every learnable action and every element.

// Function tier: teaches a weapon you own a new action. The player can apply it or skip it.
public class FunctionReward : Reward
{
    readonly int weaponId, action;
    public string pic;      // own picture on the reward screen (null = the weapon's icon)
    public int WeaponId { get { return weaponId; } }

    // a function's own picture: Firearms Explode = bomb, Bomber = the radio he holds (null = use the weapon icon)
    public static string FnPic(string weaponName, string fnName)
    {
        if (weaponName == "Firearms" && fnName == "Explode") return "bomb";
        if (weaponName == "Firearms" && fnName == "Bomber") return "radio";
        return null;
    }

    // the action the weapon uses right now (what Skip keeps), or null if you don't own it
    public FunctionDef CurrentAction(HeroController hero)
    {
        int slot = Slot(hero);
        return slot >= 0 ? hero.Weapons[slot].Resolve() : null;
    }

    public FunctionReward(int weaponId, int action)
    {
        this.weaponId = weaponId;
        this.action = action;
        WeaponDef wd = CombatData.Weapons[weaponId];
        FunctionDef f = wd.actions[action];
        tier = Tier.Function;
        icon = wd.name;         // show the weapon this function is for
        pic = FnPic(wd.name, f.name);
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
    public string pic;      // Resources/Pixel/Extra/pic_<pic>.bytes, same order as CombatData.ElementNames
    static readonly string[] ElementPics = { "el_ignite", "el_chill", "el_shock", "el_venom", "el_blackhole" };

    public ElementReward(int element)
    {
        this.element = element;
        tier = Tier.Element;
        pic = ElementPics[element];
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