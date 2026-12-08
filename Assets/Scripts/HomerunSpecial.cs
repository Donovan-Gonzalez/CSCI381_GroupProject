using System.Collections.Generic;
using UnityEngine;

// Hammer Homerun special (E charges the hammer with the combo; the next catch fires one of these).
// Damage scales with the bases spent (PerBase each). At a full HOME RUN (4 bases): hit-stop, screen shake, big text.
//   no element : Golden Ray  - a very fast golden ball that ricochets from enemy to enemy (bases + 1 hits)
//   Fire       : Meteor      - drops from the sky onto the nearest enemy in front, explodes, leaves the ground burning
//   Ice        : Ice Fan     - 5 piercing ice shards in a fan (half damage each)
//   Shock      : Thunder     - lightning strikes (bases + 1) enemies from the sky
//   Poison     : Toxic Bomb  - a venom bomb lands on the target and leaves a big toxic pool
//   Void       : Black Hole  - the ball flies out, opens a big black hole that drags everyone in, then implodes
public static class HomerunSpecial
{
    public const float PerBase = 15f;

    public static void Launch(HeroController hero, Vector2 from, Vector2 dir, FunctionDef f)
    {
        int bases = Mathf.Max(1, hero.ConsumeHomerunCharge());
        bool full = bases >= HomerunBall.MaxCombo;
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
        Color gold = new Color(1f, 0.85f, 0.3f);

        if (full)
        {
            RoomDirector.HitStop(0.1f);
            RoomDirector.Shake(0.25f, 0.3f);
            HudView.FloatBig((Vector3)from + Vector3.up * 1.4f, "HOME RUN!!", gold, 40);
            if (ExtraFx.Play("crit", from, Vector2.one * 3f, 0f, 19, false) == null)
                PixelFx.Play(Fx.MagicBurst, from, 2.2f, gold, 16f, 18);
            for (int i = 0; i < 12; i++)
                PixelFx.Dot(from, Random.insideUnitCircle.normalized * Random.Range(2f, 4.5f), 0f, 0.5f, gold,
                            new Color(1f, 0.6f, 0.1f, 0f), 0.14f, 0.03f);
        }
        else HudView.Float((Vector3)from + Vector3.up * 1.2f, "SPECIAL x" + bases, gold);

        if (f.attrs.Contains(Attr.Fire)) Meteor.Spawn(from, dir, PerBase * bases, f.attrs);
        else if (f.attrs.Contains(Attr.Frozen)) IceFan(from, dir, PerBase * bases * 0.5f, f.attrs);
        else if (f.attrs.Contains(Attr.Shock)) Thunder.Spawn(from, PerBase * bases * 0.6f, bases + 1, f.attrs);
        else if (f.attrs.Contains(Attr.Poison)) ToxicBomb.Spawn(from, dir, PerBase * bases * 0.6f, f.attrs);
        else if (f.attrs.Contains(Attr.Void)) VoidBall.Spawn(from, dir, PerBase * bases, f.attrs);
        else GoldenRay.Spawn(from, PerBase, bases + 1, f.attrs);
    }

    static void IceFan(Vector2 from, Vector2 dir, float damage, List<Attr> attrs)
    {
        Sprite[] shard = PixelFx.Frames(Fx.IceShard);
        float baseAng = Mathf.Atan2(dir.y, dir.x);
        for (int i = 0; i < 5; i++)
        {
            float a = baseAng + (i - 2) * 15f * Mathf.Deg2Rad;      // 60 degree fan
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            BoltProjectile b = BoltProjectile.Create(from + d * 0.4f, d, 15f, damage, attrs, 0.2f, true,
                                                     CombatData.AttrColor(Attr.Frozen), 99, 0f, ShotLook.Orb);
            if (shard != null) b.Restyle(shard[0], 1.3f, -90f);     // the shard picture points up
        }
        PixelFx.Frost(from, 8, 1f);
    }
}

