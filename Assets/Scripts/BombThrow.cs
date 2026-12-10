using System.Collections.Generic;
using UnityEngine;

// Firearms Explode: a bomb flies in an arc from the hero to where it was aimed (a shadow runs along the
// ground under it). When it lands, the blast circle shows and it goes off after the fuse.
public class BombThrow : MonoBehaviour
{
    Vector2 from, to;
    float flight, fuse, damage, aoe, t;
    List<Attr> attrs;
    Color color;
    Transform bombVis;
    SpriteRenderer shadow;

    // Firearms x element (EmberFx.Grenade): what happens when it lands instead of the normal blast; Ember: no generic pool / hole
    public System.Action<Vector2> onLand;
    public bool noPlace;

    public static BombThrow Spawn(Vector2 from, Vector2 to, float flight, float fuse, float damage, float aoe, List<Attr> attrs, Color color)
    {
        GameObject go = new GameObject("BombThrow");
        go.transform.position = from;
        BombThrow b = go.AddComponent<BombThrow>();
        b.from = from;
        b.to = to;
        b.flight = Mathf.Max(0.05f, flight);
        b.fuse = fuse;
        b.damage = damage;
        b.aoe = aoe;
        b.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
        b.color = color;
        b.shadow = SpriteFactory.Make("Shadow", SpriteFactory.Circle, new Color(0f, 0f, 0f, 0.35f), new Vector2(0.45f, 0.2f), 6, go.transform)
                                .GetComponent<SpriteRenderer>();
        b.bombVis = SpriteFactory.Make("Bomb", SpriteFactory.Bomb, Color.white, Vector2.one * 0.5f, 17, go.transform).transform;
        return b;
    }

    // the bomb sitting on the ground until its fuse runs out
    public static void SitBomb(Vector2 at, float fuse)
    {
        GameObject sit = SpriteFactory.Make("Bomb", SpriteFactory.Bomb, Color.white, Vector2.one * 0.5f, 17, null);
        sit.transform.position = at;
        Object.Destroy(sit, fuse);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        float p = Mathf.Clamp01(t / flight);
        transform.position = Vector2.Lerp(from, to, p);                       // ground position (shadow)
        float h = Mathf.Sin(p * Mathf.PI) * (0.6f + 0.12f * Vector2.Distance(from, to));   // arc height
        bombVis.localPosition = new Vector3(0f, h, 0f);
        bombVis.localRotation = Quaternion.Euler(0f, 0f, -540f * p);
        if (Random.value < 0.7f)       // sparks from the lit fuse
            PixelFx.Dot(bombVis.position, Random.insideUnitCircle * 0.2f, 0.6f, 0.3f, new Color(1f, 0.85f, 0.35f), new Color(1f, 0.3f, 0.1f, 0f), 0.09f, 0.02f);
        shadow.transform.localScale = new Vector3(0.45f, 0.2f, 1f) * (1f - 0.4f * Mathf.Sin(p * Mathf.PI));

        if (p < 1f) return;
        // landed: the blast circle + the bomb sitting there until it goes off
        PixelFx.DustPuff(to, 0.9f);
        if (onLand != null) { onLand(to); Destroy(gameObject); return; }
        Blast.Spawn(to, aoe, fuse, damage, attrs, color).noPlace = noPlace;
        SitBomb(to, fuse);
        Destroy(gameObject);
    }
}