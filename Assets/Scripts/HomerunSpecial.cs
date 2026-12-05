using System.Collections.Generic;
using UnityEngine;

// Hammer Homerun special (E charges the hammer with the combo; the next catch fires one of these).
// Damage scales with the bases spent (PerBase each). At a full HOME RUN (4 bases): hit-stop, screen shake, big text.
//   no element : Golden Ray  - a very fast golden ball that ricochets from enemy to enemy (bases + 1 hits)
//   Fire       : Meteor      - drops from the sky onto the nearest enemy in front, explodes, leaves the ground burning
//   Ice        : Ice Fan     - 5 piercing ice shards in a fan (half damage each)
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
            PixelFx.Play(Fx.MagicBurst, from, 2.2f, gold, 16f, 18);
            for (int i = 0; i < 12; i++)
                PixelFx.Dot(from, Random.insideUnitCircle.normalized * Random.Range(2f, 4.5f), 0f, 0.5f, gold,
                            new Color(1f, 0.6f, 0.1f, 0f), 0.14f, 0.03f);
        }
        else HudView.Float((Vector3)from + Vector3.up * 1.2f, "SPECIAL x" + bases, gold);

        if (f.attrs.Contains(Attr.Fire)) Meteor.Spawn(from, dir, PerBase * bases, f.attrs);
        else if (f.attrs.Contains(Attr.Frozen)) IceFan(from, dir, PerBase * bases * 0.5f, f.attrs);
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
    float damage, t;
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
        float k = Mathf.Clamp01(t / FallTime);
        // speeds up as it falls; the picture's rock sits low in the frame, so lift it a bit to land on the spot
        rock.localPosition = new Vector3(0f, Height * (1f - k * k) + 0.55f, 0f);
        shadow.transform.localScale = Vector3.one * Mathf.Lerp(0.4f, BlastRadius * 1.4f, k);
        shadow.color = new Color(0f, 0f, 0f, 0.2f + 0.3f * k);
        if (Random.value < 0.7f) PixelFx.Embers((Vector2)rock.position + Vector2.up * 0.6f, 1, 0.4f);
        if (k < 1f) return;

        foreach (FoeController f in new List<FoeController>(FoeController.All))
        {
            if (f == null || f.IsDead) continue;
            float d = Vector2.Distance(ground, f.transform.position) - f.radius;
            if (d <= CoreRadius) f.Damage(damage, attrs);
            else if (d <= BlastRadius) f.Damage(damage * 0.5f, attrs);
        }
        if (!PixelFx.Burst(attrs, ground, BlastRadius, new Color(1f, 0.5f, 0.15f)))
            FadeSprite.Spawn(ground, Vector2.one * BlastRadius * 2f, new Color(1f, 0.5f, 0.15f, 0.6f), 0.3f, true);
        PixelFx.RockBurst(ground, 8, 1f, false);
        PixelFx.Embers(ground, 10, 1.2f);
        RoomDirector.Shake(0.18f, 0.25f);
        AreaStrike.SpawnFire(ground, 1.5f, 2f, 0.4f, 3f, new List<Attr> { Attr.Fire });     // burning ground
        Destroy(gameObject);
    }
}
