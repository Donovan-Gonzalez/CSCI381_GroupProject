using System.Collections.Generic;
using UnityEngine;

// Vanguard weapon x element specials (Sword: Thrust / Swing / Sword Wave, Axe: Swing / Spin / Axe Throw) and the
// shared pieces they are built from: ground patches (fire line, frost, void rift), toxic clouds, tornadoes, storm
// clouds, lightning strikes, ice-spike lines and the frost nova. Damage numbers live in the constants at the top.
public static class KnightFx
{
    // ---------------- tuning ----------------
    public const float PatchGap = 0.45f;        // distance between the pieces of a ground line
    const float StrikeScale = 0.45f;

    // which element an attack carries (the last one added wins, like the attack color)
    public static bool Element(List<Attr> attrs, out Attr e)
    {
        e = Attr.Slash;
        if (attrs == null) return false;
        for (int i = attrs.Count - 1; i >= 0; i--)
        {
            Attr a = attrs[i];
            if (a == Attr.Fire || a == Attr.Frozen || a == Attr.Shock || a == Attr.Poison || a == Attr.Void) { e = a; return true; }
        }
        return false;
    }

    // some element versions are slower or harder-hitting: cooldown and damage multipliers per weapon action
    public static void Tune(string weapon, FunctionDef f, out float cdMul, out float dmgMul)
    {
        cdMul = 1f; dmgMul = 1f;
        Attr e;
        if (!Element(f.attrs, out e)) return;
        if (weapon == "Sword")
        {
            if (f.kind == FnKind.Thrust && e == Attr.Shock) { cdMul = 1.35f; dmgMul = 1.1f; }      // the long lightning thrust
            if (f.kind == FnKind.Arc && e == Attr.Void) { cdMul = 2f; dmgMul = 1.2f; }            // the black-hole cut
            if (f.kind == FnKind.Projectile && (e == Attr.Poison || e == Attr.Void)) cdMul = 1.2f;
        }
        if (weapon == "Axe" && f.kind == FnKind.Boomerang && e == Attr.Fire) cdMul = 1.4f;       // the axe doesn't come back
        if (weapon == "Bow" && f.kind == FnKind.Volley && e == Attr.Void) cdMul = 1.6f;          // the shadow explosion (0.85 -> 1.36 s)
    }

    // ---------------- shared pieces ----------------
    public static List<FoeController> Near(Vector2 p, float r, FoeController except = null)
    {
        List<FoeController> list = new List<FoeController>();
        foreach (FoeController f in FoeController.All)
            if (f != null && !f.IsDead && f != except && Vector2.Distance(p, f.transform.position) <= r + f.radius) list.Add(f);
        return list;
    }

    public static FoeController Nearest(Vector2 p, float r, FoeController except = null)
    {
        FoeController best = null; float bd = r;
        foreach (FoeController f in FoeController.All)
        {
            if (f == null || f.IsDead || f == except) continue;
            float d = Vector2.Distance(p, f.transform.position);
            if (d < bd) { bd = d; best = f; }
        }
        return best;
    }

    static readonly List<Attr> FireA = new List<Attr> { Attr.Fire };
    static readonly List<Attr> ShockA = new List<Attr> { Attr.Shock };

    // a bolt from the sky on a spot, then the current jumps to `chains` more enemies nearby
    public static void Strike(Vector2 at, float dmg, int chains, float stun = 0f)
    {
        if (ExtraFx.Play("strike", at, Vector2.one * StrikeScale, 0f, 19, false) == null)
            PixelFx.Dot(at, Vector2.zero, 0f, 0.2f, Color.white, new Color(1f, 0.95f, 0.45f, 0f), 0.8f, 0.1f);
        RoomDirector.Shake(0.05f, 0.1f);
        FoeController first = null;
        foreach (FoeController f in Near(at, 0.8f))
        {
            f.TickDamage(dmg, Attr.Shock, ElementProcs.ShockColor);
            if (stun > 0f) f.Stun(stun);
            if (first == null) first = f;
        }
        Chain(first != null ? (Vector2)first.transform.position : at, first, dmg * 0.6f, chains);
    }

