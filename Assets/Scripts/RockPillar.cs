using System.Collections.Generic;
using UnityEngine;

// The Hammer's Rock Spike leaves a pillar: a solid block that enemy shots and enemies can't pass.
// The hero's own shots fly through it (see BoltProjectile). At most MaxPillars at once; the oldest crumbles.
// With an element it changes:  Ice = an ice spike.  Fire = a burning rock in a ring of fire that sets enemies
// close to it alight.  Shock = a tesla coil that zaps the nearest enemy (within 3.5) every second.
// Poison = a rock standing in a toxic pool (1.8).  Black Hole = no rock: a black hole that drags enemies in.
public class RockPillar : MonoBehaviour
{
    public const int MaxPillars = 2;
    static readonly List<RockPillar> all = new List<RockPillar>();

    float life, t;
    SpriteRenderer sr;
    Color color = new Color(0.62f, 0.52f, 0.40f);
    Vector3 fullScale = new Vector3(0.9f, 0.9f, 1f);
    bool pixel, ice, fire, shock, poison, voidHole;
    float auraT;
    const float FireAura = 1.4f, ZapRange = 3.5f, ZapDamage = 6f, PoolRadius = 1.8f, HoleRadius = 2.5f;
    static readonly List<Attr> FireOnly = new List<Attr> { Attr.Fire };
    static readonly List<Attr> ShockOnly = new List<Attr> { Attr.Shock };
    SpriteRenderer burnArt;
    readonly List<SpriteRenderer> cracks = new List<SpriteRenderer>();   // Fire: glowing cracks on the rock
    SpriteRenderer flame;                                               // Fire: a flame burning on top
    BlackHole hole;                                                     // Black Hole: goes away with the pillar
    float emberT;
    const float TallStretch = 1.25f;     // the rock is drawn a bit taller than it is wide, so it reads as a pillar

    public static void Spawn(Vector2 pos, float life, List<Attr> attrs = null)
    {
        while (all.Count >= MaxPillars)
        {
            RockPillar old = all[0];
            all.RemoveAt(0);
            if (old != null) { old.Crumble(); Destroy(old.gameObject); }
        }

        GameObject go = new GameObject("RockPillar");
        go.transform.position = pos;
        RockPillar p = go.AddComponent<RockPillar>();
        p.life = life;
        CircleCollider2D col = go.AddComponent<CircleCollider2D>();   // static collider (no rigidbody)
        col.radius = 0.45f;
        p.sr = SpriteFactory.Make("Rock", SpriteFactory.Square, p.color, new Vector2(0.9f, 0.9f), 9, go.transform).GetComponent<SpriteRenderer>();
        p.sr.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        // pixel art: a stone pillar (an ice spike with Chill) that bursts up in a spray of rock
        p.ice = attrs != null && attrs.Contains(Attr.Frozen);
        p.fire = !p.ice && attrs != null && attrs.Contains(Attr.Fire);
        p.shock = attrs != null && attrs.Contains(Attr.Shock);
        p.poison = attrs != null && attrs.Contains(Attr.Poison);
        p.voidHole = attrs != null && attrs.Contains(Attr.Void);
        Sprite[] art = PixelFx.Frames(p.ice ? Fx.IceSpike : Fx.RockPillar);
        if (art != null)
        {
            p.pixel = true;
            p.sr.sprite = art[0];                              // always the tall rock (the short one looked like a boulder)
            p.sr.transform.localRotation = Quaternion.identity;
            p.color = p.fire ? new Color(0.85f, 0.55f, 0.45f) : Color.white;    // Fire: scorched, reddish rock
            p.fullScale = p.ice ? Vector3.one * 1.5f : new Vector3(0.7f, 0.7f * TallStretch, 1f);
            if (p.fire) p.AddFireLook();
            if (p.poison) p.color = new Color(0.72f, 0.85f, 0.6f);          // mossy, poisoned stone
            if (!p.voidHole) PixelFx.RockBurst(pos, 8, 0.8f, p.ice);
        }
        if (p.shock)            // the rock is replaced by a tesla coil
        {
            ExtraFx.Sheet coil = ExtraFx.Get("tesla");
            if (coil != null)
            {
                p.sr.sprite = coil.frames[0];
                p.sr.transform.localRotation = Quaternion.identity;
                p.color = Color.white;
                p.fullScale = Vector3.one * 1.7f;
                p.pixel = true;
            }
        }
        if (p.poison) PoisonPool.Spawn(pos, PoolRadius, life);           // stands in a toxic pool for its whole life
        if (p.voidHole)                                                  // no rock at all: a black hole that holds enemies
        {
            Destroy(col);
            p.sr.enabled = false;
            p.pixel = false;                                             // no rubble when it ends
            p.hole = BlackHole.Spawn(pos, HoleRadius, life, 2.5f);
        }
        all.Add(p);
    }

    void OnDestroy()
    {
        all.Remove(this);
        if (hole != null) Destroy(hole.gameObject);     // a replaced pillar takes its black hole with it
    }

