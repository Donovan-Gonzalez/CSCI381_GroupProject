using System.Collections.Generic;
using UnityEngine;

// A projectile. Friendly ones (arrows, knives, sword waves, thrown axes) hurt foes;
// hostile ones (arrows, magic orbs) hurt the hero.
// The collider lives on the root object; the picture is a child so it can be stretched / rotated / spun.
public class BoltProjectile : MonoBehaviour
{
    bool friendly;
    float damage;
    List<Attr> attrs = new List<Attr>();
    int pierce;
    float falloff = 1f;      // damage multiplier after each enemy a piercing shot goes through
    float aoe;
    float life = 3.5f;
    readonly HashSet<FoeController> alreadyHit = new HashSet<FoeController>();

    Rigidbody2D rb;
    Transform visual;
    bool spin;

    // boomerang (Axe Throw): flies out `outDist`, then homes back to `owner`
    bool boomerang;
    bool returning;
    float outDist;
    float travelled;
    float speed;
    Transform owner;

    // Sorcerer extras
    public bool Friendly { get { return friendly; } }
    float growth;                 // Arcane Orb: damage multiplier reached after flying `growDist` (0 = off)
    float growDist;
    float flown;                  // distance flown so far
    Vector3 baseScale;
    FoeController homing;         // Arcane Barrage: steers toward this enemy
    float splash;                 // Arcane Orb: on hit, nearby enemies take this fraction of the hit's damage
    float splashRadius;
    Color splashColor;

    // Old signature, still used by enemies: a round orb.
    public static BoltProjectile Spawn(Vector2 pos, Vector2 dir, float speed, float damage, List<Attr> attrs, float radius,
                                       bool friendly, Color color, int pierce, float aoe)
    {
        return Create(pos, dir, speed, damage, attrs, radius, friendly, color, pierce, aoe, ShotLook.Orb);
    }

    // enemy shots remember who fired them (the Fire Soul Drain shield burns the shooter)
    FoeController source;
    public BoltProjectile SetSource(FoeController f) { source = f; return this; }

    public static BoltProjectile Create(Vector2 pos, Vector2 dir, float speed, float damage, List<Attr> attrs, float radius,
                                        bool friendly, Color color, int pierce, float aoe, ShotLook look)
    {
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;

        GameObject go = new GameObject(friendly ? "HeroShot" : "Bolt");
        go.transform.position = pos;

        // pixel art first (arrows, daggers, hammers, bones, glowing orbs...); the old circles / Kenney tiles are the fallback
        GameObject vis = PixelFx.ProjectileVisual(look, radius, color, attrs, dir, go.transform);
        if (vis == null)
        {
            Sprite sp = SpriteFactory.Circle;
            Vector2 size = new Vector2(radius * 2f, radius * 2f);
            switch (look)
            {
                case ShotLook.Arrow: sp = SpriteFactory.Square; size = new Vector2(0.6f, 0.09f); break;
                case ShotLook.Knife: sp = SpriteFactory.Square; size = new Vector2(0.42f, 0.13f); break;
                case ShotLook.Crescent: sp = SpriteFactory.Crescent; size = new Vector2(radius * 1.4f, radius * 3.4f); break;
                case ShotLook.Axe: sp = SpriteFactory.Square; size = new Vector2(radius * 1.4f, radius * 1.4f); break;
            }

            // arrows / knives / thrown axes use the Kenney weapon tiles (they point up-right, so turn them -45 degrees)
            Sprite tile = null;
            switch (look)
            {
                case ShotLook.Arrow: tile = SpriteFactory.Tile(SpriteFactory.TileArrow); size = Vector2.one * 0.9f; break;
                case ShotLook.Knife: tile = SpriteFactory.Tile(SpriteFactory.TileDagger); size = Vector2.one * 0.8f; break;
                case ShotLook.Axe: tile = SpriteFactory.Tile(SpriteFactory.TileAxe); size = Vector2.one * Mathf.Max(0.9f, radius * 3f); break;
            }
            if (tile != null) { sp = tile; color = Color.white; }

            vis = SpriteFactory.Make("Visual", sp, color, size, 15, go.transform);
            vis.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - (tile != null ? 45f : 0f));
        }

        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = radius;