    // lightning hops from `from` to the nearest enemies in turn
    public static void Chain(Vector2 from, FoeController skip, float dmg, int hops, float reach = 3f)
    {
        HashSet<FoeController> done = new HashSet<FoeController>();
        if (skip != null) done.Add(skip);
        Vector2 p = from;
        for (int i = 0; i < hops; i++)
        {
            FoeController best = null; float bd = reach;
            foreach (FoeController f in FoeController.All)
            {
                if (f == null || f.IsDead || done.Contains(f)) continue;
                float d = Vector2.Distance(p, f.transform.position);
                if (d < bd) { bd = d; best = f; }
            }
            if (best == null) return;
            Zap.Spawn(p, best.transform.position, ElementProcs.ShockColor);
            best.TickDamage(dmg, Attr.Shock, ElementProcs.ShockColor);
            done.Add(best);
            p = best.transform.position;
        }
    }

    // fiery explosion (axe kills)
    public static void Explode(Vector2 at, float radius, float dmg)
    {
        if (ExtraFx.Play("boom", at, Vector2.one * radius * 1.1f, 0f, 19, false) == null) PixelFx.Embers(at, 10, radius);
        RoomDirector.Shake(0.06f, 0.12f);
        foreach (FoeController f in Near(at, radius)) { f.TickDamage(dmg, Attr.Fire, CombatData.AttrColor(Attr.Fire)); f.Ignite(0.6f); }
    }

    // a ring of ice spikes bursting up around a spot
    public static void FrostNova(Vector2 at, float radius, float dmg)
    {
        for (int i = 0; i < 10; i++)
        {
            float a = i * Mathf.PI * 2f / 10f;
            ExtraFx.Play("icespk", at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * 0.8f, Vector2.one * 0.6f, 0f, 14, false);
        }
        PixelFx.Frost(at, 10, radius);
        RoomDirector.Shake(0.05f, 0.1f);
        foreach (FoeController f in Near(at, radius)) { f.TickDamage(dmg, Attr.Frozen, CombatData.AttrColor(Attr.Frozen)); f.Chill(1.5f); }
    }

    // a line of ice spikes bursting up one after another
    // a sweeping arc of ice spikes (two rows: on the blade's edge and beyond it) - the sword's icy Swing
    public static void IceSpikeArc(Vector2 center, float faceDeg, float arcDeg, float reach, float dmg, int sweep)
    {
        IceArc a = new GameObject("IceSpikeArc").AddComponent<IceArc>();
        a.center = center; a.face = faceDeg; a.arc = arcDeg; a.reach = reach; a.dmg = dmg; a.sweep = sweep >= 0 ? 1 : -1;
    }
    public const float TightGap = 0.28f;

    // flames licking up along a sword swing's arc (just the look - the swing itself does the hitting and burning)
    public static void FlameArc(Vector2 center, float faceDeg, float arcDeg, float reach, int sweep)
    {
        FlameArcFx a = new GameObject("FlameArc").AddComponent<FlameArcFx>();
        a.center = center; a.face = faceDeg; a.arc = arcDeg; a.reach = reach; a.sweep = sweep >= 0 ? 1 : -1;
    }      // fire wall / ice run of the Sword Wave: pieces close enough to read as one line

    public static void IceSpikeLine(Vector2 from, Vector2 to, float dmg)
    {
        IceLine l = new GameObject("IceSpikeLine").AddComponent<IceLine>();
        l.from = from; l.to = to; l.dmg = dmg;
    }

    // a ground line made of patches (fire line / frost / void rift / poison)
    public static void PatchLine(Vector2 from, Vector2 to, GroundPatch.Kind k, float life, float dps)
    {
        float len = Vector2.Distance(from, to);
        int n = Mathf.Max(1, Mathf.CeilToInt(len / PatchGap));
        for (int i = 0; i <= n; i++) GroundPatch.Spawn(Vector2.Lerp(from, to, i / (float)n), k, life, dps);
    }

