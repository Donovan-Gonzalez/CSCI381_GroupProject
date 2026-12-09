using System.Collections.Generic;
using UnityEngine;

// Soul Banner ghosts. They float through everything (no physics) and enemies ignore them.
//   Soldier : chases the nearest enemy, hits it every 0.5s, fades after its lifetime
//   Bomber  : (Fire) chases, then explodes on contact - area damage + burn
//   Thrall  : (Ice) raised from a killed enemy; walks slowly to the nearest enemy, slows everything
//             around it, then shatters (on contact or when time runs out) - area damage + slow (weaker)
//   Frost   : (Ice) an ice demon that fights like a soldier (its hits chill)
//   Viper   : (Poison) a viper that bites like a soldier (bites leave toxic pools)
//   Storm   : (Shock) a crackling demon: faster, bites more often (hits chain lightning)
// Black Hole doesn't summon ghosts: bone hands crawl through the ground instead (VoidHands below).
public class SpiritGhost : MonoBehaviour
{
    public enum Kind { Soldier, Bomber, Thrall, Frost, Viper, Storm }
    public static readonly List<SpiritGhost> All = new List<SpiritGhost>();

    public const int MaxThralls = 4;
    const float BombRadius = 1.2f, BombDamage = 12f;
    const float ThrallRadius = 1.5f, ThrallDamage = 9f, ThrallSpeed = 2.5f, ThrallLife = 3f;     // raised for free from a corpse, so weaker

    public Kind kind;
    float damage, speed, life, hitCd, auraT;
    List<Attr> attrs;
    Color color;
    SpriteRenderer sr;
    bool drawn;          // colored pixel art: shown in its own colors, not tinted
    bool facesRight;     // which way the picture looks; it's mirrored to face the way the spirit moves
    bool lookRight = true;
    Sprite[] stormFrames;    // Storm: [0] the demon, [1] the demon with its outline lit up (flashed with each spark)
    float flashT;
    const float FrostSize = 1.5f, ThrallSize = 0.75f;     // summoned ice demons are big; the ones raised from corpses are small
    const float BallSize = 1.4f;
    const float WraithSize = 1.05f;
    float wispT;                          // the storm spirit as a ball of lightning (its sparks reach out past the core)

    public static int Count(Kind k)
    {
        int n = 0;
        foreach (SpiritGhost g in All) if (g != null && g.kind == k) n++;
        return n;
    }

    public static void Spawn(Kind k, Vector2 pos, float damage, float speed, float life, List<Attr> attrs, Color color)
    {
        GameObject go = new GameObject("Ghost_" + k);
        go.transform.position = pos;
        SpiritGhost g = go.AddComponent<SpiritGhost>();
        g.kind = k;
        g.damage = damage;
        g.speed = k == Kind.Thrall ? ThrallSpeed : k == Kind.Storm ? speed * 1.4f : speed;
        g.life = k == Kind.Thrall ? ThrallLife : life;
        g.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
        g.color = color;
        float size = k == Kind.Frost ? 0.75f : k == Kind.Thrall ? 0.45f : 0.55f;
        g.sr = SpriteFactory.Make("Body", SpriteFactory.Circle, color, Vector2.one * size, 11, go.transform).GetComponent<SpriteRenderer>();
        // wailing ghost (no element) / fire demon / ice demon / viper / crackling demon (pixel art sheets);
        // the code-drawn skull / ice wraith / atlas ghost if a sheet is missing
        string sheet = k == Kind.Bomber ? "spirit_fire" : k == Kind.Frost || k == Kind.Thrall ? "spirit_ice"
                     : k == Kind.Soldier ? "spirit_wraith"                                 // a hooded wraith, its tail streaming
                     : k == Kind.Viper ? "spirit_poison"
                     : k == Kind.Storm ? (ExtraFx.Get("ballzap") != null ? "ballzap" : "spirit_shock") : null;   // storm: a ball of lightning
        bool ball = sheet == "ballzap";
        float px = k == Kind.Frost ? FrostSize : k == Kind.Thrall ? ThrallSize : ball ? BallSize : k == Kind.Soldier ? WraithSize : 1f;
        g.drawn = sheet != null && g.DressSheet(sheet, px, k != Kind.Storm || ball);
        g.facesRight = false;                                 // every picture (demons and the viper's head) looks left
        if (k == Kind.Storm && g.drawn && !ball) g.stormFrames = ExtraFx.Get(sheet).frames;
        if (!g.drawn)
        {
            string art = k == Kind.Bomber ? "skull" : k == Kind.Thrall || k == Kind.Frost ? "ice" : "ghost";
            g.drawn = PixelDraw.Dress(g.sr, art, k == Kind.Bomber ? 0.95f : size * 2f, k == Kind.Bomber ? 10f : 3f);
        }
        if (!g.drawn) PixelFx.Dress(g.sr, Fx.Ghost, size * 1.9f, 4f);
        if (ExtraFx.Play("summon", pos, Vector2.one * 1.1f, 0f, 5, false) != null) { }          // a summoning circle where it rises
        else if (PixelFx.Play(Fx.MagicBurst, pos, 0.8f, new Color(color.r, color.g, color.b, 0.9f), 16f, 18) == null)
            FadeSprite.Spawn(pos, Vector2.one * 0.9f, new Color(color.r, color.g, color.b, 0.5f), 0.25f, true);
    }

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    // shows a 16x16 sprite sheet (Resources/Pixel/Extra) on the body, `size` units across; animates if it has frames
    bool DressSheet(string name, float size, bool animate = true)
    {
        ExtraFx.Sheet s = ExtraFx.Get(name);
        if (s == null) return false;
        sr.sprite = s.frames[0];
        sr.transform.localScale = Vector3.one * size * s.ppu / s.w;
        if (animate && s.frames.Length > 1) sr.gameObject.AddComponent<FxLoop>().Setup(s.frames, s.fps);
        return true;
    }
    float zapT;

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        life -= dt;
        if (hitCd > 0f) hitCd -= dt;

