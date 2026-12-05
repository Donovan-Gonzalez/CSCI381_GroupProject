using System.Collections.Generic;
using UnityEngine;

// Soul Banner ghosts. They float through everything (no physics) and enemies ignore them.
//   Soldier : chases the nearest enemy, hits it every 0.5s, fades after its lifetime
//   Bomber  : (Fire) chases, then explodes on contact - area damage + burn
//   Thrall  : (Ice) raised from a killed enemy; walks slowly to the nearest enemy, slows everything
//             around it, then shatters (on contact or when time runs out) - area damage + slow
public class SpiritGhost : MonoBehaviour
{
    public enum Kind { Soldier, Bomber, Thrall }
    public static readonly List<SpiritGhost> All = new List<SpiritGhost>();

    public const int MaxThralls = 4;
    const float BombRadius = 1.2f, BombDamage = 12f;
    const float ThrallRadius = 1.5f, ThrallDamage = 15f, ThrallSpeed = 2.5f, ThrallLife = 3f;

    public Kind kind;
    float damage, speed, life, hitCd, auraT;
    List<Attr> attrs;
    Color color;
    SpriteRenderer sr;
    bool drawn;          // colored pixel art: shown in its own colors, not tinted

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
        g.speed = k == Kind.Thrall ? ThrallSpeed : speed;
        g.life = k == Kind.Thrall ? ThrallLife : life;
        g.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
        g.color = color;
        float size = k == Kind.Thrall ? 0.75f : 0.55f;
        g.sr = SpriteFactory.Make("Body", SpriteFactory.Circle, color, Vector2.one * size, 11, go.transform).GetComponent<SpriteRenderer>();
        // wailing ghost / flaming skull (Fire) / ice wraith (Ice); the old atlas ghost if those fail
        string art = k == Kind.Bomber ? "skull" : k == Kind.Thrall ? "ice" : "ghost";
        g.drawn = PixelDraw.Dress(g.sr, art, k == Kind.Bomber ? 0.95f : size * 2f, k == Kind.Bomber ? 10f : 3f);
        if (!g.drawn) PixelFx.Dress(g.sr, Fx.Ghost, size * 1.9f, 4f);
        if (PixelFx.Play(Fx.MagicBurst, pos, 0.8f, new Color(color.r, color.g, color.b, 0.9f), 16f, 18) == null)
            FadeSprite.Spawn(pos, Vector2.one * 0.9f, new Color(color.r, color.g, color.b, 0.5f), 0.25f, true);
    }

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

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

            if (Vector2.Distance(p, tp) <= target.radius + 0.4f)
            {
                if (kind == Kind.Bomber) { Burst(BombRadius, BombDamage, new Color(1f, 0.55f, 0.2f)); return; }
                if (kind == Kind.Thrall) { Burst(ThrallRadius, ThrallDamage, new Color(0.6f, 0.9f, 1f)); return; }
                if (hitCd <= 0f) { target.Damage(damage, attrs); hitCd = 0.5f; }
            }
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
        if (drawn) sr.color = new Color(1f, 1f, 1f, kind == Kind.Bomber ? Mathf.Min(1f, a + 0.25f) : a + 0.1f);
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