    // the void line from a Black Hole thrust: everyone it touched is dragged onto it, toward its tip
    // a black line that closes in on its middle: enemies along it are dragged to the centre, then take a hit
    public static void VoidLine(Vector2 from, Vector2 to, float width, float dmg)
    {
        VoidSlash v = new GameObject("VoidLine").AddComponent<VoidSlash>();
        v.from = from; v.to = to; v.toMiddle = true; v.width = width; v.dmg = dmg;
    }

    // a thin pure-white streak that flashes out and shuts toward the tip in a blink (the shock thrust, before the bolt)
    public const float StreakLife = 0.15f;
    public static void Streak(Vector2 from, Vector2 to) { Streak(from, to, StreakLife); }

    // life: how long the streak shows (the bow's shock Piercing Shot uses a faster one)
    public static void Streak(Vector2 from, Vector2 to, float life)
    {
        VoidSlash v = new GameObject("Streak").AddComponent<VoidSlash>();
        v.from = from; v.to = to; v.core = Color.white; v.glowCol = new Color(1f, 1f, 1f, 0.3f);
        v.life = life; v.thick = 0.028f;
    }

    // run something a moment later (skipped if the room is gone by then)
    public static void After(float t, System.Action a)
    {
        Delay d = new GameObject("Delay").AddComponent<Delay>();
        d.t = t; d.a = a;
    }
}

// ---------------- ground patch: one piece of a fire line, frosted ground or a void rift ----------------
public class GroundPatch : MonoBehaviour
{
    public enum Kind { Fire, Frost, Rift }
    const float Radius = 0.42f, Tick = 0.25f, RiftPull = 2.2f;
    Kind kind; float life, dps, t, tickT, radius = Radius;
    SpriteRenderer art;

    // art = false: only the effect (the Sword Wave's void rift draws itself as one long tear - RiftLine)
    // size: smaller / bigger patch (the bow's thin fire line uses 0.6) - scales both the picture and the radius
    public static void Spawn(Vector2 pos, Kind k, float life, float dps, bool art = true, float size = 1f)
    {
        GroundPatch g = new GameObject("Patch_" + k).AddComponent<GroundPatch>();
        g.transform.position = pos;
        g.kind = k; g.life = life; g.dps = dps; g.radius = Radius * size;
        if (art) switch (k)
        {
            case Kind.Fire:
                g.art = ExtraFx.Play("burning", pos + Random.insideUnitCircle * 0.04f * size, Vector2.one * Random.Range(0.52f, 0.6f) * size, 0f, 6, true, g.transform);
                break;
            case Kind.Frost:
                ExtraFx.Play("icespk", pos + Random.insideUnitCircle * 0.06f, Vector2.one * Random.Range(0.62f, 0.75f), 0f, 6, false);
                break;
            case Kind.Rift:
                SpriteFactory.Make("Rift", SpriteFactory.Circle, new Color(0.05f, 0.02f, 0.1f, 0.75f), new Vector2(Radius * 2f, Radius * 1.2f), 2, g.transform);
                g.art = ExtraFx.Play("shadowflame", pos, Vector2.one * Random.Range(0.42f, 0.5f), 0f, 6, true, g.transform);
                break;
        }
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;
        if (t >= life) { Destroy(gameObject); return; }
        float fade = Mathf.Clamp01((life - t) / 0.3f);
        if (art != null) { Color c = art.color; c.a = fade; art.color = c; }
        Vector2 me = transform.position;
        bool tick = (tickT -= dt) <= 0f;
        if (tick) tickT = Tick;
        foreach (FoeController f in KnightFx.Near(me, radius))
        {
            switch (kind)
            {
                case Kind.Fire: if (tick) { f.TickDamage(dps * Tick, Attr.Fire, CombatData.AttrColor(Attr.Fire)); f.Ignite(0.4f); } break;
                case Kind.Frost: f.Chill(0.4f, true); break;
                case Kind.Rift:
                    f.Pull(me, RiftPull * dt);
                    if (tick) f.TickDamage(dps * Tick, Attr.Void, ElementProcs.VoidColor);
                    break;
            }
        }
    }
}

// ---------------- toxic cloud: a lingering green fog that poisons whoever is inside ----------------
public class ToxicCloud : MonoBehaviour
{
    float radius, life, dps, t, tickT, puffT;

