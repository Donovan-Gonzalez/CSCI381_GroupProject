using System.Collections.Generic;
using UnityEngine;

// A delayed burst on the ground: a circle shows where it will hit, then after `delay` seconds
// every enemy inside takes damage once. Used by the Tome's Chant (and later by bombs / rock spikes).
public class Blast : MonoBehaviour
{
    float radius;
    float delay;
    float damage;
    float t;
    List<Attr> attrs;
    Color color;
    SpriteRenderer rim;
    bool pixelRim, explosive;     // explosive = bombs (Impact): a real explosion; otherwise Chant (magic circle)
    SpriteRenderer fill;

    // Chant with Black Hole: a black dot opens, a purple void swirl gathers around it while the chant runs,
    // and when it bursts the swirl folds flat into a black line that slides shut toward the middle.
    bool voidChant;
    // Chant (other elements): a round magic circle in the element's color, with that element's particles
    SpriteRenderer magic;
    Attr elem;
    bool hasElem;
    float partT;
    SpriteRenderer orb, core, barGlow;
    float collapseT = -1f;
    static readonly Color VoidBlack = new Color(0.024f, 0.016f, 0.043f);
    const float CoreFrac = 0.21f;                       // the black centre of the swirl art, as a share of its width
    // Black Hole Chant lingers like a singularity: it opens slowly, then hurts and pulls everything inside for a while
    const float OpenDot = 0.25f, OpenTime = 0.9f, Active = 2.5f, TickGap = 0.25f, TickShare = 0.3f, HolePull = 1.3f;
    const float Stretch = 0.5f, Shut = 0.6f, LineH = 0.045f;
    float tickT;

    // element finishers: Fire = a meteor lands on the circle, Ice = hail falls into it, Shock = a giant lightning bolt
    const float MeteorImpact = 10f / 15f, StrikeImpact = 0.29f, HailFall = 0.22f;
    bool finisherOut, volleyOut;
    float hailT;

    // Firearms x element (EmberFx): Ember blasts leave no generic pool / black hole; some also stun or freeze what they hit
    public bool noPlace;
    public float stun;      // shock grenade: stuns everything it hits this long
    public float freeze;    // freeze grenade: freezes everything it hits this long

