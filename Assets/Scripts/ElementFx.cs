using System.Collections.Generic;
using UnityEngine;

// The three newer elements. Every hit that carries one of them goes through ElementProcs.OnHit (called from
// FoeController.Damage). Damage over time (burn, poison pool, curse...) uses ApplyDamage / TickDamage instead,
// so it never triggers these again.
//   SHOCK  : lightning jumps from the target to the nearest other enemy (within 4) for 40% damage.
//            The same enemy can only send a jump every 0.3s.
//   POISON : leaves a toxic pool where the enemy stands (radius 1.2, 3s): 2 dmg/s and 30% slow inside.
//            At most one new pool every 0.8s; a pool close to an old one just refreshes the old one.
//   VOID   : opens a small black hole on the enemy for 1s that pulls nearby enemies toward its middle.
//            At most one every 1s. The boss only feels half the pull.

// Effect sheets exported from the pixfang / PixelFX site (MIT), packed into Resources/Pixel/Extra:
//   fx_<name>.bytes      = the PNG (renamed so Unity loads it as raw bytes, like Donnie's atlases)
//   fx_<name>_meta.txt   = "cols rows frameW frameH count fps pivotX pivotY pixelsPerUnit"
// Every effect falls back to the code-drawn look if its files are missing.
public static class ExtraFx
{
    public class Sheet { public Sprite[] frames; public float fps; public float ppu; public int w, h; }
    static readonly Dictionary<string, Sheet> cache = new Dictionary<string, Sheet>();

    public static Sheet Get(string name)
    {
        Sheet s;
        if (cache.TryGetValue(name, out s)) return s;
        cache[name] = null;
        TextAsset png = Resources.Load<TextAsset>("Pixel/Extra/fx_" + name);
        TextAsset meta = Resources.Load<TextAsset>("Pixel/Extra/fx_" + name + "_meta");
        if (png == null || meta == null) return null;
        string[] m = meta.text.Trim().Split(' ');
        if (m.Length < 9) return null;
        int cols = int.Parse(m[0]), rows = int.Parse(m[1]), w = int.Parse(m[2]), h = int.Parse(m[3]), count = int.Parse(m[4]);
        float fps = float.Parse(m[5], System.Globalization.CultureInfo.InvariantCulture);
        float px = float.Parse(m[6], System.Globalization.CultureInfo.InvariantCulture);
        float py = float.Parse(m[7], System.Globalization.CultureInfo.InvariantCulture);
        float ppu = float.Parse(m[8], System.Globalization.CultureInfo.InvariantCulture);
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(png.bytes)) return null;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Sprite[] frames = new Sprite[count];
        for (int i = 0; i < count; i++)
        {
            int c = i % cols, r = i / cols;
            Rect rect = new Rect(c * w, tex.height - (r + 1) * h, w, h);       // PNG rows go top-down, textures bottom-up
            frames[i] = Sprite.Create(tex, rect, new Vector2(px, py), ppu, 0, SpriteMeshType.FullRect);
        }
        s = new Sheet { frames = frames, fps = fps, ppu = ppu, w = w, h = h };
        cache[name] = s;
        return s;
    }

    // plays a sheet once (or loops it) on a new object; returns the renderer, or null if the sheet is missing
    // how far the picture reaches in front of its pivot (world units at scale 1) - for stretching a streak to a distance
    public static float Reach(string name)
    {
        Sheet s = Get(name);
        if (s == null) return 1f;
        return (s.w - s.frames[0].pivot.x) / s.ppu;
    }

    // true when the attack carries one of the five elements (then the grey copy of a sheet is tinted with its color)
    public static bool Elemental(List<Attr> attrs)
    {
        if (attrs == null) return false;
        foreach (Attr a in attrs)
            if (a == Attr.Fire || a == Attr.Frozen || a == Attr.Shock || a == Attr.Poison || a == Attr.Void) return true;
        return false;
    }

    public static SpriteRenderer Play(string name, Vector2 pos, Vector2 scale, float angle, int order, bool loop, Transform parent = null)
    {
        Sheet s = Get(name);
        if (s == null) return null;
        GameObject go = new GameObject("Fx_" + name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s.frames[0];
        sr.sortingOrder = order;
        FxLoop l = go.AddComponent<FxLoop>().Setup(s.frames, s.fps);
        l.once = !loop;
        if (!loop) l.FromStart();
        return sr;
    }
}