    public static void Spawn(Vector2 pos, float radius, float life, float dps)
    {
        ToxicCloud c = new GameObject("ToxicCloud").AddComponent<ToxicCloud>();
        c.transform.position = pos; c.radius = radius; c.life = life; c.dps = dps;
        SpriteFactory.Make("Haze", SpriteFactory.Circle, new Color(0.45f, 0.85f, 0.25f, 0.18f), Vector2.one * radius * 2f, 3, c.transform);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;
        if (t >= life) { Destroy(gameObject); return; }
        Vector2 me = transform.position;
        if ((puffT -= dt) <= 0f)
        {
            puffT = 0.05f;
            PixelFx.Dot(me + Random.insideUnitCircle * radius * 0.9f, Random.insideUnitCircle * 0.25f + Vector2.up * 0.1f, 0f, Random.Range(0.6f, 1f),
                        new Color(0.55f, 0.9f, 0.3f, 0.45f), new Color(0.3f, 0.6f, 0.15f, 0f), Random.Range(0.25f, 0.45f), 0.5f);
        }
        if ((tickT -= dt) > 0f) return;
        tickT = 0.3f;
        foreach (FoeController f in KnightFx.Near(me, radius))
        {
            f.Poison(0.6f);
            f.TickDamage(dps * 0.3f, Attr.Poison, CombatData.AttrColor(Attr.Poison));
        }
    }
}

// ---------------- tornado: a slow funnel (fire or poison) that wanders into the nearest enemy ----------------
public class Tornado : MonoBehaviour
{
    const float Speed = 1.6f, Radius = 1.3f, Pull = 1.2f;
    bool poison; float life, dps, t, tickT;
    SpriteRenderer art;

    public static void Spawn(Vector2 pos, bool poison, float life, float dps)
    {
        Tornado tn = new GameObject(poison ? "PoisonTornado" : "FireTornado").AddComponent<Tornado>();
        tn.transform.position = pos; tn.poison = poison; tn.life = life; tn.dps = dps;
        tn.art = poison ? ExtraFx.Play("tornadog", pos, Vector2.one * 1.5f, 0f, 14, true, tn.transform)
                        : ExtraFx.Play("firetornado", pos, Vector2.one * 1.6f, 0f, 14, true, tn.transform);
        if (tn.art != null && poison) tn.art.color = new Color(0.6f, 1f, 0.4f);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;
        if (t >= life) { Destroy(gameObject); return; }
        if (art != null) { Color c = art.color; c.a = Mathf.Clamp01((life - t) / 0.3f) * Mathf.Clamp01(t / 0.2f); art.color = c; }
        Vector2 me = transform.position;
        FoeController target = KnightFx.Nearest(me, 8f);
        if (target != null) transform.position = Vector2.MoveTowards(me, target.transform.position, Speed * dt);
        bool tick = (tickT -= dt) <= 0f;
        if (tick) tickT = 0.3f;
        foreach (FoeController f in KnightFx.Near(me, Radius))
        {
            f.Pull(me, Pull * dt);
            if (!tick) continue;
            if (poison) { f.Poison(0.8f); f.TickDamage(dps * 0.3f, Attr.Poison, CombatData.AttrColor(Attr.Poison)); }
            else { f.Ignite(0.5f); f.TickDamage(dps * 0.3f, Attr.Fire, CombatData.AttrColor(Attr.Fire)); }
        }
        if (poison && Random.value < 0.3f)
            PixelFx.Dot(me + Random.insideUnitCircle * 0.4f, Random.insideUnitCircle * 1.5f, 0f, 0.4f, new Color(0.6f, 1f, 0.35f), new Color(0.3f, 0.6f, 0.1f, 0f), 0.1f, 0.04f);
    }
}

// ---------------- storm cloud: hangs over a spot and keeps zapping the nearest enemy ----------------
public class StormCloud : MonoBehaviour
{
    const float Height = 1.3f, Reach = 3f, Gap = 0.6f;
    float life, dmg, t, zapT;
    SpriteRenderer art, shadow;

