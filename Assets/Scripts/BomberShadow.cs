using UnityEngine;

// The Firearms Bomber's plane: just a shadow gliding along the line of explosions.
public class BomberShadow : MonoBehaviour
{
    Vector2 from, to;
    float dur, t;
    SpriteRenderer sr;

    public static void Spawn(Vector2 from, Vector2 to, float dur)
    {
        GameObject go = new GameObject("BomberShadow");
        BomberShadow s = go.AddComponent<BomberShadow>();
        s.from = from;
        s.to = to;
        s.dur = Mathf.Max(0.1f, dur);
        Vector2 d = to - from;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        s.sr = SpriteFactory.Make("Shadow", SpriteFactory.Circle, new Color(0f, 0f, 0f, 0.4f), new Vector2(1.8f, 0.7f), 7, go.transform)
                            .GetComponent<SpriteRenderer>();
        go.transform.position = from;
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        float p = Mathf.Clamp01(t / dur);
        transform.position = Vector2.Lerp(from, to, p);
        sr.color = new Color(0f, 0f, 0f, 0.4f * Mathf.Clamp01((1f - p) / 0.2f));
        if (t >= dur) Destroy(gameObject);
    }
}
