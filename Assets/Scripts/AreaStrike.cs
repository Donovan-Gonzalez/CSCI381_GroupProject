using System.Collections.Generic;
using UnityEngine;

// Arrow Rain: a zone on the ground that keeps raining arrows for `duration` seconds.
// Every `tick` seconds, every enemy inside takes damage (attributes / elements apply on each tick).
public class AreaStrike : MonoBehaviour
{
    float radius;
    float duration;
    float tick;
    float damage;
    float t;
    float tickT;
    float streakT;
    List<Attr> attrs;
    Color color;
    SpriteRenderer marker;
    SpriteRenderer rim;
    bool pixel;
    bool burning;       // fire ground (Homerun meteor): flames instead of arrows

    // Bow x element (EmberFx.BowRain): what falls into the zone instead of arrows. Damage ticks stay the same.
    public enum Style { Arrows, Meteors, Hail, Acid, Pillar }
    Style style = Style.Arrows;
    public bool noPlace;                // Ember: no generic poison pool / black hole on the ticks
    public int venom;                   // venom stacks added to every enemy on every tick (acid rain)
    const float MeteorGap = 0.45f, MeteorImpact = 10f / 15f, MeteorSize = 1.4f;    // the meteor clip lands on its 10th frame at 15 fps
    const float HailGap = 0.12f, AcidGap = 0.035f;
    const float PillarLand = 0.4f, PillarScale = 1.3f;                              // the void pillar reaches the ground 0.4 s in
    static readonly Color AcidColor = new Color(0.6f, 1f, 0.3f);

    public AreaStrike SetStyle(Style s)
    {
        style = s;
        streakT = 0f;
        if (s == Style.Pillar)
        {
            tickT = PillarLand;                                                            // no damage until the light comes down
            ExtraFx.Play("voidpillar", transform.position, Vector2.one * PillarScale, 0f, 17, false, transform);
            rim.enabled = marker.enabled = false;                                          // the pillar's own light marks the spot
        }
        return this;
    }

    // what falls into the zone for the element versions of Arrow Rain
    void StyleFx(float dt)
    {
        if ((streakT -= dt) > 0f) return;
        Vector2 c = transform.position;
        switch (style)
        {
            case Style.Meteors:
                {
                    streakT = MeteorGap;
                    if (t > duration - MeteorImpact) break;                                // it wouldn't land before the zone ends
                    Vector2 p = c + Random.insideUnitCircle * radius * 0.75f;
                    bool flip = Random.value < 0.5f;
                    ExtraFx.Play("meteor", p, new Vector2(flip ? -MeteorSize : MeteorSize, MeteorSize), 0f, 17, false);
                    KnightFx.After(MeteorImpact, () => { PixelFx.Embers(p, 5, 0.5f); RoomDirector.Shake(0.03f, 0.06f); });
                    break;
                }
            case Style.Hail:
                streakT = HailGap;
                Hail.Spawn(c + Random.insideUnitCircle * radius * 0.85f, 0.22f, Random.Range(0.75f, 1f));
                break;
            case Style.Acid:
                {
                    streakT = AcidGap;
                    Vector2 p = c + Random.insideUnitCircle * radius * 0.9f;
                    PixelFx.Dot(p + Vector2.up * 1.4f, new Vector2(0f, -7f), 0f, 0.2f, AcidColor, new Color(0.45f, 0.9f, 0.2f, 0.9f), 0.16f, 0.13f);   // a falling drop
                    if (Random.value < 0.5f)                                                                                                          // splash
                        PixelFx.Dot(p, Random.insideUnitCircle * 0.9f, 0f, 0.3f, AcidColor, new Color(0.3f, 0.6f, 0.1f, 0f), 0.2f, 0.06f);
                    break;
                }
        }
    }

    // burning ground: same damage ticks, but it shows flames licking up from scorched ground instead of arrows
    public static void SpawnFire(Vector2 pos, float radius, float duration, float tick, float damage, List<Attr> attrs)
    {
        AreaStrike a = Spawn(pos, radius, duration, tick, damage, attrs, new Color(1f, 0.45f, 0.15f));
        a.burning = true;
        a.gameObject.name = "BurningGround";
        a.pixel = false;
        a.rim.sprite = SpriteFactory.Circle;
        a.rim.transform.localScale = Vector3.one * (radius * 2f + 0.12f);
        a.ring = ExtraFx.Play("firering", pos, Vector2.one * radius * 2f / 1.3f, 0f, 4, true, a.transform);
        if (a.ring != null) a.rim.enabled = false;
    }
    SpriteRenderer ring;