    public static Blast Spawn(Vector2 pos, float radius, float delay, float damage, List<Attr> attrs, Color color)
    {
        GameObject go = new GameObject("Blast");
        go.transform.position = pos;

        Blast b = go.AddComponent<Blast>();
        b.radius = radius;
        b.delay = Mathf.Max(0.05f, delay);
        b.damage = damage;
        b.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
        b.color = color;

        // outer ring = where it will hit; inner fill grows until it reaches the ring, then it bursts
        b.rim = SpriteFactory.Make("Rim", SpriteFactory.Circle, new Color(color.r, color.g, color.b, 0.35f),
                                   Vector2.one * (radius * 2f + 0.12f), 2, go.transform).GetComponent<SpriteRenderer>();
        b.pixelRim = PixelFx.Dress(b.rim, Fx.RuneCircle, radius * 2f + 0.3f, 0);     // a pixel rune circle (Chant, bombs)
        b.fill = SpriteFactory.Make("Fill", SpriteFactory.Circle, new Color(color.r, color.g, color.b, 0.25f),
                                    Vector2.one * 0.1f, 3, go.transform).GetComponent<SpriteRenderer>();
        b.explosive = b.attrs.Contains(Attr.Impact);
        if (!b.explosive)      // Chant: an animated magic circle instead of the rune ring
        {
            for (int i = b.attrs.Count - 1; i >= 0 && !b.hasElem; i--)
            {
                Attr a = b.attrs[i];
                if (a == Attr.Fire || a == Attr.Frozen || a == Attr.Shock || a == Attr.Poison) { b.elem = a; b.hasElem = true; }
            }
            SpriteRenderer c = null;
            if (b.attrs.Contains(Attr.Void) && ExtraFx.Get("voidorb") != null) { }
            else if ((b.magic = ExtraFx.Play("circle2", pos, Vector2.one * radius * 2f, 0f, 3, true, go.transform)) != null)
            {
                b.magic.color = new Color(color.r, color.g, color.b, 0f);
                b.rim.enabled = false;
                b.pixelRim = false;
                b.fill.sortingOrder = 2;                  // the filling glow sits under the circle
            }
            else c = ExtraFx.Play("circle", pos, Vector2.one * radius * 2f / 0.78f, 0f, 3, true, go.transform);
            if (c != null) { b.rim.enabled = false; b.pixelRim = false; }
            if (b.attrs.Contains(Attr.Void) && ExtraFx.Get("voidorb") != null)
            {
                b.voidChant = true;
                b.rim.enabled = false;
                b.pixelRim = false;
                b.fill.enabled = false;
                b.core = SpriteFactory.Make("VoidCore", SpriteFactory.Circle, VoidBlack, Vector2.zero, 3, go.transform).GetComponent<SpriteRenderer>();
                b.orb = ExtraFx.Play("voidorb", pos, Vector2.zero, 0f, 4, true, go.transform);
                b.orb.color = new Color(1f, 1f, 1f, 0f);
            }
        }
        return b;
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        if (voidChant) { VoidUpdate(); return; }

        float p = Mathf.Clamp01(t / delay);
        fill.transform.localScale = Vector3.one * Mathf.Max(0.1f, radius * 2f * p);
        fill.color = new Color(color.r, color.g, color.b, 0.2f + 0.35f * p);
        if (pixelRim)
        {
            rim.transform.Rotate(0f, 0f, -90f * Time.deltaTime);
            rim.color = new Color(color.r, color.g, color.b, 0.75f + 0.25f * Mathf.Sin(t * 25f) * p);
        }
        else rim.color = new Color(color.r, color.g, color.b, 0.35f + 0.3f * Mathf.Sin(t * 25f) * p);
        if (magic != null) { MagicUpdate(p); Finisher(); }

        if (t < delay) return;

        GameSfx.Play(SoundCue.Blast);
        Vector2 pos = transform.position;
        HitAll(pos);
        if (magic != null && hasElem && FinisherBurst(pos)) { Destroy(gameObject); return; }
        if (explosive && ExtraFx.Play("boom", pos, Vector2.one * radius * 1.6f, 0f, 18, false) != null)
        {
            // a real explosion; the element still shows (flames / frost / sparks)
            if (attrs.Contains(Attr.Fire)) PixelFx.Embers(pos, 8, radius);
            else if (attrs.Contains(Attr.Frozen)) PixelFx.Frost(pos, 8, radius);
            RoomDirector.Shake(0.06f, 0.12f);
        }
        else if (!PixelFx.Burst(attrs, pos, radius, color))
            FadeSprite.Spawn(pos, Vector2.one * radius * 2.3f, new Color(color.r, color.g, color.b, 0.7f), 0.3f, true);
        Destroy(gameObject);
    }

    void HitAll(Vector2 pos)
    {
        foreach (FoeController foe in new List<FoeController>(FoeController.All))
        {
            if (foe == null || foe.IsDead) continue;
            if (Vector2.Distance(pos, foe.transform.position) > radius + foe.radius) continue;
            bool placeWas = ElementProcs.NoPlace;
            ElementProcs.NoPlace = placeWas || noPlace;
            foe.Damage(damage, attrs);
            ElementProcs.NoPlace = placeWas;
            if (foe.IsDead) continue;
            if (stun > 0f) foe.Stun(stun);
            if (freeze > 0f) foe.Stun(freeze, true);
        }
    }

    // the element's big moment, timed so it lands exactly when the circle bursts
    void Finisher()
    {
        Vector2 pos = transform.position;
        if (!hasElem) return;
        if (elem == Attr.Fire && !finisherOut && t >= delay - MeteorImpact)
        {
            // the meteor clip streaks down at an angle and explodes on its 10th frame
            finisherOut = true;
            bool flip = Random.value < 0.5f;
            SpriteRenderer m = ExtraFx.Play("meteor", pos, new Vector2(flip ? -radius * 2f : radius * 2f, radius * 2f), 0f, 17, false);
            if (m != null) m.GetComponent<FxLoop>().At(Mathf.Max(0f, MeteorImpact - delay));
        }
        else if (elem == Attr.Shock && !finisherOut && t >= delay - StrikeImpact)
        {
            finisherOut = true;
            ExtraFx.Play("strike", pos, new Vector2(1.5f, 2.3f), 0f, 19, false);       // a huge bolt from the sky
        }
        else if (elem == Attr.Frozen)
        {
            // hail keeps falling into the circle while it charges, then a heavy volley lands with the burst
            hailT -= Time.deltaTime;
            if (hailT <= 0f && t < delay - HailFall)
            {
                hailT = Mathf.Lerp(0.09f, 0.04f, t / delay);
                Hail.Spawn(pos + Random.insideUnitCircle * radius * 0.85f, HailFall, Random.Range(0.4f, 0.6f));
            }
            if (!volleyOut && t >= delay - HailFall)
            {
                volleyOut = true;
                for (int i = 0; i < 8; i++)
                    Hail.Spawn(pos + Random.insideUnitCircle * radius * 0.8f, HailFall, Random.Range(0.65f, 0.85f));
            }
        }
    }

