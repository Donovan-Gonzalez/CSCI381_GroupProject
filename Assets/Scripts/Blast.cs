using System.Collections.Generic;
using UnityEngine;

// A delayed burst on the ground: a circle shows where it will hit, then after `delay` seconds
// every enemy inside takes damage once. Used by the Tome's Chant (and later by bombs / rock spikes).
public class Blast : MonoBehaviour
{
    float radius;
    float delay;
    float damage;
    float t;
    List<Attr> attrs;
    Color color;
    SpriteRenderer rim;
    bool pixelRim;
    SpriteRenderer fill;

    public static Blast Spawn(Vector2 pos, float radius, float delay, float damage, List<Attr> attrs, Color color)
    {
        GameObject go = new GameObject("Blast");
        go.transform.position = pos;

        Blast b = go.AddComponent<Blast>();
        b.radius = radius;
        b.delay = Mathf.Max(0.05f, delay);
        b.damage = damage;
        b.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
        b.color = color;

        // outer ring = where it will hit; inner fill grows until it reaches the ring, then it bursts
        b.rim = SpriteFactory.Make("Rim", SpriteFactory.Circle, new Color(color.r, color.g, color.b, 0.35f),
                                   Vector2.one * (radius * 2f + 0.12f), 2, go.transform).GetComponent<SpriteRenderer>();
        b.pixelRim = PixelFx.Dress(b.rim, Fx.RuneCircle, radius * 2f + 0.3f, 0);     // a pixel rune circle (Chant, bombs)
        b.fill = SpriteFactory.Make("Fill", SpriteFactory.Circle, new Color(color.r, color.g, color.b, 0.25f),
                                    Vector2.one * 0.1f, 3, go.transform).GetComponent<SpriteRenderer>();
        return b;
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;

        float p = Mathf.Clamp01(t / delay);
        fill.transform.localScale = Vector3.one * Mathf.Max(0.1f, radius * 2f * p);
        fill.color = new Color(color.r, color.g, color.b, 0.2f + 0.35f * p);
        if (pixelRim)
        {
            rim.transform.Rotate(0f, 0f, -90f * Time.deltaTime);
            rim.color = new Color(color.r, color.g, color.b, 0.75f + 0.25f * Mathf.Sin(t * 25f) * p);
        }
        else rim.color = new Color(color.r, color.g, color.b, 0.35f + 0.3f * Mathf.Sin(t * 25f) * p);

        if (t < delay) return;

        Vector2 pos = transform.position;
        foreach (FoeController foe in new List<FoeController>(FoeController.All))
        {
            if (foe == null || foe.IsDead) continue;
            if (Vector2.Distance(pos, foe.transform.position) <= radius + foe.radius) foe.Damage(damage, attrs);
        }
        if (!PixelFx.Burst(attrs, pos, radius, color))
            FadeSprite.Spawn(pos, Vector2.one * radius * 2.3f, new Color(color.r, color.g, color.b, 0.7f), 0.3f, true);
        Destroy(gameObject);
    }
}