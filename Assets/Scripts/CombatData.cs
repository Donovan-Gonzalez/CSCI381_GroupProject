using System.Collections.Generic;
using UnityEngine;

// ---------------------------------------------------------------------------
//  All the "design data" lives here so teammates can tune it in one place:
//  weapons, their actions, elements, and the characters.
//
//  Progression inside one stage (per weapon):
//    start        -> pick a primary weapon (it uses its default action)
//    room 1 clear -> pick an ACTION (keep the default, or switch to one of the two alternates).
//                    The action decides the weapon's attack style from then on.
//    room 2 clear -> pick an ELEMENT (Ignite or Chill)
//    room 3 clear -> get the other ELEMENT
//    boss clear   -> pick a SECONDARY weapon from the class's other weapons
//  In game: Left / Right = switch weapon, Up / Down = switch element (none / Ignite / Chill).
// ---------------------------------------------------------------------------

public enum Attr { Slash, Puncture, Fire, Frozen, Impact, Shock, Poison, Void }   // attack attributes (used to hit weaknesses). Impact = blunt (hammer, explosions)
public enum FnKind
{
    Arc, Thrust, Projectile, Volley, Boomerang, Rain,
    Deflect,    // melee swing that also knocks enemy shots back (Sorcerer Staff)
    Beam,       // channeled beam on one target, ramps up while it stays on it (Staff)
    Chant,      // magic circle under the target, bursts after a short delay (Tome)
    Barrage,    // orbs gather around the hero, then all fly at enemies at once (Tome)
    Link,       // chains the target to nearby enemies: they bleed over time and share damage (Tome)
    Shockwave,  // ring that spreads out from the hero, stuns what it passes (Hammer)
    RockSpike,  // spike under the target, stuns, leaves a pillar that blocks enemy shots (Hammer)
    Homerun,    // bouncing ball the hero keeps hitting back; combo builds damage (Hammer)
    Revolver,   // 6 quick shots then a reload; the 6th shot crits (Firearms)
    Bomb,       // thrown bomb, explodes after a short fuse (Firearms)
    Bomber,     // a row of explosions from the hero toward the target (Firearms)
    Drain,      // soul tether: damage over time, half of it becomes a shield (Soul Banner)
    Soldiers,   // summons ghost soldiers that chase enemies (Soul Banner)
    Curse       // curses an enemy: it takes more damage; the curse jumps on death (Soul Banner)
}
public enum ShotLook { Orb, Arrow, Knife, Crescent, Axe, Bone, Bullet }        // how a projectile looks
public enum HeroAbility { Dash, Surge, Blink, Roll }             // character abilities (Ember: Roll on the ability key, Rapid Fire = the old Surge on E)

// One attack ("action"): stats + attributes. Attacks fire automatically at the nearest enemy.
public class FunctionDef
{
    public string name;
    public string desc;
    public FnKind kind;
    public ShotLook look;
    public float damage;
    public float reach;       // melee reach (world units)
    public float arc;         // Arc: angle in degrees (360 = full circle)
    public float width;       // Thrust: half-width of the stab line
    public float speed;       // projectile speed
    public float range;       // ranged: how close an enemy must be before the hero auto-fires
    public float cooldown;
    public float radius;      // projectile hit radius
    public float aoe;         // Rain: circle radius
    public int pierce;        // extra enemies a projectile can pass through
    public int count = 1;     // Volley: number of projectiles
    public float spread;      // Volley: degrees between projectiles
    public float duration;    // Rain: how long the zone lasts (seconds)
    public float tick;        // Rain: seconds between damage ticks
    public float knockback;   // melee: push speed applied to enemies that are hit (0 = none; heavy weapons only)
    public float growth;      // Projectile: damage multiplier reached at full range (Arcane Orb: 2 = double far away); 0 = none
    public float delay;       // Chant: seconds between the circle appearing and the burst
    public int links;         // Link: how many nearby enemies get chained to the target
    public float dot;         // Link: damage per second each chained enemy takes while the chain lasts
    public float splash;      // Projectile: on hit, bursts for this fraction of the hit's damage on nearby enemies (Arcane Orb)
    public float splashRadius;
    public float stun;        // Shockwave / RockSpike: seconds the enemies hit are stunned
    public float crack;       // RockSpike: damage to enemies the crack runs past (they're also slowed)
    public float flight;      // Bomb: seconds the bomb is in the air
    public float falloff;     // piercing shots: damage multiplier after each enemy it goes through (0 = no change)
    public bool arcane;       // Sorcerer attacks: no attribute (never resisted, never a weakness), purple when no element
    public List<Attr> attrs = new List<Attr>();
    public int element = -1;  // -1 = no element, otherwise index into CombatData.ElementNames

