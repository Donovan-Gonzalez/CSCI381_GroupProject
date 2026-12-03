using System.Collections.Generic;
using UnityEngine;

// A ring that spreads out from a point. Every enemy it passes is hit once (and stunned / feared if set).
// Used by the Hammer's Shockwave.
public class ShockRing : MonoBehaviour
{
    float radius, expand, damage, stun, fear, t;
    bool melee;
    List<Attr> attrs;
    Color color;
    SpriteRenderer disc;
    readonly HashSet<FoeController> hit = new HashSet<FoeController>();

    public static void Spawn(Vector2 pos, float radius, float expand, float damage, List<Attr> attrs,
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
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        float p = Mathf.Clamp01(t / expand);
        float r = radius * p;

        disc.transform.localScale = Vector3.one * Mathf.Max(0.2f, r * 2f);
        disc.color = new Color(color.r, color.g, color.b, 0.45f * (1f - Mathf.Clamp01((t - expand) / 0.2f)) * (1f - 0.5f * p));

        Vector2 pos = transform.position;
        foreach (FoeController foe in new List<FoeController>(FoeController.All))
        {
            if (foe == null || foe.IsDead || hit.Contains(foe)) continue;
            if (Vector2.Distance(pos, foe.transform.position) - foe.radius > r) continue;
            hit.Add(foe);
            if (damage > 0f) foe.Damage(damage, attrs, melee);
            if (stun > 0f) foe.Stun(stun);
            if (fear > 0f) foe.Fear(fear);
        }

        if (t >= expand + 0.2f) Destroy(gameObject);
    }
}
