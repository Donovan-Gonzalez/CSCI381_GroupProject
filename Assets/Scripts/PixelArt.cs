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
    // Stage 1 uses the atlas tiles (stone dungeon). Stages 2-4 have their own tile row in
    // Assets/Resources/Pixel/Extra/tiles_stage<N>.bytes, same layout as the atlas row (20px cells, 4 floor tiles then 2 wall tiles):
    //   2 = orc camp (dirt + wooden palisade), 3 = tomb (purple slabs + bone bricks), 4 = throne hall (red marble + gold-trimmed wall).
    // If a stage's file is missing, that stage just uses the stage 1 tiles.
    const string StageTilesName = "Pixel/Extra/tiles_stage";
    static int tileStage = 1;
    static readonly System.Collections.Generic.Dictionary<int, Sprite[]> stageTiles = new System.Collections.Generic.Dictionary<int, Sprite[]>();

    // RoomDirector calls this before it builds a stage's dungeon
    public static void SetStage(int stage) { tileStage = stage; }

    public static Sprite FloorTile(int seed)
    {
        if (!Load()) return null;
        Sprite[] s = StageTiles(tileStage);
        return s != null ? s[Mathf.Abs(seed) % FloorTiles] : floor[Mathf.Abs(seed) % FloorTiles];
    }

    public static Sprite WallTile(int seed)
    {
        if (!Load()) return null;
        Sprite[] s = StageTiles(tileStage);
        return s != null ? s[FloorTiles + Mathf.Abs(seed) % WallTiles] : wall[Mathf.Abs(seed) % WallTiles];
    }

    // the 6 tiles (4 floor + 2 wall) of a stage, or null = use the atlas tiles. Loaded once per stage.
    static Sprite[] StageTiles(int stage)
    {
        if (stage <= 1) return null;
        if (stageTiles.TryGetValue(stage, out Sprite[] cached)) return cached;

        Sprite[] sprites = null;
        TextAsset data = Resources.Load<TextAsset>(StageTilesName + stage);
        if (data != null)
        {
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (tex.LoadImage(data.bytes))
            {
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                sprites = new Sprite[FloorTiles + WallTiles];
                for (int i = 0; i < sprites.Length; i++)
                {
                    Rect r = new Rect(i * TileCell + Pad, tex.height - (Pad + TileSize), TileSize, TileSize);
                    sprites[i] = Sprite.Create(tex, r, new Vector2(0.5f, 0.5f), TileSize, 0, SpriteMeshType.FullRect);
                }
            }
        }
        stageTiles[stage] = sprites;      // a missing file is remembered too, so it is only looked up once
        return sprites;
    }

    // ---------------------------------------------------------------- doors
    // Assets/Resources/Pixel/Extra/door_stage<N>.bytes: 42x32, the CLOSED door on top, the OPEN door under it (16 px each).
    // Drawn for a north wall: the top row faces out of the room (RoomDirector turns it for the other walls).
    // The open door is see-through in the middle. null = no picture for this stage, use the old red / green block.
    const string DoorName = "Pixel/Extra/door_stage";
    const int DoorW = 42, DoorH = 16;
    static readonly System.Collections.Generic.Dictionary<int, Sprite[]> stageDoors = new System.Collections.Generic.Dictionary<int, Sprite[]>();

    public static Sprite DoorSprite(bool open)
    {
        if (!stageDoors.TryGetValue(tileStage, out Sprite[] pair))
        {
            pair = null;
            TextAsset data = Resources.Load<TextAsset>(DoorName + tileStage);
            if (data != null)
            {
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (tex.LoadImage(data.bytes) && tex.width >= DoorW && tex.height >= DoorH * 2)
                {
                    tex.filterMode = FilterMode.Point;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    pair = new Sprite[2];
                    for (int i = 0; i < 2; i++)     // 0 = closed (top half of the picture), 1 = open
                    {
                        Rect r = new Rect(0, tex.height - DoorH * (i + 1), DoorW, DoorH);
                        pair[i] = Sprite.Create(tex, r, new Vector2(0.5f, 0.5f), TileSize, 0, SpriteMeshType.FullRect);
                    }
                }
            }
            stageDoors[tileStage] = pair;
        }
        return pair != null ? pair[open ? 1 : 0] : null;
    }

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
            case FoeType.Lich:
            case FoeType.Goblin: return false;      // one-picture enemies (ExtraFoes.cs); no picture = circle placeholder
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