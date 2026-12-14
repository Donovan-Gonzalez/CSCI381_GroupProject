using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum GState { Title, WeaponPick, Playing, Paused, Reward, Win, Lose, Keybinds }

// Owns the game flow: title -> pick a hero -> pick a primary weapon -> rooms (doors locked until enemies are cleared)
// -> boss -> win / game over. Clearing a room gives a reward (see CombatData for the progression).
// Also builds the room geometry (floor, walls, door) from code.
public class RoomDirector : MonoBehaviour
{
    // ---------------------------------------------------------------- key states (one per screen)
    // Declared ABOVE the keys, so they exist when the keys are put .In() them.
    public static readonly KeyBinds.KeyState StartKeys = KeyBinds.CreateState("Start");
    public static readonly KeyBinds.KeyState WeaponPickKeys = KeyBinds.CreateState("WeaponPick");
    public static readonly KeyBinds.KeyState GameplayKeys = KeyBinds.CreateState("Gameplay");
    public static readonly KeyBinds.KeyState PauseKeys = KeyBinds.CreateState("Pause");
    public static readonly KeyBinds.KeyState RewardKeys = KeyBinds.CreateState("Rewards");
    public static readonly KeyBinds.KeyState EndKeys = KeyBinds.CreateState("WinLose");
    public static readonly KeyBinds.KeyState KeybindKeys = KeyBinds.CreateState("Keybinds");   // no leased keys: the menu reads its own

    // ---------------------------------------------------------------- keys (leased from KeyBinds, rebindable)
    public static readonly InputAction Choice1 = KeyBinds.Lease("Choice1", "<Keyboard>/1").In(StartKeys, WeaponPickKeys, RewardKeys);      // hero / weapon / reward 1
    public static readonly InputAction Choice2 = KeyBinds.Lease("Choice2", "<Keyboard>/2").In(StartKeys, WeaponPickKeys, RewardKeys);
    public static readonly InputAction Choice3 = KeyBinds.Lease("Choice3", "<Keyboard>/3").In(StartKeys, WeaponPickKeys, RewardKeys);      // hero / weapon / reward 3
    public static readonly InputAction MenuNext = KeyBinds.Lease("MenuNext", "<Keyboard>/rightArrow", "<Keyboard>/d").In(StartKeys, WeaponPickKeys, RewardKeys);
    public static readonly InputAction MenuPrev = KeyBinds.Lease("MenuPrev", "<Keyboard>/leftArrow", "<Keyboard>/a").In(StartKeys, WeaponPickKeys, RewardKeys);
    public static readonly InputAction MenuUp = KeyBinds.Lease("MenuUp", "<Keyboard>/upArrow", "<Keyboard>/w").In(RewardKeys);        // balance column pick (a vertical list)
    public static readonly InputAction MenuDown = KeyBinds.Lease("MenuDown", "<Keyboard>/downArrow", "<Keyboard>/s").In(RewardKeys);
    public static readonly InputAction Confirm = KeyBinds.Lease("Confirm", "<Keyboard>/enter", "<Keyboard>/space").In(StartKeys, WeaponPickKeys);
    // feedback #1: Space confirms too. The hero ignores Space on the frame the screen closes (ResumeFrame),
    // and the screen ignores confirms for a moment after it opens, so a Space held in combat can't pick by accident.
    public static readonly InputAction ConfirmReward = KeyBinds.Lease("ConfirmReward", "<Keyboard>/enter", "<Keyboard>/space").In(RewardKeys);
    public static readonly InputAction Back = KeyBinds.Lease("Back", "<Keyboard>/escape", "<Keyboard>/backspace").In(WeaponPickKeys, RewardKeys);
    public static readonly InputAction Pause = KeyBinds.Lease("Pause", "<Keyboard>/p", "<Keyboard>/escape").In(GameplayKeys, PauseKeys);
    public static readonly InputAction Retry = KeyBinds.Lease("Retry", "<Keyboard>/r").In(EndKeys, PauseKeys);     // also from the pause menu: restart the run
    public static readonly InputAction ToTitle = KeyBinds.Lease("ToTitle", "<Keyboard>/t").In(EndKeys, PauseKeys);   // also from the pause menu: back to the title screen
    public static readonly InputAction OpenKeybindsKey = KeyBinds.Lease("Keybinds", "<Keyboard>/k").In(StartKeys, PauseKeys);

    public class RoomDef
    {
        public string name;
        public string tip;
        public FoeType[] foes;
        public int gx, gy;        // cell on the dungeon map (x = right, y = up)
        public int[] links;       // rooms this one has a door to (list each pair once, either side)
        public bool side;         // optional room: a CHEST appears when it is cleared (instead of the normal room reward)
        public bool guaranteedBalance;   // one strong enemy in this room always drops a balance chest (stage 1's first side room)
    }

    // one choice on the reward screen
    public class RewardOption
    {
        public string title;
        public string desc;
        public System.Action apply;    // null = "keep what you have"
        public string icon;            // weapon name for the card's icon (null = use the title)
        public string pic;             // picture name (Resources/Pixel/Extra/pic_<pic>); wins over icon
        public string drawback;        // bad part, drawn under a red DRAWBACK label (null = none)
        public bool dim;               // draw the icon grayed out (the card that leaves the item behind)
    }

    public static RoomDirector Instance { get; private set; }
    public static GState State { get; private set; }

    // every room is the same size; rooms sit on a grid and are joined by short corridors (the map is all built at once)
    public const float RoomW = 22f;
    public const float RoomH = 12f;
    public const float Corridor = 6f;       // gap between two neighbouring rooms
    const int ChestTile = 301;              // Kenney chest (side-room reward)

    // the room the hero is in right now (other scripts use it as "the room bounds")
    public static Vector2 Center { get; private set; } = new Vector2(0f, -0.4f);

    // The rooms of the CURRENT run. RunGenerator.Generate() fills this in every time a run starts
    // (random main path, side rooms, enemies and names - see RunGenerator.cs). The boss is always the LAST entry.
    public RoomDef[] Rooms { get; private set; }
    public int Seed { get; private set; }               // the seed of the whole run: same seed = same dungeons (shown under the mini-map)
    public int Stage { get; private set; } = 1;         // which stage you are in (1..StageCount)
    public const int StageCount = 4;                    // beat the boss of the last stage to win the run
    bool advanceAfterReward;                            // the reward on screen is a stage-boss reward: start the next stage when it closes
    bool stageActionDone;                               // this stage's first room reward (an ACTION) has been given
    readonly HashSet<int> actionPicked = new HashSet<int>();   // weapons (ids) whose action was already chosen this run

    public int RoomIndex { get; private set; }
    public int Remaining { get; private set; }
    public float RoomTime { get; private set; }
    public bool DoorOpen { get; private set; }
    public HeroController Hero { get; private set; }
    public int SelectedChar { get; private set; }
    public int SelectedWeapon { get; private set; }     // index into the selected hero's CharacterDef.weapons

    // reward screen
    public string RewardTitle { get; private set; }
    public string RewardSub { get; private set; }
    public readonly List<RewardOption> RewardOptions = new List<RewardOption>();
    public int RewardSel { get; private set; }
    public string EarnedWeapon { get; private set; }    // shown on the win screen
    GState afterReward;
    float rewardOpenedAt;   // unscaled time the reward screen opened (the game is paused while it's up)
    const float RewardConfirmDelay = 0.35f;
    public static int ResumeFrame { get; private set; } = -1;   // frame a reward screen closed: the ability key is ignored on it
    bool rewardPending;     // a room reward is about to show: keep the door shut until it's picked
    // slot pick: you accepted a ring / balance item with every slot full -> pick a worn one to take off (the reward card stays up)
    public bool SlotPick { get; private set; }
    public int SlotSel { get; private set; }
    public Wearable Pending { get; private set; }     // the ring / balance item waiting for a slot

