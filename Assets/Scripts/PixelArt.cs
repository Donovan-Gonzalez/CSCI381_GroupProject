using UnityEngine;

// Pixel Crawler art (free pack by Anokolisa) for the heroes, enemies, floors and walls.
//
// Everything lives in ONE picture, Assets/Resources/Pixel/pixel_atlas.bytes (a PNG renamed to .bytes so Unity
// leaves the pixels alone - no import settings to fiddle with). This script cuts it into sprites at startup.
// If that file is missing, every method here says "no" and the game falls back to the old Kenney tiles / circles.
//
// Atlas layout (made by the art script, see CellW / CellH below):
//   rows 0-6 : one row per Actor, 10 frames each  (frames 0-3 = idle, 4-9 = run). Everyone is drawn facing LEFT except the Orc Shaman (see DrawnFacingRight).
//   last row : tiles, 16x16 each: 4 floor tiles, then 2 wall tiles.
public static class PixelArt
{
    public enum Actor { Knight, Rogue, Wizard, OrcWarrior, OrcRogue, OrcShaman, SkeletonWarrior }

    const string AtlasName = "Pixel/pixel_atlas";       // Assets/Resources/Pixel/pixel_atlas.bytes
    const int ActorCount = 7;
    const int CellW = 36, CellH = 44, Pad = 2;           // one frame sits in a cell, with 2px of empty space around it
    const int FrameW = 32, FrameH = 40;
    const int IdleFrames = 4, RunFrames = 6;
    const int TileCell = 20, TileSize = 16;              // tile cells have 2px of repeated edge pixels (no seams between tiles)
    const int FloorTiles = 4, WallTiles = 2;

    const float ActorPixelsPerUnit = 24f;                // bigger number = smaller characters (Kenney tiles were 16)
    const float FeetPivotY = 0.36f;                      // the sprite pivot sits in the middle of the body, so it lines up with the collider

    static bool tried;
    static Sprite[][] idle, run;
    static Sprite[] floor, wall;

    // ---------------------------------------------------------------- loading
    static bool Load()
    {
        if (tried) return idle != null;
        tried = true;

        TextAsset data = Resources.Load<TextAsset>(AtlasName);
        if (data == null)
        {
            Debug.Log("PixelArt: Assets/Resources/Pixel/pixel_atlas.bytes not found - using the old placeholder art.");
            return false;
        }

        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(data.bytes)) return false;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        idle = new Sprite[ActorCount][];
        run = new Sprite[ActorCount][];
        for (int a = 0; a < ActorCount; a++)
        {
            idle[a] = new Sprite[IdleFrames];
            run[a] = new Sprite[RunFrames];
            for (int f = 0; f < IdleFrames + RunFrames; f++)
            {
                // the picture is stored top-down, Unity's texture rects are bottom-up
                Rect r = new Rect(f * CellW + Pad, tex.height - (a * CellH + Pad + FrameH), FrameW, FrameH);
                Sprite sp = Sprite.Create(tex, r, new Vector2(0.5f, FeetPivotY), ActorPixelsPerUnit, 0, SpriteMeshType.FullRect);
                if (f < IdleFrames) idle[a][f] = sp; else run[a][f - IdleFrames] = sp;
            }
        }