        BoltProjectile b = go.AddComponent<BoltProjectile>();
        PixelFx.AttachTrail(go, look, attrs, color);      // embers / frost / wind / sparkles behind the shot
        b.friendly = friendly;
        b.damage = damage;
        if (attrs != null) b.attrs = new List<Attr>(attrs);
        b.pierce = pierce;
        b.aoe = aoe;
        b.rb = rb;
        b.visual = vis.transform;
        b.speed = speed;
        b.spin = (look == ShotLook.Axe);

        rb.linearVelocity = dir * speed;
        b.baseScale = vis.transform.localScale;
        b.look = look;
        // the hero's arrows and bullets: pixfang arrow / bullet tracer (the element trail stays)
        if (friendly && look == ShotLook.Arrow) b.Reskin("arrow", ArrowScale, Color.white);
        else if (friendly && look == ShotLook.Bullet) b.Reskin("tracer", 0.55f, Color.white);
        // thrown / shot weapons carrying an element shed that element's particles as they fly (easier to see than the trail)
        b.elemTrail = friendly && look != ShotLook.Orb && ExtraFx.Elemental(attrs);
        return b;
    }

    // swap the shot's picture (Homerun ice fan: ice shards). turn = rotation so the picture's front points along the flight
    // swaps the picture for an animated pixfang sheet (head first, keeps pointing where it flies - homing shots curve)
    bool faceFlight;
    float turnOffset;        // picture angle minus flight angle, kept while it turns (TurnWithFlight)
    ShotLook look;
    bool elemTrail;
    float elemT;

    void ElementTrail(float dt)
    {
        if ((elemT -= dt) > 0f) return;
        elemT = 0.025f;
        Vector2 p = (Vector2)transform.position + Random.insideUnitCircle * 0.08f;
        Vector2 back = -rb.linearVelocity.normalized * 0.6f;
        if (attrs.Contains(Attr.Fire)) PixelFx.Embers(p, 1, 0.1f);
        else if (attrs.Contains(Attr.Frozen)) { PixelFx.Frost(p, 1, 0.05f); PixelFx.Dot(p, back, 0f, 0.35f, new Color(0.85f, 0.97f, 1f), new Color(0.5f, 0.8f, 1f, 0f), 0.09f, 0.03f); }
        else if (attrs.Contains(Attr.Shock)) PixelFx.Dot(p, Random.insideUnitCircle * 2.5f, 0f, 0.15f, Color.white, new Color(1f, 0.95f, 0.45f, 0f), 0.1f, 0.02f);
        else if (attrs.Contains(Attr.Poison)) PixelFx.Dot(p, new Vector2(0f, -0.5f), -2f, 0.4f, new Color(0.7f, 1f, 0.35f), new Color(0.3f, 0.65f, 0.1f, 0f), 0.1f, 0.04f);
        else if (attrs.Contains(Attr.Void)) PixelFx.Dot(p, back, 0f, 0.4f, ElementProcs.VoidColor, new Color(0.1f, 0.05f, 0.2f, 0f), 0.12f, 0.03f);
    }
    public void Reskin(string sheet, float scale, Color tint)
    {
        Vector2 v = rb.linearVelocity;
        SpriteRenderer sr2 = ExtraFx.Play(sheet, transform.position, Vector2.one * scale, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg, 15, true, transform);
        if (sr2 == null) return;
        sr2.color = tint;
        if (visual != null) Destroy(visual.gameObject);
        visual = sr2.transform;
        baseScale = visual.localScale;
        faceFlight = true;
    }

    // the Sword Wave: a crescent with trailing arms in three layers - a dark body and a light band in the element's
    // colour, and a white core - so one picture works for every element (white when it has none)
    public void WaveSkin(Color col, float scale)
    {
        if (ExtraFx.Get("wave_body") == null) return;
        Transform box = new GameObject("WaveVis").transform;
        box.SetParent(transform, false);
        string[] keys = { "wave_body", "wave_light", "wave_core" };
        Color[] cols = { col, Color.Lerp(col, Color.white, 0.55f), Color.white };
        for (int i = 0; i < 3; i++)
        {
            SpriteRenderer sr = ExtraFx.Play(keys[i], transform.position, Vector2.one, 0f, 15 + i, true, box);
            if (sr == null) continue;
            sr.color = cols[i];
            FxLoop l = sr.GetComponent<FxLoop>();
            if (l != null) l.FromStart();                      // the three layers animate in step
        }
        box.localScale = Vector3.one * scale;
        Vector2 v = rb.linearVelocity;
        box.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg);
        if (visual != null) Destroy(visual.gameObject);
        visual = box;
        baseScale = box.localScale;
        faceFlight = true;
    }

    public void Restyle(Sprite sprite, float scale, float turn)
    {
        if (visual == null || sprite == null) return;
        SpriteRenderer vsr = visual.GetComponent<SpriteRenderer>();
        if (vsr == null) return;
        FxLoop loop = visual.GetComponent<FxLoop>();
        if (loop != null) Destroy(loop);
        vsr.sprite = sprite;
        vsr.color = Color.white;
        visual.localScale = Vector3.one * scale;
        Vector2 v = rb.linearVelocity;
        visual.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg + turn);
        baseScale = visual.localScale;
    }

    // Poison staff glob: drips as it flies and leaves a toxic pool where it hits an enemy
    float poolRadius, poolLife, dripT;
    public void SetVenom(float radius, float life) { poolRadius = radius; poolLife = life; }

    public void SetFalloff(float k) { falloff = k > 0f ? k : 1f; }

    // Arcane Orb: hits harder the farther it flies (x1 at the hero, x`maxMult` after `dist`)
    public void SetGrowth(float maxMult, float dist)
    {
        growth = maxMult;
        growDist = Mathf.Max(0.1f, dist);
    }

    // Arcane Barrage: steer toward an enemy
    public void SetHoming(FoeController target) { homing = target; }

    // Arcane Orb: burst on hit, nearby enemies take `fraction` of the damage
    public void SetSplash(float fraction, float radius, Color color)
    {
        splash = fraction;
        splashRadius = radius;
        splashColor = color;
    }

    // Staff Deflect: an enemy shot becomes the hero's, flying the other way.
    // With a target it aims where that enemy will be when the shot arrives (like the Mage's orbs).
    public void Reflect(Vector2 dir, FoeController target, float newDamage, List<Attr> newAttrs, Color color)
    {
        friendly = true;
        damage = newDamage;
        attrs = newAttrs != null ? new List<Attr>(newAttrs) : new List<Attr>();
        alreadyHit.Clear();
        life = 3f;
        speed = Mathf.Max(speed, 8f) * 1.5f;    // comes back faster than it came in (8 -> 12)
        if (target != null && !target.IsDead)
        {
            Vector2 p = transform.position;
            Vector2 tp = target.transform.position;
            Rigidbody2D trb = target.GetComponent<Rigidbody2D>();
            Vector2 tv = trb != null ? trb.linearVelocity : Vector2.zero;
            dir = tp + tv * (Vector2.Distance(p, tp) / speed) - p;     // lead the target
        }
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
        rb.linearVelocity = dir * speed;
        gameObject.name = "HeroShot";
        SpriteRenderer sr = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        if (sr != null) sr.color = color;
    }

    float CurrentDamage()
    {
        if (growth <= 1f) return damage;
        float k = Mathf.Clamp01(flown / growDist);
        return damage * (1f + (growth - 1f) * k);
    }

    public static BoltProjectile SpawnBoomerang(Vector2 pos, Vector2 dir, float speed, float damage, List<Attr> attrs, float radius,
                                      Color color, float range, Transform owner)
    {
        BoltProjectile b = Create(pos, dir, speed, damage, attrs, radius, true, color, 999, 0f, ShotLook.Axe);
        b.boomerang = true;
        b.outDist = range;
        b.owner = owner;
        b.life = 6f;
        return b;
    }

    // hooks for weapon x element specials (KnightFx): per enemy hit, every frame in flight, when the axe turns, when it ends
    public System.Action<BoltProjectile, FoeController> onHitFoe;
    public bool noProcs;          // a knight special handles this shot's element itself (no generic chain / pool / black hole)
    public bool noPlace;          // Ember weapons: no generic poison pool / black hole (the shock chain still happens)
    public void Ignore(FoeController f) { if (f != null) alreadyHit.Add(f); }     // e.g. ice shards don't hit the enemy they broke on
    public void SetLife(float seconds) { life = seconds; }                         // short-lived shots (ice shards)
    public const float ArrowScale = 1.6f;          // the hero's arrows (was 1.3)
    public int PierceLeft { get { return pierce; } }
    public void SetPierce(int n) { pierce = n; }
    public float Speed { get { return speed; } }
    public void SetSpeed(float s) { speed = s; rb.linearVelocity = rb.linearVelocity.normalized * s; }
    public void Steer(Vector2 dir) { if (dir.sqrMagnitude > 0.0001f) rb.linearVelocity = dir.normalized * speed; }   // faces where it flies
    public void ScaleVisual(float k) { if (visual == null) return; visual.localScale *= k; baseScale = visual.localScale; }
    // flies back to `to` (the hero) right away, hitting enemies on the way - the void Knife Throw's knife coming home
    public void ReturnTo(Transform to) { boomerang = true; returning = true; owner = to; life = 3f; alreadyHit.Clear(); TurnWithFlight(); }

    // from now on the picture turns with the flight, keeping how it is drawn relative to it (a knife that ricochets / curves home)
    public void TurnWithFlight()
    {
        if (faceFlight || visual == null) return;
        Vector2 v = rb.linearVelocity;
        if (v.sqrMagnitude > 0.0001f) turnOffset = visual.eulerAngles.z - Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        faceFlight = true;
    }
    public System.Action<BoltProjectile, float> onFly;
    public System.Action<BoltProjectile> onTurn, onEnd;
    public bool Returning { get { return returning; } }
    public Vector2 Velocity { get { return rb.linearVelocity; } }
    bool ended;
    public void End()
    {
        if (ended) return;
        ended = true;
        if (onEnd != null) onEnd(this);
        Destroy(gameObject);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;

        if (spin && visual != null) visual.Rotate(0f, 0f, -900f * dt);

        flown += speed * dt;
        if (elemTrail) ElementTrail(dt);
        if (onFly != null) { onFly(this, dt); if (ended) return; }
        if (poolRadius > 0f && (dripT -= dt) <= 0f)
        {
            dripT = 0.07f;
            PixelFx.Dot((Vector2)transform.position + Random.insideUnitCircle * 0.08f, new Vector2(0f, -0.4f), -2f, 0.35f,
                        new Color(0.6f, 0.95f, 0.3f, 0.95f), new Color(0.3f, 0.65f, 0.1f, 0f), 0.08f, 0.04f);
        }
        if (growth > 1f && visual != null)      // the orb swells as it gets stronger
            visual.localScale = baseScale * (1f + 0.6f * Mathf.Clamp01(flown / growDist));

        if (homing != null && !homing.IsDead)   // turn toward the target (limited turn rate, so it curves)
        {
            Vector2 v = rb.linearVelocity;
            Vector2 want = ((Vector2)homing.transform.position - (Vector2)transform.position).normalized * speed;
            rb.linearVelocity = Vector2.Lerp(v, want, Mathf.Clamp01(dt * 7f)).normalized * speed;
        }
        if (faceFlight && visual != null)
        {
            Vector2 fv = rb.linearVelocity;
            if (fv.sqrMagnitude > 0.01f) visual.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(fv.y, fv.x) * Mathf.Rad2Deg + turnOffset);
        }

        if (boomerang)
        {
            if (!returning)
            {
                travelled += speed * dt;
                if (travelled >= outDist) StartReturn();
            }
            else
            {
                if (owner == null) { Destroy(gameObject); return; }
                Vector2 to = (Vector2)owner.position - (Vector2)transform.position;
                if (to.magnitude < 0.6f) { Destroy(gameObject); return; }
                rb.linearVelocity = to.normalized * speed * 1.25f;
            }
        }

        life -= dt;
        if (life <= 0f) End();
    }

    void StartReturn()
    {
        if (onTurn != null) { onTurn(this); if (ended) return; }
        returning = true;
        alreadyHit.Clear();          // the axe can hit the same enemy again on the way back
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (RoomDirector.State != GState.Playing) return;
        if (other.isTrigger) return;

        if (friendly)
        {
            FoeController foe = other.GetComponent<FoeController>();
            if (foe != null)
            {
                if (alreadyHit.Contains(foe)) return;
                alreadyHit.Add(foe);

                if (aoe > 0f)
                {
                    Explode();
                    Destroy(gameObject);
                    return;
                }

                float dmg = CurrentDamage();
                ElementProcs.Suppress = noProcs;
                bool placeWas = ElementProcs.NoPlace;
                ElementProcs.NoPlace = placeWas || noPlace;
                foe.Damage(dmg, attrs);
                ElementProcs.NoPlace = placeWas;
                ElementProcs.Suppress = false;
                Vector2 hv = rb.linearVelocity;
                if (look != ShotLook.Bullet || ExtraFx.Play("bulhit", transform.position, Vector2.one * 0.6f, Mathf.Atan2(hv.y, hv.x) * Mathf.Rad2Deg + 180f, 18, false) == null)
                    PixelFx.Play(Fx.HitSpark, transform.position, 0.8f, Color.white, 16f, 18);
                if (splash > 0f) Splash(foe, dmg);
                if (poolRadius > 0f) PoisonPool.Spawn(transform.position, poolRadius, poolLife);
                if (onHitFoe != null) onHitFoe(this, foe);
                if (pierce > 0) { pierce--; damage *= falloff; }
                else End();
            }
            else if (other.GetComponent<HeroController>() == null && other.GetComponent<RockPillar>() == null)   // the hero's own pillars don't block the hero's shots
            {
                if (boomerang) { if (!returning) StartReturn(); }   // bounce off the wall and come back
                else End();                                        // hit a wall
            }
        }
        else
        {
            HeroController hero = other.GetComponent<HeroController>();
            if (hero != null)
            {
                hero.Hit(damage, transform.position, source);
                PixelFx.Play(Fx.HitSpark, transform.position, 0.8f, Color.white, 16f, 18);
                Destroy(gameObject);
            }
            else if (other.GetComponent<FoeController>() == null)
            {
                Destroy(gameObject);      // hit a wall
            }
        }
    }

    // small burst around the enemy that was hit (that enemy already took the full hit)
    void Splash(FoeController hit, float dmg)
    {
        Vector2 p = transform.position;
        foreach (FoeController f in new List<FoeController>(FoeController.All))
        {
            if (f == null || f == hit || f.IsDead) continue;
            if (Vector2.Distance(p, f.transform.position) <= splashRadius + f.radius) f.Damage(dmg * splash, attrs);
        }
        if (PixelFx.Burst(attrs, p, splashRadius, splashColor)) return;
        Color c = splashColor; c.a = 0.55f;
        FadeSprite.Spawn(p, Vector2.one * splashRadius * 2f, c, 0.25f, true);
    }

    void Explode()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, aoe);
        foreach (Collider2D c in hits)
        {
            FoeController foe = c.GetComponent<FoeController>();
            if (foe != null) foe.Damage(damage, attrs);
        }
        if (PixelFx.Burst(attrs, transform.position, aoe, new Color(1f, 0.55f, 0.15f))) return;
        FadeSprite.Spawn(transform.position, new Vector2(aoe * 2f, aoe * 2f), new Color(1f, 0.55f, 0.15f, 0.6f), 0.35f, true);
    }
}