    // keybinds menu (GState.Keybinds: opened from Title or Paused, Esc goes back)
    GState keybindsReturn;                           // the screen the menu was opened from
    public int KeybindSel { get; private set; }      // highlighted row
    bool enterArmed;                                 // Enter was pressed in the menu (not while rebinding)

    // ================================================================ DUNGEON MAP
    // How the map works (read this first):
    //  * Rooms[] says WHAT each room is and WHERE it sits on a grid (gx, gy) and who it connects to (links).
    //    It is generated at random for every run by RunGenerator.cs (the seed is shown under the mini-map).
    //  * BuildRoom() builds every room + corridor + door when a run starts. Nothing is loaded or unloaded during the run.
    //  * The hero walks between rooms. Stepping inside a room that has enemies spawns them and locks its doors.
    //  * Clearing the room unlocks the doors for good, so you can walk back through it any time.
    //  * Side rooms (RoomDef.side) drop a chest when cleared instead of the normal room reward.

    public enum MapMarker { Hidden, Known, Fighting, Cleared }     // what the HUD mini-map shows for a room
    enum RoomState { Unvisited, Fighting, Cleared }
    enum Side { East, West, North, South }

    const float DoorGap = 2.6f;             // width of a doorway
    const float EntryInset = 1.2f;          // how far past the doorway you must step before the room counts as entered
    const float ChestTouchRange = 1.1f;     // how close the hero must get to open the chest
    const float CameraSmoothing = 9f;       // bigger = the camera catches up faster
    const float CameraBelowCenter = 2.04f;  // the HUD covers the bottom of the screen, so the camera sits this far below the hero
    static readonly Color DoorOpenColor = new Color(0.25f, 0.8f, 0.35f, 0.25f);
    static readonly Color DoorLockedColor = new Color(0.8f, 0.2f, 0.2f);

    // one doorway in a room's wall
    class DoorRuntime
    {
        public int leadsTo;               // index of the room on the other side
        public Vector2 position;          // centre of the doorway
        public Vector2 outward;           // direction pointing out of the room
        public BoxCollider2D blocker;     // solid while the door is locked
        public SpriteRenderer look;       // red when locked, green when open (only when the stage has no door picture)
        public SpriteRenderer art;        // the stage's door picture (PixelArt.DoorSprite), or null
        public Sprite closedArt, openArt;
    }

    // everything the game remembers about one room while you play
    class RoomRuntime
    {
        public Vector2 center;
        public RoomState status = RoomState.Unvisited;
        public bool seen;                 // the hero has been inside (the mini-map reveals it and its neighbours)
        public readonly List<DoorRuntime> doors = new List<DoorRuntime>();
    }

    RoomRuntime[] runtime;                // same order as Rooms[]
    Transform geometryRoot;               // parent of all the floors / walls / doors of the current dungeon
    Camera cam;
    bool camSnap;                         // jump the camera to the hero on the next frame (new run)
    GameObject chestObj;
    Vector2 chestPos;
    readonly List<SpriteRenderer> nextArrows = new List<SpriteRenderer>();   // feedback #11: flashing arrows to the open door