    public bool IsMelee { get { return kind == FnKind.Arc || kind == FnKind.Thrust || kind == FnKind.Deflect || kind == FnKind.Shockwave; } }

    // the distance at which the hero starts attacking an enemy
    public float EngageRange { get { return IsMelee ? reach : range; } }

    public FunctionDef Clone()
    {
        FunctionDef f = (FunctionDef)MemberwiseClone();
        f.attrs = new List<Attr>(attrs);
        return f;
    }
}

public class WeaponDef
{
    public string name;
    public string blurb;            // shown on the weapon pick / reward screens
    public FunctionDef[] actions;   // [0] = default action, [1] and [2] = learnable alternates
}

public class CharacterDef
{
    public string name;
    public string blurb;
    public Color color;
    public int[] weapons;           // the class's weapons (index into CombatData.Weapons); pick 1 at the start
    public HeroAbility ability;
    public int ringSlots = 3;       // how many rings this class can wear at once
    public int balanceSlots = 3;    // how many balance items this class can hold
}

public static class CombatData
{
    public const int AttrCount = 8;     // number of values in Attr

    // ----- Elements (rewarded in rooms). Fire = burn, Frozen = slow, Shock = chain, Poison = toxic pool, Void = black hole -----
    // (Shock / Poison / Void effects live in ElementFx.cs)
    public static readonly string[] ElementNames = { "Ignite", "Chill", "Shock", "Venom", "Black Hole" };
    public static readonly Attr[] ElementAttrs = { Attr.Fire, Attr.Frozen, Attr.Shock, Attr.Poison, Attr.Void };
    static readonly string[] ElementPrefix = { "Flame", "Frost", "Storm", "Venom", "Void" };
    public static readonly string[] ElementEffect =
    {
        "FIRE: burns for 3s",
        "FROZEN: slows for 2.5s",
        "SHOCK: lightning jumps to the nearest other enemy (40% damage)",
        "POISON: leaves a toxic pool (2/s, slows 30%)",
        "VOID: opens a small black hole that pulls enemies together"
    };

    public const float BurnDps = 4f;
    public const float BurnTime = 3f;
    public const float SlowTime = 2.5f;

    // ----- helpers to build actions -----
    static FunctionDef ArcFn(string name, string desc, float dmg, float reach, float arc, float cd, params Attr[] a)
    {
        FunctionDef f = new FunctionDef { name = name, desc = desc, kind = FnKind.Arc, damage = dmg, reach = reach, arc = arc, cooldown = cd };
        f.attrs.AddRange(a);
        return f;
    }

    static FunctionDef ThrustFn(string name, string desc, float dmg, float reach, float halfWidth, float cd, params Attr[] a)
    {
        FunctionDef f = new FunctionDef { name = name, desc = desc, kind = FnKind.Thrust, damage = dmg, reach = reach, width = halfWidth, cooldown = cd };
        f.attrs.AddRange(a);
        return f;
    }

    // heavy hits push enemies back a little (feedback #10: only heavy attacks knock back)
    static FunctionDef Knock(FunctionDef f, float push)
    {
        f.knockback = push;
        return f;
    }

    // Bow default: goes through 3 enemies, -30% damage after each one
    static FunctionDef PiercingShot()
    {
        FunctionDef f = ShotFn("Piercing Shot", "An arrow that goes through up to 3 enemies - 30% weaker after each one",
                               ShotLook.Arrow, 12f, 14f, 8f, 0.12f, 3, 0.75f, Attr.Puncture);
        f.falloff = 0.7f;
        return f;
    }

    static FunctionDef ShotFn(string name, string desc, ShotLook look, float dmg, float speed, float range, float radius,
                              int pierce, float cd, params Attr[] a)
    {
        FunctionDef f = new FunctionDef
        {
            name = name,
            desc = desc,
            kind = FnKind.Projectile,
            look = look,
            damage = dmg,
            speed = speed,
            range = range,
            radius = radius,
            pierce = pierce,
            cooldown = cd
        };
        f.attrs.AddRange(a);
        return f;
    }

