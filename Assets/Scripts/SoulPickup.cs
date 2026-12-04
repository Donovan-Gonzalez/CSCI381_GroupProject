using UnityEngine;

// A soul flying from a dead enemy to the hero (Soul Banner): purely visual, the soul is already counted.
public class SoulPickup : MonoBehaviour
{
    Vector2 from;
    Transform hero;
    float t;
    const float Dur = 0.4f;
    SpriteRenderer sr;

    public static void Spawn(Vector2 from, Transform hero)
    {
        GameObject go = new GameObject("SoulPickup");
        go.transform.position = from;
        SoulPickup p = go.AddComponent<SoulPickup>();
        p.from = from;
        p.hero = hero;
        p.sr = SpriteFactory.Make("Wisp", SpriteFactory.Circle, CombatData.SoulColor, Vector2.one * 0.3f, 16, go.transform).GetComponent<SpriteRenderer>();
        PixelFx.Dress(p.sr, Fx.Wisp, 0.6f, 10f);                     // a flickering pixel soul
    }

    void Update()
    {
        if (hero == null) { Destroy(gameObject); return; }
        t += Time.deltaTime;
        float p = Mathf.Clamp01(t / Dur);
        float e = p * p;                                   // speeds up as it goes
        Vector2 to = hero.position;
        Vector2 side = new Vector2(-(to - from).y, (to - from).x).normalized * Mathf.Sin(p * Mathf.PI) * 0.8f;   // swoops sideways
        transform.position = Vector2.Lerp(from, to, e) + side;
        if (Random.value < 0.5f)
            if (PixelFx.Available)
                PixelFx.Dot(transform.position, Random.insideUnitCircle * 0.3f, 0.5f, 0.35f, Color.Lerp(CombatData.SoulColor, Color.white, 0.5f), new Color(CombatData.SoulColor.r, CombatData.SoulColor.g, CombatData.SoulColor.b, 0f), 0.1f, 0.02f);
            else
                FadeSprite.Spawn(transform.position, Vector2.one * 0.18f, new Color(CombatData.SoulColor.r, CombatData.SoulColor.g, CombatData.SoulColor.b, 0.5f), 0.2f, true);
        if (p >= 1f) Destroy(gameObject);
    }
}