public static class ElementProcs
{
    public const float ShockRange = 4f, ShockShare = 0.4f, ShockCd = 0.3f;
    public const float PoolRadius = 1.2f, PoolTime = 3f, PoolDps = 2f, PoolSlow = 0.7f, PoolCd = 0.8f;
    public const float HoleRadius = 2f, HoleTime = 1f, HolePull = 3f, HoleCd = 1f;

    public static readonly Color ShockColor = new Color(1f, 0.95f, 0.45f);
    public static readonly Color PoisonColor = new Color(0.55f, 0.95f, 0.3f);
    public static readonly Color VoidColor = new Color(0.68f, 0.42f, 1f);

    public static bool Suppress;          // set around a hit that must not trigger element procs (e.g. the shadow arms' grab)
    public static bool NoPlace;           // no poison pool / black hole at the enemy (the hammer's shockwave makes one at the hero instead)
    static bool busy;                  // a lightning jump must not start another jump
    static float poolReady, holeReady;
    static readonly List<Attr> ShockOnly = new List<Attr> { Attr.Shock };

    public static void Reset() { poolReady = holeReady = 0f; }

    public static void OnHit(FoeController foe, float dmg, List<Attr> attrs)
    {
        if (busy || Suppress || foe == null || attrs == null) return;
        Vector2 at = foe.transform.position;

        if (attrs.Contains(Attr.Shock) && foe.shockCd <= 0f)
        {
            FoeController next = Nearest(at, ShockRange, foe);
            if (next != null)
            {
                foe.shockCd = ShockCd;
                Zap.Spawn(at, next.transform.position, ShockColor);
                busy = true;
                next.Damage(dmg * ShockShare, ShockOnly);
                busy = false;
            }
        }
        if (attrs.Contains(Attr.Poison) && !NoPlace && Time.time >= poolReady)
        {
            poolReady = Time.time + PoolCd;
            PoisonPool.Spawn(at, PoolRadius, PoolTime);
        }
        if (attrs.Contains(Attr.Void) && !NoPlace && Time.time >= holeReady)
        {
            holeReady = Time.time + HoleCd;
            BlackHole.Spawn(at, HoleRadius, HoleTime, HolePull);
        }
    }

    public static FoeController Nearest(Vector2 p, float range, FoeController skip)
    {
        FoeController best = null;
        float bd = range;
        foreach (FoeController f in FoeController.All)
        {
            if (f == null || f.IsDead || f == skip) continue;
            float d = Vector2.Distance(p, f.transform.position) - f.radius;
            if (d < bd) { bd = d; best = f; }
        }
        return best;
    }
}

// A quick zig-zag lightning line between two points (a bright core + a soft glow), gone in 0.18s.
public class Zap : MonoBehaviour
{
    const float Life = 0.18f;
    float t;
    readonly List<SpriteRenderer> parts = new List<SpriteRenderer>();
    readonly List<float> baseA = new List<float>();

