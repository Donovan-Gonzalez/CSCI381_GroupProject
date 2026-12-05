using System.Collections.Generic;
using UnityEngine;

// The Hammer's Homerun ball. Flies straight, bounces off walls and enemies (hitting them).
// When it comes back near the hero, the hero bats it at the nearest enemy: every catch in a row is a base
// (SINGLE, DOUBLE, TRIPLE, HOME RUN) and adds +20% damage (max +80%). Too many bounces or too long without a
// catch = dropped, combo lost. E spends the combo to charge the hammer: the next catch is a special shot
// (see HomerunSpecial). The ball's look follows the element: stone / fireball / ice ball.
public class HomerunBall : MonoBehaviour
{
    public const int MaxCombo = 4;
    public const float ComboStep = 0.2f;
    static readonly string[] Bases = { "SINGLE!", "DOUBLE!", "TRIPLE!", "HOME RUN!" };
    const float CatchRadius = 1.5f;

    public int Combo { get; private set; }

    HeroController hero;
    FunctionDef def;
    Color baseColor;
    Vector2 vel;
    float sinceCatch, sinceHit;
    int bounces;
    FoeController lastFoe;
    SpriteRenderer sr;

    public static HomerunBall Spawn(HeroController hero, FunctionDef f, Color color, Vector2 dir)
    {
        GameObject go = new GameObject("HomerunBall");
        go.transform.position = (Vector2)hero.transform.position + dir.normalized * 0.7f;
        HomerunBall b = go.AddComponent<HomerunBall>();
        b.hero = hero;
        b.def = f;
        b.baseColor = color;
        b.vel = dir.normalized * f.speed;
        b.sr = SpriteFactory.Make("Ball", SpriteFactory.Circle, color, Vector2.one * f.radius * 2f, 15, go.transform).GetComponent<SpriteRenderer>();
        b.Restyle();
        return b;
    }

    // 0 = no element (stone), 1 = fire (a burning ball), 2 = ice (frosted ball)
    int style = -1;
    int StyleOf(FunctionDef f)
    {
        if (f.attrs.Contains(Attr.Fire)) return 1;
        if (f.attrs.Contains(Attr.Frozen)) return 2;
        return 0;
    }

    void Restyle()
    {
        int want = StyleOf(def);
        if (want == style) return;
        style = want;
        FxTrail old = GetComponent<FxTrail>();
        if (old != null) Destroy(old);
        if (flame != null) { Destroy(flame.gameObject); flame = null; }

        bool art = PixelFx.Dress(sr, Fx.Ball, 1f, 0);
        ballK = art ? 1.6f : 1f;                                  // the ball picture is 0.625 units across
        ballTint = want == 1 ? new Color(1f, 0.62f, 0.35f) : want == 2 ? new Color(0.65f, 0.88f, 1f) : Color.white;
        if (want == 1)
        {
            // Fire: a flame streams off the back of the ball (rotated against its flight in Update)
            flame = SpriteFactory.Make("Flame", SpriteFactory.Circle, new Color(1f, 0.5f, 0.15f, 0.7f), Vector2.one * 0.5f, 14, transform).GetComponent<SpriteRenderer>();
            if (PixelFx.Dress(flame, Fx.FireSmall, 1.0f, 12f)) flame.color = Color.white;
        }
        if (art) PixelFx.AttachTrail(gameObject, ShotLook.Orb, def.attrs, baseColor);    // magic sparks / embers / frost behind it
    }
    SpriteRenderer flame;
    Color ballTint = Color.white;

    // the hero updates this every frame, so switching element changes the ball's attributes
    float ballK = 1f;

    public void SetDef(FunctionDef f, Color color) { def = f; baseColor = color; Restyle(); }

    // E: the combo is spent to charge the hammer
    public void SpendCombo() { Combo = 0; }