    public static void Spawn(Vector2 pos, float life, float dmg) { Spawn(pos, life, dmg, 1f); }

    // the shock Bomber's cloud: drifts from where it spawned to `to` over `time`, striking every `gap` seconds
    Vector2 travelFrom, travelTo;
    float travelTime, gap = Gap;
    public StormCloud Travel(Vector2 to, float time, float strikeGap)
    {
        travelFrom = transform.position; travelTo = to; travelTime = Mathf.Max(0.1f, time); gap = strikeGap;
        return this;
    }

    // size: a bigger cloud (the bow's storm Arrow Rain uses 1.7) - the picture, its shadow and how high it hangs
    public static StormCloud Spawn(Vector2 pos, float life, float dmg, float size)
    {
        StormCloud s = new GameObject("StormCloud").AddComponent<StormCloud>();
        s.transform.position = pos; s.life = life; s.dmg = dmg; s.zapT = 0.3f; s.height = Height * Mathf.Max(1f, size * 0.8f);
        s.shadow = SpriteFactory.Make("Shadow", SpriteFactory.Circle, new Color(0f, 0f, 0f, 0.25f), new Vector2(1.3f, 0.5f) * size, 2, s.transform).GetComponent<SpriteRenderer>();
        s.art = ExtraFx.Play("stormcloud", pos + Vector2.up * s.height, Vector2.one * 0.9f * size, 0f, 22, true, s.transform);
        return s;
    }
    float height = Height;

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;
        if (t >= life) { Destroy(gameObject); return; }
        if (travelTime > 0f) transform.position = Vector2.Lerp(travelFrom, travelTo, Mathf.Clamp01(t / travelTime));
        float a = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((life - t) / 0.3f);
        if (art != null) art.color = new Color(1f, 1f, 1f, a);
        shadow.color = new Color(0f, 0f, 0f, 0.25f * a);
        if ((zapT -= dt) > 0f) return;
        zapT = gap;
        Vector2 me = transform.position;
        FoeController f = KnightFx.Nearest(me, Reach);
        if (f == null) return;
        Zap.Spawn(me + Vector2.up * (height - 0.2f), f.transform.position, ElementProcs.ShockColor);
        f.TickDamage(dmg, Attr.Shock, ElementProcs.ShockColor);
        if (art != null) art.color = new Color(1.3f, 1.3f, 1.5f, a);      // the cloud lights up from inside
    }
}

// ---------------- ice-spike line: spikes burst up from `from` to `to`, one after another ----------------
// The void Sword Wave's rift: one long tear in the ground along the wave's path, widest in the middle and pointed at
// both ends (lens-shaped). Pieces open as the wave passes, stay a while, then close up again.
public class RiftLine : MonoBehaviour
{
    class Seg { public SpriteRenderer sr; public float d, t, flip; }
    readonly List<Seg> segs = new List<Seg>();
    Vector2 origin, dir;
    float total, life, laid, age;
    bool stopped;
    const float TileLen = 0.78f, OpenT = 0.15f, CloseT = 0.3f;

    public static RiftLine Begin(Vector2 origin, Vector2 dir, float range, float life)
    {
        RiftLine r = new GameObject("RiftLine").AddComponent<RiftLine>();
        r.origin = origin; r.dir = dir.normalized; r.total = Mathf.Max(TileLen, range); r.life = life;
        return r;
    }

    // the wave has got to p: tear the ground open up to there
    public void Reach(Vector2 p)
    {
        if (stopped) return;
        float d = Vector2.Dot(p - origin, dir);
        while (laid + TileLen * 0.5f <= d)
        {
            Seg s = new Seg { d = laid + TileLen * 0.5f, flip = Random.value < 0.5f ? -1f : 1f };
            s.sr = ExtraFx.Play("rift", origin + dir * s.d, new Vector2(1f, 0f), Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, 3, true, transform);
            if (s.sr != null) segs.Add(s);
            laid += TileLen;
        }
    }