    void Awake()
    {
        Instance = this;
        cam = Camera.main;
        // lease the hero's keys now (its static fields), so they're in the keybinds menu before the first run
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(HeroController).TypeHandle);
        SetState(GState.Title);
        Seed = NewSeed();
        Stage = 1;
        GenerateAndBuild();                   // something to stand on behind the title screen; every run builds a fresh dungeon
    }

    static int NewSeed() { return Random.Range(10000, 100000); }

    // rolls the dungeon for the current stage (from the run's seed) and builds it (the old one is thrown away)
    void GenerateAndBuild()
    {
        Rooms = RunGenerator.Generate(Seed + (Stage - 1) * 7919, Stage);
        PixelArt.SetStage(Stage);             // each stage has its own floor / wall tiles
        BuildRoom();
    }

    static void SetState(GState s)
    {
        State = s;
        Time.timeScale = (s == GState.Playing) ? 1f : 0f;
        KeyBinds.SetState(KeysFor(s));
    }

    // ---- mouse support for the title screen (HudView calls these when you click a hero / weapon / button)
    public void PickHero(int i)
    {
        if (State == GState.Title) SelectedChar = Mathf.Clamp(i, 0, CombatData.Roster.Length - 1);
    }

    public void ConfirmHero()
    {
        if (State != GState.Title) return;
        SelectedWeapon = 0;
        SetState(GState.WeaponPick);
    }

    public void PickWeapon(int i)
    {
        if (State == GState.WeaponPick) SelectedWeapon = Mathf.Clamp(i, 0, CombatData.Roster[SelectedChar].weapons.Length - 1);
    }

    public void ConfirmWeapon() { if (State == GState.WeaponPick) StartGame(); }

    public void BackToHeroSelect() { if (State == GState.WeaponPick) SetState(GState.Title); }

    // which key state each screen uses
    static KeyBinds.KeyState KeysFor(GState s)
    {
        switch (s)
        {
            case GState.WeaponPick: return WeaponPickKeys;
            case GState.Playing: return GameplayKeys;
            case GState.Paused: return PauseKeys;
            case GState.Reward: return RewardKeys;
            case GState.Win:
            case GState.Lose: return EndKeys;
            case GState.Keybinds: return KeybindKeys;
            default: return StartKeys;     // Title
        }
    }

    // ---------------------------------------------------------------- room geometry
    // Builds the whole dungeon once: every room, the corridors between them, and a door blocker in each doorway.
    void BuildRoom()
    {
        if (geometryRoot != null)
        {
            geometryRoot.gameObject.SetActive(false);        // its walls stop blocking right away; Destroy() happens at the end of the frame
            Destroy(geometryRoot.gameObject);
        }
        Transform root = new GameObject("RoomGeometry").transform;
        geometryRoot = root;
        int count = Rooms.Length;

        // 1. where each room sits in the world
        runtime = new RoomRuntime[count];
        for (int i = 0; i < count; i++)
        {
            Vector2 at = new Vector2(Rooms[i].gx * (RoomW + Corridor), Rooms[i].gy * (RoomH + Corridor) - 0.4f);
            runtime[i] = new RoomRuntime { center = at };
        }

        // 2. rooms (floor, walls, doorways) and the corridors that join them
        Color wall = new Color(0.32f, 0.34f, 0.44f);
        for (int i = 0; i < count; i++) BuildFloor(root, runtime[i].center);
        for (int i = 0; i < count; i++) BuildWalls(root, i, wall);
        for (int i = 0; i < count; i++)
            if (Rooms[i].links != null)
                foreach (int j in Rooms[i].links) BuildCorridor(root, i, j, wall);

        // 3. three chevrons that point at the next door while the doors are open
        nextArrows.Clear();
        for (int i = 0; i < 3; i++)
        {
            GameObject a = SpriteFactory.Make("NextArrow", SpriteFactory.Spike, new Color(0.5f, 1f, 0.6f, 0f), new Vector2(0.7f, 0.9f), 6, root);
            SpriteRenderer sr = a.GetComponent<SpriteRenderer>();
            sr.enabled = false;
            nextArrows.Add(sr);
        }

        Center = runtime[0].center;
    }

    // checkered floor with small dirt tiles on top (the dirt is skipped if the sprite sheet isn't found)
    void BuildFloor(Transform root, Vector2 c)
    {
        if (PixelArt.FloorTile(0) != null) { FillFloor(root, c, Mathf.RoundToInt(RoomW), Mathf.RoundToInt(RoomH)); return; }

        int cols = Mathf.RoundToInt(RoomW / 2f), rows = Mathf.RoundToInt(RoomH / 2f);
        for (int x = 0; x < cols; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                bool alt = (x + y) % 2 == 0;
                Color shade = alt ? new Color(0.14f, 0.15f, 0.20f) : new Color(0.17f, 0.18f, 0.24f);
                GameObject tile = SpriteFactory.Make("Tile", SpriteFactory.Square, shade, new Vector2(2f, 2f), -10, root);
                tile.transform.position = new Vector3(c.x - RoomW / 2f + 1f + x * 2f, c.y - RoomH / 2f + 1f + y * 2f, 0f);

                for (int fx = 0; fx < 2; fx++)
                {
                    for (int fy = 0; fy < 2; fy++)
                    {
                        Sprite dirt = SpriteFactory.Tile(SpriteFactory.TileFloor[(x * 3 + y * 5 + fx * 7 + fy * 11) % SpriteFactory.TileFloor.Length]);
                        if (dirt == null) continue;
                        GameObject d = SpriteFactory.Make("Floor", dirt, new Color(0.45f, 0.50f, 0.68f, 0.55f), Vector2.one, -9, root);
                        d.transform.position = tile.transform.position + new Vector3(fx - 0.5f, fy - 0.5f, 0f);
                    }
                }
            }
        }
    }

    // pixel-art floor: one 1x1 stone tile per cell, centred on c (cols x rows cells)
    void FillFloor(Transform root, Vector2 c, int cols, int rows)
    {
        for (int x = 0; x < cols; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                GameObject t = SpriteFactory.Make("Floor", PixelArt.FloorTile(x * 7 + y * 13), Color.white, Vector2.one, -10, root);
                t.transform.position = new Vector3(c.x - cols / 2f + 0.5f + x, c.y - rows / 2f + 0.5f + y, 0f);
            }
        }
    }

    // the four walls of room i. A side that has a neighbour gets a doorway (and a door blocker) in its middle.
    void BuildWalls(Transform root, int i, Color wall)
    {
        Vector2 c = runtime[i].center;
        float hx = RoomW / 2f, hy = RoomH / 2f;

        // top and bottom walls run the full width (+2 so they cover the corners)
        foreach (Side side in new[] { Side.North, Side.South })
        {
            float sign = side == Side.North ? 1f : -1f;
            float y = c.y + sign * (hy + 0.5f);
            int neighbour = NeighbourOn(i, side);
            if (neighbour < 0) { Wall(root, c.x, y, RoomW + 2f, 1f, wall); continue; }

            float piece = (RoomW + 2f) / 2f - DoorGap / 2f;           // the two wall pieces either side of the doorway
            float offset = DoorGap / 2f + piece / 2f;
            Wall(root, c.x - offset, y, piece, 1f, wall);
            Wall(root, c.x + offset, y, piece, 1f, wall);
            AddDoor(root, i, neighbour, new Vector2(c.x, y), new Vector2(0f, sign), DoorGap, 1f);
        }

        // right and left walls
        foreach (Side side in new[] { Side.East, Side.West })
        {
            float sign = side == Side.East ? 1f : -1f;
            float x = c.x + sign * (hx + 0.5f);
            int neighbour = NeighbourOn(i, side);
            if (neighbour < 0) { Wall(root, x, c.y, 1f, RoomH, wall); continue; }

            float piece = hy - DoorGap / 2f;
            Wall(root, x, c.y + DoorGap / 2f + piece / 2f, 1f, piece, wall);
            Wall(root, x, c.y - DoorGap / 2f - piece / 2f, 1f, piece, wall);
            AddDoor(root, i, neighbour, new Vector2(x, c.y), new Vector2(sign, 0f), 1f, DoorGap);
        }
    }

    // the room next to room i on the given side (decided by the grid positions), or -1 if there is no door that way
    int NeighbourOn(int i, Side side)
    {
        for (int j = 0; j < Rooms.Length; j++)
        {
            if (!AreLinked(i, j)) continue;
            int dx = Rooms[j].gx - Rooms[i].gx, dy = Rooms[j].gy - Rooms[i].gy;
            if (side == Side.East && dx == 1) return j;
            if (side == Side.West && dx == -1) return j;
            if (side == Side.North && dy == 1) return j;
            if (side == Side.South && dy == -1) return j;
        }
        return -1;
    }

    // true if a door joins rooms a and b (RoomDef.links only has to list each pair once)
    public bool AreLinked(int a, int b)
    {
        return (Rooms[a].links != null && System.Array.IndexOf(Rooms[a].links, b) >= 0)
            || (Rooms[b].links != null && System.Array.IndexOf(Rooms[b].links, a) >= 0);
    }

    // door blocker: solid while locked, passable when open (closed / open door picture, or red / green without one). Rooms start unlocked.
    void AddDoor(Transform root, int room, int leadsTo, Vector2 pos, Vector2 outward, float w, float h)
    {
        GameObject go = Wall(root, pos.x, pos.y, w, h, DoorLockedColor, false);
        DoorRuntime door = new DoorRuntime
        {
            leadsTo = leadsTo,
            position = pos,
            outward = outward,
            blocker = go.GetComponent<BoxCollider2D>(),
            look = go.GetComponent<SpriteRenderer>(),
            closedArt = PixelArt.DoorSprite(false),
            openArt = PixelArt.DoorSprite(true)
        };

        // the stage's door picture (closed / open) instead of the red / green block. The picture is drawn for a north wall,
        // so it is turned until its top faces `outward`, and squeezed a little to fit the doorway (42 px = 2.625 units).
        if (door.closedArt != null && door.openArt != null)
        {
            float picW = door.closedArt.bounds.size.x;
            GameObject art = SpriteFactory.Make("DoorArt", door.closedArt, Color.white, new Vector2(DoorGap / picW, 1f), 6, root);
            art.transform.position = new Vector3(pos.x, pos.y, 0f);
            art.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(outward.y, outward.x) * Mathf.Rad2Deg - 90f);
            door.art = art.GetComponent<SpriteRenderer>();
            door.look.enabled = false;
        }
        UnlockDoor(door);
        runtime[room].doors.Add(door);
    }

    static void LockDoor(DoorRuntime d)
    {
        d.blocker.enabled = true;
        if (d.art != null) d.art.sprite = d.closedArt; else d.look.color = DoorLockedColor;
    }

    static void UnlockDoor(DoorRuntime d)
    {
        d.blocker.enabled = false;
        if (d.art != null) d.art.sprite = d.openArt; else d.look.color = DoorOpenColor;
    }

    // a short walkable hall between two neighbouring rooms
    void BuildCorridor(Transform root, int a, int b, Color wall)
    {
        Vector2 mid = (runtime[a].center + runtime[b].center) / 2f;
        bool horizontal = Rooms[a].gx != Rooms[b].gx;

        if (PixelArt.FloorTile(0) != null)
        {
            // 3 tiles wide (a little wider than the doorway; the corridor walls cover the extra)
            FillFloor(root, mid, horizontal ? Mathf.RoundToInt(Corridor) : 3, horizontal ? 3 : Mathf.RoundToInt(Corridor));
        }
        else
        {
            Vector2 floorSize = horizontal ? new Vector2(Corridor + 0.2f, DoorGap) : new Vector2(DoorGap, Corridor + 0.2f);
            GameObject floor = SpriteFactory.Make("CorridorFloor", SpriteFactory.Square, new Color(0.12f, 0.13f, 0.17f), floorSize, -10, root);
            floor.transform.position = new Vector3(mid.x, mid.y, 0f);
        }

        float length = Corridor - 2f + 0.04f;               // the stretch between the two room walls
        float offset = DoorGap / 2f + 0.5f;
        if (horizontal)
        {
            Wall(root, mid.x, mid.y + offset, length, 1f, wall);
            Wall(root, mid.x, mid.y - offset, length, 1f, wall);
        }
        else
        {
            Wall(root, mid.x + offset, mid.y, 1f, length, wall);
            Wall(root, mid.x - offset, mid.y, 1f, length, wall);
        }
    }

    GameObject Wall(Transform parent, float x, float y, float w, float h, Color color, bool brick = true)
    {
        GameObject go = SpriteFactory.Make("Wall", SpriteFactory.Square, color, new Vector2(w, h), 5, parent);
        go.transform.position = new Vector3(x, y, 0f);
        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.size = Vector2.one;        // scaled by the transform

        // brick tiles along the wall (the collider/square stays as the invisible hitbox)
        Sprite pixelBrick = brick ? PixelArt.WallTile(0) : null;                      // Pixel Crawler brick, else the old Kenney one
        Sprite brickSp = pixelBrick != null ? pixelBrick : (brick ? SpriteFactory.Tile(SpriteFactory.TileWall) : null);
        Color brickTint = pixelBrick != null ? Color.white : new Color(0.62f, 0.66f, 0.86f);
        if (brickSp != null)
        {
            go.GetComponent<SpriteRenderer>().enabled = false;
            bool horiz = w >= h;
            int n = Mathf.Max(1, Mathf.CeilToInt((horiz ? w : h) - 0.01f));
            float stepW = horiz ? w / n : w;
            float stepH = horiz ? h : h / n;
            for (int i = 0; i < n; i++)
            {
                GameObject b = SpriteFactory.Make("Brick", pixelBrick != null ? PixelArt.WallTile(i) : brickSp, brickTint, new Vector2(stepW, stepH), 5, parent);
                float ox = horiz ? -w / 2f + stepW * (i + 0.5f) : 0f;
                float oy = horiz ? 0f : -h / 2f + stepH * (i + 0.5f);
                b.transform.position = new Vector3(x + ox, y + oy, 0f);
            }
        }
        return go;
    }

    // ---------------------------------------------------------------- doors of the current room
    // open = true: the room is cleared (doors unlock for good). open = false: a fight starts (doors lock).
    void SetDoor(bool open)
    {
        DoorOpen = open;
        runtime[RoomIndex].status = open ? RoomState.Cleared : RoomState.Fighting;
        foreach (DoorRuntime d in runtime[RoomIndex].doors)
        {
            if (open) UnlockDoor(d); else LockDoor(d);
        }
    }

    // the door of this room that leads to the next room on the main path you haven't been in yet (optional side rooms come last)
    DoorRuntime NextDoor()
    {
        if (runtime == null || Hero == null) return null;
        DoorRuntime best = null;
        foreach (DoorRuntime d in runtime[RoomIndex].doors)
            if (runtime[d.leadsTo].status == RoomState.Unvisited && (best == null || DoorRank(d) < DoorRank(best))) best = d;
        return best;
    }

    int DoorRank(DoorRuntime d) { return d.leadsTo + (Rooms[d.leadsTo].side ? 1000 : 0); }

    // pulses the arrows one after another toward the next unexplored door (feedback #11)
    void UpdateNextArrows()
    {
        DoorRuntime target = NextDoor();
        bool show = target != null && DoorOpen && !rewardPending && State == GState.Playing;
        for (int i = 0; i < nextArrows.Count; i++)
        {
            SpriteRenderer sr = nextArrows[i];
            sr.enabled = show;
            if (!show) continue;
            float wave = Mathf.Repeat(Time.time * 1.6f - i * 0.25f, 1f);   // runs toward the door
            sr.color = new Color(0.5f, 1f, 0.6f, 0.25f + 0.65f * (1f - wave));
            sr.transform.position = (Vector3)(target.position - target.outward * (2.9f - i * 0.8f));
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(target.outward.y, target.outward.x) * Mathf.Rad2Deg);
        }
    }

    // ---------------------------------------------------------------- mini-map (read by HudView)
    public MapMarker MarkerFor(int i)
    {
        if (runtime == null) return MapMarker.Hidden;
        if (runtime[i].status == RoomState.Cleared) return MapMarker.Cleared;
        if (runtime[i].status == RoomState.Fighting) return MapMarker.Fighting;
        if (runtime[i].seen) return MapMarker.Known;
        for (int j = 0; j < Rooms.Length; j++)                 // next to a room the hero has been in
            if (runtime[j].seen && AreLinked(i, j)) return MapMarker.Known;
        return MapMarker.Hidden;
    }

    // ---------------------------------------------------------------- game flow
    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        switch (State)
        {
            case GState.Title:
                if (Choice1.WasPressedThisFrame()) SelectedChar = 0;
                if (Choice2.WasPressedThisFrame()) SelectedChar = 1;
                if (Choice3.WasPressedThisFrame() && CombatData.Roster.Length > 2) SelectedChar = 2;
                if (MenuNext.WasPressedThisFrame()) SelectedChar = (SelectedChar + 1) % CombatData.Roster.Length;
                if (MenuPrev.WasPressedThisFrame()) SelectedChar = (SelectedChar + CombatData.Roster.Length - 1) % CombatData.Roster.Length;
                if (OpenKeybindsKey.WasPressedThisFrame()) OpenKeybinds();
                if (Confirm.WasPressedThisFrame())
                {
                    SelectedWeapon = 0;
                    SetState(GState.WeaponPick);
                }
                break;

            case GState.WeaponPick:
                {
                    int n = CombatData.Roster[SelectedChar].weapons.Length;
                    if (Choice1.WasPressedThisFrame()) SelectedWeapon = 0;
                    if (Choice2.WasPressedThisFrame() && n > 1) SelectedWeapon = 1;
                    if (Choice3.WasPressedThisFrame() && n > 2) SelectedWeapon = 2;
                    if (MenuNext.WasPressedThisFrame()) SelectedWeapon = (SelectedWeapon + 1) % n;
                    if (MenuPrev.WasPressedThisFrame()) SelectedWeapon = (SelectedWeapon + n - 1) % n;
                    if (Back.WasPressedThisFrame()) SetState(GState.Title);
                    else if (Confirm.WasPressedThisFrame()) StartGame();
                    break;
                }

            case GState.Reward:
                {
                    if (SlotPick) { UpdateSlotPick(); break; }
                    int n = RewardOptions.Count;
                    if (n == 0) { CloseReward(); break; }
                    if (Choice1.WasPressedThisFrame()) RewardSel = 0;
                    if (Choice2.WasPressedThisFrame() && n > 1) RewardSel = 1;
                    if (Choice3.WasPressedThisFrame() && n > 2) RewardSel = 2;
                    if (MenuNext.WasPressedThisFrame()) RewardSel = (RewardSel + 1) % n;
                    if (MenuPrev.WasPressedThisFrame()) RewardSel = (RewardSel + n - 1) % n;
                    if (ConfirmReward.WasPressedThisFrame() && Time.unscaledTime - rewardOpenedAt >= RewardConfirmDelay)
                    {
                        RewardOption o = RewardOptions[RewardSel];
                        if (o.apply != null) o.apply();
                        if (SlotPick) break;                    // accepted a ring with every slot full: pick one to take off first
                        ResumeFrame = Time.frameCount;          // this Space press must not also fire the ability
                        CloseReward();
                    }
                    break;
                }

            case GState.Playing:
                // testing keys (editor / development builds only): F6 = a brand new random run, F7 = the same run again,
                // F8 = skip to the next stage, F9 = all elements, F10 = the current weapon's next action
                if (Debug.isDebugBuild && Hero != null)
                {
                    if (kb.f6Key.wasPressedThisFrame) { StartGame(); break; }
                    if (kb.f7Key.wasPressedThisFrame) { StartGame(Seed); break; }
                    if (kb.f8Key.wasPressedThisFrame && Stage < StageCount) { NextStage(); break; }
                    if (kb.f9Key.wasPressedThisFrame) Hero.DebugAllElements();
                    if (kb.f10Key.wasPressedThisFrame) Hero.DebugNextAction();
                }
                if (Pause.WasPressedThisFrame()) SetState(GState.Paused);
                UpdateNextArrows();
                RoomTime += Time.deltaTime;
                UpdateHitStop();
                if (Hero != null && !rewardPending) { WatchHero(); WatchChest(); }
                break;

            case GState.Paused:
                if (Pause.WasPressedThisFrame()) SetState(GState.Playing);
                else if (OpenKeybindsKey.WasPressedThisFrame()) OpenKeybinds();
                else if (Retry.WasPressedThisFrame()) StartGame();                                   // restart with the same hero + weapon
                else if (ToTitle.WasPressedThisFrame()) { ClearWorld(); SetState(GState.Title); }   // quit to the main menu
                break;

            case GState.Keybinds:
                UpdateKeybindsMenu(kb);
                break;

            case GState.Win:
            case GState.Lose:
                if (Retry.WasPressedThisFrame()) StartGame();                 // retry with the same hero
                if (ToTitle.WasPressedThisFrame()) { ClearWorld(); SetState(GState.Title); }
                break;
        }
    }

    // ---------------------------------------------------------------- keybinds menu
    // The menu's own keys (arrows, Enter, Esc, Backspace) read the keyboard directly on purpose:
    // they are NOT rebindable, so a player can never lock themselves out of the menu.
    void OpenKeybinds()
    {
        keybindsReturn = State;
        KeybindSel = 0;
        enterArmed = false;
        SetState(GState.Keybinds);            // KeybindKeys: every game key off while the menu is open
    }

    void UpdateKeybindsMenu(Keyboard kb)
    {
        if (KeyBinds.IsRebinding) return;                              // waiting for the player's new key
        if (Time.frameCount == KeyBinds.LastRebindFrame) return;       // that key shouldn't also drive the menu

        if (kb.escapeKey.wasPressedThisFrame) { SetState(keybindsReturn); return; }   // back, with that screen's keys
        if (kb.backspaceKey.wasPressedThisFrame) KeyBinds.ResetAll();

        int count = KeyBinds.Rows.Count;
        if (count == 0) return;                                        // nothing leased yet
        if (kb.downArrowKey.wasPressedThisFrame) KeybindSel = (KeybindSel + 1) % count;
        if (kb.upArrowKey.wasPressedThisFrame) KeybindSel = (KeybindSel + count - 1) % count;

        // start on RELEASE, so the Enter key itself isn't picked up as the new binding.
        // enterArmed makes sure it was pressed here, not as the new key at the end of a rebind.
        if (kb.enterKey.wasPressedThisFrame) enterArmed = true;
        if (kb.enterKey.wasReleasedThisFrame && enterArmed)
        {
            enterArmed = false;
            KeyBinds.StartRebind(KeyBinds.Rows[KeybindSel]);
        }
    }

    void ClearWorld(bool keepHero = false)
    {
        CancelInvoke();         // drop any reward / win that was still scheduled
        rewardPending = false;
        SlotPick = false;
        Pending = null;
        rewardQueue.Clear();
        foreach (FoeController f in FindObjectsByType<FoeController>()) Destroy(f.gameObject);
        foreach (BoltProjectile b in FindObjectsByType<BoltProjectile>()) Destroy(b.gameObject);
        foreach (AreaStrike a in FindObjectsByType<AreaStrike>()) Destroy(a.gameObject);
        foreach (Blast bl in FindObjectsByType<Blast>()) Destroy(bl.gameObject);
        foreach (VoidOrb x in FindObjectsByType<VoidOrb>()) Destroy(x.gameObject);
        foreach (Hail x in FindObjectsByType<Hail>()) Destroy(x.gameObject);
        foreach (ShockRing x in FindObjectsByType<ShockRing>()) Destroy(x.gameObject);
        foreach (RockPillar x in FindObjectsByType<RockPillar>()) Destroy(x.gameObject);
        foreach (BomberShadow x in FindObjectsByType<BomberShadow>()) Destroy(x.gameObject);
        foreach (SpiritGhost x in FindObjectsByType<SpiritGhost>()) Destroy(x.gameObject);
        foreach (HomerunBall x in FindObjectsByType<HomerunBall>()) Destroy(x.gameObject);
        foreach (Fissure x in FindObjectsByType<Fissure>()) Destroy(x.gameObject);
        Loot.ClearAll();                                // dropped loot (health orbs, chests)
        PoisonPool.ClearAll();
        BlackHole.ClearAll();
        ElementProcs.Reset();
        foreach (BombThrow x in FindObjectsByType<BombThrow>()) Destroy(x.gameObject);
        if (!keepHero)
        {
            if (Hero != null) Destroy(Hero.gameObject);
            Hero = null;
        }
        if (chestObj != null) Destroy(chestObj);
        chestObj = null;
        foreach (SpriteRenderer sr in nextArrows) sr.enabled = false;
        HudView.ClearFloats();
    }

    // seed 0 = roll a new random run, anything else replays that run (all of its stages)
    void StartGame(int seed = 0)
    {
        ClearWorld();
        Seed = seed != 0 ? seed : NewSeed();
        Stage = 1;
        advanceAfterReward = false;
        actionPicked.Clear();
        GenerateAndBuild();

        GameObject h = new GameObject("Hero");
        Hero = h.AddComponent<HeroController>();
        CharacterDef c = CombatData.Roster[SelectedChar];
        Hero.Setup(c, c.weapons[SelectedWeapon]);
        EarnedWeapon = null;

        BeginStage();
    }

    // the stage boss is down: a new dungeon, same hero (weapons, elements and health carry over)
    void NextStage()
    {
        ClearWorld(true);
        Stage++;
        advanceAfterReward = false;
        GenerateAndBuild();
        BeginStage();
        HudView.Float(Hero.transform.position + Vector3.up * 1.8f, "STAGE " + Stage, new Color(1f, 0.85f, 0.3f));
    }

    // fresh map: every room unexplored, doors open, hero in the first room
    void BeginStage()
    {
        stageActionDone = false;
        foreach (RoomRuntime r in runtime)
        {
            r.status = RoomState.Unvisited;
            r.seen = false;
            foreach (DoorRuntime d in r.doors) UnlockDoor(d);
        }
        Hero.transform.position = new Vector3(runtime[0].center.x - RoomW / 2f + 2f, runtime[0].center.y, 0f);
        camSnap = true;
        EnterRoom(0);
        SetState(GState.Playing);
    }

    // ---------------------------------------------------------------- moving between rooms
    // The hero stepped into a room (past its doorway): make it "the current room".
    // A room you haven't cleared spawns its enemies and locks its doors; a cleared one just stays open.
    void EnterRoom(int index)
    {
        RoomIndex = index;
        RoomTime = 0f;
        Center = runtime[index].center;
        runtime[index].seen = true;

        if (runtime[index].status == RoomState.Cleared) { DoorOpen = true; Remaining = 0; return; }

        SpawnFoes(Rooms[index]);
        Remaining = Rooms[index].foes.Length;
        SetDoor(false);                                  // fight on: lock every door of this room
    }

    // enemies appear anywhere in the room, at least 7 units from the hero and never right next to a door
    // (the boss starts on the far side of the room from the door you came in by)
    const float DoorClearance = 4.5f;

    public bool IsDungeonWall(Collider2D collider)
    {
        return geometryRoot != null && collider.transform.IsChildOf(geometryRoot);
    }

    void SpawnFoes(RoomDef def)
    {
        const float swarmRadius = 0.8f;
        for (int i = 0; i < def.foes.Length; i++)
        {
            FoeType type = def.foes[i];
            if (type != FoeType.SkeletonSwarm)
            {
                SpawnFoe(type, FoeController.IsBossType(type) ? BossSpot() : FoeSpawnPoint(0f));
                continue;
            }

            // RunGenerator puts all members of a swarm next to each other in the encounter list.
            int first = i;
            while (i + 1 < def.foes.Length && def.foes[i + 1] == type) i++;
            int count = i - first + 1;
            Vector2 center = FoeSpawnPoint(swarmRadius);
            float rotation = Random.Range(0f, 2f * Mathf.PI);
            for (int member = 0; member < count; member++)
            {
                float angle = rotation + member * (2f * Mathf.PI / count);
                Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * swarmRadius;
                SpawnFoe(type, center + offset);
            }
        }

        if (def.guaranteedBalance)      // mark one strong enemy: it always drops a balance chest
        {
            foreach (FoeController f in FindObjectsByType<FoeController>())
                if (System.Array.IndexOf(RunGenerator.StrongFoes, f.type) >= 0) { f.dropsBalance = true; break; }
            def.guaranteedBalance = false;      // only once, even if the room is entered again
        }
    }

    Vector2 FoeSpawnPoint(float padding)
    {
        Vector2 p;
        int tries = 0;
        do
        {
            p = new Vector2(Random.Range(Center.x - RoomW / 2f + 2f, Center.x + RoomW / 2f - 2f),
                            Random.Range(Center.y - RoomH / 2f + 1.5f, Center.y + RoomH / 2f - 1.5f));
            tries++;
        } while ((Vector2.Distance(p, Hero.transform.position) < 7f + padding || NearDoor(p, padding)) && tries < 60);
        if (NearDoor(p, padding)) p = Center + new Vector2(Random.Range(-2f, 2f), Random.Range(-2f, 2f));
        return p;
    }

    void SpawnFoe(FoeType type, Vector2 position)
    {
        GameObject go = new GameObject(type.ToString());
        go.transform.position = position;
        go.AddComponent<FoeController>().Setup(type, Hero);
    }

    // enemies that appear in the middle of a fight (slime halves, the Necromancer's skeletons).
    // They count toward clearing the room, so the doors stay locked until they're dead too.
    public FoeController SpawnAdd(FoeType type, Vector2 position)
    {
        if (State != GState.Playing) return null;
        Remaining++;
        return MakeAdd(type, position);
    }

    // Same, but the enemy appears at the end of this frame. Use this from inside a hit (the slime splitting when it
    // dies): many attacks loop over FoeController.All while they deal damage, and a new enemy joining that list in
    // the middle of the loop would throw an error. The count goes up right away, so the room can't clear in between.
    readonly List<KeyValuePair<FoeType, Vector2>> pendingAdds = new List<KeyValuePair<FoeType, Vector2>>();
    public void QueueAdd(FoeType type, Vector2 position)
    {
        if (State != GState.Playing) return;
        Remaining++;
        pendingAdds.Add(new KeyValuePair<FoeType, Vector2>(type, position));
    }

    void FlushAdds()
    {
        if (pendingAdds.Count == 0) return;
        List<KeyValuePair<FoeType, Vector2>> list = new List<KeyValuePair<FoeType, Vector2>>(pendingAdds);
        pendingAdds.Clear();
        foreach (KeyValuePair<FoeType, Vector2> a in list) MakeAdd(a.Key, a.Value);
    }

    FoeController MakeAdd(FoeType type, Vector2 position)
    {
        position.x = Mathf.Clamp(position.x, Center.x - RoomW / 2f + 1f, Center.x + RoomW / 2f - 1f);
        position.y = Mathf.Clamp(position.y, Center.y - RoomH / 2f + 1f, Center.y + RoomH / 2f - 1f);
        GameObject go = new GameObject(type.ToString());
        go.transform.position = position;
        FoeController f = go.AddComponent<FoeController>();
        f.Setup(type, Hero);
        return f;
    }

    bool NearDoor(Vector2 p, float padding)
    {
        foreach (DoorRuntime d in runtime[RoomIndex].doors)
            if (Vector2.Distance(p, d.position) < DoorClearance + padding) return true;
        return false;
    }

    // the boss room has one door: the boss waits on the opposite side of the room
    Vector2 BossSpot()
    {
        List<DoorRuntime> doors = runtime[RoomIndex].doors;
        return doors.Count > 0 ? Center - doors[0].outward * 4f : Center + new Vector2(4f, 0f);
    }

    // which room is the hero standing inside (a little past the doorway)? -1 = in a corridor
    int RoomUnderHero()
    {
        Vector3 hp = Hero.transform.position;
        for (int i = 0; i < runtime.Length; i++)
        {
            Vector2 c = runtime[i].center;
            if (Mathf.Abs(hp.x - c.x) < RoomW / 2f - EntryInset && Mathf.Abs(hp.y - c.y) < RoomH / 2f - EntryInset) return i;
        }
        return -1;
    }

    // called every frame while playing: enter a new room as soon as the hero walks into it
    void WatchHero()
    {
        if (runtime[RoomIndex].status == RoomState.Fighting) return;      // can't leave a room mid-fight
        int at = RoomUnderHero();
        if (at >= 0 && at != RoomIndex) EnterRoom(at);
    }

    // ---------------------------------------------------------------- side-room chest
    // Clearing an optional room drops a chest in the middle of it. Touch it to pick a bonus.
    // (Devaun: swap the options in OpenChest for the real chest rewards.)
    void SpawnChest()
    {
        chestPos = Center;
        Sprite tile = SpriteFactory.Tile(ChestTile);
        chestObj = SpriteFactory.Make("Chest", tile != null ? tile : SpriteFactory.Square, tile != null ? Color.white : new Color(0.9f, 0.7f, 0.2f),
                                      Vector2.one * 1.6f, 8, null);
        chestObj.transform.position = chestPos;
        HudView.Float(chestPos + Vector2.up * 1.6f, "CHEST!", new Color(1f, 0.85f, 0.3f));
    }

    void WatchChest()
    {
        if (chestObj != null && Vector2.Distance(Hero.transform.position, chestPos) < ChestTouchRange) OpenChest();
    }

    void OpenChest()
    {
        FadeSprite.Spawn(chestPos, Vector2.one * 2.2f, new Color(1f, 0.85f, 0.3f, 0.7f), 0.4f, true);
        Destroy(chestObj);
        chestObj = null;

        List<RewardOption> opts = new List<RewardOption>();
        opts.Add(new RewardOption
        {
            title = "Healing Potion",
            desc = "Restores 50 health right now.",
            apply = () => Hero.Heal(50f)
        });
        opts.Add(new RewardOption
        {
            title = "Vitality Charm",
            desc = "+20 max health for the rest of the run, and heals 20.",
            apply = () => { Hero.maxHp += 20f; Hero.Heal(20f); }
        });
        OfferReward("CHEST OPENED  -  CHOOSE YOUR REWARD", "A bonus for clearing the optional room.", opts, GState.Playing);
    }

    // ---------------------------------------------------------------- hit-stop + screen shake (big moments)
    static float hitStopUntil, shakeAmp, shakeT, shakeDur;
    Vector3 camBase;
    bool camBaseSet;

    // freezes the game for a split second (it keeps running at 5% speed)
    public static void HitStop(float seconds) { hitStopUntil = Time.unscaledTime + seconds; }

    public static void Shake(float amplitude, float seconds)
    {
        shakeAmp = Mathf.Max(shakeAmp * (shakeDur > 0f ? shakeT / shakeDur : 0f), amplitude);
        shakeDur = shakeT = seconds;
    }

    void UpdateHitStop()
    {
        if (hitStopUntil <= 0f) return;
        if (Time.unscaledTime < hitStopUntil) Time.timeScale = 0.05f;
        else { Time.timeScale = 1f; hitStopUntil = 0f; }
    }

    // ---------------------------------------------------------------- camera
    // Follows the hero and stops at the edge of the dungeon so you never see empty space.
    void LateUpdate()
    {
        FlushAdds();
        if (cam == null) cam = Camera.main;
        if (cam == null || Hero == null || runtime == null) return;

        // the area of the screen above the HUD, in world units
        float halfHeight = cam.orthographicSize - CameraBelowCenter;
        float halfWidth = cam.orthographicSize * cam.aspect;

        // the outer edge of the whole dungeon
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (RoomRuntime r in runtime)
        {
            minX = Mathf.Min(minX, r.center.x - RoomW / 2f - 1f);
            maxX = Mathf.Max(maxX, r.center.x + RoomW / 2f + 1f);
            minY = Mathf.Min(minY, r.center.y - RoomH / 2f - 1f);
            maxY = Mathf.Max(maxY, r.center.y + RoomH / 2f + 1f);
        }

        Vector3 hero = Hero.transform.position;
        float goalX = ClampView(hero.x, minX, maxX, halfWidth);
        float goalY = ClampView(hero.y, minY, maxY, halfHeight) - CameraBelowCenter;

        if (!camBaseSet) { camBase = cam.transform.position; camBaseSet = true; }
        Vector3 now = camBase;                                // follow from the un-shaken position
        float follow = camSnap ? 1f : 1f - Mathf.Exp(-CameraSmoothing * Time.unscaledDeltaTime);
        camSnap = false;
        camBase = new Vector3(Mathf.Lerp(now.x, goalX, follow), Mathf.Lerp(now.y, goalY, follow), now.z);

        Vector3 jolt = Vector3.zero;
        if (shakeT > 0f)
        {
            shakeT -= Time.unscaledDeltaTime;
            float k = shakeAmp * Mathf.Clamp01(shakeT / shakeDur);
            jolt = new Vector3(Random.Range(-k, k), Random.Range(-k, k), 0f);
        }
        cam.transform.position = camBase + jolt;
    }

    // keeps the view inside [min, max]; if the whole dungeon already fits on screen, centre it
    static float ClampView(float v, float min, float max, float half)
    {
        if (max - min <= 2f * half) return (min + max) / 2f;
        return Mathf.Clamp(v, min + half, max - half);
    }

    public void FoeDied(FoeController foe)
    {
        Remaining--;
        if (Remaining > 0) return;
        GameSfx.Play(SoundCue.RoomClear);

        if (RoomIndex == Rooms.Length - 1)
        {
            Invoke("BossCleared", 1.2f);                 // boss down -> secondary weapon reward -> win screen
        }
        else
        {
            SetDoor(true);                               // room cleared -> unlock the door
            HudView.Float(Hero.transform.position + Vector3.up * 1.6f, "DOOR UNLOCKED", new Color(0.5f, 1f, 0.6f));
            if (Rooms[RoomIndex].side) Chest.Spawn(foe.transform.position, Tier.Element, Tier.Element, false, Tier.Balance);     // side room: an element chest; a balance item once you have every element
        }
    }

    // ---------------------------------------------------------------- rewards
    // the reward screen is done (picked, or there was nothing to pick)
    void CloseReward()
    {
        SetState(afterReward);
        if (advanceAfterReward) { advanceAfterReward = false; NextStage(); }
        ShowNextQueued();
    }

    // more rewards waiting to be shown one after another (a merged chest). Each one is rolled when its turn
    // comes, so it never repeats something you got a moment ago.
    readonly Queue<System.Func<Reward>> rewardQueue = new Queue<System.Func<Reward>>();

    public void QueueReward(System.Func<Reward> roll)
    {
        rewardQueue.Enqueue(roll);
        ShowNextQueued();
    }

    void ShowNextQueued()
    {
        while (rewardQueue.Count > 0 && State == GState.Playing)
        {
            Reward r = rewardQueue.Dequeue()();
            if (r != null) ShowReward(r);      // (Heal is given quietly, so the loop goes on to the next one)
        }
    }

    void OfferReward(string title, string sub, List<RewardOption> options, GState after)
    {
        RewardTitle = title;
        RewardSub = sub;
        RewardOptions.Clear();
        RewardOptions.AddRange(options);
        RewardSel = 0;
        afterReward = after;
        rewardOpenedAt = Time.unscaledTime;
        SetState(options.Count > 0 ? GState.Reward : after);
        if (options.Count > 0) GameSfx.Play(SoundCue.Reward);
    }

    // one reward (chest / boss): Heal is given quietly; anything else opens the reward screen to tell the player.
    // Rewards with AskFirst (weapon functions) show Apply / Skip; the rest are given right away and show OK.
    // alwaysScreen = true (boss): even a reward with no choice stops on an OK screen, so the player isn't thrown into the next stage
    const float RefuseHeal = 20f;      // health for refusing a balance item or skipping a function

    // the picture the reward screen shows for a reward (null = none, so its weapon icon is used)
    static string PicOf(Reward r)
    {
        if (r is Wearable) return ((Wearable)r).pic;
        if (r is Consumable) return ((Consumable)r).pic;
        if (r is ElementReward) return ((ElementReward)r).pic;
        if (r is FunctionReward) return ((FunctionReward)r).pic;
        return null;
    }

    public void ShowReward(Reward r, GState after = GState.Playing, bool alwaysScreen = false)
    {
        if (r.tier == Tier.Heal) { r.Give(Hero); return; }
        List<RewardOption> opts = new List<RewardOption>();
        string sub = r.tier + " reward";
        string pic = PicOf(r);
        if (r is Wearable w && (w.SlotsFull(Hero) || w is BalanceItem))     // balance items always ask; rings only when full (then pick one to take off)
        {
            string kind = w is Ring ? "Rings" : "Balance slots", one = w is Ring ? "a ring" : "an item";
            sub = w.SlotsFull(Hero) ? kind + " full  -  Accept, then choose " + one + " to replace.  Refuse leaves it."
                                    : "Balance item  -  Accept to wear it (it has a drawback).  Refuse leaves it.";
            BalanceItem bi = r as BalanceItem;
            opts.Add(new RewardOption
            {
                title = "Accept",
                desc = bi != null && bi.drawback != null ? r.desc.Replace(" " + bi.drawback, "") : r.desc,
                drawback = bi != null ? bi.drawback : null,
                apply = () => AcceptWear(w),
                icon = r.icon,
                pic = pic
            });
            bool healOnRefuse = w is BalanceItem;      // refusing a balance item gives a little health back
            opts.Add(new RewardOption
            {
                title = "Refuse",
                desc = healOnRefuse ? "Leave it.  +" + RefuseHeal + " health." : "Leave it.",
                apply = healOnRefuse ? (System.Action)(() => Hero.Heal(RefuseHeal)) : null,
                icon = r.icon,
                pic = pic,
                dim = true
            });
        }
        else if (r.AskFirst && !(r is Wearable))     // (a ring / balance item with a free slot is just put on, below)
        {
            opts.Add(new RewardOption { title = "Apply", desc = r.desc, apply = () => r.Give(Hero), icon = r.icon, pic = pic });
            bool healOnSkip = r is FunctionReward;     // skipping a function gives a little health back
            FunctionDef keep = (r as FunctionReward) != null ? ((FunctionReward)r).CurrentAction(Hero) : null;     // Skip shows the action you keep (e.g. the revolver)
            opts.Add(new RewardOption
            {
                title = "Skip",
                desc = healOnSkip ? "Keep what you have.  +" + RefuseHeal + " health." : "Keep what you have.",
                apply = healOnSkip ? (System.Action)(() => Hero.Heal(RefuseHeal)) : null,
                icon = r.icon,
                pic = keep != null ? FunctionReward.FnPic(r.icon, keep.name) : pic
            });
        }
        else
        {
            r.Give(Hero);
            opts.Add(new RewardOption { title = "OK", desc = r.desc, apply = null, icon = r.icon, pic = pic });
        }
        OfferReward("REWARD  -  " + r.title.ToUpper(), sub, opts, after);
    }

    // ---- rings / balance items: picking a slot ----
    // Accept: put it on, or (every slot full) start the slot pick
    void AcceptWear(Wearable w)
    {
        if (!w.SlotsFull(Hero)) { w.Give(Hero); return; }
        Pending = w;
        SlotPick = true;
        SlotSel = 0;
        rewardOpenedAt = Time.unscaledTime;     // so the same key press can't also pick a slot
    }

    void UpdateSlotPick()
    {
        int n = Pending.Worn(Hero).Count;
        bool column = Pending is BalanceItem;       // balance slots are a column: up / down; rings are a row: left / right
        if ((column ? MenuDown : MenuNext).WasPressedThisFrame()) SlotSel = (SlotSel + 1) % n;
        if ((column ? MenuUp : MenuPrev).WasPressedThisFrame()) SlotSel = (SlotSel + n - 1) % n;
        if (Choice1.WasPressedThisFrame()) SlotSel = 0;
        if (Choice2.WasPressedThisFrame() && n > 1) SlotSel = 1;
        if (Choice3.WasPressedThisFrame() && n > 2) SlotSel = 2;
        if (Back.WasPressedThisFrame()) { BackFromSlotPick(); return; }
        if (ConfirmReward.WasPressedThisFrame() && Time.unscaledTime - rewardOpenedAt >= RewardConfirmDelay) SwapSlot(SlotSel);
    }

    // mouse over a slot (HudView)
    public void HoverSlot(int slot)
    {
        if (SlotPick && slot >= 0 && slot < Pending.Worn(Hero).Count) SlotSel = slot;
    }

    // back to Accept / Refuse
    public void BackFromSlotPick()
    {
        SlotPick = false;
        Pending = null;
        rewardOpenedAt = Time.unscaledTime;
    }

    // take off the one in this slot, put the new one on, close the reward screen (keys or a click in HudView)
    public void SwapSlot(int slot)
    {
        if (!SlotPick || slot < 0 || slot >= Pending.Worn(Hero).Count) return;
        Pending.Replace(Hero, slot);      // the new one goes in the same slot
        SlotPick = false;
        Pending = null;
        ResumeFrame = Time.frameCount;
        CloseReward();
    }

    // (no longer called: main rooms give no reward screen now - see ShowReward / Chest)
    // room 1 -> an ACTION for the primary weapon, rooms 2 and 3 -> an ELEMENT
    void RoomReward()
    {
        rewardPending = false;
        if (State != GState.Playing || Hero == null) return;

        HeroController.OwnedWeapon w = Hero.Weapons[0];
        WeaponDef wd = w.Def;
        List<RewardOption> opts = new List<RewardOption>();

        // the first room cleared in each stage teaches an ACTION to a weapon that hasn't picked one yet (stage 1: the
        // primary weapon, later stages: the weapon the last boss gave); every other room gives an ELEMENT
        int slot = -1;
        if (!stageActionDone)
            for (int i = Hero.Weapons.Count - 1; i >= 0 && slot < 0; i--)
                if (!actionPicked.Contains(Hero.Weapons[i].id) && Hero.Weapons[i].Def.actions.Length > 1) slot = i;
        if (slot >= 0)
        {
            stageActionDone = true;
            int ws = slot;
            wd = Hero.Weapons[ws].Def;
            actionPicked.Add(Hero.Weapons[ws].id);
            for (int i = 1; i < wd.actions.Length; i++)
            {
                int a = i;      // copy for the closure
                FunctionDef f = wd.actions[a];
                opts.Add(new RewardOption
                {
                    title = f.name,
                    desc = f.desc + "\n" + CombatData.StatLine(f) + "\n" + AttrList(f),
                    apply = () => Hero.SetAction(ws, a)
                });
            }
            FunctionDef d = wd.actions[0];
            opts.Add(new RewardOption
            {
                title = "Keep " + d.name,
                desc = d.desc + "\n" + CombatData.StatLine(d) + "\n" + AttrList(d),
                apply = null
            });
            OfferReward("ROOM CLEARED  -  CHOOSE AN ACTION",
                        "This decides how your " + wd.name + " attacks for the rest of the run.", opts, GState.Playing);
        }
        else
        {
            // up to 3 elements you don't have yet, in random order
            List<int> pool = new List<int>();
            for (int e = 0; e < CombatData.ElementNames.Length; e++) if (!w.elements.Contains(e)) pool.Add(e);
            for (int i = pool.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); int tmp = pool[i]; pool[i] = pool[j]; pool[j] = tmp; }
            if (pool.Count > 3) pool.RemoveRange(3, pool.Count - 3);
            foreach (int e in pool)
            {
                int el = e;
                FunctionDef f = CombatData.Resolve(w.id, w.action, el);
                opts.Add(new RewardOption
                {
                    title = CombatData.ElementNames[el],
                    desc = "Adds " + CombatData.ElementEffect[el] + "\nYour attack becomes: " + f.name + "\nSwitch with " + HeroController.NextElement.Keys() + " / " + HeroController.PrevElement.Keys(),
                    apply = () => Hero.AddElement(0, el)
                });
            }
            OfferReward("ROOM CLEARED  -  " + (opts.Count > 1 ? "CHOOSE AN ELEMENT" : "NEW ELEMENT"),
                        "Elements add an attribute and a special effect to your " + wd.name + ".", opts, GState.Playing);
        }
    }

    // stage boss -> ONE Weapon-tier reward on the reward screen, then the next stage (or the win screen after the last one)
    void BossCleared()
    {
        if (State != GState.Playing || Hero == null) return;
        bool lastStage = Stage >= StageCount;
        EarnedWeapon = null;                     // (the win screen only mentions a weapon from THIS boss)

        Reward r = RewardPool.Roll(Tier.Weapon, Tier.Weapon, Hero);
        if (r is WeaponReward) EarnedWeapon = r.title;
        if (r != null) ShowReward(r, lastStage ? GState.Win : GState.Playing, true);     // boss: keep the OK screen
        else if (lastStage) SetState(GState.Win);        // nothing left to give

        if (!lastStage)
        {
            if (State == GState.Reward) advanceAfterReward = true;     // start the next stage once the reward is closed
            else NextStage();                                          // (nothing to show)
        }
    }

    static string AttrList(FunctionDef f)
    {
        string s = "";
        foreach (Attr a in f.attrs) s += (s == "" ? "" : " + ") + "<color=#" + CombatData.AttrHex(a) + ">" + a.ToString().ToUpper() + "</color>";
        return s;
    }

    public void PlayerDied()
    {
        SetState(GState.Lose);
        GameSfx.Play(SoundCue.GameOver);
    }
}