// A very fast golden ball that ricochets: hits `hits` times, each time jumping to the nearest enemy it hasn't hit
// (if it's the only one left, it bounces off and comes back to the same one).
public class GoldenRay : MonoBehaviour
{
    const float Speed = 25f;
    float damage;
    int hitsLeft;
    List<Attr> attrs;
    FoeController target;
    readonly HashSet<FoeController> done = new HashSet<FoeController>();
    float awayT, life = 3f, trailT;
    Vector2 awayDir;

    public static void Spawn(Vector2 from, float damage, int hits, List<Attr> attrs)
    {
        GameObject go = new GameObject("GoldenRay");
        go.transform.position = from;
        GoldenRay g = go.AddComponent<GoldenRay>();
        g.damage = damage;
        g.hitsLeft = hits;
        g.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
        Color gold = new Color(1f, 0.85f, 0.3f);
        SpriteRenderer sr = SpriteFactory.Make("Core", SpriteFactory.Circle, gold, Vector2.one * 0.45f, 16, go.transform).GetComponent<SpriteRenderer>();
        if (PixelFx.Dress(sr, Fx.Orb, 0.75f, 14f)) sr.color = gold;
        g.target = g.Next(from);
    }

    FoeController Next(Vector2 p)
    {
        FoeController best = null, any = null;
        float bd = float.MaxValue, ad = float.MaxValue;
        foreach (FoeController f in FoeController.All)
        {
            if (f == null || f.IsDead) continue;
            float d = Vector2.Distance(p, f.transform.position);
            if (d < ad) { ad = d; any = f; }
            if (!done.Contains(f) && d < bd) { bd = d; best = f; }
        }
        if (best == null) { done.Clear(); best = any; }      // everyone's been hit once: start over
        return best;
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        life -= dt;
        Vector2 p = transform.position;

        // a golden streak behind it
        trailT -= dt;
        if (trailT <= 0f)
        {
            trailT = 0.015f;
            PixelFx.Dot(p, Vector2.zero, 0f, 0.25f, new Color(1f, 0.9f, 0.45f), new Color(1f, 0.6f, 0.1f, 0f), 0.2f, 0.04f);
        }

        if (target == null || target.IsDead) target = Next(p);
        if (target == null || hitsLeft <= 0 || life <= 0f) { Vanish(p); return; }

        if (awayT > 0f) { awayT -= dt; transform.position = p + awayDir * Speed * 0.6f * dt; return; }

        Vector2 tp = target.transform.position;
        Vector2 to = tp - p;
        float step = Speed * dt;
        if (to.magnitude <= step + target.radius)
        {
            target.Damage(damage, attrs);
            PixelFx.Play(Fx.HitSpark, tp, 1.1f, new Color(1f, 0.85f, 0.3f), 18f, 18);
            hitsLeft--;
            done.Add(target);
            FoeController prev = target;
            target = Next(tp);
            if (target == prev)                       // only one enemy left: bounce off it, then come back
            {
                awayDir = (p - tp).sqrMagnitude > 0.0001f ? (p - tp).normalized : Random.insideUnitCircle.normalized;
                awayT = 0.12f;
            }
            transform.position = tp - to.normalized * (target != null ? target.radius : 0f);
            return;
        }
        transform.position = p + to.normalized * step;
    }

    void Vanish(Vector2 p)
    {
        PixelFx.Play(Fx.Sparkle, p, 1.2f, new Color(1f, 0.85f, 0.3f), 14f, 18);
        Destroy(gameObject);
    }
}

// Fire Homerun special: a meteor drops straight down out of the sky onto the nearest enemy in front (a shadow marks
// the spot first). Everything within 0.9 of the impact takes full damage, up to 1.6 takes half, and the ground keeps burning for 2s.
public class Meteor : MonoBehaviour
{
    const float FallTime = 0.45f, Height = 7f, CoreRadius = 0.9f, BlastRadius = 1.6f;
    const float ClipImpact = 10f / 15f;     // the meteor clip (pixfang) hits the ground on its 10th frame at 15 fps
    float damage, t, fall = FallTime;
    bool clip;                              // the animated meteor clip plays the whole fall + explosion
    Vector2 ground;
    List<Attr> attrs;
    Transform rock;
    SpriteRenderer shadow;