    public static void Spawn(Vector2 a, Vector2 b, Color color)
    {
        ExtraFx.Sheet chain = ExtraFx.Get("chain");
        if (chain != null)
        {
            Vector2 dd = b - a;
            float natural = chain.w * 0.96f / chain.ppu;                 // length of the bolt in the picture
            float sx = dd.magnitude / natural;
            ExtraFx.Play("chain", a, new Vector2(sx, Mathf.Clamp(sx, 0.6f, 1.1f)), Mathf.Atan2(dd.y, dd.x) * Mathf.Rad2Deg, 18, false);
            ExtraFx.Play("zap", b, Vector2.one * 0.8f, Mathf.Atan2(dd.y, dd.x) * Mathf.Rad2Deg, 19, false);
            return;
        }
        GameObject go = new GameObject("Zap");
        Zap z = go.AddComponent<Zap>();
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.01f) { Destroy(go); return; }
        Vector2 n = new Vector2(-d.y, d.x) / len;
        int segs = Mathf.Clamp(Mathf.RoundToInt(len / 0.45f), 3, 9);
        Vector2 prev = a;
        for (int i = 1; i <= segs; i++)
        {
            Vector2 p = i == segs ? b : a + d * (i / (float)segs) + n * Random.Range(-0.28f, 0.28f);
            z.Segment(prev, p, new Color(color.r, color.g, color.b, 0.35f), 0.22f, 17);   // glow
            z.Segment(prev, p, Color.Lerp(color, Color.white, 0.6f), 0.07f, 18);          // core
            prev = p;
        }
        PixelFx.Dot(b, Random.insideUnitCircle * 2f, 0f, 0.2f, Color.white, new Color(color.r, color.g, color.b, 0f), 0.12f, 0.02f);
        PixelFx.Dot(b, Random.insideUnitCircle * 2f, 0f, 0.2f, Color.white, new Color(color.r, color.g, color.b, 0f), 0.1f, 0.02f);
    }

    void Segment(Vector2 a, Vector2 b, Color c, float width, int order)
    {
        Vector2 d = b - a;
        GameObject s = SpriteFactory.Make("Bolt", SpriteFactory.Square, c, new Vector2(d.magnitude + width * 0.5f, width), order, transform);
        s.transform.position = (a + b) / 2f;
        s.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        SpriteRenderer sr = s.GetComponent<SpriteRenderer>();
        parts.Add(sr);
        baseA.Add(c.a);
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = 1f - t / Life;
        if (k <= 0f) { Destroy(gameObject); return; }
        for (int i = 0; i < parts.Count; i++)
        {
            Color c = parts[i].color;
            c.a = baseA[i] * k * (Random.value < 0.2f ? 0.4f : 1f);      // a little flicker
            parts[i].color = c;
        }
    }
}

// A toxic pool on the ground: enemies inside take 2 dmg/s and move 30% slower. Pools don't stack:
// hitting near an existing pool refreshes it instead.
public class PoisonPool : MonoBehaviour
{
    static readonly List<PoisonPool> all = new List<PoisonPool>();
    float radius, life, t, tick, bubbleT;
    SpriteRenderer pool, rim;

    public static void ClearAll()
    {
        foreach (PoisonPool p in all.ToArray()) if (p != null) Destroy(p.gameObject);
        all.Clear();
    }

    public static PoisonPool Spawn(Vector2 pos, float radius, float life)
    {
        foreach (PoisonPool p in all)
            if (p != null && Vector2.Distance(p.transform.position, pos) < radius * 0.8f)
            {
                p.t = 0f; p.life = Mathf.Max(p.life, life);
                return p;
            }
        GameObject go = new GameObject("PoisonPool");
        go.transform.position = pos;
        PoisonPool pp = go.AddComponent<PoisonPool>();
        pp.radius = radius;
        pp.life = life;
        Color c = ElementProcs.PoisonColor;
        pp.rim = SpriteFactory.Make("Rim", SpriteFactory.Circle, new Color(c.r * 0.6f, c.g * 0.8f, c.b * 0.4f, 0.5f), Vector2.one * (radius * 2f + 0.1f), 2, go.transform).GetComponent<SpriteRenderer>();
        pp.pool = SpriteFactory.Make("Pool", SpriteFactory.Circle, new Color(c.r * 0.45f, c.g * 0.7f, c.b * 0.3f, 0.45f), Vector2.one * radius * 2f, 3, go.transform).GetComponent<SpriteRenderer>();
        // the round bubbling pool (drawn for this game, top-down); 0.83 units across at scale 1
        pp.art = ExtraFx.Play("pool2", pos, Vector2.one * radius * 2f / 0.83f, 0f, 3, true, go.transform);
        if (pp.art != null) { pp.pool.enabled = false; pp.rim.enabled = false; }
        all.Add(pp);
        return pp;
    }
    SpriteRenderer art;
    float baseAlpha = 0.45f;

    void OnDestroy() { all.Remove(this); }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;
        if (t >= life) { Destroy(gameObject); return; }
        if (art != null) { Color ac = art.color; ac.a = Mathf.Clamp01((life - t) / 0.4f); art.color = ac; }

