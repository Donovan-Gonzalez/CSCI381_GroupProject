using System.Collections.Generic;
using UnityEngine;

// One-picture enemies: Slime, Imp, Necromancer, Shield Orc, Bomb Goblin, the Charger (minotaur), the Orc Warchief and the Lich bosses.
//
// Each one is a single 16x16 PNG in Assets/Resources/Pixel/Extra/foe_<name>.bytes (renamed to .bytes like the other
// pixel art, so Unity needs no import settings). There are no animation frames, so ExtraFoeAnimator moves the
// picture itself: a gentle bob when standing, a waddle when walking, floating for the Imp, squash-and-stretch for
// slimes. If a file is missing, Dress returns false and the enemy keeps its circle placeholder.
public static class ExtraFoes
{
    const float PixelsPerUnit = 16f;           // the picture is 1 world unit across at size 1
    const float PivotY = 0.4f;                 // a bit below the middle, so the body sits on the collider
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Get(string name)
    {
        Sprite s;
        if (cache.TryGetValue(name, out s)) return s;
        cache[name] = null;
        TextAsset png = Resources.Load<TextAsset>("Pixel/Extra/foe_" + name);
        if (png == null) return null;
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(png.bytes)) return null;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, PivotY), PixelsPerUnit, 0, SpriteMeshType.FullRect);
        cache[name] = s;
        return s;
    }

    // picture, size, which way the picture looks, how it moves. Returns false for every other enemy type.
    public static bool Dress(SpriteRenderer body, FoeType type)
    {
        switch (type)
        {
            case FoeType.Slime:       return Dress(body, "slime", 1.0f, true, ExtraFoeAnimator.Style.Squish);
            case FoeType.SlimeMini:   return Dress(body, "slime", 0.6f, true, ExtraFoeAnimator.Style.Squish);
            case FoeType.Imp:         return Dress(body, "imp", 0.95f, false, ExtraFoeAnimator.Style.Hover);
            case FoeType.Necromancer: return Dress(body, "necro", 1.2f, true, ExtraFoeAnimator.Style.Walk);
            case FoeType.Shielder:    return Dress(body, "shield", 1.3f, true, ExtraFoeAnimator.Style.Walk);   // shield on its right = the side it faces
            case FoeType.Charger:     return Dress(body, "minotaur", 1.5f, true, ExtraFoeAnimator.Style.Walk); // no picture -> falls back to the atlas orc (PixelArt)
            case FoeType.Warchief:    return Dress(body, "chieftain", 2.6f, true, ExtraFoeAnimator.Style.Walk);
            case FoeType.Lich:        return Dress(body, "lich", 2.6f, false, ExtraFoeAnimator.Style.Hover);
            case FoeType.Goblin:      return Dress(body, "goblin", 1.0f, true, ExtraFoeAnimator.Style.Walk);   // its bomb: foe_goblinbomb (FoeController / GoblinBomb)
        }
        return false;
    }

    static bool Dress(SpriteRenderer body, string name, float size, bool drawnFacingRight, ExtraFoeAnimator.Style style)
    {
        Sprite s = Get(name);
        if (s == null) return false;

        body.sprite = s;
        body.color = Color.white;
        body.transform.localScale = Vector3.one * size;
        body.gameObject.AddComponent<ExtraFoeAnimator>().Setup(body, size, drawnFacingRight, style);

        // a soft shadow under the feet (on the parent, so it doesn't stretch with the body)
        GameObject shadow = SpriteFactory.Make("Shadow", SpriteFactory.Circle, new Color(0f, 0f, 0f, 0.35f),
                                               new Vector2(0.75f * size, 0.25f * size), 9, body.transform.parent);
        shadow.transform.localPosition = new Vector3(0f, -PivotY * size + 0.05f * size, 0f);
        return true;
    }
}

// Moves a one-picture enemy so it doesn't look frozen: faces the hero (the Shield Orc faces where its shield points),
// and bobs / waddles / floats / squishes depending on Style. Stops while the game is paused or the enemy is stunned.
public class ExtraFoeAnimator : MonoBehaviour
{
    public enum Style { Walk, Hover, Squish }
    const float MovingSpeed = 0.45f;

    SpriteRenderer sr;
    Rigidbody2D rb;
    FoeController foe;
    Style style;
    float size, clock;
    bool drawnFacingRight, faceRight = true;
    Vector3 basePos;

    public void Setup(SpriteRenderer body, float size, bool drawnFacingRight, Style style)
    {
        sr = body;
        this.size = size;
        this.drawnFacingRight = drawnFacingRight;
        this.style = style;
        rb = GetComponentInParent<Rigidbody2D>();
        foe = GetComponentInParent<FoeController>();
        basePos = transform.localPosition;
        clock = Random.value * 3f;              // a crowd doesn't bob in step
    }

    void Update()
    {
        if (sr == null || rb == null) return;
        if (RoomDirector.State != GState.Playing || (foe != null && foe.IsStunned)) return;

        clock += Time.deltaTime;
        Vector2 v = rb.linearVelocity;
        bool moving = v.magnitude > MovingSpeed;

        // which way to look
        float lookX = v.x;
        if (foe != null && foe.type == FoeType.Shielder) lookX = foe.ShieldFacing.x;
        else if (RoomDirector.Instance != null && RoomDirector.Instance.Hero != null)
            lookX = RoomDirector.Instance.Hero.transform.position.x - transform.position.x;
        if (Mathf.Abs(lookX) > 0.05f) faceRight = lookX > 0f;
        sr.flipX = faceRight != drawnFacingRight;

        float sx = 1f, sy = 1f, rot = 0f, lift = 0f;
        switch (style)
        {
            case Style.Walk:
                if (moving)
                {
                    float w = Mathf.Sin(clock * 14f);
                    rot = w * 7f;                                  // waddle side to side
                    lift = Mathf.Abs(w) * 0.06f;                   // little steps
                }
                else { sy = 1f + Mathf.Sin(clock * 4f) * 0.035f; sx = 2f - sy; }   // breathing
                break;

            case Style.Hover:
                lift = 0.15f + Mathf.Sin(clock * 5f) * 0.06f;      // floats above its shadow
                rot = moving ? Mathf.Clamp(-v.x * 3f, -12f, 12f) : 0f;   // leans into the way it flies
                break;

            case Style.Squish:
                {
                    float s = Mathf.Sin(clock * (moving ? 12f : 5f));
                    sy = 1f + s * (moving ? 0.14f : 0.06f);
                    sx = 1f - s * (moving ? 0.10f : 0.04f);
                    lift = moving ? Mathf.Max(0f, s) * 0.1f : 0f;
                    break;
                }
        }

        transform.localScale = new Vector3(sx * size, sy * size, 1f);
        transform.localPosition = basePos + Vector3.up * lift * size;
        transform.localRotation = Quaternion.Euler(0f, 0f, style == Style.Hover ? rot : (faceRight ? -rot : rot));
    }
}
