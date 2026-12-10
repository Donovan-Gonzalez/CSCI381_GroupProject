using System.Collections.Generic;
using UnityEngine;

// Arcane Barrage with an element (Tome). The orbs that gather around the hero show the element's icon; what happens
// when they are released depends on the element:
//   Fire / Ice : the orbs fly as fireballs / ice lances (HeroController)
//   Shock      : no orbs fly - a lightning storm bursts around the hero and zaps nearby enemies (ShockStorm)
//   Poison     : the first enemy the volley hits gets vines whipping out from under it, both ways (VineWhip)
//   Void       : orbs that hit don't vanish - they drift together to where the first one hit and burst there (VoidGather)
public static class BarrageFx
{
    public static string IconFor(Attr e)
    {
        switch (e)
        {
            case Attr.Fire: return "bicon_fire";
            case Attr.Frozen: return "bicon_ice";
            case Attr.Shock: return "bicon_shock";
            case Attr.Poison: return "bicon_poison";
            case Attr.Void: return "bicon_void";
        }
        return null;
    }

    // enemies in range, nearest first
    public static List<FoeController> Near(Vector2 p, float r)
    {
        List<FoeController> l = new List<FoeController>();
        foreach (FoeController f in FoeController.All)
            if (f != null && !f.IsDead && Vector2.Distance(p, f.transform.position) <= r + f.radius) l.Add(f);
        l.Sort((a, b) => Vector2.Distance(p, a.transform.position).CompareTo(Vector2.Distance(p, b.transform.position)));
        return l;
    }
}

// Shock: a dome of lightning bursts around the hero; one bolt per gathered orb lashes out at nearby enemies.
public class ShockStorm : MonoBehaviour
{
    Transform hero; int bolts; float dmg, range, t, nextT;
    const float FirstBolt = 0.3f, BoltGap = 0.14f;

    public static void Run(Transform hero, int bolts, float dmg, float range)
    {
        ShockStorm s = new GameObject("ShockStorm").AddComponent<ShockStorm>();
        s.hero = hero; s.bolts = bolts; s.dmg = dmg; s.range = range; s.nextT = FirstBolt;
        if (ExtraFx.Play("chargeup", hero.position, Vector2.one * 1.1f, 0f, 19, false, hero) == null)
            ExtraFx.Play("thunderclap", hero.position, Vector2.one * 2f, 0f, 19, false);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        if (hero == null || bolts <= 0) { Destroy(gameObject); return; }
        t += Time.deltaTime;
        if (t < nextT) return;
        nextT += BoltGap;
        bolts--;
        Vector2 c = (Vector2)hero.position + Vector2.up * 0.5f;
        List<FoeController> near = BarrageFx.Near(hero.position, range);
        if (near.Count == 0) return;
        FoeController f = near[Random.Range(0, Mathf.Min(near.Count, 4))];     // favours the closest few
        Vector2 p = f.transform.position;
        Zap.Spawn(c, p, ElementProcs.ShockColor);
        ExtraFx.Play("zaphitv", p, Vector2.one * 0.8f, 0f, 19, false);
        f.TickDamage(dmg, Attr.Shock, ElementProcs.ShockColor);
    }
}

// Poison: vines burst up under the enemy and whip out to both sides; whatever they lash is hurt and poisoned.
public class VineWhip : MonoBehaviour
{
    float dmg, t; bool struck;
    const float StrikeAt = 0.55f, Reach = 2.3f, Band = 0.75f, Life = 1.5f;

    public static void Spawn(Vector2 at, float dmg)
    {
        VineWhip v = new GameObject("VineWhip").AddComponent<VineWhip>();
        v.transform.position = at;
        v.dmg = dmg;
        ExtraFx.Play("vinewhip", at, new Vector2(1f, 1f), 0f, 14, false);
        ExtraFx.Play("vinewhip", at, new Vector2(-1f, 1f), 0f, 14, false);          // the mirrored one, lashing left
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        if (!struck && t >= StrikeAt)
        {
            struck = true;
            Vector2 c = transform.position;
            foreach (FoeController f in new List<FoeController>(FoeController.All))
            {
                if (f == null || f.IsDead) continue;
                Vector2 d = (Vector2)f.transform.position - c;
                if (Mathf.Abs(d.x) > Reach + f.radius || Mathf.Abs(d.y) > Band + f.radius) continue;
                f.TickDamage(dmg, Attr.Poison, CombatData.AttrColor(Attr.Poison));
                f.Poison(3f);
            }
        }
        if (t >= Life) Destroy(gameObject);
    }
}

// Void: one per volley. Orbs that hit fly together to the first hit point; once every orb of the volley is done,
// the gathered void bursts there (more orbs gathered = a bigger hit).
public class VoidGather : MonoBehaviour
{
    int pending, charges, moving;
    float perOrb, waitT, age;
    bool hasPoint, burst;
    Vector2 point;
    const float Radius = 1.7f, FlyTime = 0.3f, MaxWait = 1.5f;

    public static VoidGather Begin(int orbs, float perOrbDamage)
    {
        VoidGather g = new GameObject("VoidGather").AddComponent<VoidGather>();
        g.pending = orbs; g.perOrb = perOrbDamage;
        return g;
    }

    // an orb of this volley hit an enemy at p
    public void Hit(Vector2 p)
    {
        if (burst) return;
        if (!hasPoint) { hasPoint = true; point = p; transform.position = p; }
        charges++;
        moving++;
        Gatherer.Fly(p, point, FlyTime, this);
    }

    // an orb of this volley is gone (hit or missed)
    public void OrbDone() { pending--; }
    public void Arrived() { moving--; }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        if (burst) return;
        age += Time.deltaTime;
        if (age > 6f) { Destroy(gameObject); return; }                 // the room changed under it, or orbs were cleared
        if (!hasPoint) { if (pending <= 0) Destroy(gameObject); return; }
        waitT += Time.deltaTime;
        if ((pending > 0 || moving > 0) && waitT < MaxWait) return;
        burst = true;
        ExtraFx.Play("darkboom", point + Vector2.down * 0.55f, Vector2.one * (0.7f + 0.06f * charges), 0f, 21, false);
        RoomDirector.Shake(0.06f, 0.12f);
        foreach (FoeController f in BarrageFx.Near(point, Radius))
            f.TickDamage(perOrb * charges, Attr.Void, ElementProcs.VoidColor);
        Destroy(gameObject);
    }

    // a void orb drifting to the gathering point
    class Gatherer : MonoBehaviour
    {
        Vector2 from, to; float t, total; VoidGather owner;
        public static void Fly(Vector2 from, Vector2 to, float time, VoidGather owner)
        {
            SpriteRenderer sr = ExtraFx.Play("bicon_void", from, Vector2.one * 0.55f, 0f, 18, true);
            GameObject go = sr != null ? sr.gameObject
                                       : SpriteFactory.Make("VoidOrb", SpriteFactory.Circle, ElementProcs.VoidColor, Vector2.one * 0.3f, 18, null);
            go.transform.position = from;
            Gatherer g = go.AddComponent<Gatherer>();
            g.from = from; g.to = to; g.total = time; g.owner = owner;
        }
        void Update()
        {
            if (RoomDirector.State != GState.Playing) return;
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / total);
            transform.position = Vector2.Lerp(from, to, k * k);
            transform.Rotate(0f, 0f, 540f * Time.deltaTime);
            if (k < 1f) return;
            if (owner != null) owner.Arrived();
            Destroy(gameObject);
        }
    }
}