        float grow = Mathf.Clamp01(t / 0.15f), fade = Mathf.Clamp01((life - t) / 0.4f);
        transform.localScale = Vector3.one * (0.5f + 0.5f * grow);
        float wob = 1f + 0.04f * Mathf.Sin(Time.time * 5f);
        pool.transform.localScale = Vector3.one * radius * 2f * wob;
        Color pc = pool.color; pc.a = baseAlpha * fade; pool.color = pc;
        Color rc = rim.color; rc.a = 0.5f * fade; rim.color = rc;

        bubbleT -= dt;
        if (art == null && bubbleT <= 0f)
        {
            bubbleT = 0.12f;
            Vector2 bp = (Vector2)transform.position + Random.insideUnitCircle * radius * 0.85f;
            PixelFx.Dot(bp, new Vector2(0f, Random.Range(0.3f, 0.7f)), 0f, 0.45f, ElementProcs.PoisonColor,
                        new Color(0.3f, 0.6f, 0.2f, 0f), 0.13f, 0.05f);
        }

        tick -= dt;
        bool hurt = tick <= 0f;
        if (hurt) tick = 0.5f;
        Vector2 me = transform.position;
        foreach (FoeController f in new List<FoeController>(FoeController.All))
        {
            if (f == null || f.IsDead) continue;
            if (Vector2.Distance(me, f.transform.position) > radius + f.radius * 0.5f) continue;
            f.Poison(0.3f);
            if (hurt) f.TickDamage(ElementProcs.PoolDps * 0.5f, Attr.Poison, ElementProcs.PoisonColor);
        }
    }
}

// A small black hole: pulls enemies within its radius toward the middle for a short time.
public class BlackHole : MonoBehaviour
{
    static readonly List<BlackHole> all = new List<BlackHole>();
    float radius, life, pull, t, motesT, ringBase = 1f, artBase;
    SpriteRenderer core, ring, halo, art;

    public static void ClearAll()
    {
        foreach (BlackHole b in all.ToArray()) if (b != null) Destroy(b.gameObject);
        all.Clear();
    }

    public static BlackHole Spawn(Vector2 pos, float radius, float life, float pull)
    {
        // keep it inside the room
        Vector2 c = RoomDirector.Center;
        pos.x = Mathf.Clamp(pos.x, c.x - RoomDirector.RoomW / 2f + 0.6f, c.x + RoomDirector.RoomW / 2f - 0.6f);
        pos.y = Mathf.Clamp(pos.y, c.y - RoomDirector.RoomH / 2f + 0.6f, c.y + RoomDirector.RoomH / 2f - 0.6f);
        GameObject go = new GameObject("BlackHole");
        go.transform.position = pos;
        BlackHole b = go.AddComponent<BlackHole>();
        b.radius = radius; b.life = life; b.pull = pull;
        Color v = ElementProcs.VoidColor;
        b.halo = SpriteFactory.Make("Halo", SpriteFactory.Circle, new Color(v.r, v.g, v.b, 0.18f), Vector2.one * radius * 2f, 3, go.transform).GetComponent<SpriteRenderer>();
        b.ring = SpriteFactory.Make("Ring", SpriteFactory.Circle, new Color(v.r, v.g, v.b, 0.8f), Vector2.one * 0.9f, 16, go.transform).GetComponent<SpriteRenderer>();
        if (!PixelFx.Dress(b.ring, Fx.Ring, 0.95f, 0)) b.ring.color = new Color(v.r, v.g, v.b, 0.6f);
        else b.ring.color = v;
        b.ringBase = b.ring.transform.localScale.x;
        b.core = SpriteFactory.Make("Core", SpriteFactory.Circle, new Color(0.05f, 0.02f, 0.1f, 0.95f), Vector2.one * 0.55f, 17, go.transform).GetComponent<SpriteRenderer>();
        // the round swirling hole (drawn for this game, top-down); ~0.97 units across at scale 1
        float k = radius * 2f / 0.97f * 0.85f;
        b.art = ExtraFx.Play("hole2", pos, Vector2.one * k, 0f, 4, true, go.transform);
        if (b.art != null)
        {
            b.artBase = k;
            b.ring.enabled = false;
            b.halo.enabled = false;
            b.core.enabled = false;
        }
        all.Add(b);
        return b;
    }