    public static void Spawn(Vector2 from, Vector2 dir, float damage, List<Attr> attrs)
    {
        // aim: the nearest enemy roughly in front, else 4 units ahead
        Vector2 at = from + dir.normalized * 4f;
        float best = float.MaxValue;
        foreach (FoeController f in FoeController.All)
        {
            if (f == null || f.IsDead) continue;
            Vector2 to = (Vector2)f.transform.position - from;
            if (to.magnitude > 9f || Vector2.Dot(to.normalized, dir.normalized) < 0.3f) continue;
            if (to.magnitude < best) { best = to.magnitude; at = f.transform.position; }
        }
        Vector2 c = RoomDirector.Center;
        at.x = Mathf.Clamp(at.x, c.x - RoomDirector.RoomW / 2f + 1f, c.x + RoomDirector.RoomW / 2f - 1f);
        at.y = Mathf.Clamp(at.y, c.y - RoomDirector.RoomH / 2f + 1f, c.y + RoomDirector.RoomH / 2f - 1f);

        GameObject go = new GameObject("Meteor");
        go.transform.position = at;
        Meteor m = go.AddComponent<Meteor>();
        m.ground = at;
        m.damage = damage;
        m.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();

        // the animated clip: a meteor streaks down at an angle, explodes and leaves smoke
        bool flip = Random.value < 0.5f;
        if (ExtraFx.Play("meteor", at, new Vector2(flip ? -BlastRadius * 2f : BlastRadius * 2f, BlastRadius * 2f), 0f, 17, false) != null)
        {
            m.clip = true;
            m.fall = ClipImpact;
            return;
        }
        // shadow on the ground that grows as the meteor comes down
        m.shadow = SpriteFactory.Make("Shadow", SpriteFactory.Circle, new Color(0f, 0f, 0f, 0.35f), Vector2.one * 0.4f, 3, go.transform)
                                .GetComponent<SpriteRenderer>();
        // the meteor: a dark rock with its flames trailing up (drawn falling straight down)
        SpriteRenderer sr = SpriteFactory.Make("Rock", SpriteFactory.Circle, new Color(1f, 0.5f, 0.15f), Vector2.one * 0.9f, 17, go.transform)
                                         .GetComponent<SpriteRenderer>();
        PixelDraw.Dress(sr, "meteor", 2.2f, 12f);
        m.rock = sr.transform;
        m.rock.localPosition = new Vector3(0f, Height, 0f);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        if (clip) { if (t >= fall) Impact(); return; }
        float k = Mathf.Clamp01(t / FallTime);
        // speeds up as it falls; the picture's rock sits low in the frame, so lift it a bit to land on the spot
        rock.localPosition = new Vector3(0f, Height * (1f - k * k) + 0.55f, 0f);
        shadow.transform.localScale = Vector3.one * Mathf.Lerp(0.4f, BlastRadius * 1.4f, k);
        shadow.color = new Color(0f, 0f, 0f, 0.2f + 0.3f * k);
        if (Random.value < 0.7f) PixelFx.Embers((Vector2)rock.position + Vector2.up * 0.6f, 1, 0.4f);
        if (k < 1f) return;
        Impact();
    }

    void Impact()
    {

        foreach (FoeController f in new List<FoeController>(FoeController.All))
        {
            if (f == null || f.IsDead) continue;
            float d = Vector2.Distance(ground, f.transform.position) - f.radius;
            if (d <= CoreRadius) f.Damage(damage, attrs);
            else if (d <= BlastRadius) f.Damage(damage * 0.5f, attrs);
        }
        if (!clip)        // the clip already shows the blast
        {
            if (!PixelFx.Burst(attrs, ground, BlastRadius, new Color(1f, 0.5f, 0.15f)))
                FadeSprite.Spawn(ground, Vector2.one * BlastRadius * 2f, new Color(1f, 0.5f, 0.15f, 0.6f), 0.3f, true);
            PixelFx.RockBurst(ground, 8, 1f, false);
        }
        PixelFx.Embers(ground, 10, 1.2f);
        RoomDirector.Shake(0.18f, 0.25f);
        AreaStrike.SpawnFire(ground, 1.5f, 2f, 0.4f, 3f, new List<Attr> { Attr.Fire });     // burning ground
        Destroy(gameObject);
    }
}

