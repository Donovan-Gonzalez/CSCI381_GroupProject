using System.Collections.Generic;
using UnityEngine;

// A ring that spreads out from a point. Every enemy it passes is hit once (and stunned / feared if set).
// Used by the Hammer's Shockwave.
public class ShockRing : MonoBehaviour
{
    float radius, expand, damage, stun, fear, t;
    bool melee;
    public bool centerProcs;     // hammer shockwave: pools / black holes are made at the hero, not on each enemy
    List<Attr> attrs;
    Color color;
    SpriteRenderer disc;
    bool pixel;
    float particleT;
    readonly HashSet<FoeController> hit = new HashSet<FoeController>();

    public static ShockRing Spawn(Vector2 pos, float radius, float expand, float damage, List<Attr> attrs,
                             float stun, float fear, Color color, bool melee)
    {
        GameObject go = new GameObject("ShockRing");
        go.transform.position = pos;
        ShockRing r = go.AddComponent<ShockRing>();
        r.radius = radius;
        r.expand = Mathf.Max(0.05f, expand);
        r.damage = damage;
        r.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
        r.stun = stun;
        r.fear = fear;
        r.color = color;
        r.melee = melee;
        r.disc = SpriteFactory.Make("Wave", SpriteFactory.Circle, color, Vector2.one * 0.2f, 4, go.transform).GetComponent<SpriteRenderer>();
        r.pixel = PixelFx.Dress(r.disc, Fx.Ring, 0.2f, 0);        // a pixel ring instead of a flat disc
        if (r.pixel && damage > 0f) PixelFx.DustPuff(pos, 1.6f);
        return r;
    }

    // dust and stones kicked up along the edge of the ring (embers for fire, frost for ice)
    void SpawnEdgeParticles(float r)
    {
        if (t >= expand) return;
        particleT -= Time.deltaTime;
        if (particleT > 0f) return;
        particleT = 0.025f;
        float a = Random.value * Mathf.PI * 2f;
        Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        Vector2 at = (Vector2)transform.position + dir * r;
        if (attrs.Contains(Attr.Fire)) PixelFx.Embers(at, 1, 0.2f);
        else if (attrs.Contains(Attr.Frozen)) PixelFx.Frost(at, 1, 0.2f);
        else if (damage > 0f)
        {
            PixelFx.Dot(at, dir * Random.Range(0.4f, 1.2f), 1.0f, 0.45f, new Color(0.8f, 0.72f, 0.6f, 0.9f), new Color(0.5f, 0.45f, 0.4f, 0f), 0.15f, 0.05f);
            if (Random.value < 0.25f) PixelFx.RockBurst(at, 1, 0.4f, false);
        }
        else   // the Wail: ghostly wisps
            PixelFx.Dot(at, dir * 0.4f, 0.8f, 0.5f, Color.Lerp(color, Color.white, 0.5f), new Color(color.r, color.g, color.b, 0f), 0.13f, 0.03f);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        float p = Mathf.Clamp01(t / expand);
        float r = radius * p;

        float fade = 1f - Mathf.Clamp01((t - expand) / 0.2f);
        if (pixel)
        {
            disc.transform.localScale = Vector3.one * Mathf.Max(0.2f, r * 2f) / 4f;     // the ring picture is 4 units across
            Color pc = Color.Lerp(color, Color.white, 0.35f);
            disc.color = new Color(pc.r, pc.g, pc.b, 0.95f * fade * (1f - 0.4f * p));
            SpawnEdgeParticles(r);
        }
        else
        {
            disc.transform.localScale = Vector3.one * Mathf.Max(0.2f, r * 2f);
            disc.color = new Color(color.r, color.g, color.b, 0.45f * fade * (1f - 0.5f * p));
        }

        Vector2 pos = transform.position;
        foreach (FoeController foe in new List<FoeController>(FoeController.All))
        {
            if (foe == null || foe.IsDead || hit.Contains(foe)) continue;
            if (Vector2.Distance(pos, foe.transform.position) - foe.radius > r) continue;
            hit.Add(foe);
            ElementProcs.NoPlace = centerProcs;
            if (damage > 0f) foe.Damage(damage, attrs, melee);
            ElementProcs.NoPlace = false;
            if (stun > 0f) foe.Stun(stun);
            if (fear > 0f) foe.Fear(fear);
        }

        if (t >= expand + 0.2f) Destroy(gameObject);
    }
}