    void OnDestroy() { all.Remove(this); }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;
        if (t >= life) { Collapse(); return; }

        float open = Mathf.Clamp01(t / 0.12f), shut = Mathf.Clamp01((life - t) / 0.15f), k = Mathf.Min(open, shut);
        core.transform.localScale = Vector3.one * 0.55f * k * (1f + 0.08f * Mathf.Sin(Time.time * 30f));
        if (art != null) { art.transform.localScale = Vector3.one * artBase * k; core.enabled = false; art.transform.Rotate(0f, 0f, -90f * dt); }
        ring.transform.localScale = Vector3.one * ringBase * k;
        ring.transform.Rotate(0f, 0f, -540f * dt);
        Color hc = halo.color; hc.a = 0.18f * k; halo.color = hc;

        // motes spiral in from the edge (only for the plain version)
        motesT -= dt;
        if (art == null && motesT <= 0f)
        {
            motesT = 0.03f;
            float a = Random.value * Mathf.PI * 2f;
            Vector2 from = (Vector2)transform.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            Vector2 toward = ((Vector2)transform.position - from) / 0.35f;
            Vector2 swirl = new Vector2(-toward.y, toward.x) * 0.35f;
            PixelFx.Dot(from, toward + swirl, 0f, 0.33f, ElementProcs.VoidColor, new Color(0.2f, 0.05f, 0.35f, 0f), 0.1f, 0.03f);
        }

        Vector2 me = transform.position;
        dmgTick = dps > 0f && (dmgT -= dt) <= 0f;
        if (dmgTick) dmgT = 0.25f;
        foreach (FoeController f in new List<FoeController>(FoeController.All))
        {
            if (f == null || f.IsDead) continue;
            float d = Vector2.Distance(me, f.transform.position);
            if (d > radius + f.radius) continue;
            f.Pull(me, pull * (0.6f + 0.4f * (1f - d / (radius + f.radius))) * dt);
            if (dmgTick) f.TickDamage(dps * 0.25f, Attr.Void, ElementProcs.VoidColor);
        }
    }

    public float dps;              // > 0: also hurts everything inside (the sword's black-hole cut)
    float dmgT;
    bool dmgTick;

    public void End() { Collapse(); }

    void Collapse()
    {
        PixelFx.Dot(transform.position, Vector2.zero, 0f, 0.2f, Color.white, new Color(ElementProcs.VoidColor.r, ElementProcs.VoidColor.g, ElementProcs.VoidColor.b, 0f), 0.6f, 0.05f);
        Destroy(gameObject);
    }
}

// A fading copy of a sprite (the Ember roll leaves a few behind).
public class Afterimage : MonoBehaviour
{
    float life, t;
    SpriteRenderer sr;
    Color c;

    public static void Spawn(SpriteRenderer src, Color tint, float life)
    {
        if (src == null || src.sprite == null) return;
        GameObject go = new GameObject("Afterimage");
        go.transform.position = src.transform.position;
        go.transform.rotation = src.transform.rotation;
        go.transform.localScale = src.transform.lossyScale;
        Afterimage a = go.AddComponent<Afterimage>();
        a.sr = go.AddComponent<SpriteRenderer>();
        a.sr.sprite = src.sprite;
        a.sr.flipX = src.flipX;
        a.sr.sortingOrder = src.sortingOrder - 1;
        a.c = tint;
        a.sr.color = tint;
        a.life = life;
    }

    void Update()
    {
        t += Time.deltaTime;
        if (t >= life) { Destroy(gameObject); return; }
        Color k = c; k.a = c.a * (1f - t / life);
        sr.color = k;
    }
}

// Ice Chant: an ice spike drops out of the sky, point down, and shatters where it lands (a shadow marks the spot)
public class Hail : MonoBehaviour
{
    const float Height = 3.2f;
    float fall, t;
    Transform spike;
    SpriteRenderer shadow;
    Vector2 ground;