        Vector2 p = transform.position;
        FoeController target = Nearest(p);
        if (target != null)
        {
            Vector2 tp = target.transform.position;
            Vector2 to = tp - p;
            if (to.magnitude > target.radius + 0.25f) p += to.normalized * speed * dt;
            transform.position = p;
            if (Mathf.Abs(to.x) > 0.15f) lookRight = to.x > 0f;      // turn to face the enemy (a dead zone so it doesn't jitter)
            sr.flipX = lookRight != facesRight;

            if (Vector2.Distance(p, tp) <= target.radius + 0.4f)
            {
                if (kind == Kind.Bomber) { Burst(BombRadius, BombDamage, new Color(1f, 0.55f, 0.2f)); return; }
                if (kind == Kind.Thrall) { Burst(ThrallRadius, ThrallDamage, new Color(0.6f, 0.9f, 1f)); return; }
                if (hitCd <= 0f) { target.Damage(damage, attrs); hitCd = kind == Kind.Storm ? 0.35f : 0.5f; }
            }
        }

        // the storm demon crackles like a Super Saiyan 2: tiny sparks flash on and off around its body at
        // uneven moments, and its outline lights up for an instant with each one
        if (kind == Kind.Storm)
        {
            if ((zapT -= dt) <= 0f)
            {
                zapT = stormFrames != null ? Random.Range(0.05f, 0.18f) : Random.Range(0.12f, 0.3f);   // the ball crackles by itself
                int n = Random.value < 0.3f ? 2 : 1;
                for (int i = 0; i < n; i++) Spark.Spawn(sr.transform);      // on the body, so they bob with it
                if (stormFrames != null && stormFrames.Length > 1 && Random.value < 0.6f) flashT = 0.06f;
            }
            if (stormFrames != null)
            {
                flashT -= dt;
                sr.sprite = stormFrames[flashT > 0f && stormFrames.Length > 1 ? 1 : 0];
            }
        }

        // the wraith leaves a thin trail of dark mist behind its tail
        if (kind == Kind.Soldier && drawn && (wispT -= dt) <= 0f)
        {
            wispT = 0.06f;
            Vector2 back = new Vector2(lookRight ? -1f : 1f, 0f);
            Vector2 tail = p + back * 0.25f + Vector2.down * 0.3f + Random.insideUnitCircle * 0.08f;
            PixelFx.Dot(tail, back * 0.5f + Vector2.up * 0.15f, 0f, Random.Range(0.35f, 0.55f),
                        new Color(0.3f, 0.4f, 0.4f, 0.55f), new Color(0.12f, 0.12f, 0.18f, 0f), 0.13f, 0.04f);
        }

        // ice thralls slow everything around them
        if (kind == Kind.Thrall)
        {
            auraT -= dt;
            if (auraT <= 0f)
            {
                auraT = 0.3f;
                foreach (FoeController f in FoeController.All)
                    if (f != null && !f.IsDead && Vector2.Distance(p, f.transform.position) <= ThrallRadius + f.radius) f.Chill(0.5f);
            }
        }

        if (life <= 0f)
        {
            if (kind == Kind.Thrall) { Burst(ThrallRadius, ThrallDamage, new Color(0.6f, 0.9f, 1f)); return; }
            if (PixelFx.Play(Fx.MagicBurst, p, 0.7f, new Color(color.r, color.g, color.b, 0.8f), 16f, 18) == null)
                FadeSprite.Spawn(p, Vector2.one * 0.6f, new Color(color.r, color.g, color.b, 0.4f), 0.3f, true);
            Destroy(gameObject);
            return;
        }