// where a special shot aims: the nearest enemy roughly in front, else `ahead` units ahead (kept inside the room)
public static class SpecialAim
{
    public static Vector2 Point(Vector2 from, Vector2 dir, float ahead)
    {
        Vector2 at = from + dir.normalized * ahead;
        float best = float.MaxValue;
        foreach (FoeController f in FoeController.All)
        {
            if (f == null || f.IsDead) continue;
            Vector2 to = (Vector2)f.transform.position - from;
            if (to.magnitude > 9f || Vector2.Dot(to.normalized, dir.normalized) < 0.3f) continue;
            if (to.magnitude < best) { best = to.magnitude; at = f.transform.position; }
        }
        Vector2 c = RoomDirector.Center;
        at.x = Mathf.Clamp(at.x, c.x - RoomDirector.RoomW / 2f + 1f, c.x + RoomDirector.RoomW / 2f - 1f);
        at.y = Mathf.Clamp(at.y, c.y - RoomDirector.RoomH / 2f + 1f, c.y + RoomDirector.RoomH / 2f - 1f);
        return at;
    }
}

// Shock special: bolts come down on (bases + 1) enemies one after another (the nearest ones first;
// with fewer enemies the bolts go round again). Each bolt: full damage on its target, half within 0.9.
public class Thunder : MonoBehaviour
{
    const float Gap = 0.12f, ImpactDelay = 0.29f;     // the strike clip lands ~0.29s after it starts
    float damage, t;
    int left;
    List<Attr> attrs;
    readonly List<FoeController> order = new List<FoeController>();
    readonly List<KeyValuePair<float, Vector2>> pending = new List<KeyValuePair<float, Vector2>>();
    int next;
    float nextT;

    public static void Spawn(Vector2 from, float damage, int bolts, List<Attr> attrs)
    {
        Thunder th = new GameObject("Thunder").AddComponent<Thunder>();
        th.damage = damage; th.left = bolts;
        th.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
        foreach (FoeController f in FoeController.All) if (f != null && !f.IsDead) th.order.Add(f);
        th.order.Sort((a, b) => Vector2.Distance(from, a.transform.position).CompareTo(Vector2.Distance(from, b.transform.position)));
        if (th.order.Count == 0) { Destroy(th.gameObject); return; }
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        order.RemoveAll(f => f == null || f.IsDead);
        if (left > 0 && t >= nextT && order.Count > 0)
        {
            FoeController f = order[next++ % order.Count];
            Vector2 at = f.transform.position;
            if (ExtraFx.Play("strike", at, Vector2.one, 0f, 19, false) == null)
                Zap.Spawn(at + Vector2.up * 6f, at, ElementProcs.ShockColor);
            pending.Add(new KeyValuePair<float, Vector2>(t + ImpactDelay, at));
            left--;
            nextT = t + Gap;
        }
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (t < pending[i].Key) continue;
            Vector2 at = pending[i].Value;
            pending.RemoveAt(i);
            foreach (FoeController f in new List<FoeController>(FoeController.All))
            {
                if (f == null || f.IsDead) continue;
                float d = Vector2.Distance(at, f.transform.position) - f.radius;
                if (d <= 0.3f) f.Damage(damage, attrs);
                else if (d <= 0.9f) f.Damage(damage * 0.5f, attrs);
            }
            RoomDirector.Shake(0.07f, 0.1f);
        }
        if (left <= 0 && pending.Count == 0) Destroy(gameObject);
        if (order.Count == 0 && pending.Count == 0) Destroy(gameObject);
    }
}

