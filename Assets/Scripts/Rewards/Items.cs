using System.Collections.Generic;
using UnityEngine;

// Single-use items (from Buff-tier chests). You hold one kind in the ITEM slot; more of the same kind stack.
// Use key: HeroController.UseItem (Q).
public abstract class Consumable : Reward
{
    public int amount = 1;      // how many one pickup gives
    public string pic;          // picture for the ITEM slot (Resources/Pixel/Extra/pic_<pic>.bytes); null = name only
    protected Consumable() { tier = Tier.Buff; }

    public override void Give(HeroController hero)
    {
        if (hero.Item == null || hero.Item.GetType() != GetType()) { hero.Item = this; hero.ItemCount = 0; }   // a new kind replaces the old one (inventory later)
        hero.ItemCount += amount;
    }

    public abstract void Use(HeroController hero);
}

// thrown at the nearest enemy (or ahead of you); the explosion carries the element you have selected
public class BombItem : Consumable
{
    const float Damage = 40f, Radius = 2.2f, Flight = 0.45f, Fuse = 0.6f, Range = 7f, NoTarget = 3f;

    public BombItem()
    {
        pic = "bomb"; title = "Bomb"; desc = "Throw it at the nearest enemy. It explodes with your selected element.";
        weight = 2;     // rings are weight 1 each
    }

    public override void Use(HeroController hero)
    {
        Vector2 from = hero.transform.position;
        Vector2 at = hero.Target != null ? (Vector2)hero.Target.transform.position : from + hero.Face * NoTarget;
        if ((at - from).magnitude > Range) at = from + (at - from).normalized * Range;

        List<Attr> attrs = new List<Attr> { Attr.Impact };      // Impact = a real explosion (Blast)
        Color col = new Color(1f, 0.6f, 0.2f);
        int e = hero.Equipped.ElementAt(hero.Equipped.elementSlot);
        if (e >= 0)
        {
            Attr a = CombatData.ElementAttrs[e];
            attrs.Add(a);
            col = CombatData.AttrColor(a);
        }
        BombThrow.Spawn(from + hero.Face * 0.4f, at, Flight, Fuse, Damage, Radius, attrs, col);
    }
}
