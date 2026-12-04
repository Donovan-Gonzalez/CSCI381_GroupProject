using System.Collections.Generic;
using UnityEngine;

// The Hammer's Rock Spike leaves a pillar: a solid block that enemy shots and enemies can't pass.
// The hero's own shots fly through it (see BoltProjectile). At most MaxPillars at once; the oldest crumbles.
public class RockPillar : MonoBehaviour
{
    public const int MaxPillars = 2;
    static readonly List<RockPillar> all = new List<RockPillar>();

    float life, t;
    SpriteRenderer sr;
    Color color = new Color(0.62f, 0.52f, 0.40f);
    Vector3 fullScale = new Vector3(0.9f, 0.9f, 1f);
    bool pixel, ice;

    public static void Spawn(Vector2 pos, float life, List<Attr> attrs = null)
    {
        while (all.Count >= MaxPillars)
        {
            RockPillar old = all[0];
            all.RemoveAt(0);
            if (old != null) { old.Crumble(); Destroy(old.gameObject); }
        }

        GameObject go = new GameObject("RockPillar");
        go.transform.position = pos;
        RockPillar p = go.AddComponent<RockPillar>();
        p.life = life;
        CircleCollider2D col = go.AddComponent<CircleCollider2D>();   // static collider (no rigidbody)
        col.radius = 0.45f;
        p.sr = SpriteFactory.Make("Rock", SpriteFactory.Square, p.color, new Vector2(0.9f, 0.9f), 9, go.transform).GetComponent<SpriteRenderer>();
        p.sr.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        // pixel art: a stone pillar (an ice spike with Chill) that bursts up in a spray of rock
        p.ice = attrs != null && attrs.Contains(Attr.Frozen);
        Sprite[] art = PixelFx.Frames(p.ice ? Fx.IceSpike : Fx.RockPillar);
        if (art != null)
        {
            p.pixel = true;
            p.sr.sprite = p.ice ? art[0] : art[Random.Range(0, art.Length)];
            p.sr.transform.localRotation = Quaternion.identity;
            p.color = Color.white;
            p.fullScale = Vector3.one * (p.ice ? 1.5f : 0.62f);
            PixelFx.RockBurst(pos, 8, 0.8f, p.ice);
        }
        all.Add(p);
    }

    void OnDestroy() { all.Remove(this); }

    // it falls apart into rubble
    void Crumble()
    {
        if (pixel) PixelFx.RockBurst(transform.position, 6, 0.5f, ice);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        // pops up quickly, crumbles (fades) in the last 0.4s
        float grow = Mathf.Clamp01(t / 0.12f);
        sr.transform.localScale = fullScale * (0.4f + 0.6f * grow);
        float a = Mathf.Clamp01((life - t) / 0.4f);
        sr.color = new Color(color.r, color.g, color.b, a);
        if (t >= life) { Crumble(); Destroy(gameObject); }
    }
}