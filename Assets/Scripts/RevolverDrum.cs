using UnityEngine;

// The Firearms Revolver's cylinder, shown next to the hero while the Revolver is equipped.
// Pixel art redrawn in code: 6 chambers, brass = loaded, dark = empty. It turns 60 degrees per shot
// and per bullet loaded during the reload, so you can always see how many shots are left.
public class RevolverDrum : MonoBehaviour
{
    const int N = 16;                 // texture size (pixels)
    Texture2D tex;
    Color32[] px;
    SpriteRenderer sr;
    float shownAngle, targetAngle;
    int loadedMask = -1;              // bit i = chamber i has a bullet
    int drawnMask = -2;
    float drawnAngle = -999f;

    static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    static readonly Color32 Body = new Color32(70, 72, 82, 255);
    static readonly Color32 Rim = new Color32(40, 41, 48, 255);
    static readonly Color32 Hole = new Color32(15, 15, 18, 255);
    static readonly Color32 Brass = new Color32(235, 195, 90, 255);
    static readonly Color32 Primer = new Color32(180, 120, 60, 255);
    static readonly Color32 Pin = new Color32(120, 122, 135, 255);

    public static RevolverDrum Create(Transform hero)
    {
        GameObject go = new GameObject("RevolverDrum");
        go.transform.SetParent(hero, false);
        go.transform.localPosition = new Vector3(0.75f, 0.85f, 0f);
        RevolverDrum d = go.AddComponent<RevolverDrum>();
        d.tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        d.tex.filterMode = FilterMode.Point;
        d.tex.wrapMode = TextureWrapMode.Clamp;
        d.px = new Color32[N * N];
        Sprite sp = Sprite.Create(d.tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        d.sr = SpriteFactory.Make("Drum", sp, Color.white, Vector2.one * 0.6f, 16, go.transform).GetComponent<SpriteRenderer>();
        return d;
    }

    // loaded: bullets in chambers 0..5 (bit mask); steps: how many 60-degree turns the drum has made
    public void Set(int mask, int steps)
    {
        loadedMask = mask;
        targetAngle = steps * 60f;
    }

    public void Show(bool on) { if (sr != null) sr.enabled = on; }

    // hammer cocked after a reload: the drum gives a little jolt
    float kickT;
    public void Kick() { kickT = 0.3f; }

    void Update()
    {
        // turn smoothly toward the target angle (a quick click of 60 degrees)
        shownAngle = Mathf.MoveTowards(shownAngle, targetAngle, 600f * Time.unscaledDeltaTime);
        if (kickT > 0f)
        {
            kickT -= Time.deltaTime;
            float k = Mathf.Max(0f, kickT) / 0.3f;
            transform.localScale = Vector3.one * (1f + 0.25f * k);
            transform.localRotation = Quaternion.Euler(0f, 0f, 12f * Mathf.Sin(k * Mathf.PI * 3f) * k);
        }
        if (loadedMask != drawnMask || Mathf.Abs(shownAngle - drawnAngle) > 0.5f) Redraw();
    }

    void Redraw()
    {
        drawnMask = loadedMask;
        drawnAngle = shownAngle;
        float c = (N - 1) / 2f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                px[y * N + x] = d <= 7.4f ? (d >= 6.4f ? Rim : Body) : Clear;
            }

        for (int i = 0; i < 6; i++)
        {
            // chamber 0 starts at the top; the drum turns clockwise
            float a = (90f - i * 60f + shownAngle) * Mathf.Deg2Rad;
            float cx = c + Mathf.Cos(a) * 4.2f, cy = c + Mathf.Sin(a) * 4.2f;
            bool loaded = (loadedMask & (1 << i)) != 0;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d > 1.8f) continue;
                    px[y * N + x] = !loaded ? Hole : (d < 0.8f ? Primer : Brass);
                }
        }
        for (int y = (int)c; y <= (int)c + 1; y++)
            for (int x = (int)c; x <= (int)c + 1; x++) px[y * N + x] = Pin;

        tex.SetPixels32(px);
        tex.Apply();
    }
}