    // Weapon ids (index into Weapons)
    public const int Sword = 0, Axe = 1, Dagger = 2, Bow = 3, Staff = 4, Tome = 5, Hammer = 6, Firearms = 7, SoulBanner = 8;
    public static readonly Color SoulColor = new Color(0.55f, 1f, 0.85f);  // Soul Banner color when no element is on

    public static readonly Color Arcane = new Color(0.75f, 0.45f, 1f);   // Sorcerer color when no element is on

    public static readonly WeaponDef[] Weapons =
    {
        // ---------- Sword: fast, straight stab ----------
        new WeaponDef
        {
            name = "Sword",
            blurb = "Fast, straight THRUST that pierces a whole line.\nActions to learn: Swing (fan) / Sword Wave (ranged crescent)",
            actions = new[]
            {
                ThrustFn("Thrust", "Straight stab that pierces every enemy in a line", 12f, 2.3f, 0.35f, 0.38f, Attr.Puncture),
                ArcFn("Swing", "Fan-shaped slash in front of you", 11f, 1.8f, 120f, 0.42f, Attr.Slash),
                ShotFn("Sword Wave", "Crescent wave that flies through enemies", ShotLook.Crescent, 10f, 9f, 7.5f, 0.45f, 99, 0.7f, Attr.Slash)
            }
        },
        // ---------- Axe: slow, big area ----------
        new WeaponDef
        {
            name = "Axe",
            blurb = "Slow, heavy SWING that hits a wide fan.\nActions to learn: Spin (full circle) / Axe Throw (comes back)",
            actions = new[]
            {
                Knock(ArcFn("Swing", "Wide, heavy chop in front of you - knocks enemies back", 22f, 2.6f, 150f, 0.95f, Attr.Slash), 5f),
                Knock(ArcFn("Spin", "Spin attack that hits everything around you - knocks enemies back", 18f, 2.2f, 360f, 1.05f, Attr.Slash), 4f),
                new FunctionDef
                {
                    name = "Axe Throw", desc = "Thrown axe that flies out and returns to you", kind = FnKind.Boomerang,
                    look = ShotLook.Axe, damage = 16f, speed = 10f, range = 5.5f, radius = 0.35f, pierce = 99,
                    cooldown = 1.3f, attrs = new List<Attr> { Attr.Slash }
                }
            }
        },
        // ---------- Dagger: very fast, short range ----------
        new WeaponDef
        {
            name = "Dagger",
            blurb = "Very fast, short-range SWING (small fan).\nActions to learn: Stab (straight thrust) / Knife Throw (ranged)",
            actions = new[]
            {
                ArcFn("Swing", "Quick, short slash in front of you", 6.5f, 1.7f, 100f, 0.22f, Attr.Slash),
                ThrustFn("Stab", "Quick straight stab that pierces a short line", 8f, 2.0f, 0.25f, 0.22f, Attr.Puncture),
                ShotFn("Knife Throw", "Throws a fast knife at range", ShotLook.Knife, 7f, 15f, 8f, 0.12f, 0, 0.32f, Attr.Puncture)
            }
        },
        // ---------- Bow: medium speed, ranged ----------
        new WeaponDef
        {
            name = "Bow",
            blurb = "PIERCING SHOT: an arrow that goes through up to 3 enemies (weaker after each).\nActions to learn: Triple Shot (fan of 3) / Arrow Rain (area)",
            actions = new[]
            {
                PiercingShot(),
                new FunctionDef
                {
                    name = "Triple Shot", desc = "Three arrows in a fan - damage is spread out", kind = FnKind.Volley,
                    look = ShotLook.Arrow, damage = 6f, speed = 13f, range = 8f, radius = 0.12f, count = 3, spread = 14f,
                    cooldown = 0.85f, attrs = new List<Attr> { Attr.Puncture }
                },
                new FunctionDef
                {
                    name = "Arrow Rain", desc = "Arrows keep raining on a circle - damages everything inside over time", kind = FnKind.Rain,
                    damage = 3f, tick = 0.4f, duration = 2.4f, range = 8f, aoe = 1.9f, cooldown = 1.6f,
                    attrs = new List<Attr> { Attr.Puncture }
                }
            }
        },
        // ---------- Staff (Sorcerer): direct magic. No attribute: add an element to hit weaknesses ----------
        new WeaponDef
        {
            name = "Staff",
            blurb = "Slow ARCANE ORB that bursts on hit and hits harder the farther it flies.\nActions to learn: Deflect (melee, knocks shots back) / Beam (ramps up)",
            actions = new[]
            {
                new FunctionDef
                {
                    name = "Arcane Orb", desc = "Slow orb that bursts on hit (25% splash) - up to 2x damage at long range", kind = FnKind.Projectile,
                    look = ShotLook.Orb, damage = 10f, speed = 7f, range = 9f, radius = 0.25f, pierce = 0, cooldown = 0.8f,
                    growth = 2f, splash = 0.25f, splashRadius = 1.3f, arcane = true
                },
                new FunctionDef
                {
                    name = "Deflect", desc = "Melee swing. Auto-guards incoming shots (1.5s cooldown); every 3 blocks, the next one is sent back (1.5x)", kind = FnKind.Deflect,
                    damage = 11f, reach = 1.9f, arc = 160f, cooldown = 0.45f, arcane = true
                },
                new FunctionDef
                {
                    name = "Beam", desc = "Beam on one enemy - damage ramps 1x to 3x over 2s while it stays on it", kind = FnKind.Beam,
                    damage = 1f, tick = 0.1f, duration = 2f, range = 7f, cooldown = 0.1f, arcane = true
                }
            }
        },
        // ---------- Tome (Sorcerer): indirect magic - circles, orbs, links ----------
        new WeaponDef
        {
            name = "Tome",
            blurb = "CHANT: a magic circle under the enemy bursts after 0.6s (area damage).\nActions to learn: Arcane Barrage (6 homing orbs) / Soul Link (chain + switch weapons)",
            actions = new[]
            {
                new FunctionDef
                {
                    name = "Chant", desc = "Magic circle under the target bursts after 0.6s - hits everything inside", kind = FnKind.Chant,
                    damage = 22f, aoe = 1.4f, delay = 0.6f, range = 8f, cooldown = 1.2f, arcane = true
                },
                new FunctionDef
                {
                    name = "Arcane Barrage", desc = "An orb gathers every 0.5s; at 6 they all fly at nearby enemies", kind = FnKind.Barrage,
                    damage = 8f, count = 6, speed = 9f, radius = 0.18f, range = 8f, cooldown = 0.5f, arcane = true
                },
                new FunctionDef
                {
                    name = "Soul Link", desc = "Chains the target + 2 nearby enemies for 5s: they bleed 6/s and take 25% of each other's damage. Switch weapons and hit them!",
                    kind = FnKind.Link, damage = 5f, dot = 6f, duration = 5f, range = 8f, cooldown = 2.5f, links = 2, arcane = true
                }
            }
        },
        // ---------- Hammer (Vanguard): blunt control - stuns and pillars ----------
        new WeaponDef
        {
            name = "Hammer",
            blurb = "SHOCKWAVE: slam the ground, a ring spreads around you and stuns.\nActions to learn: Rock Spike (stun + pillar) / Homerun (bouncing ball combo)",
            actions = new[]
            {
                new FunctionDef
                {
                    name = "Shockwave", desc = "A ring spreads out around you (radius 2.8) and stuns everything it passes for 0.3s",
                    kind = FnKind.Shockwave, damage = 26f, reach = 2.8f, cooldown = 1.2f, stun = 0.3f,
                    attrs = new List<Attr> { Attr.Impact }
                },
                new FunctionDef
                {
                    name = "Rock Spike", desc = "A crack runs to the enemy (10 dmg + slow), then a pillar bursts up in front of it: stuns 0.5s and blocks shots for 3s (max 2)",
                    kind = FnKind.RockSpike, damage = 20f, crack = 10f, range = 6f, aoe = 0.8f, cooldown = 1.4f, stun = 0.5f, duration = 3f,
                    attrs = new List<Attr> { Attr.Impact }
                },
                new FunctionDef
                {
                    name = "Homerun", desc = "Bat a ball around the room - each catch is a base (SINGLE, DOUBLE, TRIPLE, HOME RUN), +20% damage each. Miss it and the combo resets. E: spend the bases to charge the hammer - the next catch is a special shot (15 per base). Enemies up close get a light bat swing",
                    kind = FnKind.Homerun, damage = 10f, speed = 9f, range = 8f, radius = 0.3f, cooldown = 1.5f, count = 6, duration = 5f,
                    attrs = new List<Attr> { Attr.Impact }
                }
            }
        },
        // ---------- Firearms (Ember): gunpowder ----------
        new WeaponDef
        {
            name = "Firearms",
            blurb = "REVOLVER: 6 quick shots, the 6th crits (x2), then a reload.\nActions to learn: Explode (bomb) / Bomber (a row of explosions)",
            actions = new[]
            {
                new FunctionDef
                {
                    name = "Revolver", desc = "6 quick shots (the 6th does x2), then a 1.2s reload + 0.3s to cock the hammer. Rapid Fire speeds up the reload too",
                    kind = FnKind.Revolver, look = ShotLook.Orb, damage = 6f, speed = 16f, range = 7f, radius = 0.09f,
                    count = 6, cooldown = 0.15f, duration = 1.2f, attrs = new List<Attr> { Attr.Puncture }
                },
                new FunctionDef
                {
                    name = "Explode", desc = "Throws a bomb where the enemy is going; it lands, then blows up (radius 1.5)",
                    kind = FnKind.Bomb, damage = 18f, range = 7f, aoe = 1.5f, flight = 0.6f, delay = 0.35f, cooldown = 1.2f,
                    attrs = new List<Attr> { Attr.Impact }
                },
                new FunctionDef
                {
                    name = "Bomber", desc = "Radio in a plane: its shadow passes, then 5 explosions in a row centered on the enemy",
                    kind = FnKind.Bomber, damage = 12f, range = 8.5f, aoe = 1.1f, delay = 0.5f, tick = 0.12f, spread = 1.2f, count = 5,
                    cooldown = 2.5f, attrs = new List<Attr> { Attr.Impact }
                }
            }
        },
        // ---------- Soul Banner (Sorcerer): souls - kills charge it ----------
        new WeaponDef
        {
            name = "Soul Banner",
            blurb = "Kills while holding it give SOULS (max 5, they circle you): each makes the banner stronger; E releases them (Soul Burst). Enemies that get too close are scared off. SOUL DRAIN: tether, 12/s, 40% becomes a shield.\nActions to learn: Spirit Soldiers / Curse",
            actions = new[]
            {
                new FunctionDef
                {
                    name = "Soul Drain", desc = "Tether drains 12/s (+8% per soul); 40% becomes a shield (max 20 +10 per soul). Fire: the shield burns attackers. Ice: 2s on one enemy freezes it",
                    kind = FnKind.Drain, damage = 12f, tick = 0.25f, range = 6f, cooldown = 0.25f, arcane = true
                },
                new FunctionDef
                {
                    name = "Spirit Soldiers", desc = "A ghost every 2s chases enemies (5 dmg / 0.5s, 5s). Max 3, +1 per 2 souls; +8% damage per soul. Fire: they explode. Ice: kills raise ice thralls",
                    kind = FnKind.Soldiers, damage = 5f, speed = 4.5f, range = 8f, cooldown = 2f, duration = 5f, count = 3, arcane = true
                },
                new FunctionDef
                {
                    name = "Curse", desc = "Curses an enemy for 4s (+0.6s per soul): 4 dmg/s and +25% damage taken; jumps when it dies. Fire: spreads a weak burn. Ice: roots 1s, +50%",
                    kind = FnKind.Curse, damage = 6f, dot = 4f, range = 7f, cooldown = 2.5f, duration = 4f, arcane = true
                }
            }
        }
    };