        // ghostly bob + fade near the end
        float a = Mathf.Clamp01(life / 0.5f) * (0.65f + 0.15f * Mathf.Sin(Time.time * 8f + p.x));
        bool solid = kind == Kind.Bomber || kind == Kind.Frost || kind == Kind.Viper || kind == Kind.Storm;   // demons aren't see-through
        if (drawn) sr.color = new Color(1f, 1f, 1f, solid ? Mathf.Min(1f, a + 0.35f) : a + 0.1f);
        else sr.color = new Color(color.r, color.g, color.b, a);
        sr.transform.localPosition = new Vector3(0f, 0.08f * Mathf.Sin(Time.time * 5f + p.y), 0f);
    }

    // area hit around the ghost, then it's gone (Bomber explosion / Thrall shatter)
    void Burst(float radius, float dmg, Color fx)
    {
        Vector2 p = transform.position;
        foreach (FoeController f in new List<FoeController>(FoeController.All))
            if (f != null && !f.IsDead && Vector2.Distance(p, f.transform.position) <= radius + f.radius) f.Damage(dmg, attrs);
        if (!PixelFx.Burst(attrs, p, radius, fx))
            FadeSprite.Spawn(p, Vector2.one * radius * 2f, new Color(fx.r, fx.g, fx.b, 0.6f), 0.3f, true);
        Destroy(gameObject);
    }

    static FoeController Nearest(Vector2 p)
    {
        FoeController best = null;
        float bd = float.MaxValue;
        foreach (FoeController f in FoeController.All)
        {
            if (f == null || f.IsDead) continue;
            float d = Vector2.Distance(p, f.transform.position);
            if (d < bd) { bd = d; best = f; }
        }
        return best;
    }
}
// Soul Banner + Black Hole: instead of a ghost, a trail of bone hands crawls through the ground toward an enemy
// (a hand bursts up every 0.1s along the way). When it reaches it, four hands grab it: it takes the hit, is held
// for 1s, and enemies within 2.2 are dragged toward it while it's held.
public class VoidHands : MonoBehaviour
{
    public static readonly List<VoidHands> All = new List<VoidHands>();
    const float Crawl = 6f, Step = 0.1f, HoldTime = 1.2f, MaxLife = 3f;
    FoeController target;
    float damage, stepT, holdT, life;
    bool holding;
    List<Attr> attrs;

    public static int Count { get { All.RemoveAll(h => h == null); return All.Count; } }

    public static void Spawn(Vector2 from, FoeController target, float damage, List<Attr> attrs)
    {
        VoidHands h = new GameObject("VoidHands").AddComponent<VoidHands>();
        h.transform.position = from;
        h.target = target;
        h.damage = damage;
        h.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
        All.Add(h);
    }

    void OnDestroy() { All.Remove(this); }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        life += dt;
        if (!holding)
        {
            if (target == null || target.IsDead) target = Nearest(transform.position);
            if (target == null || life > MaxLife) { Destroy(gameObject); return; }
            Vector2 p = transform.position, tp = target.transform.position;
            p = Vector2.MoveTowards(p, tp, Crawl * dt);
            transform.position = p;
            if ((stepT -= dt) <= 0f)
            {
                stepT = Step;
                BoneHand.Spawn(p + Random.insideUnitCircle * 0.25f, 0.45f, Random.value < 0.5f);
            }
            if (Vector2.Distance(p, tp) > target.radius + 0.2f) return;
            // grab: a portal opens under the enemy and the shadow arms rise out of it and hold it down (pixfang clip)
            holding = true;
            holdT = HoldTime;
            Vector2 feet = tp + Vector2.down * target.radius * 0.6f;
            if (ExtraFx.Play("grasp", feet, Vector2.one * Mathf.Max(1f, target.radius * 1.8f), 0f, 12, false) == null)
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI / 2f + 0.4f;
                    BoneHand.Spawn(tp + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (target.radius + 0.15f), HoldTime + 0.1f, i % 2 == 0, true);
                }
            ElementProcs.Suppress = true;             // just the grab - no black hole
            target.Damage(damage, attrs);
            ElementProcs.Suppress = false;
            target.Root(HoldTime);
            return;
        }
        holdT -= dt;
        if (holdT <= 0f) Destroy(gameObject);
    }

    static FoeController Nearest(Vector2 p)
    {
        FoeController best = null;
        float bd = 9f;
        foreach (FoeController f in FoeController.All)
        {
            if (f == null || f.IsDead) continue;
            float d = Vector2.Distance(p, f.transform.position);
            if (d < bd) { bd = d; best = f; }
        }
        return best;
    }
}