    // the wave is gone at p: the rift ends here (its far end tapers to a point there)
    public void Stop(Vector2 p)
    {
        Reach(p);
        stopped = true;
        total = Mathf.Max(TileLen, Mathf.Min(total, Vector2.Dot(p - origin, dir)));
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        age += dt;
        bool any = false;
        foreach (Seg s in segs)
        {
            if (s.sr == null) continue;
            s.t += dt;
            if (s.t >= life) { Destroy(s.sr.gameObject); s.sr = null; continue; }
            any = true;
            float env = Mathf.Pow(Mathf.Max(0.12f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(s.d / total))), 0.7f);
            float open = Mathf.Clamp01(s.t / OpenT) * Mathf.Clamp01((life - s.t) / CloseT);
            s.sr.transform.localScale = new Vector3(1f, env * open * s.flip, 1f);
        }
        if ((stopped && !any) || age > 12f) Destroy(gameObject);
    }
}

public class FlameArcFx : MonoBehaviour
{
    public Vector2 center; public float face, arc, reach; public int sweep;
    float t, done;
    const float SweepTime = 0.12f;

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / SweepTime);
        float step = 0.26f / reach * Mathf.Rad2Deg;              // a flame about every 0.26 units along the edge
        while (done <= arc * k)
        {
            float a = (face - sweep * arc * 0.5f + sweep * done) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float edge = 1f - Mathf.Abs(done / arc - 0.5f) * 1.2f;      // bigger in the middle of the sweep
            Vector2 p = center + d * reach * Random.Range(0.72f, 0.98f);
            FlameLick.Spawn(p, Random.Range(0.36f, 0.48f) * (0.7f + 0.4f * edge), Random.Range(0.3f, 0.45f));
            if (Random.value < 0.5f) FlameLick.Spawn(center + d * reach * Random.Range(0.45f, 0.7f), Random.Range(0.24f, 0.32f), Random.Range(0.25f, 0.35f));
            PixelFx.Embers(p, 2, 0.15f);
            done += step;
        }
        if (k >= 1f) Destroy(gameObject);
    }
}

// one short-lived tongue of flame: flares up, then shrinks and fades
public class FlameLick : MonoBehaviour
{
    SpriteRenderer sr; float life, t; Vector3 s0;
    public static void Spawn(Vector2 pos, float scale, float life)
    {
        SpriteRenderer sr = ExtraFx.Play(ExtraFx.Get("burningv") != null ? "burningv" : "burning", pos, Vector2.one * scale, 0f, 21, true);
        if (sr == null) return;
        FlameLick l = sr.gameObject.AddComponent<FlameLick>();
        l.sr = sr; l.life = life; l.s0 = sr.transform.localScale;
        sr.transform.localScale = l.s0 * 0.5f;
    }
    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        float k = t / life;
        if (k >= 1f) { Destroy(gameObject); return; }
        float grow = k < 0.2f ? Mathf.Lerp(0.5f, 1.1f, k / 0.2f) : Mathf.Lerp(1.1f, 0.6f, (k - 0.2f) / 0.8f);
        transform.localScale = s0 * grow;
        Color c = sr.color; c.a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f; sr.color = c;
    }
}

// The sword's icy Swing: ice-spike clusters burst up across the swing's fan, following the blade from the side the
// swing starts on to the side it ends on, in even rows along the arc, growing a little toward the end.
// A glob of venom flung by the poison axe's spin: it arcs through the air dripping, then splats into a small pool.
public class VenomSpit : MonoBehaviour
{
    Vector2 from, to; float poolR, poolLife, t, dripT;
    const float Flight = 0.38f, Lift = 0.7f;
    SpriteRenderer sr;

    public static void Throw(Vector2 from, Vector2 to, float poolRadius, float poolLife)
    {
        VenomSpit v = new GameObject("VenomSpit").AddComponent<VenomSpit>();
        v.from = from; v.to = to; v.poolR = poolRadius; v.poolLife = poolLife;
        ExtraFx.Sheet art = ExtraFx.Get("venomglob");
        if (art != null)
            v.sr = SpriteFactory.Make("Glob", art.frames[0], Color.white, Vector2.one * 0.75f, 18, v.transform).GetComponent<SpriteRenderer>();
        else
            v.sr = SpriteFactory.Make("Glob", SpriteFactory.Circle, ElementProcs.PoisonColor, Vector2.one * 0.18f, 18, v.transform).GetComponent<SpriteRenderer>();
        v.transform.position = from;
    }