    // ----- Characters: each class has its own weapons; the player picks one as the primary -----
    // TODO (design): each class should get a 3rd weapon so the boss reward is a real choice of 2.
    public static readonly CharacterDef[] Roster =
    {
        new CharacterDef
        {
            name = "Vanguard",
            blurb = "Weapons: Sword / Axe / Hammer\nAbility: Dash (2 charges that refill).\nDash, then a melee hit = Dash Slash.",
            color = new Color(0.30f, 0.65f, 1f),
            weapons = new[] { Sword, Axe, Hammer },
            ability = HeroAbility.Dash
        },
        new CharacterDef
        {
            name = "Ember",
            blurb = "Weapons: Bow / Dagger / Firearms\nAbility: Roll (quick dodge, can't be hit).\nE: Rapid Fire (4s of much faster attacks).",
            color = new Color(1f, 0.55f, 0.20f),
            weapons = new[] { Bow, Dagger, Firearms },
            ability = HeroAbility.Roll
        },
        new CharacterDef
        {
            name = "Sorcerer",
            blurb = "Weapons: Staff / Tome / Soul Banner\nAbility: Blink (teleport a short way, 3s cooldown).\nMagic has no attribute: add elements to hit weaknesses.",
            color = Arcane,
            weapons = new[] { Staff, Tome, SoulBanner },
            ability = HeroAbility.Blink
        }
    };