    // what the burst looks like with an element (true = handled)
    bool FinisherBurst(Vector2 pos)
    {
        switch (elem)
        {
            case Attr.Fire:
                if (ExtraFx.Get("meteor") == null) return false;
                PixelFx.Embers(pos, 10, radius);
                RoomDirector.Shake(0.1f, 0.18f);
                return true;
            case Attr.Shock:
                if (ExtraFx.Get("strike") == null) return false;
                // the whole screen flashes white for an instant
                Camera cam = Camera.main;
                if (cam != null) FadeSprite.Spawn(cam.transform.position, Vector2.one * 60f, new Color(1f, 1f, 0.9f, 0.45f), 0.12f, false);
                for (int i = 0; i < 4; i++)
                    PixelFx.Dot(pos, Random.insideUnitCircle.normalized * Random.Range(2f, 4f), 0f, 0.25f, Color.white,
                                new Color(1f, 0.95f, 0.45f, 0f), 0.14f, 0.03f);
                RoomDirector.Shake(0.14f, 0.2f);
                return true;
            case Attr.Poison:
                // a green blast whose cloud rises into a mushroom, turns into a grinning skull, then drifts apart
                SpriteRenderer sk = ExtraFx.Play("skullcloud", pos, Vector2.one * radius * 0.85f, 0f, 18, false);
                if (sk == null) return false;
                sk.color = new Color(1f, 1f, 1f, 0.85f);         // a little see-through so it doesn't hide the fight
                for (int i = 0; i < 10; i++)
                    PixelFx.Dot(pos, Random.insideUnitCircle.normalized * Random.Range(1.5f, 3.5f), 0f, 0.4f,
                                new Color(0.75f, 1f, 0.45f), new Color(0.3f, 0.7f, 0.1f, 0f), 0.16f, 0.05f);
                RoomDirector.Shake(0.07f, 0.14f);
                return true;
            case Attr.Frozen:
                if (ExtraFx.Get("icespike") == null) return false;
                PixelFx.Frost(pos, 8, radius);
                RoomDirector.Shake(0.05f, 0.1f);
                return true;
        }
        return false;
    }

    // the round circle pops in, turns slowly and gets brighter and more restless as the burst nears
    void MagicUpdate(float p)
    {
        float dt = Time.deltaTime;
        fill.color = new Color(color.r, color.g, color.b, 0.1f + 0.2f * p);
        magic.transform.localScale = Vector3.one * radius * 2f * (0.6f + 0.4f * EaseOut(t / 0.1f));
        magic.transform.Rotate(0f, 0f, -60f * dt);
        Color lit = Color.Lerp(color, Color.white, 0.3f * p);
        lit.a = Mathf.Clamp01(t / 0.08f) * (0.8f + 0.2f * p) * (1f - 0.2f * p * Mathf.Abs(Mathf.Sin(t * 25f)));
        magic.color = lit;

        partT -= dt;
        if (partT > 0f) return;
        float more = 1.3f - 0.6f * p;                      // particles come faster as it charges
        Vector2 c = transform.position;
        Vector2 inside = c + Random.insideUnitCircle * radius * 0.9f;
        if (!hasElem)
        {
            // arcane: motes drawn in from the edge, curling toward the middle
            partT = 0.05f * more;
            float a = Random.value * Mathf.PI * 2f;
            Vector2 from = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * 0.95f;
            Vector2 toward = (c - from) * 1.6f;
            PixelFx.Dot(from, toward + new Vector2(-toward.y, toward.x) * 0.5f, 0f, 0.45f,
                        Color.Lerp(color, Color.white, 0.4f), new Color(color.r, color.g, color.b, 0f), 0.09f, 0.03f);
            return;
        }
        switch (elem)
        {
            case Attr.Fire:                                // embers float up off the circle
                partT = 0.04f * more;
                PixelFx.Embers(inside, 1, 0.1f);
                break;
            case Attr.Frozen:                              // frost glints and cold motes drifting up
                partT = 0.06f * more;
                if (Random.value < 0.5f) PixelFx.Frost(inside, 1, 0.05f);
                else PixelFx.Dot(inside, new Vector2(Random.Range(-0.15f, 0.15f), 0.25f), 0f, Random.Range(0.4f, 0.7f),
                                 new Color(0.85f, 0.97f, 1f, 0.95f), new Color(0.5f, 0.8f, 1f, 0f), 0.08f, 0.04f);
                break;
            case Attr.Shock:                               // little arcs flick on and off along the ring
                partT = Random.Range(0.04f, 0.11f) * more;
                Spark.SpawnOn(transform, radius * 0.93f, radius * 0.93f, 0f, 1.5f,
                              Random.value < 0.7f ? new Color(1f, 0.95f, 0.5f) : new Color(0.6f, 0.85f, 1f));
                break;
            case Attr.Poison:                              // bubbles swell as they rise, then pop
                partT = 0.06f * more;
                PixelFx.Dot(inside, new Vector2(Random.Range(-0.1f, 0.1f), 0.35f), 0.2f, Random.Range(0.35f, 0.6f),
                            new Color(0.75f, 1f, 0.45f, 0.9f), new Color(0.35f, 0.75f, 0.15f, 0f), 0.05f, 0.14f);
                break;
        }
    }