    Vector2 At(float k) { return Vector2.Lerp(from, to, k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * Lift; }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;
        float k = Mathf.Clamp01(t / Flight);
        Vector2 p = At(k), ahead = At(Mathf.Min(1f, k + 0.05f)) - p;
        transform.position = p;
        if (ahead.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(ahead.y, ahead.x) * Mathf.Rad2Deg);
        if ((dripT -= dt) <= 0f)
        {
            dripT = 0.05f;
            PixelFx.Dot(p, new Vector2(0f, -0.5f), -2f, 0.3f, new Color(0.6f, 0.95f, 0.3f, 0.9f), new Color(0.3f, 0.65f, 0.1f, 0f), 0.07f, 0.03f);
        }
        if (k < 1f) return;
        for (int i = 0; i < 6; i++)
            PixelFx.Dot(to, Random.insideUnitCircle.normalized * Random.Range(0.8f, 1.6f), 0f, 0.3f,
                        new Color(0.7f, 1f, 0.4f), new Color(0.3f, 0.7f, 0.1f, 0f), 0.08f, 0.03f);
        PoisonPool.Spawn(to, poolR, poolLife);
        Destroy(gameObject);
    }
}

public class IceArc : MonoBehaviour
{
    public Vector2 center; public float face, arc, reach, dmg; public int sweep;
    float t, done;
    bool finished;
    readonly HashSet<FoeController> hit = new HashSet<FoeController>();
    const float SweepTime = 0.22f;

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / SweepTime);
        while (done <= arc * k)
        {
            float q = done / arc;                                        // 0 = where the swing starts, 1 = where it ends
            float a = (face - sweep * arc * 0.5f + sweep * done) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            // two even rows along the arc (so the fan reads round), a third row joining in over the last part;
            // the clusters grow a little as the sweep goes on
            for (int row = 0; row < 2; row++)
            {
                float sc = (0.45f + 0.4f * q) * Random.Range(0.9f, 1.08f);
                ExtraFx.Play("icespk", center + d * reach * ((row == 0 ? 0.7f : 0.97f) + Random.Range(-0.04f, 0.04f)), Vector2.one * sc, 0f, 14, false);
            }
            if (q > 0.55f)
            {
                float a2 = a + sweep * 0.08f;
                ExtraFx.Play("icespk", center + new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * reach * 0.83f, Vector2.one * (0.5f + 0.35f * q), 0f, 14, false);
            }
            done += 11f;
        }
        // enemies in the fan the sweep has passed (once each)
        foreach (FoeController f in KnightFx.Near(center, reach * 1.15f + 0.3f))
        {
            Vector2 to = (Vector2)f.transform.position - center;
            if (to.magnitude < reach * 0.35f - f.radius) continue;
            float ang = Mathf.DeltaAngle(face, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg);
            if (Mathf.Abs(ang) > arc * 0.5f || sweep * ang + arc * 0.5f > arc * k + 5f) continue;
            if (hit.Add(f)) { f.TickDamage(dmg, Attr.Frozen, CombatData.AttrColor(Attr.Frozen)); f.Chill(1.2f); }
        }
        if (k >= 1f && !finished)
        {
            finished = true;
            Destroy(gameObject);
        }
    }
}

public class IceLine : MonoBehaviour
{
    public Vector2 from, to;
    public float dmg;
    float done, t;
    readonly HashSet<FoeController> hit = new HashSet<FoeController>();
    const float Speed = 9f;

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        float len = Vector2.Distance(from, to);
        float reach = Mathf.Min(len, t * Speed);
        while (done <= reach)
        {
            Vector2 p = Vector2.Lerp(from, to, len > 0f ? done / len : 1f);
            ExtraFx.Play("icespk", p + Random.insideUnitCircle * 0.08f, Vector2.one * Random.Range(0.5f, 0.62f), 0f, 14, false);
            foreach (FoeController f in KnightFx.Near(p, 0.45f))
                if (hit.Add(f)) { f.TickDamage(dmg, Attr.Frozen, CombatData.AttrColor(Attr.Frozen)); f.Chill(1.2f); }
            done += KnightFx.PatchGap;
        }
        if (reach >= len) Destroy(gameObject);
    }
}

