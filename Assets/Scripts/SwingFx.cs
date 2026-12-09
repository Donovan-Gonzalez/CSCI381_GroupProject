using System.Collections.Generic;
using UnityEngine;

// Swing animation: the fan is "painted" from one side of the arc to the other (a blade sweep),
// with a bright line on the leading edge, then the whole fan fades out.
// It's a child of the hero so it follows him while it plays. Damage is applied instantly by HeroController;
// this is only the visual.
public class SwingFx : MonoBehaviour
{
    const float Step = 6f;          // the fan sprite is rebuilt in 6-degree steps (cached in SpriteFactory)
    const float FadeTime = 0.1f;

    SpriteRenderer fan;
    SpriteRenderer edge;
    Transform edgePivot;
    float faceAngle, arc, sweepTime, t;
    int dir;                        // +1 = sweep counter-clockwise, -1 = clockwise
    Color color;
    bool pixel;
    List<Attr> attrs;
    float sparkT;
    float reachNow;

    // faceAngle: where the swing is aimed (degrees). dir alternates so consecutive swings go back and forth.
    // vividFire: the sword's fire swing - a two-tone (yellow + orange-red) flame slash instead of the tinted one
    public static void Spawn(Transform parent, float faceAngle, float arc, float reach, Color color, int dir, List<Attr> attrs = null, bool vividFire = false)
    {
        GameObject go = new GameObject("SwingFx");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;

        SwingFx fx = go.AddComponent<SwingFx>();
        fx.faceAngle = faceAngle;
        fx.arc = Mathf.Clamp(arc, Step, 360f);
        fx.dir = dir >= 0 ? 1 : -1;
        fx.color = color;
        fx.sweepTime = arc >= 360f ? 0.2f : Mathf.Lerp(0.08f, 0.14f, Mathf.Clamp01(arc / 150f));   // wider = a bit slower

        fx.fan = SpriteFactory.Make("Fan", SpriteFactory.Sector(Step), color, Vector2.one * reach * 2f, 20, go.transform)
                              .GetComponent<SpriteRenderer>();

        // leading-edge "blade" line: a thin bar from the hero out to the reach, rotated by an unscaled pivot
        fx.edgePivot = new GameObject("EdgePivot").transform;
        fx.edgePivot.SetParent(go.transform, false);
        GameObject e = SpriteFactory.Make("Edge", SpriteFactory.Square, Color.white, new Vector2(reach, 0.07f), 21, fx.edgePivot);
        e.transform.localPosition = new Vector3(reach * 0.5f, 0f, 0f);
        fx.edge = e.GetComponent<SpriteRenderer>();


        // pixel art: a curved slash band with a bright leading edge instead of the flat fan + bar
        fx.attrs = attrs;
        fx.reachNow = reach;
        fx.pixel = PixelFx.Available;
        if (fx.pixel)
        {
            fx.edge.enabled = false;
            if (fx.dir < 0)                       // the leading edge is on the + side of the picture; flip it for clockwise swings
            {
                Vector3 sc = fx.fan.transform.localScale;
                fx.fan.transform.localScale = new Vector3(sc.x, -sc.y, sc.z);
            }
        }
        // pixfang sword slash: one crescent swung at the target (four around for a full spin); the tip sparks stay
        if (fx.pixel && ExtraFx.Get("slash") != null)
        {
            bool elem = ExtraFx.Elemental(attrs);
            string key = elem && ExtraFx.Get("slashg") != null ? "slashg" : "slash";
            if (vividFire && attrs != null && attrs.Contains(Attr.Fire) && ExtraFx.Get("slashfire") != null) key = "slashfire";
            Color tint = Color.Lerp(new Color(color.r, color.g, color.b, 1f), Color.white, 0.25f);
            if (arc >= 360f && ExtraFx.Get("spinring") != null)
            {
                // a full spin: one round blade ring sweeping all the way around, just inside the reach
                string rk = elem && ExtraFx.Get("spinringg") != null ? "spinringg" : "spinring";
                float rs = reach * 2f * SpinFit;
                SpriteRenderer ring = ExtraFx.Play(rk, parent.position, new Vector2(rs, fx.dir < 0 ? -rs : rs), faceAngle, 20, false, parent);
                if (ring != null && rk == "spinringg") ring.color = tint;
            }
            else
            {
                float s = reach / SlashRadius * SlashFit;
                SpriteRenderer sl = ExtraFx.Play(key, parent.position, new Vector2(s, fx.dir < 0 ? -s : s), faceAngle - SlashBulge, 20, false, parent);
                if (sl != null && key == "slashg") sl.color = tint;
            }
            fx.fan.enabled = false;
        }
        fx.Apply();
    }

    const float SlashRadius = 0.75f;     // the crescent's radius in the sheet (world units at scale 1)
    const float SlashBulge = -2.5f;      // which way the crescent's outer edge faces in the sheet (degrees)
    const float SlashFit = 0.7f;         // the art's glow and sparks reach past the blade: shrink so the blade matches the hit range
    const float SpinFit = 0.85f;

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        if (t >= sweepTime + FadeTime) { Destroy(gameObject); return; }
        Apply();
    }

    // particles shed from the tip of the blade as it sweeps (embers / frost / white sparks)
    void LeadSparks(float angleDeg)
    {
        sparkT -= Time.deltaTime;
        if (sparkT > 0f) return;
        sparkT = 0.015f;
        float a = angleDeg * Mathf.Deg2Rad;
        Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        Vector2 at = (Vector2)transform.position + d * (reachNow * 0.92f);
        if (attrs != null && attrs.Contains(Attr.Fire)) PixelFx.Embers(at, 1, 0.15f);
        else if (attrs != null && attrs.Contains(Attr.Frozen)) PixelFx.Frost(at, 1, 0.15f);
        else PixelFx.Dot(at, d * 0.6f + Random.insideUnitCircle * 0.4f, 0f, 0.22f, Color.white, new Color(color.r, color.g, color.b, 0f), 0.1f, 0.02f);
    }

    void Apply()
    {
        float p = Mathf.Clamp01(t / sweepTime);
        float covered = Mathf.Max(Step, arc * p);
        float shown = p >= 1f ? arc : Mathf.Min(arc, Mathf.Ceil(covered / Step) * Step);

        // the fan always starts at the same side and grows toward the other side
        float start = faceAngle - dir * arc * 0.5f;
        fan.sprite = pixel ? PixelFx.ArcSprite(shown) : SpriteFactory.Sector(shown);
        fan.transform.localRotation = Quaternion.Euler(0f, 0f, start + dir * shown * 0.5f);
        edgePivot.localRotation = Quaternion.Euler(0f, 0f, start + dir * covered);

        float fade = 1f - Mathf.Clamp01((t - sweepTime) / FadeTime);
        if (pixel)
        {
            Color pc = Color.Lerp(color, Color.white, 0.3f);
            fan.color = new Color(pc.r, pc.g, pc.b, Mathf.Max(0.85f, color.a) * fade);
            LeadSparks(start + dir * covered);
            return;
        }
        fan.color = new Color(color.r, color.g, color.b, color.a * fade);
        Color ec = Color.Lerp(Color.white, color, 0.3f);
        edge.color = new Color(ec.r, ec.g, ec.b, 0.95f * fade * fade);
    }
}