        floor = new Sprite[FloorTiles];
        wall = new Sprite[WallTiles];
        int tileTop = ActorCount * CellH;
        for (int i = 0; i < FloorTiles + WallTiles; i++)
        {
            Rect r = new Rect(i * TileCell + Pad, tex.height - (tileTop + Pad + TileSize), TileSize, TileSize);
            Sprite sp = Sprite.Create(tex, r, new Vector2(0.5f, 0.5f), TileSize, 0, SpriteMeshType.FullRect);
            if (i < FloorTiles) floor[i] = sp; else wall[i - FloorTiles] = sp;
        }
        return true;
    }

    // ---------------------------------------------------------------- tiles (null = no pixel art, use the old look)
    public static Sprite FloorTile(int seed) { return Load() ? floor[Mathf.Abs(seed) % FloorTiles] : null; }
    public static Sprite WallTile(int seed) { return Load() ? wall[Mathf.Abs(seed) % WallTiles] : null; }

    // ---------------------------------------------------------------- characters
    // Each returns false (and changes nothing) if the atlas isn't there.
    public static bool DressHero(SpriteRenderer body, string heroName)
    {
        Actor who = heroName == "Ember" ? Actor.Rogue : heroName == "Sorcerer" ? Actor.Wizard : Actor.Knight;
        return Dress(body, who, 1.0f, false);
    }

    // for the menus: the idle (or run) frames of a hero, drawn facing LEFT. null = no pixel art, so the menu draws a plain circle instead
    public static Sprite[] HeroFrames(string heroName, bool running)
    {
        if (!Load()) return null;
        Actor who = heroName == "Ember" ? Actor.Rogue : heroName == "Sorcerer" ? Actor.Wizard : Actor.Knight;
        return running ? run[(int)who] : idle[(int)who];
    }

    public static bool DressFoe(SpriteRenderer body, FoeType type)
    {
        switch (type)
        {
            case FoeType.Brute: return Dress(body, Actor.OrcWarrior, 1.4f, true);
            case FoeType.Archer: return Dress(body, Actor.OrcRogue, 1.0f, true);
            case FoeType.Mage: return Dress(body, Actor.OrcShaman, 1.0f, true);
            case FoeType.SkeletonSwarm: return Dress(body, Actor.SkeletonWarrior, 0.72f, true);
            case FoeType.Charger: return Dress(body, Actor.OrcWarrior, 1.6f, true);
            case FoeType.Slime:
            case FoeType.SlimeMini:
            case FoeType.Imp:
            case FoeType.Necromancer:
            case FoeType.Shielder:
            case FoeType.Warchief:
            case FoeType.Lich: return false;      // one-picture enemies (ExtraFoes.cs); no picture = circle placeholder
            default: return Dress(body, Actor.SkeletonWarrior, 2.6f, true);      // The Warden
        }
    }

    // the pack draws most characters looking LEFT; only the Orc Shaman looks right
    static bool DrawnFacingRight(Actor who) { return who == Actor.OrcShaman; }

    // size = 1 means the sprite's natural size (about 1.2 world units tall for a hero)
    static bool Dress(SpriteRenderer body, Actor who, float size, bool facesPlayer)
    {
        if (!Load()) return false;

        body.sprite = idle[(int)who][0];
        body.color = Color.white;
        body.transform.localScale = Vector3.one * size;

        body.gameObject.AddComponent<PixelAnimator>().Setup(body, idle[(int)who], run[(int)who], facesPlayer, DrawnFacingRight(who));

        // a soft shadow under the feet (on the parent, so it doesn't stretch with the body)
        GameObject shadow = SpriteFactory.Make("Shadow", SpriteFactory.Circle, new Color(0f, 0f, 0f, 0.35f), new Vector2(0.8f * size, 0.28f * size), 9, body.transform.parent);
        shadow.transform.localPosition = new Vector3(0f, -FeetPivotY * FrameH / ActorPixelsPerUnit * size + 0.04f * size, 0f);
        return true;
    }
}

// Plays the idle / run frames of one character. Heroes face the way they aim, enemies face the hero.
public class PixelAnimator : MonoBehaviour
{
    const float IdleFps = 5f, RunFps = 11f, MovingSpeed = 0.45f;

    SpriteRenderer sr;
    Sprite[] idle, run;
    Rigidbody2D rb;
    HeroController hero;          // set for the player
    bool facesPlayer;             // set for enemies
    bool faceRight = true;
    bool drawnFacingRight = true;   // which way the art itself looks
    float clock;

    public void Setup(SpriteRenderer body, Sprite[] idleFrames, Sprite[] runFrames, bool enemy, bool drawnFacingRight)
    {
        this.drawnFacingRight = drawnFacingRight;
        sr = body;
        idle = idleFrames;
        run = runFrames;
        facesPlayer = enemy;
        rb = GetComponentInParent<Rigidbody2D>();
        hero = GetComponentInParent<HeroController>();
        clock = Random.value * 3f;              // so a crowd of enemies doesn't march in step
    }

    void Update()
    {
        if (sr == null || rb == null) return;

        Vector2 v = rb.linearVelocity;
        bool moving = v.magnitude > MovingSpeed;

        float lookX = v.x;
        if (hero != null) lookX = hero.Face.x;
        else if (facesPlayer && RoomDirector.Instance != null && RoomDirector.Instance.Hero != null)
            lookX = RoomDirector.Instance.Hero.transform.position.x - transform.position.x;
        if (Mathf.Abs(lookX) > 0.05f) faceRight = lookX > 0f;
        sr.flipX = faceRight != drawnFacingRight;     // flip only when the art looks the wrong way

        clock += Time.deltaTime;
        Sprite[] frames = moving ? run : idle;
        sr.sprite = frames[(int)(clock * (moving ? RunFps : IdleFps)) % frames.Length];
    }
}