    public static Color AttrColor(Attr a)
    {
        switch (a)
        {
            case Attr.Slash: return new Color(0.85f, 0.95f, 1f);
            case Attr.Puncture: return new Color(0.50f, 0.88f, 0.55f);
            case Attr.Fire: return new Color(1f, 0.60f, 0.24f);
            case Attr.Impact: return new Color(0.85f, 0.70f, 0.50f);
            case Attr.Shock: return new Color(1f, 0.95f, 0.45f);
            case Attr.Poison: return new Color(0.55f, 0.95f, 0.3f);
            case Attr.Void: return new Color(0.68f, 0.42f, 1f);
            default: return new Color(0.56f, 0.83f, 1f);
        }
    }

    public static string AttrHex(Attr a)
    {
        switch (a)
        {
            case Attr.Slash: return "d9f2ff";
            case Attr.Puncture: return "80e08c";
            case Attr.Fire: return "ff9a3d";
            case Attr.Impact: return "d9b380";
            case Attr.Shock: return "fff273";
            case Attr.Poison: return "8cf24d";
            case Attr.Void: return "ad6bff";
            default: return "8fd4ff";
        }
    }

    // Final attack = the weapon's chosen action, plus an element (-1 = none).
    public static FunctionDef Resolve(int weaponId, int action, int element)
    {
        FunctionDef f = Weapons[weaponId].actions[action].Clone();
        if (element >= 0)
        {
            f.element = element;
            f.name = ElementPrefix[element] + " " + f.name;
            Attr add = ElementAttrs[element];
            if (!f.attrs.Contains(add)) f.attrs.Add(add);
        }
        return f;
    }