    public static void Spawn(Vector2 ground, float fall, float size)
    {
        ExtraFx.Sheet art = ExtraFx.Get("icespike");
        if (art == null) { PixelFx.Frost(ground, 1, 0.1f); return; }
        Hail h = new GameObject("Hail").AddComponent<Hail>();
        h.transform.position = ground;
        h.ground = ground;
        h.fall = Mathf.Max(0.05f, fall);
        h.shadow = SpriteFactory.Make("Shadow", SpriteFactory.Circle, new Color(0f, 0f, 0f, 0f), Vector2.one * 0.3f * size, 3, h.transform).GetComponent<SpriteRenderer>();
        GameObject g = SpriteFactory.Make("Spike", art.frames[0], Color.white, Vector2.one * size, 17, h.transform);
        g.transform.localRotation = Quaternion.Euler(0f, 0f, 180f + Random.Range(-12f, 12f));     // point down
        h.spike = g.transform;
        h.spike.localPosition = new Vector3(0f, Height, 0f);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / fall);
        spike.localPosition = new Vector3(0f, Height * (1f - k * k) + 0.2f, 0f);
        shadow.color = new Color(0f, 0f, 0f, 0.35f * k);
        if (k < 1f) return;
        PixelFx.Frost(ground, 1, 0.1f);
        for (int i = 0; i < 3; i++)
            PixelFx.Dot(ground, new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(0.4f, 1.4f)), -5f, 0.3f,
                        new Color(0.85f, 0.97f, 1f), new Color(0.6f, 0.85f, 1f, 0f), 0.08f, 0.04f);
        Destroy(gameObject);
    }
}

// Staff + Black Hole: a black ball drifts slowly at the enemy. When it touches one it opens into the void swirl and
// pulls in everything around it, then the black centre stretches into a thin line that closes up - everything
// inside takes the hit when it starts to close.
public class VoidOrb : MonoBehaviour
{
    const float Speed = 2.6f, MaxFlight = 4f, Touch = 0.3f, Swirl = 0.6f, Stretch = 0.3f, Shut = 0.4f, LineH = 0.045f, PullSpeed = 3f;
    const float CoreFrac = 0.21f;
    static readonly Color Black = new Color(0.024f, 0.016f, 0.043f);
    FoeController target;
    float damage, radius, t, phaseT;
    int phase;                          // 0 flying, 1 swirl (pulling), 2 stretching into a line, 3 line closing
    Vector2 dir;
    List<Attr> attrs;
    SpriteRenderer ball, glow, orb;

