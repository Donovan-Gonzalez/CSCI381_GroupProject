using System.Collections.Generic;
using UnityEngine;

// Something you wear in a limited set of slots (rings, balance items). Getting one with every slot full asks
// Accept / Refuse, then you pick a worn one to take off (RoomDirector.SlotPick).
public abstract class Wearable : Reward
{
    public Color color = Color.white;      // the icon / bar color on the HUD
    public string pic;                     // picture for the HUD icon (Resources/Pixel/Extra/pic_<pic>.bytes); null = colored circle + initial
    // the letter on the icon: first letter of the last word ("Ring of Vitality" -> V)
    public string Initial { get { return title.Substring(title.LastIndexOf(' ') + 1, 1); } }

    public override bool AskFirst => true;

    public abstract List<Wearable> Worn(HeroController hero);   // the hero's list this kind goes in
    public abstract int SlotCount(HeroController hero);         // how many the hero can wear (per class, CombatData)
    public bool SlotsFull(HeroController hero) { return Worn(hero).Count >= SlotCount(hero); }

    // puts it on (RoomDirector only calls this when there is a free slot)
    public override void Give(HeroController hero)
    {
        Worn(hero).Add(this);
        OnEquip(hero);
    }

    // swaps the worn one in this slot for this one, keeping the slot order
    public void Replace(HeroController hero, int slot)
    {
        List<Wearable> list = Worn(hero);
        Wearable old = list[slot];
        list[slot] = this;
        old.OnUnequip(hero);
        OnEquip(hero);
    }

    protected abstract void OnEquip(HeroController hero);
    protected abstract void OnUnequip(HeroController hero);
}
