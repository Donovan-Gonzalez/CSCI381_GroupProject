using UnityEngine;

// A soul flying from a dead enemy to the hero (Soul Banner): purely visual, the soul is already counted.
public class SoulPickup : MonoBehaviour
{
    Vector2 from;
    Transform hero;
    float t;
    // the soul is torn out of the body: it floats up out of the corpse and hangs there a moment, then is yanked to the hero
    const float Rise = 0.35f, Hang = 0.15f, Dur = 0.4f, RiseHeight = 0.7f;
    SpriteRenderer sr;
    Color baseCol;

    public static void Spawn(Vector2 from, Transform hero)
    {
        GameObject go = new GameObject("SoulPickup");
        go.transform.position = from;
        SoulPickup p = go.AddComponent<SoulPickup>();
        p.from = from;
        p.hero = hero;
        p.sr = SpriteFactory.Make("Wisp", SpriteFactory.Circle, CombatData.SoulColor, Vector2.one * 0.3f, 16, go.transform).GetComponent<SpriteRenderer>();
        PixelFx.Dress(p.sr, Fx.Wisp, 0.6f, 10f);                     // a flickering pixel soul
        p.baseCol = p.sr.color;
    }

    void Update()
    {
        if (hero == null) { Destroy(gameObject); return; }
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        if (t < Rise + Hang)
        {
            // pulled up out of the body, stretched tall, flickering
            float k = Mathf.Clamp01(t / Rise);
            float ease = 1f - (1f - k) * (1f - k);
            transform.position = from + Vector2.up * RiseHeight * ease + Vector2.right * 0.05f * Mathf.Sin(t * 40f);
            transform.localScale = new Vector3(1f - 0.25f * ease, 1f + 0.6f * ease, 1f);
            if (sr != null) sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * (0.5f + 0.5f * Mathf.Abs(Mathf.Sin(t * 30f))));
            if (Random.value < 0.6f && PixelFx.Available)
                PixelFx.Dot((Vector2)transform.position + Random.insideUnitCircle * 0.15f, Vector2.down * 0.6f, 0f, 0.3f,
                            Color.Lerp(CombatData.SoulColor, Color.white, 0.5f), new Color(CombatData.SoulColor.r, CombatData.SoulColor.g, CombatData.SoulColor.b, 0f), 0.08f, 0.02f);
            return;
        }
        if (t - Time.deltaTime < Rise + Hang) { from = transform.position; transform.localScale = Vector3.one; if (sr != null) sr.color = baseCol; }
        float p = Mathf.Clamp01((t - Rise - Hang) / Dur);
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