    public static AreaStrike Spawn(Vector2 pos, float radius, float duration, float tick, float damage, List<Attr> attrs, Color color)
    {
        GameObject go = new GameObject("ArrowRain");
        go.transform.position = pos;

        AreaStrike a = go.AddComponent<AreaStrike>();
        a.radius = radius;
        a.duration = Mathf.Max(0.1f, duration);
        a.tick = Mathf.Max(0.1f, tick);
        a.tickT = 0.15f;              // first hit comes almost right away
        a.damage = damage;
        a.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
        a.color = color;

        // filled zone + a slightly bigger ring so the edge is easy to read
        a.rim = SpriteFactory.Make("Rim", SpriteFactory.Circle, new Color(color.r, color.g, color.b, 0.35f),
                                   Vector2.one * (radius * 2f + 0.12f), 2, go.transform).GetComponent<SpriteRenderer>();
        a.pixel = PixelFx.Dress(a.rim, Fx.RuneCircle, radius * 2f + 0.3f, 0);      // a pixel rune circle on the ground
        a.marker = SpriteFactory.Make("Zone", SpriteFactory.Circle, new Color(0.05f, 0.05f, 0.08f, 0.55f),
                                      Vector2.one * radius * 2f, 3, go.transform).GetComponent<SpriteRenderer>();
        return a;
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;

        // zone fades in quickly, pulses with each tick, fades out at the end
        float fadeIn = Mathf.Clamp01(t / 0.15f);
        float fadeOut = Mathf.Clamp01((duration - t) / 0.3f);
        float pulse = 1f - Mathf.Clamp01(tickT / tick);
        float k = fadeIn * fadeOut;
        if (pixel) rim.transform.Rotate(0f, 0f, -20f * dt);
        rim.color = new Color(color.r, color.g, color.b, (pixel ? 0.7f + 0.3f * pulse : 0.3f + 0.35f * pulse) * k);
        marker.color = new Color(color.r * 0.25f, color.g * 0.25f, color.b * 0.25f, 0.5f * k);

        if (burning && ring != null)        // the animated fire ring does the flames; it fades out at the end
        {
            Color rc = ring.color; rc.a = Mathf.Clamp01((duration - t) / 0.4f); ring.color = rc;
        }
        else if (burning)        // flames flicker up all over the scorched patch
        {
            streakT -= dt;
            if (streakT <= 0f)
            {
                streakT = 0.08f;
                Vector2 fp = (Vector2)transform.position + Random.insideUnitCircle * radius * 0.85f;
                if (PixelFx.Play(Fx.FireSmall, fp, Random.Range(0.45f, 0.7f), Color.white, 12f, 8) == null)
                    FadeSprite.Spawn(fp, Vector2.one * 0.3f, new Color(1f, 0.5f, 0.15f, 0.8f), 0.25f, true);
                PixelFx.Embers(fp, 1, 0.3f);
            }
        }
        else if (style != Style.Arrows) StyleFx(dt);
        // falling arrow streaks the whole time
        else if ((streakT -= dt) <= 0f)
        {
            streakT = 0.05f;
            Vector2 p = (Vector2)transform.position + Random.insideUnitCircle * radius * 0.9f;
            if (pixel) PixelFx.FallingArrow(p, Color.Lerp(Color.white, color, 0.4f));      // real arrows dropping from above
            else FadeSprite.Spawn(p, new Vector2(0.06f, 0.45f), new Color(color.r, color.g, color.b, 0.85f), 0.18f, false);
        }

        // damage ticks
        tickT -= dt;
        if (tickT <= 0f)
        {
            tickT = tick;
            HitInside();
        }

        if (t >= duration) Destroy(gameObject);
    }

    void HitInside()
    {
        Vector2 pos = transform.position;
        foreach (FoeController foe in new List<FoeController>(FoeController.All))
        {
            if (foe == null || foe.IsDead) continue;
            if (Vector2.Distance(pos, foe.transform.position) > radius + foe.radius) continue;
            bool placeWas = ElementProcs.NoPlace;
            ElementProcs.NoPlace = placeWas || noPlace;
            foe.Damage(damage, attrs);
            ElementProcs.NoPlace = placeWas;
            if (venom > 0) foe.AddBeamVenom(venom);
        }
    }
}