    static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x); }
    static float EaseIn(float x) { x = Mathf.Clamp01(x); return x * x; }

    void VoidUpdate()
    {
        float d = radius * 2f;
        if (collapseT < 0f)
        {
            // 1) a black dot opens first
            core.transform.localScale = Vector3.one * d * CoreFrac * EaseOut(t / OpenDot);
            // 2) the purple pull gathers around it: the swirl fades in and grows to the full circle
            float q = Mathf.Clamp01((t - OpenDot * 0.5f) / (OpenTime - OpenDot * 0.5f));
            orb.transform.localScale = Vector3.one * d * (0.3f + 0.7f * EaseOut(q));
            orb.color = new Color(1f, 1f, 1f, q * q * (3f - 2f * q));
            if (t < OpenTime) return;

            // 3) it holds open: everything inside takes damage every TickGap and is slowly dragged to the middle
            Vector2 me = transform.position;
            float dt = Time.deltaTime;
            tickT -= dt;
            bool tick = tickT <= 0f;
            if (tick) tickT = TickGap;
            foreach (FoeController foe in new List<FoeController>(FoeController.All))
            {
                if (foe == null || foe.IsDead) continue;
                float dist = Vector2.Distance(me, foe.transform.position);
                if (dist > radius + foe.radius) continue;
                foe.Pull(me, HolePull * dt);
                if (tick) foe.TickDamage(damage * TickShare, Attr.Void, ElementProcs.VoidColor);
            }
            if (t < OpenTime + Active) return;

            // then the black centre stretches into a line and shuts
            collapseT = 0f;
            orb.transform.localScale = Vector3.one * d;
            orb.color = Color.white;
            core.sortingOrder = 6;                        // the black dot now sits on top of the fading swirl
            barGlow = SpriteFactory.Make("VoidLineGlow", SpriteFactory.Circle, new Color(ElementProcs.VoidColor.r, ElementProcs.VoidColor.g, ElementProcs.VoidColor.b, 0f),
                                         Vector2.zero, 5, transform).GetComponent<SpriteRenderer>();
            return;
        }

        collapseT += Time.deltaTime;
        float cd = d * CoreFrac;
        Color vc = ElementProcs.VoidColor;
        if (collapseT < Stretch)
        {
            // 3) the swirl fades away while the black dot in the middle is pulled out sideways into a thin line
            float s = EaseOut(collapseT / Stretch);
            orb.color = new Color(1f, 1f, 1f, 1f - s);
            orb.transform.localScale = Vector3.one * d * (1f - 0.15f * s);
            float w = Mathf.Lerp(cd, d, s), h = Mathf.Lerp(cd, LineH, s);
            core.transform.localScale = new Vector3(w, h, 1f);
            barGlow.transform.localScale = new Vector3(w + 0.06f, h + LineH, 1f);
            barGlow.color = new Color(vc.r, vc.g, vc.b, 0.4f * s);
            return;
        }
        if (orb.enabled) orb.enabled = false;
        // 4) the line closes in toward the middle and is gone
        float k = (collapseT - Stretch) / Shut;
        if (k >= 1f)
        {
            PixelFx.Dot(transform.position, Vector2.zero, 0f, 0.15f, Color.white, new Color(vc.r, vc.g, vc.b, 0f), 0.25f, 0.03f);
            Destroy(gameObject);
            return;
        }
        float lw = d * (1f - EaseIn(k));
        core.transform.localScale = new Vector3(lw, LineH, 1f);
        barGlow.transform.localScale = new Vector3(lw + 0.06f, LineH * 2f, 1f);
        barGlow.color = new Color(vc.r, vc.g, vc.b, 0.4f * (1f - 0.5f * k));
    }
}