    float Damage() { return def.damage * (1f + ComboStep * Combo); }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        if (hero == null) { Destroy(gameObject); return; }
        float dt = Time.deltaTime;
        sinceCatch += dt;
        sinceHit += dt;

        Vector2 p = (Vector2)transform.position + vel * dt;
        float r = def.radius;

        // walls
        Vector2 c = RoomDirector.Center;
        float hx = RoomDirector.RoomW / 2f - r, hy = RoomDirector.RoomH / 2f - r;
        if (p.x < c.x - hx || p.x > c.x + hx) { vel.x = -vel.x; p.x = Mathf.Clamp(p.x, c.x - hx, c.x + hx); bounces++; }
        if (p.y < c.y - hy || p.y > c.y + hy) { vel.y = -vel.y; p.y = Mathf.Clamp(p.y, c.y - hy, c.y + hy); bounces++; }

        // enemies: hit and bounce off
        foreach (FoeController foe in new List<FoeController>(FoeController.All))
        {
            if (foe == null || foe.IsDead) continue;
            if (foe == lastFoe && sinceHit < 0.25f) continue;
            Vector2 fp = foe.transform.position;
            if (Vector2.Distance(p, fp) > r + foe.radius) continue;
            foe.Damage(Damage(), def.attrs);
            Vector2 n = (p - fp).sqrMagnitude > 0.0001f ? (p - fp).normalized : -vel.normalized;
            vel = Vector2.Reflect(vel, n);
            p = fp + n * (r + foe.radius + 0.05f);
            lastFoe = foe;
            sinceHit = 0f;
            bounces++;
            break;
        }

        transform.position = p;

        // catch: the ball is close and coming toward the hero
        Vector2 hp = hero.transform.position;
        if (sinceCatch > 0.35f && Vector2.Distance(p, hp) <= CatchRadius && Vector2.Dot(vel, hp - p) > 0f)
        {
            if (hero.HomerunCharged)
            {
                // charged hammer: this catch fires the special shot instead, the ball is used up
                FoeController target = Nearest(p);
                Vector2 sdir = target != null ? (Vector2)target.transform.position - p : p - hp;
                hero.PlayBatSwing(sdir);
                HomerunSpecial.Launch(hero, p, sdir, def);
                hero.OnBallDropped();
                Destroy(gameObject);
                return;
            }
            bool wasMax = Combo >= MaxCombo;
            Combo = Mathf.Min(Combo + 1, MaxCombo);
            bounces = 0;
            sinceCatch = 0f;
            FoeController aim = Nearest(p);
            Vector2 dir = aim != null ? (Vector2)aim.transform.position - p : p - hp;
            vel = dir.normalized * def.speed * (1f + 0.05f * Combo);
            lastFoe = null;
            hero.PlayBatSwing(dir);
            HudView.Float(p + Vector2.up * 0.6f, Bases[Combo - 1], new Color(1f, 0.85f, 0.3f));
            if (Combo >= MaxCombo && !wasMax) HudView.Float(hp + Vector2.up * 1.3f, "[" + HeroController.Special.Keys() + "] charge the hammer", new Color(1f, 0.85f, 0.3f));
        }

        // dropped
        if (bounces > def.count || sinceCatch > def.duration)
        {
            if (Combo > 0) HudView.Float(p + Vector2.up * 0.6f, "DROPPED", new Color(0.7f, 0.7f, 0.75f));
            hero.OnBallDropped();
            Destroy(gameObject);
            return;
        }

        // bigger and more golden with combo
        float k = (float)Combo / MaxCombo;
        sr.transform.localScale = Vector3.one * r * 2f * (1f + 0.5f * k) * ballK;
        sr.color = Color.Lerp(ballK > 1f ? ballTint : baseColor, new Color(1f, 0.85f, 0.3f), k * 0.7f);
        if (flame != null && vel.sqrMagnitude > 0.01f)       // the flame's top points away from where the ball is going
            flame.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-vel.y, -vel.x) * Mathf.Rad2Deg - 90f);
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