    // world-space height of the top of the rock picture (pivot is near its base)
    float TopY(float grow)
    {
        Sprite s = sr.sprite;
        float h = s != null ? s.rect.height / 16f : 0.9f;
        return h * (1f - 0.18f) * fullScale.y * (0.4f + 0.6f * grow);
    }

    // Fire pillar: three glowing cracks down the rock and a small flame on top
    void AddFireLook()
    {
        Sprite[] crackArt = PixelFx.Frames(Fx.Crack);
        float[] ys = { 0.35f, 0.8f, 1.2f };
        float[] xs = { -0.12f, 0.14f, -0.05f };
        for (int i = 0; i < 3; i++)
        {
            GameObject c = SpriteFactory.Make("FireCrack", crackArt != null ? crackArt[i % crackArt.Length] : SpriteFactory.Square,
                                              new Color(1f, 0.55f, 0.15f, 0f), crackArt != null ? Vector2.one * 0.75f : new Vector2(0.5f, 0.06f), 10, transform);
            c.transform.localPosition = new Vector3(xs[i], ys[i], 0f);
            c.transform.localRotation = Quaternion.Euler(0f, 0f, 70f + i * 25f);
            cracks.Add(c.GetComponent<SpriteRenderer>());
        }
        flame = SpriteFactory.Make("Flame", SpriteFactory.Circle, Color.white, Vector2.one * 0.4f, 11, transform).GetComponent<SpriteRenderer>();
        if (!PixelFx.Dress(flame, Fx.FireSmall, 0.6f, 10f)) flame.color = new Color(1f, 0.5f, 0.15f, 0.8f);
        // the whole rock is wrapped in flames and stands in a ring of fire
        burnArt = ExtraFx.Play("burning", transform.position, Vector2.one * 1.7f, 0f, 11, true, transform);
        ExtraFx.Play("firering", transform.position, Vector2.one * FireAura * 2f / 1.3f, 0f, 4, true, transform);
    }

    // the boss doesn't get stopped by pillars: it smashes any it walks into (they still block its shots until then)
    public static void SmashNear(Vector2 pos, float radius)
    {
        for (int i = all.Count - 1; i >= 0; i--)
        {
            RockPillar p = all[i];
            if (p == null) continue;
            if (Vector2.Distance(pos, p.transform.position) > radius + 0.45f + 0.15f) continue;
            all.RemoveAt(i);
            p.Crumble();
            HudView.Float(p.transform.position + Vector3.up * 0.6f, "SMASH!", new Color(0.85f, 0.7f, 0.5f));
            Destroy(p.gameObject);
        }
    }

    // what the element does while the pillar stands
    void Aura(float dt, float alpha)
    {
        if (burnArt != null) { Color bc = burnArt.color; bc.a = alpha; burnArt.color = bc; }
        auraT -= dt;
        if (auraT > 0f || t < 0.15f) return;
        Vector2 me = transform.position;
        if (fire)
        {
            auraT = 1f;
            foreach (FoeController f in new List<FoeController>(FoeController.All))
                if (f != null && !f.IsDead && Vector2.Distance(me, f.transform.position) - f.radius <= FireAura) f.Damage(2f, FireOnly);
        }
        else if (shock)
        {
            auraT = 1f;
            FoeController f = ElementProcs.Nearest(me, ZapRange, null);
            if (f == null) { auraT = 0.2f; return; }
            Zap.Spawn(me + Vector2.up * 1.5f, f.transform.position, ElementProcs.ShockColor);     // from the top of the coil
            f.Damage(ZapDamage, ShockOnly);
        }
    }

    // it falls apart into rubble
    void Crumble()
    {
        if (pixel) PixelFx.RockBurst(transform.position, 6, 0.5f, ice);
        if (hole != null) { hole.End(); hole = null; }
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        // pops up quickly, crumbles (fades) in the last 0.4s
        float grow = Mathf.Clamp01(t / 0.12f);
        sr.transform.localScale = fullScale * (0.4f + 0.6f * grow);
        float a = Mathf.Clamp01((life - t) / 0.4f);
        sr.color = new Color(color.r, color.g, color.b, a);

        Aura(Time.deltaTime, a);
        if (fire)
        {
            // the cracks glow and pulse once the pillar is up; the flame sits on top; embers drift off
            float glow = grow >= 1f ? 0.65f + 0.35f * Mathf.Sin(Time.time * 9f) : 0f;
            for (int i = 0; i < cracks.Count; i++)
            {
                Color cc = cracks[i].color;
                cc.a = glow * a * (0.8f + 0.2f * Mathf.Sin(Time.time * 13f + i));
                cracks[i].color = cc;
            }
            float top = TopY(grow);
            if (flame != null)
            {
                flame.transform.localPosition = new Vector3(0f, top - 0.1f, 0f);
                Color fc = flame.color; fc.a = a; flame.color = fc;
            }
            emberT -= Time.deltaTime;
            if (emberT <= 0f && grow >= 1f)
            {
                emberT = 0.25f;
                PixelFx.Embers((Vector2)transform.position + Vector2.up * top, 2, 0.4f);
            }
        }
        if (t >= life) { Crumble(); Destroy(gameObject); }
    }
}