    // "DMG 12 · RCH 2.3 · CD 0.38s" style summary used by the HUD and reward cards
    public static string StatLine(FunctionDef f)
    {
        string dmg = (f.kind == FnKind.Volley || f.kind == FnKind.Barrage) ? f.count + "x" + f.damage.ToString("0")
                   : f.kind == FnKind.Rain ? Mathf.RoundToInt(f.duration / f.tick) + "x" + f.damage.ToString("0")   // ticks x damage
                   : f.kind == FnKind.Beam ? (f.damage / f.tick).ToString("0") + "-" + (3f * f.damage / f.tick).ToString("0") + "/s"
                   : f.kind == FnKind.Link ? f.damage.ToString("0") + " + " + f.dot.ToString("0") + "/s"
                   : f.kind == FnKind.Revolver ? f.count + "x" + f.damage.ToString("0") + " (last x2)"
                   : f.kind == FnKind.Bomber ? f.count + "x" + f.damage.ToString("0")

                   : f.kind == FnKind.Drain ? f.damage.ToString("0") + "/s"

                   : f.kind == FnKind.Curse ? f.damage.ToString("0") + " + " + f.dot.ToString("0") + "/s"
                   : f.kind == FnKind.Homerun ? f.damage.ToString("0") + " +20%/base"
                   : f.damage.ToString("0");
        string second;
        if (f.kind == FnKind.Rain || f.kind == FnKind.Chant || f.kind == FnKind.Bomb || f.kind == FnKind.Bomber) second = "AOE " + f.aoe.ToString("0.#");
        else if (f.kind == FnKind.Shockwave) second = "RADIUS " + f.reach.ToString("0.#");
        else if (f.IsMelee) second = "RCH " + f.reach.ToString("0.#");
        else second = "RNG " + f.range.ToString("0.#");
        return "DMG " + dmg + " · " + second + " · CD " + f.cooldown.ToString("0.0#") + "s";
    }
}