// one bone hand bursting out of a little void crack, clawing, then sinking back
public class BoneHand : MonoBehaviour
{
    float life, t;
    SpriteRenderer sr;
    const float Size = 0.85f, ArmHeight = 0.95f;

    // claw = a curled, grabbing hand (the ones that hold the enemy); otherwise an open hand reaching up
    public static void Spawn(Vector2 pos, float life, bool flip, bool claw = false)
    {
        BoneHand b = new GameObject("BoneHand").AddComponent<BoneHand>();
        b.transform.position = pos;
        b.life = life;
        b.sr = SpriteFactory.Make("Hand", SpriteFactory.Circle, new Color(0.9f, 0.88f, 0.8f), Vector2.one * 0.5f, 9, b.transform).GetComponent<SpriteRenderer>();
        ExtraFx.Sheet arms = ExtraFx.Get("vhand");                  // shadowy arms reaching out of the ground (pixfang)
        if (arms != null)
        {
            b.sr.sprite = arms.frames[claw && arms.frames.Length > 1 ? 1 : 0];
            b.sr.color = Color.white;
            b.sr.transform.localScale = Vector3.one * ArmHeight * arms.ppu / arms.h * Random.Range(0.85f, 1.1f);
        }
        else if (PixelDraw.Dress(b.sr, "hand", Size, 7f)) b.sr.color = Color.white;
        b.sr.flipX = flip;
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        if (t >= life) { Destroy(gameObject); return; }
        // bursts up from the ground (grows from its base), sinks back at the end
        float up = Mathf.Min(Mathf.Clamp01(t / 0.08f), Mathf.Clamp01((life - t) / 0.12f));
        transform.localScale = new Vector3(1f, up, 1f);
        transform.position = new Vector3(transform.position.x, transform.position.y, 0f);
    }
}

// A tiny jagged spark that hugs a body for a split second (the storm demon's Super Saiyan 2 crackle).
// It moves with the body, flickers, and is gone in ~0.08s.
public class Spark : MonoBehaviour
{
    float life, t;
    readonly List<SpriteRenderer> parts = new List<SpriteRenderer>();
    readonly List<float> baseA = new List<float>();
    static readonly Color Blue = new Color(0.55f, 0.85f, 1f), Gold = new Color(1f, 0.92f, 0.45f);

    public static void Spawn(Transform body) { SpawnOn(body, 0.42f, 0.5f, 0.05f, 1f, Random.value < 0.7f ? Blue : Gold); }

    // a spark on the edge of an ellipse (rx, ry) around `parent`; `size` scales its length (not its thickness)
    public static void SpawnOn(Transform parent, float rx, float ry, float yOff, float size, Color c)
    {
        Spark s = new GameObject("Spark").AddComponent<Spark>();
        s.transform.SetParent(parent, false);
        s.life = Random.Range(0.05f, 0.1f);

        // start somewhere on the edge, run roughly along it with a couple of sharp kinks
        float ang = Random.value * Mathf.PI * 2f;
        Vector2 p = new Vector2(Mathf.Cos(ang) * rx, Mathf.Sin(ang) * ry + yOff);
        Vector2 dir = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));
        if (Random.value < 0.5f) dir = -dir;
        dir = (dir + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(-0.2f, 0.6f)).normalized;   // sometimes flicks outward
        int segs = Random.Range(2, 4);
        float seg = Random.Range(0.09f, 0.14f) * size;
        Vector2 n = new Vector2(-dir.y, dir.x);
        for (int i = 0; i < segs; i++)
        {
            Vector2 q = p + dir * seg + n * (i % 2 == 0 ? 1f : -1f) * Random.Range(0.05f, 0.1f) * size;
            s.Segment(p, q, new Color(c.r, c.g, c.b, 0.45f), 0.08f, 12);      // glow
            s.Segment(p, q, Color.Lerp(c, Color.white, 0.7f), 0.035f, 13);    // bright core
            p = q;
        }
    }

    void Segment(Vector2 a, Vector2 b, Color c, float width, int order)
    {
        Vector2 d = b - a;
        GameObject g = SpriteFactory.Make("SparkBit", SpriteFactory.Square, c, new Vector2(d.magnitude + width * 0.5f, width), order, transform);
        g.transform.localPosition = (a + b) / 2f;
        g.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        parts.Add(g.GetComponent<SpriteRenderer>());
        baseA.Add(c.a);
    }

    void Update()
    {
        t += Time.deltaTime;
        if (t >= life) { Destroy(gameObject); return; }
        bool on = Random.value > 0.25f;             // blinks while it lives
        for (int i = 0; i < parts.Count; i++)
        {
            Color c = parts[i].color;
            c.a = on ? baseA[i] : 0f;
            parts[i].color = c;
        }
    }
}