// Poison special: a venom bomb arcs onto the target, bursts (damage within 1.5) and leaves a big toxic pool for 5s.
public class ToxicBomb : MonoBehaviour
{
    const float Flight = 0.45f, Burst = 1.5f, PoolRadius = 2.4f, PoolLife = 5f;
    Vector2 from, to;
    float damage, t;
    List<Attr> attrs;
    Transform ball;

    public static void Spawn(Vector2 from, Vector2 dir, float damage, List<Attr> attrs)
    {
        ToxicBomb b = new GameObject("ToxicBomb").AddComponent<ToxicBomb>();
        b.from = from; b.to = SpecialAim.Point(from, dir, 4f);
        b.damage = damage;
        b.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
        b.ball = SpriteFactory.Make("Venom", SpriteFactory.Circle, ElementProcs.PoisonColor, Vector2.one * 0.5f, 17, b.transform).transform;
        b.transform.position = from;
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / Flight);
        transform.position = Vector2.Lerp(from, to, k);
        ball.localPosition = new Vector3(0f, Mathf.Sin(k * Mathf.PI) * 1.6f, 0f);      // a lob
        if (Random.value < 0.6f) PixelFx.Dot(ball.position, Vector2.down * 0.8f, 0f, 0.3f, ElementProcs.PoisonColor, new Color(0.3f, 0.6f, 0.2f, 0f), 0.12f, 0.04f);
        if (k < 1f) return;
        foreach (FoeController f in new List<FoeController>(FoeController.All))
            if (f != null && !f.IsDead && Vector2.Distance(to, f.transform.position) - f.radius <= Burst) f.Damage(damage, attrs);
        SpriteRenderer fx = ExtraFx.Play("boom", to, Vector2.one * Burst * 1.4f, 0f, 18, false);
        if (fx != null) fx.color = new Color(0.6f, 1f, 0.45f);
        PoisonPool.Spawn(to, PoolRadius, PoolLife);
        RoomDirector.Shake(0.1f, 0.15f);
        Destroy(gameObject);
    }
}

// Black Hole special: the ball flies out as a small black hole, then opens into a big one (radius 3.2) that drags
// everything in for 1.6s and implodes: full damage to everyone still within 3.
public class VoidBall : MonoBehaviour
{
    const float Speed = 9f, OpenFor = 1.6f, BigRadius = 3.2f, Implode = 3f;
    Vector2 to;
    float damage, t;
    bool open;
    List<Attr> attrs;
    SpriteRenderer art;

    public static void Spawn(Vector2 from, Vector2 dir, float damage, List<Attr> attrs)
    {
        VoidBall v = new GameObject("VoidBall").AddComponent<VoidBall>();
        v.transform.position = from;
        v.to = SpecialAim.Point(from, dir, 4f);
        v.damage = damage;
        v.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
        v.art = ExtraFx.Play("hole2", from, Vector2.one * 0.9f, 0f, 17, true, v.transform);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        if (!open)
        {
            Vector2 p = Vector2.MoveTowards(transform.position, to, Speed * dt);
            transform.position = p;
            if (Vector2.Distance(p, to) > 0.05f) return;
            open = true;
            if (art != null) art.enabled = false;
            BlackHole.Spawn(to, BigRadius, OpenFor, 6f);
            return;
        }
        t += dt;
        if (t < OpenFor) return;
        foreach (FoeController f in new List<FoeController>(FoeController.All))
            if (f != null && !f.IsDead && Vector2.Distance(to, f.transform.position) - f.radius <= Implode) f.Damage(damage, attrs);
        SpriteRenderer fx = ExtraFx.Play("crit", to, Vector2.one * 3.5f, 0f, 19, false);
        if (fx != null) fx.color = ElementProcs.VoidColor;
        RoomDirector.Shake(0.15f, 0.2f);
        Destroy(gameObject);
    }
}