    public static VoidOrb Spawn(Vector2 pos, FoeController target, float damage, List<Attr> attrs, float radius)
    {
        VoidOrb v = new GameObject("VoidOrb").AddComponent<VoidOrb>();
        v.transform.position = pos;
        v.target = target;
        v.damage = damage;
        v.radius = radius;
        v.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
        v.dir = target != null ? ((Vector2)target.transform.position - pos).normalized : Vector2.right;
        Color vc = ElementProcs.VoidColor;
        v.glow = SpriteFactory.Make("Glow", SpriteFactory.Circle, new Color(vc.r, vc.g, vc.b, 0.35f), Vector2.one * 0.62f, 15, v.transform).GetComponent<SpriteRenderer>();
        v.ball = SpriteFactory.Make("Ball", SpriteFactory.Circle, Black, Vector2.one * 0.42f, 16, v.transform).GetComponent<SpriteRenderer>();
        return v;
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;
        Color vc = ElementProcs.VoidColor;
        float d = radius * 2f, cd = d * CoreFrac;
        if (phase == 0)
        {
            if (target == null || target.IsDead) target = Nearest(transform.position);
            Vector2 p = transform.position;
            if (target != null) dir = ((Vector2)target.transform.position - p).normalized;
            p += dir * Speed * dt;
            transform.position = p;
            float pulse = 1f + 0.12f * Mathf.Sin(t * 10f);
            glow.transform.localScale = Vector3.one * 0.62f * pulse;
            if (Random.value < 0.4f)
                PixelFx.Dot(p + Random.insideUnitCircle * 0.35f, -dir * 0.3f, 0f, 0.35f, vc, new Color(vc.r, vc.g, vc.b, 0f), 0.07f, 0.02f);
            bool touched = false;
            foreach (FoeController f in FoeController.All)
                if (f != null && !f.IsDead && Vector2.Distance(p, f.transform.position) <= f.radius + Touch) { touched = true; break; }
            if (touched || t >= MaxFlight) Open();
            return;
        }

        phaseT += dt;
        if (phase == 1)
        {
            // the swirl opens around the black ball and drags enemies in
            float q = Mathf.Clamp01(phaseT / Swirl);
            float e = 1f - (1f - Mathf.Min(1f, q * 2f)) * (1f - Mathf.Min(1f, q * 2f));
            if (orb != null) { orb.transform.localScale = Vector3.one * d * (0.3f + 0.7f * e); orb.color = new Color(1f, 1f, 1f, Mathf.Min(1f, q * 2.5f)); }
            ball.transform.localScale = Vector3.one * Mathf.Lerp(0.42f, cd, q);
            glow.color = new Color(vc.r, vc.g, vc.b, 0.35f * (1f - q));
            Vector2 me = transform.position;
            foreach (FoeController f in FoeController.All)
            {
                if (f == null || f.IsDead) continue;
                if (Vector2.Distance(me, f.transform.position) <= radius + f.radius) f.Pull(me, PullSpeed * dt);
            }
            if (phaseT < Swirl) return;
            // it closes: everything inside is hit
            foreach (FoeController f in new List<FoeController>(FoeController.All))
                if (f != null && !f.IsDead && Vector2.Distance(me, f.transform.position) <= radius + f.radius) f.Damage(damage, attrs);
            RoomDirector.Shake(0.04f, 0.1f);
            phase = 2; phaseT = 0f;
            ball.sortingOrder = 6;
            glow.sortingOrder = 5;
            return;
        }
        if (phase == 2)
        {
            // the swirl fades while the black centre is pulled out sideways into a thin line
            float s = 1f - (1f - Mathf.Clamp01(phaseT / Stretch)) * (1f - Mathf.Clamp01(phaseT / Stretch));
            if (orb != null) { orb.color = new Color(1f, 1f, 1f, 1f - s); orb.transform.localScale = Vector3.one * d * (1f - 0.15f * s); }
            float w = Mathf.Lerp(cd, d, s), h = Mathf.Lerp(cd, LineH, s);
            ball.transform.localScale = new Vector3(w, h, 1f);
            glow.transform.localScale = new Vector3(w + 0.06f, h + LineH, 1f);
            glow.color = new Color(vc.r, vc.g, vc.b, 0.4f * s);
            if (phaseT >= Stretch) { phase = 3; phaseT = 0f; if (orb != null) orb.enabled = false; }
            return;
        }
        // the line closes in toward the middle and is gone
        float k = phaseT / Shut;
        if (k >= 1f)
        {
            PixelFx.Dot(transform.position, Vector2.zero, 0f, 0.15f, Color.white, new Color(vc.r, vc.g, vc.b, 0f), 0.25f, 0.03f);
            Destroy(gameObject);
            return;
        }
        float lw = d * (1f - k * k);
        ball.transform.localScale = new Vector3(lw, LineH, 1f);
        glow.transform.localScale = new Vector3(lw + 0.06f, LineH * 2f, 1f);
        glow.color = new Color(vc.r, vc.g, vc.b, 0.4f * (1f - 0.5f * k));
    }

    void Open()
    {
        phase = 1; phaseT = 0f;
        orb = ExtraFx.Play("voidorb", transform.position, Vector2.zero, 0f, 4, true, transform);
        if (orb != null) orb.color = new Color(1f, 1f, 1f, 0f);
        ball.sortingOrder = 6;
    }

    static FoeController Nearest(Vector2 p)
    {
        FoeController best = null;
        float bd = 9f;
        foreach (FoeController f in FoeController.All)
        {
            if (f == null || f.IsDead) continue;
            float dd = Vector2.Distance(p, f.transform.position);
            if (dd < bd) { bd = dd; best = f; }
        }
        return best;
    }
}