// ---------------- the black line left by a Black Hole thrust: it shuts from the hero end to the tip ----------------
public class Delay : MonoBehaviour
{
    public float t; public System.Action a;
    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        if ((t -= Time.deltaTime) > 0f) return;
        Destroy(gameObject);
        if (a != null) a();
    }
}

// A thin line that shuts toward its tip (default) or closes in on its middle (toMiddle: drags enemies on it to the centre)
public class VoidSlash : MonoBehaviour
{
    public Vector2 from, to;
    public bool toMiddle;
    public float width, dmg;
    public Color core = new Color(0.03f, 0.02f, 0.05f, 1f), glowCol = new Color(0.68f, 0.42f, 1f, 0.45f);
    public float life = 0.4f, thick = 0.06f;
    float t;
    SpriteRenderer coreR, glow;
    readonly List<FoeController> caught = new List<FoeController>();

    void Start()
    {
        Vector2 d = to - from;
        float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        if (toMiddle) thick *= 1.6f;
        glow = SpriteFactory.Make("Glow", SpriteFactory.Needle, glowCol, new Vector2(d.magnitude, thick * 3f), 19, transform).GetComponent<SpriteRenderer>();
        coreR = SpriteFactory.Make("Core", SpriteFactory.Needle, core, new Vector2(d.magnitude, thick), 20, transform).GetComponent<SpriteRenderer>();
        transform.rotation = Quaternion.Euler(0f, 0f, ang);
        if (toMiddle)
        {
            // whoever lies along the line is caught by it
            float len = d.magnitude; Vector2 dir = d / Mathf.Max(0.01f, len);
            foreach (FoeController f in KnightFx.Near((from + to) * 0.5f, len * 0.5f + 1f))
            {
                Vector2 rel = (Vector2)f.transform.position - from;
                float along = Vector2.Dot(rel, dir), side = Mathf.Abs(dir.x * rel.y - dir.y * rel.x);
                if (along < -f.radius || along > len + f.radius || side > width + f.radius) continue;
                caught.Add(f);
            }
        }
        Place(0f);
    }

    void Place(float k)
    {
        Vector2 a, b;
        if (toMiddle)
        {
            Vector2 mid = (from + to) * 0.5f;
            a = Vector2.Lerp(from, mid, k * k); b = Vector2.Lerp(to, mid, k * k);   // both ends close in on the middle
        }
        else { a = Vector2.Lerp(from, to, k * k); b = to; }                         // the near end slides toward the tip
        float len = Mathf.Max(0.02f, Vector2.Distance(a, b));
        transform.position = (a + b) * 0.5f;
        coreR.transform.localScale = new Vector3(len, thick, 1f);
        glow.transform.localScale = new Vector3(len + 0.06f, thick * 3f, 1f);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;
        float k = Mathf.Clamp01(t / life);
        Place(k);
        Vector2 end = toMiddle ? (from + to) * 0.5f : to;
        if (toMiddle)
        {
            // drag the caught ones to the middle while it closes
            float span = Vector2.Distance(from, to) * 0.5f;
            foreach (FoeController f in caught)
                if (f != null && !f.IsDead) f.Pull(end, span * 2.2f * dt / life + 0.02f);
        }
        if (k >= 1f)
        {
            PixelFx.Dot(end, Vector2.zero, 0f, 0.15f, Color.white, new Color(glowCol.r, glowCol.g, glowCol.b, 0f), toMiddle ? 0.45f : 0.25f, 0.03f);
            if (toMiddle)
            {
                ExtraFx.Play("darkboom", end, Vector2.one * 0.45f, 0f, 21, false);
                foreach (FoeController f in caught)
                    if (f != null && !f.IsDead) f.TickDamage(dmg, Attr.Void, ElementProcs.VoidColor);
            }
            Destroy(gameObject);
        }
    }
}
