using System.Collections.Generic;
using UnityEngine;

public enum FoeType { Brute, Archer, Mage, Boss, SkeletonSwarm, Charger, Slime, SlimeMini, Imp, Necromancer, Shielder, Warchief, Lich, Goblin }

// Every enemy has an obvious strength (resists an attribute) and an exploitable weakness.
//   Brute : armored       -> resists SLASH,    weak to PUNCTURE   (slow, melee contact)
//   Archer: wind cloak    -> resists PUNCTURE, weak to FIRE       (fast, keeps its distance)
//   Mage  : fire barrier  -> resists FIRE,     weak to SLASH      (slow, long range, accurate; must be rushed)
//   Slime : squishy       -> resists IMPACT,   weak to FROZEN     (hops; splits in two on death - unless it dies chilled: then it shatters)
//   Imp   : fire demon    -> resists FIRE,     weak to VOID       (throws fireballs, blinks away when hit; a Void hit pins it in place)
//   Necromancer           -> resists VOID,     weak to SHOCK      (keeps away and raises skeletons; a Shock hit breaks the spell)
//   Shielder (Shield Orc) -> blocks SLASH / PUNCTURE from the front, weak to POISON (turns slowly: get behind it; poison seeps past the shield)
//   Goblin (Bomb Goblin)  -> resists FIRE,     weak to FROZEN     (keeps away, lobs bombs at where you stand; a Frozen hit puts the fuse out)
//   Boss  : weakness CHANGES each phase (Slash -> Fire -> Puncture); the aura color shows the current weakness.
//   Warchief (Orc Warchief, stage 2 boss): Puncture -> Frozen -> Shock. Charges (a wall stuns him), jump slams, calls Brutes.
//   Lich (stage 3 boss): Impact -> Fire -> Void. Keeps its distance; lines of shadow spikes, raises skeletons, graves erupt under you.
public class FoeController : MonoBehaviour
{
    public static readonly List<FoeController> All = new List<FoeController>();
    static readonly Attr[] WardenWeak = { Attr.Slash, Attr.Fire, Attr.Puncture };
    static readonly Attr[] WarchiefWeak = { Attr.Puncture, Attr.Frozen, Attr.Shock };
    static readonly Attr[] LichWeak = { Attr.Impact, Attr.Fire, Attr.Void };
    Attr[] BossWeak { get { return type == FoeType.Warchief ? WarchiefWeak : type == FoeType.Lich ? LichWeak : WardenWeak; } }   // weakness of each phase
    public static bool IsBossType(FoeType t) { return t == FoeType.Boss || t == FoeType.Warchief || t == FoeType.Lich; }
    public bool IsBoss { get { return IsBossType(type); } }

    public FoeType type;
    public bool dropsBalance;     // always drops a balance chest when it dies (RoomDirector.SpawnFoes marks one on stage 1)
    public float hp;
    public float maxHp;
    public float radius;
    public int phase;
    public bool IsDead { get { return dead; } }
    public bool Burning { get { return burnT > 0f; } }                    // for the flame effect
    public bool Chilled { get { return slowT > 0f || (stunT > 0f && frozenLook); } }   // for the ice effect

    HeroController hero;
    Rigidbody2D rb;
    SpriteRenderer bodySr;
    Color flashColor = Color.white;     // body color while hit-flashing
    SpriteRenderer auraSr;
    Color baseColor;

    float speed;
    float slowT, contactCd, shootT, windupT, flash, invuln;
    float poisonT;                  // standing in a toxic pool: a little slower
    float critFxCd;                 // throttles the weak-spot flash
    SpriteRenderer burnArt, curseArt, stunArt;    // animated status effects on the enemy (pixfang sheets)
    [System.NonSerialized] public float shockCd;     // Shock element: this enemy just sent a lightning jump
    float burnT, burnTick;          // Fire element: damage over time
    float burnMult = 1f;            // weak burns (passed on by a Fire Curse) only do part of the damage
    float strafeDir = 1f;
    bool dead;
    bool windingUp;
    Vector2 lockedAim;              // Archer: direction locked in when the wind-up starts (shown by the aim line)
    Vector2 knockVel; float knockT; // short push from heavy melee hits (feedback #10)
    SpriteRenderer aimLine;         // Archer telegraph (feedback #15)
    float castRingK = 1f;           // 1 for the old circle, 1/3 for the pixel rune circle
    SpriteRenderer castRing;        // Mage telegraph: magic circle under its feet while it charges (feedback #15)

    // Soul Link (Sorcerer Tome): linked enemies take a share of each other's damage
    public const float LinkShare = 0.25f;     // share of the damage that spreads to the other chained enemies
    public const float LinkRadius = 3.5f;
    static int nextLinkGroup = 1;
    static bool sharingDamage;      // stops shared damage from being shared again (no chain reaction)
    int linkGroup;
    float linkT;
    FoeController linkAnchor;       // the enemy the chain was cast on; the others draw their chain to it
    SpriteRenderer linkLine;
    BeamFx linkFx;                  // pixel chain (null = old flat line)
    BeamStyle linkStyle = BeamStyle.Arcane;
    float linkDps, linkTick;        // damage over time while chained
    // the element the chain carries: Fire = everyone on it burns, Ice = everyone on it is slowed, Shock = a jolt runs
    // along the chain, Void = the chain drags them together, Poison = when one dies the chain grabs another enemy nearby
    Attr linkElem; bool linkHasElem;
    float linkFxT, linkJoltT;
    const float LinkJoltGap = 0.8f, LinkJolt = 5f, LinkDrag = 1f;

    // control effects from the hero's weapons
    float stunT;                    // can't move or attack (hammer, rock spike, ice Soul Drain)
    bool frozenLook;                // the stun is a freeze: tinted ice blue
    float fearT;                    // runs away from the hero and doesn't attack (Soul Banner Wail)
    public bool IsStunned { get { return stunT > 0f; } }
    public bool Frozen { get { return stunT > 0f && frozenLook; } }
    public bool Poisoned { get { return poisonT > 0f; } }
    // knight weapon x element counters: sword ice hits (3 = freeze), sword poison stacks (5 = burst)
    [System.NonSerialized] public int swordIce, venom;
    float swordIceT;                // the sword's ice shards melt off if the enemy isn't stabbed again for a while
    bool iceBlock;                  // frozen solid in a block of ice (3rd ice sword thrust): the next hit shatters it
    float iceFormT;
    SpriteRenderer iceArt;
    public const float SwordIceKeep = 4f, IceBlockTime = 3f, IceBlockMul = 3f;

    // the ice sword's thrust: one more shard on this enemy; returns the count (3 = it freezes into a block)
    public int AddSwordIce()
    {
        if (dead || iceBlock) return 0;
        swordIceT = SwordIceKeep;
        return ++swordIce;
    }
    // shards shown on the enemy by StatusFx: the ice sword's 1-2-3, otherwise 3 while chilled
    public int IceShards { get { return iceBlock ? 0 : swordIce > 0 ? swordIce : (Chilled ? 3 : 0); } }
    public bool IceBlocked { get { return iceBlock; } }

    // the 3rd shard: the enemy is frozen solid in a block of ice
    public void IceBlock() { IceBlock(IceBlockTime); }

    // a frozen enemy is cracked out of the ice (the ice Dagger Swing's crit): the freeze ends
    public void Thaw()
    {
        if (!Frozen) return;
        stunT = 0f;
        BreakIce();
    }

    // frozen solid for `time` seconds (the ice Piercing Shot freezes for 1 s); the next hit shatters it (x3), like the sword's
    public void IceBlock(float time)
    {
        swordIce = 0;
        Stun(time, true);
        if (!Frozen) return;                      // the boss resisted
        iceBlock = true;
        ExtraFx.Sheet form = ExtraFx.Get("iceform");
        iceFormT = form != null ? form.frames.Length / form.fps : 0f;
        if (iceArt != null) Destroy(iceArt.gameObject);
        iceArt = ExtraFx.Play(iceFormT > 0f ? "iceform" : "icehold", transform.position, IceScale, 0f, 14, iceFormT <= 0f, transform);
        if (iceArt != null) iceArt.transform.localPosition = new Vector3(0f, -radius * 0.95f, 0f);
    }
    Vector2 IceScale { get { return Vector2.one * Mathf.Clamp(radius / 0.42f, 0.8f, 2.4f); } }

    // the block breaks (struck, or it just thawed)
    void BreakIce()
    {
        if (!iceBlock) return;
        iceBlock = false;
        if (iceArt != null) Destroy(iceArt.gameObject);
        iceArt = null;
        SpriteRenderer b = ExtraFx.Play("icebreak", (Vector2)transform.position + Vector2.down * radius * 0.95f, IceScale, 0f, 19, false);
        if (b == null) ExtraFx.Play("shatter", transform.position, Vector2.one * Mathf.Max(0.5f, radius), 0f, 19, false);
    }

    void UpdateIceBlock(float dt)
    {
        if (swordIceT > 0f && (swordIceT -= dt) <= 0f) swordIce = 0;
        if (!iceBlock) return;
        if (!Frozen) { BreakIce(); return; }        // thawed out
        if (iceFormT > 0f && (iceFormT -= dt) <= 0f)
        {
            if (iceArt != null) Destroy(iceArt.gameObject);
            iceArt = ExtraFx.Play("icehold", transform.position, IceScale, 0f, 14, true, transform);
            if (iceArt != null) iceArt.transform.localPosition = new Vector3(0f, -radius * 0.95f, 0f);
        }
    }
    float brittleT;                 // frozen by the returning ice axe: the next hit does +50%
    public void Brittle(float t) { brittleT = Mathf.Max(brittleT, t); }

    // the boss resists crowd control: after a stun / freeze or a slow it's immune to that kind for BossCcImmunity
    // seconds after it wears off, so it can't be locked down (Rock Spike, Shockwave, ice Soul Drain, ice Curse...)
    public const float BossCcImmunity = 3f;
    float stunImmuneT, slowImmuneT, resistMsgT;

    // Curse (Soul Banner): takes more damage from everything; jumps to the nearest enemy when this one dies
    public const float CurseBonus = 0.25f, IceCurseBonus = 0.5f, FireSpread = 0.25f;
    float curseT, curseDps, curseTick;
    bool curseFire, curseIce;
    SpriteRenderer curseMark;
    public bool IsCursed { get { return curseT > 0f; } }

    const float ArcherWindup = 0.35f;
    const float MageWindup = 0.9f;
    const float ChargeWindup = 0.6f;
    const float ChargeSpeed = 15f, ChargeDuration = 0.55f, ChargeRange = 6.5f;
    const float ChargeCooldown = 1.8f, WallStun = 1.5f;
    static readonly Color ChargeFlash = new Color(1f, 0.45f, 0.3f);     // the charge warning blinks white / red-orange
    float chargeT;

    // ---------------- Slime ----------------
    const float HopTime = 0.35f, HopRest = 0.45f, HopBoost = 2.2f;   // hops: 0.35s in the air, then rests
    float hopT;
    Vector2 hopDir;

    // ---------------- Imp ----------------
    const float ImpWindup = 0.5f, ImpShotCd = 2.2f, ImpBlinkCd = 2.5f, ImpAnchorTime = 2f;
    float blinkCd, anchorT;         // anchorT > 0: pinned by a Void hit, can't blink

    // ---------------- Necromancer ----------------
    const float NecroWindup = 1.0f, NecroSummonCd = 6f, NecroBoltCd = 2.5f;
    const int NecroMaxMinions = 4, NecroPerCast = 2;
    readonly List<FoeController> minions = new List<FoeController>();
    // the blood sigil under its feet while it casts (fx_necrosigil, from the PixelFX shadow/hex-sigil sheet). It is timed
    // so its burst lands right when the skeletons rise (1.0 s = NecroWindup), then it fades out. Missing file = the old rune circle.
    SpriteRenderer sigil;
    const float SigilFeet = 0.3f;

    // ---------------- Bomb Goblin ----------------
    // keeps 5-8 away, holds a lit bomb over its head for GoblinWindup, then lobs it at where the hero stands.
    // The red circle shows from the throw; the bomb lands after GoblinBombFlight and goes off GoblinBombFuse later
    // (1.5 s to step out). A FROZEN hit while it holds the bomb puts the fuse out.
    const float GoblinWindup = 0.6f, GoblinThrowCd = 3f, GoblinRange = 10f, GoblinNear = 5f, GoblinFar = 8f;
    const float GoblinBombFlight = 0.8f, GoblinBombFuse = 0.7f, GoblinBombRadius = 1.3f, GoblinBombDmg = 14f;
    SpriteRenderer heldBomb;

    // ---------------- Shield Orc ----------------
    const float ShieldTurn = 100f;      // degrees per second: it can't keep up with a dash around it
    const float ShieldArc = 70f;        // hits from within this angle of where the shield points are blocked
    const float ShieldBlock = 0.2f;     // blocked hits do 20%
    Vector2 shieldFacing = Vector2.left;
    public Vector2 ShieldFacing { get { return shieldFacing; } }
    SpriteRenderer shieldBar;           // a pale bar on the shield side, so the player can see where it points
    float blockFxCd;

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    // multipliers per attribute: <1 = resists, >1 = weak. Index = (int)Attr
    public float[] Mods()
    {
        float[] m = new float[CombatData.AttrCount];      // one per Attr
        for (int i = 0; i < m.Length; i++) m[i] = 1f;
        switch (type)
        {
            case FoeType.Brute:
                m[(int)Attr.Slash] = 0.4f; m[(int)Attr.Puncture] = 2f; break;
            case FoeType.Archer:
                m[(int)Attr.Puncture] = 0.4f; m[(int)Attr.Fire] = 2f; break;
            case FoeType.Mage:
                m[(int)Attr.Fire] = 0.4f; m[(int)Attr.Slash] = 2f; break;
            case FoeType.SkeletonSwarm:
                m[(int)Attr.Puncture] = 0.4f; m[(int)Attr.Impact] = 2f; break;
            case FoeType.Charger:
                m[(int)Attr.Impact] = 0.4f; m[(int)Attr.Frozen] = 2f; break;
            case FoeType.Slime:
            case FoeType.SlimeMini:
                m[(int)Attr.Impact] = 0.4f; m[(int)Attr.Frozen] = 2f; break;
            case FoeType.Imp:
                m[(int)Attr.Fire] = 0.3f; m[(int)Attr.Void] = 2f; break;
            case FoeType.Necromancer:
                m[(int)Attr.Void] = 0.4f; m[(int)Attr.Shock] = 2f; break;
            case FoeType.Shielder:
                m[(int)Attr.Poison] = 2f; break;      // the front block is in Damage (it depends on where the hero is)
            case FoeType.Goblin:
                m[(int)Attr.Fire] = 0.4f; m[(int)Attr.Frozen] = 2f; break;
            case FoeType.Boss:
            case FoeType.Warchief:
            case FoeType.Lich:
                m[(int)Attr.Slash] = 0.5f; m[(int)Attr.Puncture] = 0.5f; m[(int)Attr.Fire] = 0.5f; m[(int)Attr.Frozen] = 0.7f; m[(int)Attr.Impact] = 0.5f;
                m[(int)Attr.Shock] = 0.6f; m[(int)Attr.Poison] = 0.6f; m[(int)Attr.Void] = 0.6f;
                m[(int)BossWeak[phase]] = 2.2f;
                break;
        }
        return m;
    }

    public void Setup(FoeType t, HeroController target)
    {
        type = t;
        hero = target;

        rb = gameObject.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        CircleCollider2D col = gameObject.AddComponent<CircleCollider2D>();
        bodyCol = col;

        // feedback #16: enemies don't physically push the hero around (contact damage still works, like Soul Knight)
        Collider2D heroCol = target != null ? target.GetComponent<Collider2D>() : null;
        if (heroCol != null) Physics2D.IgnoreCollision(col, heroCol);

        switch (t)
        {
            case FoeType.Brute:
                hp = 60f; speed = 1.8f; radius = 0.65f; baseColor = new Color(0.55f, 0.57f, 0.62f); rb.mass = 5f; break;
            case FoeType.Archer:
                hp = 36f; speed = 2.9f; radius = 0.40f; baseColor = new Color(0.30f, 0.70f, 0.42f); rb.mass = 1f; break;
            case FoeType.Mage:
                hp = 32f; speed = 1.4f; radius = 0.40f; baseColor = new Color(0.63f, 0.40f, 0.91f); rb.mass = 1f; break;
            case FoeType.SkeletonSwarm:
                hp = 14f; speed = 3.7f; radius = 0.28f; baseColor = new Color(0.87f, 0.84f, 0.75f); rb.mass = 0.6f; break;
            case FoeType.Charger:
                hp = 65f; speed = 2.2f; radius = 0.62f; baseColor = new Color(1f, 0.68f, 0.44f); rb.mass = 6f;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                break;
            case FoeType.Slime:
                hp = 30f; speed = 2.0f; radius = 0.42f; baseColor = new Color(0.45f, 0.85f, 0.8f); rb.mass = 1.5f; break;
            case FoeType.SlimeMini:
                hp = 10f; speed = 2.6f; radius = 0.26f; baseColor = new Color(0.45f, 0.85f, 0.8f); rb.mass = 0.6f; break;
            case FoeType.Imp:
                hp = 26f; speed = 3.2f; radius = 0.36f; baseColor = new Color(1f, 0.55f, 0.25f); rb.mass = 0.8f; break;
            case FoeType.Necromancer:
                hp = 40f; speed = 1.3f; radius = 0.42f; baseColor = new Color(0.3f, 0.75f, 0.65f); rb.mass = 1f; break;
            case FoeType.Shielder:
                hp = 55f; speed = 1.7f; radius = 0.55f; baseColor = new Color(0.85f, 0.35f, 0.3f); rb.mass = 5f; break;
            case FoeType.Goblin:
                hp = 28f; speed = 2.6f; radius = 0.36f; baseColor = new Color(0.5f, 0.8f, 0.35f); rb.mass = 0.8f; break;
            case FoeType.Warchief:
                hp = 520f; speed = 1.9f; radius = 1.2f; baseColor = new Color(0.55f, 0.75f, 0.4f); rb.mass = 30f;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                break;
            case FoeType.Lich:
                hp = LichHp; speed = 1.6f; radius = 1.25f; baseColor = new Color(0.62f, 0.5f, 0.85f); rb.mass = 30f; break;
            default:
                hp = 420f; speed = 1.8f; radius = 1.3f; baseColor = new Color(0.92f, 0.92f, 0.95f); rb.mass = 30f;
                // the last stage's Warden is harder: more HP, 2 more bones per ring, rings come 0.3 s sooner
                hardWarden = RoomDirector.Instance != null && RoomDirector.Instance.Stage >= RoomDirector.StageCount;
                if (hardWarden) hp = HardWardenHp;
                break;
        }
        maxHp = hp;
        col.radius = radius;
        shootT = Random.Range(0.8f, 1.8f);

        int tileId = t == FoeType.Archer ? SpriteFactory.TileArcher
                   : t == FoeType.Mage ? SpriteFactory.TileMage
                   : t == FoeType.Boss || t == FoeType.SkeletonSwarm ? SpriteFactory.TileBoss : SpriteFactory.TileBrute;
        Sprite foeTile = SpriteFactory.Tile(tileId);
        if (foeTile != null) baseColor = Color.Lerp(Color.white, baseColor, 0.75f); // keep a class tint on the beige tile
        bodySr = SpriteFactory.Make("Body", foeTile != null ? foeTile : SpriteFactory.Circle, baseColor,
                                    Vector2.one * radius * (foeTile != null ? 2.6f : 2f), 10, transform)
                              .GetComponent<SpriteRenderer>();
        // Pixel Crawler sprite (animated, faces the hero), or a one-picture enemy (ExtraFoes).
        // Stays white so the art keeps its own colors; hits flash red. (The atlas Charger keeps its orange tint,
        // so it doesn't look like the Brute; the minotaur picture needs none.)
        bool onePicture = ExtraFoes.Dress(bodySr, t);
        if (onePicture || PixelArt.DressFoe(bodySr, t))
        {
            if (onePicture || t != FoeType.Charger) baseColor = Color.white;
            bodySr.color = baseColor;
            flashColor = new Color(1f, 0.5f, 0.5f);
            gameObject.AddComponent<StatusFx>().Setup(this);
        }

        // telegraphs (hidden until the enemy winds up a shot)
        if (t == FoeType.Archer || t == FoeType.Charger)
        {
            aimLine = SpriteFactory.Make("AimLine", SpriteFactory.Square, new Color(1f, 0.9f, 0.3f, 0.55f), new Vector2(1f, 0.05f), 8, transform)
                                   .GetComponent<SpriteRenderer>();
            aimLine.enabled = false;
        }
        else if (t == FoeType.Mage || t == FoeType.Necromancer)
        {
            castRing = SpriteFactory.Make("CastRing", SpriteFactory.Circle, new Color(0.8f, 0.45f, 1f, 0.35f), Vector2.one * radius * 3f, 8, transform)
                                    .GetComponent<SpriteRenderer>();
            if (PixelFx.Dress(castRing, Fx.RuneCircle, radius * 3f, 0)) castRingK = 1f / 3f;      // the rune circle picture is 3 units across
            castRing.enabled = false;
        }
        else if (t == FoeType.Goblin)
        {
            // the lit bomb it holds over its head while winding up a throw (the same picture it then throws)
            Sprite b = ExtraFoes.Get("goblinbomb");
            heldBomb = SpriteFactory.Make("HeldBomb", b != null ? b : SpriteFactory.Bomb, Color.white, Vector2.one * (b != null ? 0.55f : 0.5f), 12, transform)
                                    .GetComponent<SpriteRenderer>();
            heldBomb.transform.localPosition = new Vector3(0f, radius + 0.55f, 0f);
            heldBomb.enabled = false;
        }

        // new enemies: start timers off so a group doesn't act in step
        hopT = -Random.Range(0f, HopRest);
        if (t == FoeType.Necromancer) shootT = Random.Range(1.5f, 3f);       // first summon comes quickly
        if (t == FoeType.Goblin) shootT = Random.Range(1.5f, 2.5f);          // first bomb: give the player a moment to spot it
        if (t == FoeType.Shielder)
        {
            if (target != null)
            {
                Vector2 toHero = (Vector2)(target.transform.position - transform.position);
                if (toHero.sqrMagnitude > 0.0001f) shieldFacing = toHero.normalized;
            }
            shieldBar = SpriteFactory.Make("ShieldSide", SpriteFactory.Square, new Color(0.85f, 0.9f, 1f, 0.55f),
                                           new Vector2(0.1f, radius * 1.8f), 11, transform).GetComponent<SpriteRenderer>();
            PlaceShieldBar();
        }

        if (IsBossType(t)) SetupBoss();

        // little details so each type reads differently (only needed for the circle placeholders)
        if (foeTile != null && t != FoeType.Boss) return;
        switch (t)
        {
            case FoeType.Brute:
                SpriteFactory.Make("Plate", SpriteFactory.Square, new Color(0.82f, 0.84f, 0.9f), new Vector2(radius * 1.3f, radius * 0.45f), 11, transform);
                SpriteFactory.Make("Visor", SpriteFactory.Square, new Color(0.15f, 0.15f, 0.2f), new Vector2(radius * 0.9f, radius * 0.18f), 12, transform)
                             .transform.localPosition = new Vector3(0f, radius * 0.3f, 0f);
                break;
            case FoeType.Archer:
                GameObject hood = SpriteFactory.Make("Hood", SpriteFactory.Circle, new Color(0.18f, 0.45f, 0.26f), Vector2.one * radius * 1.2f, 11, transform);
                hood.transform.localPosition = new Vector3(0f, radius * 0.25f, 0f);
                GameObject bow = SpriteFactory.Make("Bow", SpriteFactory.Square, new Color(0.55f, 0.38f, 0.2f), new Vector2(0.1f, 0.8f), 11, transform);
                bow.transform.localPosition = new Vector3(radius * 0.8f, 0f, 0f);
                break;
            case FoeType.Mage:
                GameObject hat = SpriteFactory.Make("Hat", SpriteFactory.Square, new Color(0.35f, 0.18f, 0.6f), Vector2.one * radius * 1.1f, 11, transform);
                hat.transform.localPosition = new Vector3(0f, radius * 0.6f, 0f);
                hat.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                break;
            case FoeType.Boss:
                if (foeTile == null)
                {
                    GameObject h1 = SpriteFactory.Make("HornL", SpriteFactory.Square, new Color(1f, 0.8f, 0.2f), new Vector2(0.25f, 0.8f), 11, transform);
                    h1.transform.localPosition = new Vector3(-0.7f, 1.1f, 0f);
                    h1.transform.localRotation = Quaternion.Euler(0f, 0f, 20f);
                    GameObject h2 = SpriteFactory.Make("HornR", SpriteFactory.Square, new Color(1f, 0.8f, 0.2f), new Vector2(0.25f, 0.8f), 11, transform);
                    h2.transform.localPosition = new Vector3(0.7f, 1.1f, 0f);
                    h2.transform.localRotation = Quaternion.Euler(0f, 0f, -20f);
                }
                break;
        }
    }

    void Update()
    {
        if (rb == null) return;
        if (RoomDirector.State != GState.Playing || dead || hero == null)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        float dt = Time.deltaTime;
        if (slowT > 0f) slowT -= dt;
        if (brittleT > 0f) brittleT -= dt;
        UpdateIceBlock(dt);
        if (poisonT > 0f) poisonT -= dt;
        UpdateBeamVenom(dt);
        if (critFxCd > 0f) critFxCd -= dt;
        if (shockCd > 0f) shockCd -= dt;
        if (stunImmuneT > 0f) stunImmuneT -= dt;
        if (slowImmuneT > 0f) slowImmuneT -= dt;
        if (resistMsgT > 0f) resistMsgT -= dt;
        if (blinkCd > 0f) blinkCd -= dt;
        if (anchorT > 0f) anchorT -= dt;
        if (blockFxCd > 0f) blockFxCd -= dt;
        if (IsBoss) RockPillar.SmashNear(transform.position, radius);
        if (UpdateLink(dt)) return;     // the chain's damage over time killed it
        if (UpdateCurse(dt)) return;    // the curse's damage over time killed it
        if (burnT > 0f)
        {
            burnT -= dt;
            burnTick -= dt;
            if (burnTick <= 0f && invuln <= 0f)
            {
                burnTick = 0.5f;
                float tick = CombatData.BurnDps * 0.5f * burnMult;
                HudView.Float(transform.position + Vector3.up * (radius + 0.3f), tick.ToString(tick < 1f ? "0.0" : "0"), new Color(1f, 0.55f, 0.2f));
                if (ApplyDamage(tick)) return;
            }
        }
        if (invuln > 0f) invuln -= dt;
        if (contactCd > 0f) contactCd -= dt;
        if (flash > 0f) flash -= dt;

        Vector2 pos = transform.position;
        Vector2 hpos = hero.transform.position;
        Vector2 to = hpos - pos;
        float dist = to.magnitude;
        Vector2 dir = dist > 0.001f ? to / dist : Vector2.right;
        Vector2 vel = Vector2.zero;

        if (stunT > 0f)
        {
            stunT -= dt;                          // stunned: stands still, no attacks, any charged shot is lost
            CancelWindup();
        }
        else if (fearT > 0f)
        {
            fearT -= dt;                          // feared: runs away from the hero, no attacks
            CancelWindup();
            vel = -dir * speed * 1.2f;
            if (NearWall(pos, 0.9f)) vel = (new Vector2(-dir.y, dir.x) * strafeDir + OutOfWall(pos)).normalized * speed;
        }
        else switch (type)
            {
                case FoeType.Brute:
                    vel = dir * speed;
                    TryContact(pos, dist, 12f, 0.8f, SoundCue.BruteBash);
                    break;

                case FoeType.SkeletonSwarm:
                    vel = dir * speed;
                    TryContact(pos, dist, 5f, 0.8f, SoundCue.SkeletonSwipe);
                    break;

                case FoeType.Charger:
                    vel = UpdateCharge(pos, dir, dist, dt);
                    break;

                case FoeType.Slime:
                case FoeType.SlimeMini:
                    vel = UpdateHop(dir, dt);
                    if (type == FoeType.Slime) TryContact(pos, dist, 8f, 0.8f, SoundCue.SlimeBump);
                    else TryContact(pos, dist, 4f, 0.8f, SoundCue.MiniSlimeBump);
                    break;

                case FoeType.Imp:
                    vel = UpdateImp(pos, dir, dist, dt);
                    break;

                case FoeType.Necromancer:
                    vel = UpdateNecro(pos, dir, dist, dt);
                    break;

                case FoeType.Goblin:
                    vel = UpdateGoblin(pos, hpos, dir, dist, dt);
                    break;

                case FoeType.Shielder:
                    {
                        // turns slowly toward the hero, so a dash around it reaches its back
                        float turn = Vector2.SignedAngle(shieldFacing, dir);
                        float step = ShieldTurn * dt;
                        shieldFacing = (Vector2)(Quaternion.Euler(0f, 0f, Mathf.Clamp(turn, -step, step)) * shieldFacing);
                        vel = dir * speed;
                        TryContact(pos, dist, 12f, 0.9f, SoundCue.ShieldOrcBash);
                        break;
                    }

                case FoeType.Archer:
                    {
                        // feedback #15: circle around the hero instead of backing into a corner,
                        // and flash + show an aim line before every shot
                        Vector2 side = new Vector2(-dir.y, dir.x) * strafeDir;
                        if (NearWall(pos, 0.9f) && Vector2.Dot(side, OutOfWall(pos)) < 0f) strafeDir = -strafeDir;   // slide the other way along the wall
                        side = new Vector2(-dir.y, dir.x) * strafeDir;

                        if (windingUp)
                        {
                            vel = side * speed * 0.25f;          // nearly stands still while aiming
                            windupT -= dt;
                            flash = 0.05f;
                            if (windupT <= 0f)
                            {
                                windingUp = false;
                                aimLine.enabled = false;
                                GameSfx.Play(SoundCue.ArcherShot);
                                BoltProjectile.Create(pos + lockedAim * (radius + 0.2f), lockedAim, 7f, 8f, null, 0.12f, false, new Color(0.5f, 0.9f, 0.5f), 0, 0f, ShotLook.Arrow).SetSource(this);
                                shootT = 1.7f;
                                if (Random.value < 0.4f) strafeDir = -strafeDir;
                            }
                            else ShowAimLine(dist);
                        }
                        else
                        {
                            if (dist < 4f) vel = (side * 0.85f - dir * 0.5f).normalized * speed;        // back off while circling
                            else if (dist > 6f) vel = (dir * 0.8f + side * 0.4f).normalized * speed;   // close in while circling
                            else vel = side * speed * 0.6f;

                            shootT -= dt;
                            if (shootT <= 0f && dist < 11f)
                            {
                                windingUp = true;
                                windupT = ArcherWindup;
                                lockedAim = dir;                  // the shot goes where the line points: step out of it!
                                aimLine.enabled = true;
                                ShowAimLine(dist);
                            }
                        }
                        break;
                    }

                case FoeType.Mage:
                    // feedback #15: stays far away (9-11), charges ~0.9s with a magic circle under its feet;
                    // only a MELEE hit interrupts the cast (see Damage)
                    if (windingUp)
                    {
                        windupT -= dt;                       // stands still and flashes before firing (telegraph)
                        flash = 0.05f;
                        float p = 1f - Mathf.Clamp01(windupT / MageWindup);
                        castRing.transform.localScale = Vector3.one * radius * (3.6f - 1.2f * p) * castRingK;   // the circle closes in as it charges
                        castRing.color = new Color(0.8f, 0.45f, 1f, 0.3f + 0.4f * p);
                        if (windupT <= 0f)
                        {
                            windingUp = false;
                            castRing.enabled = false;
                            GameSfx.Play(SoundCue.MageOrb);
                            // near-perfect accuracy: lead the target
                            float orbSpeed = 8f;
                            Vector2 predicted = hpos + hero.Velocity * (dist / orbSpeed);
                            Vector2 aim = (predicted - pos).normalized;
                            BoltProjectile.Spawn(pos + aim * (radius + 0.2f), aim, orbSpeed, 14f, null, 0.22f, false, new Color(0.8f, 0.5f, 1f), 0, 0f).SetSource(this);
                            shootT = 2.3f;
                        }
                    }
                    else
                    {
                        if (dist < 9f) vel = -dir * speed;
                        else if (dist > 11f) vel = dir * speed;
                        if (NearWall(pos, 0.9f) && dist < 9f) vel = new Vector2(-dir.y, dir.x) * strafeDir * speed;   // cornered: slide sideways
                        shootT -= dt;
                        if (shootT <= 0f)
                        {
                            windingUp = true;
                            windupT = MageWindup;
                            castRing.enabled = true;
                        }
                    }
                    break;

                case FoeType.Boss:
                case FoeType.Warchief:
                case FoeType.Lich:
                    vel = UpdateBoss(pos, hpos, dir, dist, dt);
                    break;
            }

        if (knockT > 0f)
        {
            knockT -= dt;
            rb.linearVelocity = knockVel;
        }
        else rb.linearVelocity = vel * (slowT > 0f ? 0.4f : 1f) * (poisonT > 0f ? ElementProcs.PoolSlow : 1f);

        if (type == FoeType.Charger && windingUp)
            bodySr.color = Mathf.Repeat((ChargeWindup - windupT) * 10f, 1f) < 0.5f ? Color.white : ChargeFlash;   // blinks before it charges
        else if (IsBoss && windingUp)
            bodySr.color = Mathf.Repeat(Time.time * 10f, 1f) < 0.5f ? Color.white : ChargeFlash;                  // a boss blinks before every move
        else if (flash > 0f) bodySr.color = flashColor;
        else if (stunT > 0f) bodySr.color = frozenLook ? Color.Lerp(baseColor, new Color(0.6f, 0.9f, 1f), 0.75f)
                                                        : Color.Lerp(baseColor, new Color(0.55f, 0.55f, 0.6f), 0.6f);
        else if (fearT > 0f) bodySr.color = Color.Lerp(baseColor, new Color(0.35f, 0.2f, 0.45f), 0.5f + 0.2f * Mathf.Sin(Time.time * 18f));
        else if (burnT > 0f) bodySr.color = Color.Lerp(baseColor, new Color(1f, 0.5f, 0.2f), 0.45f + 0.15f * Mathf.Sin(Time.time * 20f));
        else if (slowT > 0f) bodySr.color = Color.Lerp(baseColor, new Color(0.5f, 0.8f, 1f), 0.6f);
        else if (poisonT > 0f) bodySr.color = Color.Lerp(baseColor, new Color(0.5f, 0.95f, 0.35f), 0.45f);
        else bodySr.color = baseColor;

        UpdateStatusArt();
        if (shieldBar != null) PlaceShieldBar();

        if (auraSr != null)
        {
            Color a = CombatData.AttrColor(BossWeak[phase]);
            a.a = 0.35f + 0.15f * Mathf.Sin(Time.time * 6f);   // pulsing aura = the current weak point
            auraSr.color = a;
        }
    }

    Vector2 UpdateCharge(Vector2 pos, Vector2 dir, float dist, float dt)
    {
        if (windingUp)
        {
            windupT -= dt;
            if (windupT > 0f)
            {
                DrawAimLine(ChargeSpeed * ChargeDuration, 1f - windupT / ChargeWindup);
                return Vector2.zero;
            }

            windingUp = false;
            aimLine.enabled = false;
            chargeT = ChargeDuration;
            contactCd = 0f;
            GameSfx.Play(SoundCue.ChargerRush);
        }

        if (chargeT > 0f)
        {
            TryContact(pos, dist, 18f, 0.8f);
            chargeT -= dt;
            if (chargeT <= 0f) shootT = ChargeCooldown;
            else return lockedAim * ChargeSpeed;
        }

        shootT -= dt;
        if (shootT <= 0f && dist <= ChargeRange && knockT <= 0f)
        {
            windingUp = true;
            windupT = ChargeWindup;
            lockedAim = dir;
            GameSfx.Play(SoundCue.Charge);
            aimLine.enabled = true;
            DrawAimLine(ChargeSpeed * ChargeDuration, 0f);
            return Vector2.zero;
        }

        TryContact(pos, dist, 9f, 0.8f, SoundCue.ChargerGore);
        return dir * speed;
    }

    // ---------------- Slime: hop, rest, hop ----------------
    Vector2 UpdateHop(Vector2 dir, float dt)
    {
        hopT -= dt;
        if (hopT <= -HopRest) { hopT = HopTime; hopDir = dir; }      // jump toward where the hero is now
        return hopT > 0f ? hopDir * speed * HopBoost : Vector2.zero;
    }

    // dies: two small slimes pop out - unless it was chilled / frozen, then it shatters
    void SplitOrShatter()
    {
        Vector2 p = transform.position;
        if (Chilled)
        {
            ExtraFx.Play("shatter", p, Vector2.one * Mathf.Max(0.6f, radius * 1.6f), 0f, 19, false);
            HudView.Float(p + Vector2.up * (radius + 0.5f), "SHATTERED", CombatData.AttrColor(Attr.Frozen));
            return;
        }
        if (RoomDirector.Instance == null) return;
        Vector2 side = hero != null ? (Vector2)(hero.transform.position) - p : Vector2.right;
        side = side.sqrMagnitude > 0.0001f ? new Vector2(-side.y, side.x).normalized : Vector2.up;
        RoomDirector.Instance.QueueAdd(FoeType.SlimeMini, p + side * 0.45f);
        RoomDirector.Instance.QueueAdd(FoeType.SlimeMini, p - side * 0.45f);
    }

    // ---------------- Imp: circles at mid range, flashes, throws a fireball ----------------
    Vector2 UpdateImp(Vector2 pos, Vector2 dir, float dist, float dt)
    {
        Vector2 side = new Vector2(-dir.y, dir.x) * strafeDir;
        if (NearWall(pos, 0.9f) && Vector2.Dot(side, OutOfWall(pos)) < 0f) strafeDir = -strafeDir;
        side = new Vector2(-dir.y, dir.x) * strafeDir;

        if (windingUp)
        {
            windupT -= dt;
            flash = 0.05f;                                  // flashes before it throws
            if (windupT <= 0f)
            {
                windingUp = false;
                GameSfx.Play(SoundCue.ImpFireball);
                BoltProjectile.Create(pos + dir * (radius + 0.2f), dir, 7.5f, 8f, null, 0.16f, false,
                                      new Color(1f, 0.55f, 0.2f), 0, 0f, ShotLook.Orb).SetSource(this);
                shootT = ImpShotCd;
                if (Random.value < 0.4f) strafeDir = -strafeDir;
            }
            return side * speed * 0.2f;
        }

        Vector2 v;
        if (dist < 4.5f) v = (side * 0.8f - dir * 0.6f).normalized * speed;          // too close: back off while circling
        else if (dist > 7.5f) v = (dir * 0.8f + side * 0.4f).normalized * speed;    // too far: close in while circling
        else v = side * speed * 0.7f;

        shootT -= dt;
        if (shootT <= 0f && dist < 10f) { windingUp = true; windupT = ImpWindup; }
        return v;
    }

    // hit: blink to a spot nearby (not when pinned by Void, stunned, or blinked recently)
    void ImpReact(List<Attr> attrs)
    {
        if (attrs.Contains(Attr.Void))
        {
            if (anchorT <= 0f) HudView.Float(transform.position + Vector3.up * (radius + 0.9f), "PINNED", ElementProcs.VoidColor);
            anchorT = ImpAnchorTime;
            return;
        }
        if (anchorT > 0f || blinkCd > 0f || stunT > 0f) return;

        Vector2 from = transform.position;
        Vector2 hpos = hero != null ? (Vector2)hero.transform.position : from;
        Vector2 c = RoomDirector.Center;
        for (int i = 0; i < 12; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector2 to = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(3f, 4.5f);
            if (Mathf.Abs(to.x - c.x) > RoomDirector.RoomW / 2f - 1.5f || Mathf.Abs(to.y - c.y) > RoomDirector.RoomH / 2f - 1.5f) continue;
            if (Vector2.Distance(to, hpos) < 2.5f) continue;

            ExtraFx.Play("blinkout", from, Vector2.one * 0.8f, 0f, 19, false);
            rb.position = to;
            transform.position = to;
            ExtraFx.Play("blinkin", to, Vector2.one * 0.8f, 0f, 19, false);
            blinkCd = ImpBlinkCd;
            knockT = 0f;
            return;
        }
    }

    // ---------------- Necromancer: keeps away, raises skeletons, or throws a slow bolt when it has enough ----------------
    Vector2 UpdateNecro(Vector2 pos, Vector2 dir, float dist, float dt)
    {
        minions.RemoveAll(m => m == null || m.IsDead);

        if (windingUp)
        {
            windupT -= dt;
            flash = 0.05f;
            float p = 1f - Mathf.Clamp01(windupT / NecroWindup);
            castRing.transform.localScale = Vector3.one * radius * (3.6f - 1.2f * p) * castRingK;
            castRing.color = new Color(0.4f, 1f, 0.6f, 0.3f + 0.4f * p);
            if (windupT <= 0f)
            {
                windingUp = false;
                castRing.enabled = false;
                Summon(pos, dir);
                shootT = NecroSummonCd;
            }
            return Vector2.zero;
        }

        Vector2 v = Vector2.zero;
        if (dist < 7f) v = -dir * speed;
        else if (dist > 10f) v = dir * speed;
        if (NearWall(pos, 0.9f) && dist < 7f) v = new Vector2(-dir.y, dir.x) * strafeDir * speed;   // cornered: slide sideways

        shootT -= dt;
        if (shootT <= 0f)
        {
            if (minions.Count + NecroPerCast <= NecroMaxMinions)
            {
                windingUp = true;
                windupT = NecroWindup;
                sigil = ExtraFx.Play("necrosigil", pos + Vector2.down * SigilFeet, Vector2.one, 0f, 8, false, transform);
                castRing.enabled = sigil == null;
            }
            else
            {
                GameSfx.Play(SoundCue.NecroBolt);
                BoltProjectile.Spawn(pos + dir * (radius + 0.2f), dir, 5.5f, 6f, null, 0.16f, false, new Color(0.45f, 1f, 0.6f), 0, 0f).SetSource(this);
                shootT = NecroBoltCd;
            }
        }
        return v;
    }

    void Summon(Vector2 pos, Vector2 dir)
    {
        if (RoomDirector.Instance == null) return;
        GameSfx.Play(SoundCue.NecroSummon);
        Vector2 side = new Vector2(-dir.y, dir.x);
        for (int i = 0; i < NecroPerCast; i++)
        {
            Vector2 at = pos + dir * 1.1f + side * (i == 0 ? 0.8f : -0.8f);         // in front of it, toward the hero
            ExtraFx.Play("summon", at, Vector2.one * 0.9f, 0f, 19, false);
            FoeController f = RoomDirector.Instance.SpawnAdd(FoeType.SkeletonSwarm, at);
            if (f != null) minions.Add(f);
        }
    }

    // ---------------- Bomb Goblin: circles at 5-8, holds a bomb up (blinking), lobs it at where the hero stands ----------------
    Vector2 UpdateGoblin(Vector2 pos, Vector2 hpos, Vector2 dir, float dist, float dt)
    {
        Vector2 side = new Vector2(-dir.y, dir.x) * strafeDir;
        if (NearWall(pos, 0.9f) && Vector2.Dot(side, OutOfWall(pos)) < 0f) strafeDir = -strafeDir;
        side = new Vector2(-dir.y, dir.x) * strafeDir;

        if (windingUp)
        {
            windupT -= dt;
            flash = 0.05f;
            if (heldBomb != null)
            {
                heldBomb.enabled = Mathf.Repeat(windupT * 8f, 1f) < 0.7f;        // the lit bomb blinks in its hands
                if (Random.value < 0.5f)
                    PixelFx.Dot(heldBomb.transform.position + Vector3.up * 0.25f, Random.insideUnitCircle * 0.3f, 0.4f, 0.25f,
                                new Color(1f, 0.85f, 0.35f), new Color(1f, 0.3f, 0.1f, 0f), 0.08f, 0.02f);
            }
            if (windupT <= 0f)
            {
                windingUp = false;
                if (heldBomb != null) heldBomb.enabled = false;
                Vector2 from = pos + Vector2.up * (radius + 0.55f);
                GameSfx.Play(SoundCue.GoblinThrow);
                GoblinBomb.Spawn(from, hpos, GoblinBombFlight, GoblinBombFuse, GoblinBombRadius, GoblinBombDmg, this);
                shootT = GoblinThrowCd;
                if (Random.value < 0.4f) strafeDir = -strafeDir;
            }
            return Vector2.zero;                                   // stands still to throw
        }

        Vector2 v;
        if (dist < GoblinNear) v = (side * 0.7f - dir * 0.7f).normalized * speed;          // too close: back off while circling
        else if (dist > GoblinFar) v = (dir * 0.8f + side * 0.4f).normalized * speed;    // too far: close in while circling
        else v = side * speed * 0.6f;

        shootT -= dt;
        if (shootT <= 0f && dist < GoblinRange)
        {
            windingUp = true;
            windupT = GoblinWindup;
            GameSfx.Play(SoundCue.GoblinFuse);
        }
        return v;
    }

    // ---------------- Shield Orc ----------------
    void PlaceShieldBar()
    {
        shieldBar.transform.localPosition = (Vector3)(shieldFacing * (radius + 0.12f));
        shieldBar.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(shieldFacing.y, shieldFacing.x) * Mathf.Rad2Deg);
        shieldBar.enabled = !dead;
    }

    // a Slash / Puncture hit from in front of the shield (judged by where the hero stands)
    bool ShieldBlocks(List<Attr> attrs)
    {
        if (type != FoeType.Shielder || hero == null || stunT > 0f) return false;
        if (!attrs.Contains(Attr.Slash) && !attrs.Contains(Attr.Puncture)) return false;
        Vector2 toHero = hero.transform.position - transform.position;
        return toHero.sqrMagnitude > 0.0001f && Vector2.Angle(shieldFacing, toHero) < ShieldArc;
    }

    void OnCollisionEnter2D(Collision2D collision) { CheckChargeImpact(collision); CheckWarchiefWall(collision); }
    void OnCollisionStay2D(Collision2D collision) { CheckChargeImpact(collision); }

    void CheckChargeImpact(Collision2D collision)
    {
        if (type != FoeType.Charger || chargeT <= 0f || IsStunned || dead || RoomDirector.State != GState.Playing) return;
        if (!RoomDirector.Instance.IsDungeonWall(collision.collider)) return;

        for (int i = 0; i < collision.contactCount; i++)
        {
            if (Vector2.Dot(lockedAim, collision.GetContact(i).normal) >= -0.05f) continue;
            CancelWindup();
            Stun(WallStun);
            GameSfx.Play(SoundCue.ChargerWall);
            rb.linearVelocity = Vector2.zero;
            return;
        }
    }

    // true when this enemy is within `margin` of a room wall
    static bool NearWall(Vector2 p, float margin)
    {
        Vector2 c = RoomDirector.Center;
        return Mathf.Abs(p.x - c.x) > RoomDirector.RoomW / 2f - margin
            || Mathf.Abs(p.y - c.y) > RoomDirector.RoomH / 2f - margin;
    }

    // direction pointing away from the nearest wall(s), back toward the middle of the room
    static Vector2 OutOfWall(Vector2 p)
    {
        Vector2 c = RoomDirector.Center;
        Vector2 o = Vector2.zero;
        if (p.x - c.x > RoomDirector.RoomW / 2f - 0.9f) o.x = -1f;
        else if (c.x - p.x > RoomDirector.RoomW / 2f - 0.9f) o.x = 1f;
        if (p.y - c.y > RoomDirector.RoomH / 2f - 0.9f) o.y = -1f;
        else if (c.y - p.y > RoomDirector.RoomH / 2f - 0.9f) o.y = 1f;
        return o;
    }

    // stretches the telegraph along the locked aim
    void ShowAimLine(float dist)
    {
        DrawAimLine(Mathf.Min(dist + 1f, 11f), 1f - windupT / ArcherWindup);
    }

    void DrawAimLine(float len, float progress)
    {
        aimLine.transform.localPosition = (Vector3)(lockedAim * (len / 2f));
        aimLine.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(lockedAim.y, lockedAim.x) * Mathf.Rad2Deg);
        aimLine.transform.localScale = new Vector3(len, 0.05f, 1f);
        aimLine.color = new Color(1f, 0.9f, 0.3f, 0.35f + 0.4f * progress);
    }

    // heavy melee hits push the enemy back a bit (the boss doesn't budge, brutes only half as far)
    // flames while burning, a skull and purple smoke while cursed, stars while stunned (not for a freeze)
    void UpdateStatusArt()
    {
        burnArt = StatusArt(burnArt, "burning", burnT > 0f, new Vector2(0f, -radius * 0.8f), radius * 2.2f, 12);
        curseArt = StatusArt(curseArt, "cursed", curseT > 0f, new Vector2(0f, -radius * 0.8f), radius * 2.4f, 12);
        if (stunT <= 0f) rootLook = false;
        stunArt = StatusArt(stunArt, "stunned", stunT > 0f && !frozenLook && !rootLook, new Vector2(0f, radius + 0.3f), Mathf.Max(0.8f, radius * 2f), 13);
    }

    SpriteRenderer StatusArt(SpriteRenderer sr, string name, bool on, Vector2 offset, float size, int order)
    {
        if (!on) { if (sr != null) sr.enabled = false; return sr; }
        if (sr == null) sr = ExtraFx.Play(name, transform.position, Vector2.one * size, 0f, order, true, transform);
        if (sr == null) return null;
        sr.enabled = true;
        sr.transform.localPosition = offset;
        return sr;
    }

    // Bone hands: held in place (a stun without the stars)
    bool rootLook;
    public void Root(float t)
    {
        Stun(t);
        rootLook = stunT > 0f;
    }

    // Poison pool: slower while inside
    public void Poison(float t) { if (!dead) poisonT = Mathf.Max(poisonT, t); }

    // Black hole: drags this enemy toward a point (the boss only half as much, heavy brutes a bit less)
    public void Pull(Vector2 center, float step)
    {
        if (dead) return;
        if (airborne) return;                       // mid-jump: can't be pulled
        if (IsBoss) step *= 0.5f;
        else if (type == FoeType.Brute) step *= 0.75f;
        Vector2 p = rb.position, to = center - p;
        float d = to.magnitude;
        if (d < 0.15f) return;
        rb.position = p + to / d * Mathf.Min(step, d - 0.1f);
    }

    // damage over time from a pool / area (no knockback, never triggers elements again)
    // ---- the poison Staff Beam's venom: stacks while the beam is on this enemy (max 10), poisons harder the more
    // stacks there are, and once the beam has been off it for 2 s the stacks drain away quickly, one by one ----
    public int BeamVenom { get { return beamVenom; } }
    int beamVenom;
    float beamVenomIdle, beamVenomTick, beamVenomDrain;
    public const int BeamVenomMax = 10;
    const float BeamVenomDpsPerStack = 0.9f, BeamVenomTickTime = 0.5f, BeamVenomGrace = 2f, BeamVenomDrainStep = 0.2f;

    // n = stacks to add at once (the beam adds 1 at a time; a poison Triple Shot arrow adds 2, acid Arrow Rain 1 per tick)
    public void AddBeamVenom(int n = 1)
    {
        if (dead || n <= 0) return;
        beamVenomIdle = 0f;
        if (beamVenom >= BeamVenomMax) return;
        int before = beamVenom;
        beamVenom = Mathf.Min(BeamVenomMax, beamVenom + n);
        poisonT = Mathf.Max(poisonT, 0.6f);                             // green tint + slow while it is venomed
        if ((before < 5 && beamVenom >= 5) || beamVenom == BeamVenomMax)
            HudView.Float(transform.position + Vector3.up * (radius + 0.6f), "VENOM x" + beamVenom, CombatData.AttrColor(Attr.Poison));
    }

    void UpdateBeamVenom(float dt)
    {
        if (beamVenom <= 0) return;
        beamVenomIdle += dt;
        if ((beamVenomTick += dt) >= BeamVenomTickTime)
        {
            beamVenomTick = 0f;
            TickDamage(BeamVenomDpsPerStack * beamVenom * BeamVenomTickTime, Attr.Poison, CombatData.AttrColor(Attr.Poison));
            if (dead) return;
            poisonT = Mathf.Max(poisonT, 0.6f);
        }
        if (beamVenomIdle < BeamVenomGrace) { beamVenomDrain = 0f; return; }
        if ((beamVenomDrain += dt) >= BeamVenomDrainStep) { beamVenomDrain = 0f; beamVenom--; }
    }

    public void TickDamage(float dmg, Attr attr, Color color)
    {
        if (dead || RoomDirector.State != GState.Playing || invuln > 0f) return;
        float final = dmg * Mods()[(int)attr];
        HudView.Float(transform.position + Vector3.up * (radius + 0.4f), Mathf.Max(1, Mathf.RoundToInt(final)).ToString(), color);
        ApplyDamage(final);
    }

    public void Knockback(Vector2 dir, float push)
    {
        if (dead || IsBoss || dir.sqrMagnitude < 0.0001f) return;
        if (type == FoeType.Charger)
        {
            if (IsStunned) return;
            CancelWindup();
        }
        if (type == FoeType.Brute) push *= 0.5f;
        knockVel = dir.normalized * push;
        knockT = 0.12f;
    }

    // ---------------- control effects ----------------
    // stun (frozen = shown as ice). The boss is only stunned half as long, then resists stuns for a while.
    public void Stun(float t, bool frozen = false)
    {
        if (dead || t <= 0f || airborne) return;
        if (IsBoss)
        {
            if (stunImmuneT > 0f) { ShowResist(); return; }
            t *= 0.5f;
            stunImmuneT = t + BossCcImmunity;
        }
        if (t > stunT) { stunT = t; frozenLook = frozen; }
        knockT = 0f;
    }

    // "RESIST" over the boss when it shrugs off crowd control (at most once a second)
    void ShowResist()
    {
        if (resistMsgT > 0f) return;
        resistMsgT = 1f;
        HudView.Float(transform.position + Vector3.up * (radius + 0.7f), "RESIST", new Color(0.8f, 0.8f, 0.85f));
    }

    // fear: runs away from the hero. The boss isn't scared.
    public void Fear(float t)
    {
        if (dead || t <= 0f || IsBoss) return;
        fearT = Mathf.Max(fearT, t);
    }

    // quiet = don't show RESIST (element hits land constantly, the boss would say it every second)
    public void Chill(float t, bool quiet = false)
    {
        if (dead || t <= 0f || airborne) return;
        if (IsBoss)
        {
            if (slowImmuneT > 0f) { if (!quiet) ShowResist(); return; }
            slowImmuneT = t + BossCcImmunity;
        }
        slowT = Mathf.Max(slowT, t);
    }

    // strength < 1 = a weak burn (Fire Curse spread). A weak burn never replaces a stronger one that's still going.
    public void Ignite(float strength = 1f)
    {
        if (dead) return;
        if (burnT > 0f && burnMult > strength) { burnT = CombatData.BurnTime; return; }
        if (burnT <= 0f) burnTick = 0.5f;
        burnMult = strength;
        burnT = CombatData.BurnTime;
    }

    // ---------------- Curse ----------------
    public void Curse(float time, bool fire, bool ice, float dps)
    {
        if (dead || time <= 0f) return;
        if (curseT <= 0f) curseTick = 0.5f;
        curseT = Mathf.Max(curseT, time);
        curseDps = dps;
        curseFire = fire;
        curseIce = ice;
        if (ice) Stun(1f, true);          // Ice: frozen stiff with fear
        if (curseMark == null)
            curseMark = SpriteFactory.Make("CurseMark", SpriteFactory.Skull, CombatData.SoulColor, Vector2.one * 0.42f, 12, transform)
                                     .GetComponent<SpriteRenderer>();
        HudView.Float(transform.position + Vector3.up * (radius + 0.9f), ice ? "CURSED  +50%" : "CURSED  +25%", CombatData.SoulColor);
    }

    // returns true if the curse's damage over time killed this enemy
    bool UpdateCurse(float dt)
    {
        if (curseMark == null) return false;
        if (curseT > 0f) curseT -= dt;
        curseMark.enabled = curseT > 0f;
        if (curseT <= 0f) return false;

        // damage over time (not boosted by the curse itself, doesn't spread through Soul Link)
        curseTick -= dt;
        if (curseTick <= 0f && curseDps > 0f && invuln <= 0f)
        {
            curseTick = 0.5f;
            float tick = curseDps * 0.5f;
            HudView.Float(transform.position + Vector3.up * (radius + 0.3f), Mathf.RoundToInt(tick).ToString(), CombatData.SoulColor);
            if (ApplyDamage(tick)) return true;
        }

        // a pixel skull bobbing above the head, colored by the curse
        curseMark.transform.localPosition = new Vector3(0f, radius + 0.5f + 0.06f * Mathf.Sin(Time.time * 4f), 0f);
        Color c = curseFire ? CombatData.AttrColor(Attr.Fire) : curseIce ? CombatData.AttrColor(Attr.Frozen) : CombatData.SoulColor;
        c.a = Mathf.Clamp01(curseT) * 0.9f;
        curseMark.color = c;

        // Fire: enemies it touches catch a weak burn (25%). Only the cursed one spreads it.
        if (curseFire)
        {
            Vector2 p = transform.position;
            foreach (FoeController f in All)
            {
                if (f == null || f == this || f.dead) continue;
                if (Vector2.Distance(p, f.transform.position) <= radius + f.radius + 0.15f) f.Ignite(FireSpread);
            }
        }
        return false;
    }

    // when a cursed enemy dies, the curse (with its time left) jumps to the nearest enemy
    void PassCurse()
    {
        if (curseT <= 0f) return;
        FoeController best = null;
        float bd = float.MaxValue;
        Vector2 p = transform.position;
        foreach (FoeController f in All)
        {
            if (f == null || f == this || f.dead) continue;
            float d = Vector2.Distance(p, f.transform.position);
            if (d < bd) { bd = d; best = f; }
        }
        if (best == null) return;
        if (!BeamFx.Flash(p, best.transform.position, CombatData.SoulColor, BeamStyle.Soul, 0.3f, 0.3f))      // the curse jumps along a ghostly tether
            FadeSprite.Spawn((p + (Vector2)best.transform.position) / 2f, new Vector2(Mathf.Max(0.3f, bd), 0.12f),
                             new Color(CombatData.SoulColor.r, CombatData.SoulColor.g, CombatData.SoulColor.b, 0.7f), 0.3f, false,
                             Mathf.Atan2(best.transform.position.y - p.y, best.transform.position.x - p.x) * Mathf.Rad2Deg);
        best.Curse(curseT, curseFire, curseIce, curseDps);
    }

    void CancelWindup()
    {
        if (bossMove != BossMove.None) EndMove();    // a stun interrupts a boss move (not a jump in the air: it can't be stunned then)
        if (!windingUp && chargeT <= 0f) return;
        windingUp = false;
        chargeT = 0f;
        if (aimLine != null) aimLine.enabled = false;
        if (castRing != null) castRing.enabled = false;
        if (heldBomb != null) heldBomb.enabled = false;
        if (sigil != null) Destroy(sigil.gameObject);           // the Necromancer's half-drawn sigil vanishes
        shootT = Mathf.Max(shootT, 0.8f);
    }

    // ---------------- Soul Link ----------------
    // chains `center` with up to `extra` of the nearest other enemies (within LinkRadius) for `time` seconds.
    // Each one first takes `hit` (with the attack's attributes / element), then bleeds `dps` until the chain ends.
    public static void LinkAround(FoeController center, int extra, float time, float dps, float hit, List<Attr> attrs)
    {
        if (center == null || center.dead) return;
        int g = nextLinkGroup++;

        List<FoeController> others = new List<FoeController>();
        Vector2 c = center.transform.position;
        foreach (FoeController f in All)
        {
            if (f == null || f == center || f.dead) continue;
            if (Vector2.Distance(c, f.transform.position) <= LinkRadius + f.radius) others.Add(f);
        }
        others.Sort((a, b) => Vector2.Distance(c, a.transform.position).CompareTo(Vector2.Distance(c, b.transform.position)));
        if (others.Count > extra) others.RemoveRange(extra, others.Count - extra);

        // the opening hit doesn't spread (sharingDamage on), then the chain goes on
        sharingDamage = true;
        center.Damage(hit, attrs);
        foreach (FoeController f in others) f.Damage(hit, attrs);
        sharingDamage = false;

        // the chain is the arcane ray (pixfang), colored by the element it carries
        Color lc = CombatData.Arcane;
        bool hasEl = false; Attr el = Attr.Slash;
        for (int i = attrs.Count - 1; i >= 0; i--)
        {
            Attr a = attrs[i];
            if (a == Attr.Fire || a == Attr.Frozen || a == Attr.Shock || a == Attr.Poison || a == Attr.Void) { lc = CombatData.AttrColor(a); el = a; hasEl = true; break; }
        }
        // no element: the arcane ray in its own bright colors; with one: the ray tinted by it
        BeamStyle style = !hasEl && ExtraFx.Get("abeamc_body") != null ? BeamStyle.ArcaneRay
                        : ExtraFx.Get("abeam_body") != null ? BeamStyle.TintRay : BeamFx.StyleOf(attrs, false);
        if (!center.dead) center.SetLink(g, center, time, dps, style, lc, hasEl, el);
        foreach (FoeController f in others) if (!f.dead) f.SetLink(g, center, time, dps, style, lc, hasEl, el);

        HudView.Float(c + Vector2.up * (center.radius + 0.9f), others.Count > 0 ? "LINKED x" + (Mathf.Min(others.Count, extra) + 1) : "LINKED",
                      CombatData.Arcane);
    }

    Color linkColor = CombatData.Arcane;

    void SetLink(int group, FoeController anchor, float time, float dps, BeamStyle style, Color color, bool hasElem, Attr elem)
    {
        linkStyle = style;
        linkColor = color;
        linkHasElem = hasElem;
        linkElem = elem;
        linkGroup = group;
        linkT = time;
        linkAnchor = anchor;
        linkDps = dps;
        linkTick = 0.5f;
        if (linkFx == null && linkLine == null) linkFx = BeamFx.Create(transform);
        if (linkFx == null && linkLine == null)
            linkLine = SpriteFactory.Make("LinkLine", SpriteFactory.Square, CombatData.Arcane, new Vector2(1f, 0.14f), 9, transform)
                                    .GetComponent<SpriteRenderer>();
    }

    public bool IsLinked { get { return linkT > 0f; } }

    // ticks the chain's damage over time and draws the chain; returns true if this enemy died
    bool UpdateLink(float dt)
    {
        if (linkT > 0f)
        {
            linkT -= dt;
            linkTick -= dt;
            if (linkTick <= 0f && linkDps > 0f && invuln <= 0f)
            {
                linkTick = 0.5f;
                float tick = linkDps * 0.5f;
                HudView.Float(transform.position + Vector3.up * (radius + 0.3f), Mathf.RoundToInt(tick).ToString(), CombatData.Arcane);
                if (linkHasElem && linkElem == Attr.Fire) Ignite(0.6f);              // the burning chain sets them all alight
                if (linkHasElem && linkElem == Attr.Frozen) Chill(0.6f, true);       // the icy chain slows them all
                if (ApplyDamage(tick)) return true;      // bleeding doesn't spread to the others
            }
            if (linkHasElem && LinkElementTick(dt)) return true;
        }
        if (linkLine == null && linkFx == null) return false;

        bool show = linkT > 0f && linkAnchor != null && linkAnchor != this && !linkAnchor.dead
                    && linkAnchor.linkGroup == linkGroup && linkAnchor.linkT > 0f;
        if (linkFx != null)
        {
            if (!show) { linkFx.Hide(); return false; }
            linkFx.Show(transform.position, linkAnchor.transform.position, linkColor, linkStyle, 0.3f, Mathf.Clamp01(linkT));
            return false;
        }
        linkLine.enabled = show;
        if (!show) return false;

        Vector2 to = (Vector2)linkAnchor.transform.position - (Vector2)transform.position;
        linkLine.transform.localPosition = (Vector3)(to / 2f);
        linkLine.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg);
        linkLine.transform.localScale = new Vector3(to.magnitude, 0.14f, 1f);
        Color lc = CombatData.Arcane;
        lc.a = (0.7f + 0.25f * Mathf.Sin(Time.time * 10f)) * Mathf.Clamp01(linkT);   // pulses; fades out in the last second
        linkLine.color = lc;
        return false;
    }

    // what the chain's element does every frame (returns true if this enemy died)
    bool LinkElementTick(float dt)
    {
        bool anchorOk = linkAnchor != null && !linkAnchor.dead && linkAnchor != this && linkAnchor.linkGroup == linkGroup && linkAnchor.linkT > 0f;
        Vector2 me = transform.position;
        if (linkElem == Attr.Void && anchorOk)
            Pull(linkAnchor.transform.position, LinkDrag * dt);                        // dragged toward the enemy the chain was cast on
        if (linkElem == Attr.Shock && linkAnchor == this)
        {
            // the anchor sends a jolt down every chain now and then
            linkJoltT -= dt;
            if (linkJoltT <= 0f)
            {
                linkJoltT = LinkJoltGap;
                foreach (FoeController f in new List<FoeController>(All))
                {
                    if (f == null || f == this || f.dead || f.linkT <= 0f || f.linkGroup != linkGroup) continue;
                    Zap.Spawn(me, f.transform.position, ElementProcs.ShockColor);
                    f.TickDamage(LinkJolt, Attr.Shock, ElementProcs.ShockColor);
                }
            }
        }
        // the chain's own particles (embers / frost / sparks / bubbles / motes) along it
        if (!anchorOk) return dead;
        linkFxT -= dt;
        if (linkFxT > 0f) return dead;
        linkFxT = 0.12f;
        Vector2 at = Vector2.Lerp(me, linkAnchor.transform.position, Random.value);
        switch (linkElem)
        {
            case Attr.Fire: PixelFx.Embers(at, 1, 0.15f); break;
            case Attr.Frozen: PixelFx.Frost(at, 1, 0.1f); break;
            case Attr.Shock: PixelFx.Dot(at, Random.insideUnitCircle * 2f, 0f, 0.15f, Color.white, new Color(1f, 0.95f, 0.45f, 0f), 0.09f, 0.02f); break;
            case Attr.Poison: PixelFx.Dot(at, new Vector2(0f, 0.4f), 0.2f, 0.4f, new Color(0.75f, 1f, 0.45f, 0.9f), new Color(0.35f, 0.75f, 0.15f, 0f), 0.05f, 0.11f); break;
            case Attr.Void: PixelFx.Dot(at, ((Vector2)(linkAnchor.transform.position - transform.position)).normalized * 1.2f, 0f, 0.4f,
                                        ElementProcs.VoidColor, new Color(ElementProcs.VoidColor.r, ElementProcs.VoidColor.g, ElementProcs.VoidColor.b, 0f), 0.08f, 0.02f); break;
        }
        return dead;
    }

    // Poison chain: this linked enemy just died - the chain grabs the nearest unchained enemy around it for the time
    // that's left. If it was the anchor, the newcomer becomes the anchor of the whole chain.
    void PassLink()
    {
        if (linkT <= 0f || !linkHasElem || linkElem != Attr.Poison) return;
        Vector2 p = transform.position;
        FoeController best = null;
        float bd = LinkRadius;
        foreach (FoeController f in All)
        {
            if (f == null || f == this || f.dead || (f.linkT > 0f && f.linkGroup == linkGroup)) continue;
            float d = Vector2.Distance(p, f.transform.position);
            if (d < bd) { bd = d; best = f; }
        }
        if (best == null) return;
        bool wasAnchor = linkAnchor == this;
        FoeController anchor = wasAnchor ? best : linkAnchor;
        best.SetLink(linkGroup, anchor, linkT, linkDps, linkStyle, linkColor, true, Attr.Poison);
        if (wasAnchor)
            foreach (FoeController f in All)
                if (f != null && !f.dead && f.linkT > 0f && f.linkGroup == linkGroup) f.linkAnchor = best;
        if (!BeamFx.Flash(p, best.transform.position, linkColor, linkStyle, 0.3f, 0.5f)) { }
        HudView.Float(best.transform.position + Vector3.up * (best.radius + 0.6f), "LINKED", linkColor);
    }

    // every other enemy in this one's link group takes LinkShare of the damage (no attributes, can't chain)
    void ShareLinkedDamage(float final)
    {
        if (sharingDamage || linkT <= 0f || final <= 0f) return;
        sharingDamage = true;
        foreach (FoeController f in new List<FoeController>(All))
        {
            if (f == null || f == this || f.dead || f.linkT <= 0f || f.linkGroup != linkGroup) continue;
            if (f.invuln > 0f) continue;
            float share = final * LinkShare;
            HudView.Float(f.transform.position + Vector3.up * (f.radius + 0.5f), Mathf.RoundToInt(share).ToString(), CombatData.Arcane);
            f.flash = 0.06f;
            f.ApplyDamage(share);
        }
        sharingDamage = false;
    }

    void TryContact(Vector2 pos, float dist, float dmg, float cooldown, SoundCue? cue = null)
    {
        if (contactCd <= 0f && dist < radius + 0.55f)
        {
            if (cue.HasValue) GameSfx.Play(cue.Value);
            MeleeHit(dmg, pos);
            contactCd = cooldown;
        }
    }

    // a melee hit on the hero; the Thorns Chestplate sends part of the health lost back
    void MeleeHit(float dmg, Vector2 pos)
    {
        float before = hero.hp;
        hero.Hit(dmg, pos, this);
        float taken = before - hero.hp;
        if (taken <= 0f || hero.thorns <= 0f || dead) return;
        float back = taken * hero.thorns;
        HudView.Float(transform.position + Vector3.up * (radius + 0.4f), Mathf.Max(1, Mathf.RoundToInt(back)).ToString(), new Color(0.55f, 0.75f, 0.35f));
        ApplyDamage(back);
    }

    void Ring(int n) { Ring(n, transform.position, new Color(1f, 0.4f, 0.25f)); }

    void Ring(int n, Vector2 pos, Color color)
    {
        float off = Random.Range(0f, 360f);
        for (int i = 0; i < n; i++)
        {
            float a = (off + i * 360f / n) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            BoltProjectile.Create(pos + d * (radius + 0.2f), d, 5f, 8f, null, 0.18f, false, color, 0, 0f, ShotLook.Bone).SetSource(this);
        }
    }

    // ================================================================ BOSSES
    // The Warden (FoeType.Boss) and the Orc Warchief share this. Three phases at 66% / 33% HP, each with its own
    // weakness (the pulsing aura shows it). One move at a time, a 0.6 s pause after each, and every move has a
    // wind-up (the boss blinks white / red-orange) so melee players can step away in time.
    enum BossMove { None, Ring, Charge, Slam, Cry, Spikes, Raise, Graves }
    BossMove bossMove;
    float moveT, moveTotal, gapT, ringCd, chargeCd, slamCd, cryCd;
    int ringCount;
    bool phaseRingPending, cryPending, airborne, hardWarden;
    Vector2 slamFrom, slamTo;
    SpriteRenderer bossRing, slamMark;
    CircleCollider2D bodyCol;                                           // a trigger while the Warchief is in the air
    readonly List<FoeController> adds = new List<FoeController>();

    const float BossGap = 0.6f;                                         // pause after every move

    // ---- Warden ----
    static readonly float[] WardenRingWindup = { 0.7f, 0.6f, 0.5f };    // per phase
    const float PhaseRingWindup = 0.6f;                                 // the 12-bone ring when a phase starts
    const float HardWardenHp = 600f;                                    // the last stage's Warden (normal: 420)
    float WardenRingCd { get { return 2.6f - 0.4f * phase - (hardWarden ? 0.3f : 0f); } }

    // ---- Orc Warchief ----
    static readonly float[] WcChargeCd = { 4.5f, 4.0f, 3.5f };
    const float WcChargeWindup = 0.8f, WcChargeSpeed = 12f, WcChargeTime = 0.8f, WcChargeDmg = 20f, WcChargeRange = 9f;
    const float WcWallStun = 1.5f;                                      // a wall always stuns him (his stun resistance doesn't apply)
    static readonly float[] WcSlamCd = { 0f, 7f, 5.5f };                // phase 1: no slam
    const float WcSlamCrouch = 0.4f, WcSlamAir = 0.6f;                  // the red circle shows for 0.4 + 0.6 = 1.0 s
    const float WcSlamRadius = 2.0f, WcSlamDmg = 22f;
    const int WcShards = 8;                                             // phase 3: rock shards from the landing (8 dmg each)
    const float WcCryWindup = 0.8f, WcCryCd = 15f;
    const int WcMaxAdds = 2;                                            // Brutes he keeps alive at once (phase 3)
    static readonly Color RockColor = new Color(0.75f, 0.6f, 0.45f);

    void SetupBoss()
    {
        auraSr = SpriteFactory.Make("Aura", SpriteFactory.Circle, Color.white, Vector2.one * radius * 2.6f, 9, transform)
                              .GetComponent<SpriteRenderer>();
        // the shrinking circle before a ring of bones
        bossRing = SpriteFactory.Make("RingWarn", SpriteFactory.Circle, new Color(0.95f, 0.92f, 0.85f, 0.3f), Vector2.one * radius * 3.4f, 8, transform)
                                .GetComponent<SpriteRenderer>();
        bossRing.enabled = false;
        ringCd = 1.5f;
        if (type == FoeType.Warchief)
        {
            // where the jump slam lands
            slamMark = SpriteFactory.Make("SlamMark", SpriteFactory.Circle, new Color(1f, 0.25f, 0.2f, 0.3f), Vector2.one * WcSlamRadius * 2f, 7, transform)
                                    .GetComponent<SpriteRenderer>();
            slamMark.enabled = false;
            aimLine = SpriteFactory.Make("AimLine", SpriteFactory.Square, new Color(1f, 0.9f, 0.3f, 0.55f), new Vector2(1f, 0.05f), 8, transform)
                                   .GetComponent<SpriteRenderer>();
            aimLine.enabled = false;
            chargeCd = 2f;
            slamCd = 3f;
            cryCd = WcCryCd;
        }
    }

    Vector2 UpdateBoss(Vector2 pos, Vector2 hpos, Vector2 dir, float dist, float dt)
    {
        if (bossMove != BossMove.None) return UpdateBossMove(pos, dir, dist, dt);

        if (type == FoeType.Lich) return UpdateLich(pos, hpos, dir, dist, dt);
        bool chief = type == FoeType.Warchief;
        float walk = speed * (chief ? 1f + 0.15f * phase : 1f + 0.3f * phase);
        TryContact(pos, dist, chief ? 16f : 18f, 1f, chief ? SoundCue.WarchiefSwipe : SoundCue.WardenSwipe);
        if (gapT > 0f) { gapT -= dt; return dir * walk * 0.5f; }

        if (phaseRingPending) { phaseRingPending = false; ringCount = 12; StartMove(BossMove.Ring, PhaseRingWindup); return Vector2.zero; }
        if (cryPending) { cryPending = false; StartCry(pos); return Vector2.zero; }

        if (!chief)
        {
            ringCd -= dt;
            if (ringCd <= 0f)
            {
                ringCount = 8 + 2 * phase + (hardWarden ? 2 : 0);
                StartMove(BossMove.Ring, WardenRingWindup[phase]);
                return Vector2.zero;
            }
            return dir * walk;
        }

        chargeCd -= dt;
        slamCd -= dt;
        if (phase == 2)
        {
            cryCd -= dt;
            if (cryCd <= 0f && AliveAdds() < WcMaxAdds) { StartCry(pos); return Vector2.zero; }
        }
        if (phase >= 1 && slamCd <= 0f) { StartSlam(pos, hpos); return Vector2.zero; }
        if (chargeCd <= 0f && dist <= WcChargeRange)
        {
            lockedAim = dir;
            aimLine.enabled = true;
            StartMove(BossMove.Charge, WcChargeWindup);
            DrawAimLine(WcChargeSpeed * WcChargeTime, 0f);
            return Vector2.zero;
        }
        return dir * walk;
    }

    void StartMove(BossMove m, float windup)
    {
        bossMove = m;
        moveT = moveTotal = windup;
        windingUp = true;
        if (m == BossMove.Ring)
        {
            bossRing.enabled = true;
            GameSfx.Play(SoundCue.WardenGather);
        }
    }

    Vector2 UpdateBossMove(Vector2 pos, Vector2 dir, float dist, float dt)
    {
        float p = moveTotal > 0f ? 1f - Mathf.Clamp01(moveT / moveTotal) : 1f;
        switch (bossMove)
        {
            case BossMove.Ring:
                moveT -= dt;
                bossRing.transform.localScale = Vector3.one * radius * (3.4f - 1.4f * p);
                bossRing.color = new Color(0.95f, 0.92f, 0.85f, 0.25f + 0.45f * p);
                if (moveT <= 0f)
                {
                    GameSfx.Play(SoundCue.WardenRing);
                    Ring(ringCount);
                    EndMove();
                }
                return dir * speed * 0.2f;                                  // nearly stops while it gathers the bones

            case BossMove.Charge:
                if (windingUp)
                {
                    moveT -= dt;
                    DrawAimLine(WcChargeSpeed * WcChargeTime, p);
                    if (moveT > 0f) return Vector2.zero;
                    windingUp = false;
                    aimLine.enabled = false;
                    chargeT = WcChargeTime;
                    contactCd = 0f;
                    GameSfx.Play(SoundCue.WarchiefRush);
                }
                TryContact(pos, dist, WcChargeDmg, 0.8f);
                chargeT -= dt;
                if (chargeT <= 0f) { EndMove(); return Vector2.zero; }
                return lockedAim * WcChargeSpeed;

            case BossMove.Slam:
                moveT -= dt;
                slamMark.transform.position = slamTo;
                slamMark.color = new Color(1f, 0.25f, 0.2f, 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 12f)));
                if (!airborne)
                {
                    if (moveT > 0f) return Vector2.zero;                  // crouching
                    airborne = true;
                    windingUp = false;
                    moveT = moveTotal = WcSlamAir;
                    invuln = Mathf.Max(invuln, WcSlamAir + 0.05f);         // can't be hit in the air
                    bodyCol.isTrigger = true;          // passes over enemies and walls; a trigger (not switched off) keeps the hero no-push setting
                    return Vector2.zero;
                }
                rb.MovePosition(Vector2.Lerp(slamFrom, slamTo, 1f - Mathf.Clamp01(moveT / moveTotal)));
                if (moveT <= 0f) Land();
                return Vector2.zero;

            case BossMove.Cry:
                moveT -= dt;
                if (moveT <= 0f) { CallAdds(); EndMove(); }
                return Vector2.zero;

            case BossMove.Spikes:
                moveT -= dt;
                foreach (SpriteRenderer w in spikeWarn)
                    if (w != null) w.color = new Color(0.7f, 0.35f, 1f, 0.15f + 0.35f * p);
                if (moveT <= 0f) { CastSpikes(); EndMove(); }
                return Vector2.zero;

            case BossMove.Raise:
                moveT -= dt;
                if (moveT <= 0f) { RaiseDead(); EndMove(); }
                return Vector2.zero;

            case BossMove.Graves:
                moveT -= dt;
                if (moveT <= 0f) EndMove();          // the graves erupt on their own (LichGrave)
                return dir * speed * 0.3f;
        }
        return Vector2.zero;
    }

    // ends the current move (finished, or interrupted by a stun) and starts its cooldown
    void EndMove()
    {
        switch (bossMove)
        {
            case BossMove.Ring:
                bossRing.enabled = false;
                if (type == FoeType.Boss) ringCd = WardenRingCd;
                break;
            case BossMove.Charge:
                if (aimLine != null) aimLine.enabled = false;
                chargeT = 0f;
                chargeCd = WcChargeCd[phase];
                break;
            case BossMove.Slam:
                slamMark.enabled = false;
                slamCd = WcSlamCd[phase];
                if (airborne) { airborne = false; bodyCol.isTrigger = false; }
                break;
            case BossMove.Cry:
                cryCd = WcCryCd;
                break;
            case BossMove.Spikes:
                ClearSpikeWarn();
                spikeCd = LichSpikeCd[phase];
                break;
            case BossMove.Raise:
                raiseCd = LichRaiseCd;
                break;
            case BossMove.Graves:
                graveCd = LichGraveCd;
                break;
        }
        bossMove = BossMove.None;
        windingUp = false;
        gapT = BossGap;
    }

    void StartSlam(Vector2 pos, Vector2 hpos)
    {
        slamFrom = pos;
        Vector2 c = RoomDirector.Center;
        float mx = RoomDirector.RoomW / 2f - radius - 0.5f, my = RoomDirector.RoomH / 2f - radius - 0.5f;
        slamTo = new Vector2(Mathf.Clamp(hpos.x, c.x - mx, c.x + mx), Mathf.Clamp(hpos.y, c.y - my, c.y + my));   // where the hero stands now
        airborne = false;
        slamMark.enabled = true;
        slamMark.transform.position = slamTo;
        StartMove(BossMove.Slam, WcSlamCrouch);
    }

    void Land()
    {
        airborne = false;
        bodyCol.isTrigger = false;
        GameSfx.Play(SoundCue.WarchiefSlam);
        ExtraFx.Play("slam", slamTo, Vector2.one * WcSlamRadius * 2f, 0f, 19, false);
        if (hero != null && Vector2.Distance(hero.transform.position, slamTo) < WcSlamRadius + 0.3f) MeleeHit(WcSlamDmg, slamTo);
        if (phase >= 2) Ring(WcShards, slamTo, RockColor);
        EndMove();
    }

    void StartCry(Vector2 pos)
    {
        GameSfx.Play(SoundCue.WarchiefCry);
        ExtraFx.Play("rage", pos, Vector2.one * radius * 2.5f, 0f, 19, false);
        HudView.Float(transform.position + Vector3.up * (radius + 1.2f), "WAR CRY!", new Color(1f, 0.6f, 0.3f));
        StartMove(BossMove.Cry, WcCryWindup);
    }

    int AliveAdds()
    {
        adds.RemoveAll(a => a == null || a.IsDead);
        return adds.Count;
    }

    // Brutes come in from the room edges farthest from the hero
    void CallAdds()
    {
        if (RoomDirector.Instance == null || hero == null) return;
        Vector2 c = RoomDirector.Center, heroPos = hero.transform.position;
        float ex = RoomDirector.RoomW / 2f - 1.5f, ey = RoomDirector.RoomH / 2f - 1.5f;
        List<Vector2> spots = new List<Vector2> { c + new Vector2(-ex, 0f), c + new Vector2(ex, 0f), c + new Vector2(0f, ey), c + new Vector2(0f, -ey) };
        spots.Sort((a, b) => Vector2.Distance(b, heroPos).CompareTo(Vector2.Distance(a, heroPos)));
        for (int i = 0; i < spots.Count && AliveAdds() < WcMaxAdds; i++)
        {
            ExtraFx.Play("summon", spots[i], Vector2.one * 1.2f, 0f, 19, false);
            FoeController f = RoomDirector.Instance.SpawnAdd(FoeType.Brute, spots[i]);
            if (f != null) adds.Add(f);
        }
    }

    // ---- Lich (stage 3) ----
    const float LichHp = 580f;
    const float LichKeep = 4f;                                          // likes to stay about this far from the hero
    const float LichContactDmg = 16f;
    static readonly float[] LichSpikeCd = { 4f, 3.5f, 3f };
    static readonly float[] LichSpikeWindup = { 0.7f, 0.7f, 0.5f };
    const float LichSpikeLen = 7f, LichSpikeWidth = 0.8f, LichSpikeDmg = 18f, LichSpikeFan = 20f;
    const float LichRaiseWindup = 1.0f, LichRaiseCd = 12f;
    const int LichRaiseCount = 4, LichMaxSkeletons = 6;
    const float LichGraveWarn = 0.9f, LichGraveCd = 7f, LichGraveRadius = 0.9f, LichGraveDmg = 18f;
    const int LichGraveCount = 5, LichPhaseBolts = 12;
    public static readonly Color ShadowColor = new Color(0.72f, 0.42f, 1f);
    float spikeCd = 2f, raiseCd = 4f, graveCd = 3f;
    readonly List<Vector2> spikeDirs = new List<Vector2>();
    readonly List<SpriteRenderer> spikeWarn = new List<SpriteRenderer>();

    Vector2 UpdateLich(Vector2 pos, Vector2 hpos, Vector2 dir, float dist, float dt)
    {
        float walk = speed * (phase == 2 ? 1.3f : 1f);
        TryContact(pos, dist, LichContactDmg, 1f, SoundCue.LichTouch);
        if (gapT > 0f) { gapT -= dt; return Drift(dir, dist) * walk * 0.5f; }

        if (phaseRingPending) { phaseRingPending = false; PhaseBolts(pos); return Vector2.zero; }

        spikeCd -= dt;
        if (phase >= 1) raiseCd -= dt;
        if (phase >= 2) graveCd -= dt;

        if (phase >= 2 && graveCd <= 0f) { StartGraves(); return Vector2.zero; }
        if (phase >= 1 && raiseCd <= 0f && AliveAdds() < LichMaxSkeletons)
        {
            ExtraFx.Play("summon", pos, Vector2.one * radius * 2f, 0f, 19, false);
            HudView.Float(transform.position + Vector3.up * (radius + 1.2f), "RISE!", ShadowColor);
            StartMove(BossMove.Raise, LichRaiseWindup);
            return Vector2.zero;
        }
        if (spikeCd <= 0f) { StartSpikes(pos, dir); return Vector2.zero; }
        return Drift(dir, dist) * walk;
    }

    // a caster: comes closer when far, backs off when the hero gets inside its comfort distance
    Vector2 Drift(Vector2 dir, float dist)
    {
        if (dist > LichKeep + 1f) return dir;
        if (dist < LichKeep - 1f) return -dir * 0.8f;
        return new Vector2(-dir.y, dir.x) * 0.5f;                       // circles slowly in between
    }

    // lines of shadow spikes toward the hero: 1 line, then a fan of 2, then 3. Warning strips show first.
    void StartSpikes(Vector2 pos, Vector2 dir)
    {
        spikeDirs.Clear();
        int n = phase + 1;
        float baseAng = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        for (int i = 0; i < n; i++)
        {
            float a = baseAng + (n == 1 ? 0f : n == 2 ? (i == 0 ? -LichSpikeFan * 0.5f : LichSpikeFan * 0.5f) : (i - 1) * LichSpikeFan);
            Vector2 d = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
            spikeDirs.Add(d);
            GameObject w = SpriteFactory.Make("SpikeWarn", SpriteFactory.Square, new Color(0.7f, 0.35f, 1f, 0.15f),
                                              new Vector2(LichSpikeLen, LichSpikeWidth), 7, transform);   // on the Lich: gone with it
            w.transform.position = pos + d * (radius + LichSpikeLen * 0.5f);
            w.transform.rotation = Quaternion.Euler(0f, 0f, a);
            spikeWarn.Add(w.GetComponent<SpriteRenderer>());
        }
        StartMove(BossMove.Spikes, LichSpikeWindup[phase]);
    }

    void ClearSpikeWarn()
    {
        foreach (SpriteRenderer w in spikeWarn) if (w != null) Destroy(w.gameObject);
        spikeWarn.Clear();
    }

    void CastSpikes()
    {
        GameSfx.Play(SoundCue.LichSpikes);
        Vector2 pos = transform.position;
        foreach (Vector2 d in spikeDirs)
            LichSpikes.Run(pos + d * radius, d, LichSpikeLen, LichSpikeWidth, LichSpikeDmg, this);
        spikeDirs.Clear();
    }

    // skeletons climb out around the Lich (max 6 alive)
    void RaiseDead()
    {
        if (RoomDirector.Instance == null) return;
        GameSfx.Play(SoundCue.LichRaise);
        Vector2 pos = transform.position;
        float off = Random.value * 360f;
        for (int i = 0; i < LichRaiseCount && AliveAdds() < LichMaxSkeletons; i++)
        {
            float a = (off + i * 360f / LichRaiseCount) * Mathf.Deg2Rad;
            Vector2 p = pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius + 1f);
            ExtraFx.Play("summon", p, Vector2.one * 0.9f, 0f, 19, false);
            FoeController f = RoomDirector.Instance.SpawnAdd(FoeType.SkeletonSwarm, p);
            if (f != null) adds.Add(f);
        }
    }

    // phase 3: red circles around the hero, then shadow spikes burst out of each
    void StartGraves()
    {
        GameSfx.Play(SoundCue.LichGraveWarning);
        if (hero != null)
        {
            Vector2 h = hero.transform.position;
            LichGrave.Spawn(h, LichGraveRadius, LichGraveWarn, LichGraveDmg, this);              // one right under the hero
            for (int i = 1; i < LichGraveCount; i++)
                LichGrave.Spawn(h + Random.insideUnitCircle * 2.4f, LichGraveRadius, LichGraveWarn + 0.1f * i, LichGraveDmg, this);
        }
        HudView.Float(transform.position + Vector3.up * (radius + 1.2f), "THE GRAVES OPEN!", ShadowColor);
        StartMove(BossMove.Graves, 0.4f);
    }

    // entering a new phase: a burst of shadow bolts all around
    void PhaseBolts(Vector2 pos)
    {
        GameSfx.Play(SoundCue.LichPhaseBolts);
        float off = Random.Range(0f, 360f);
        for (int i = 0; i < LichPhaseBolts; i++)
        {
            float a = (off + i * 360f / LichPhaseBolts) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            BoltProjectile.Create(pos + d * (radius + 0.2f), d, 5f, 8f, null, 0.2f, false, ShadowColor, 0, 0f, ShotLook.Orb).SetSource(this);
        }
        ExtraFx.Play("darkboom", pos + Vector2.down * 0.6f, Vector2.one * 1.1f, 0f, 19, false);
        gapT = BossGap;
    }

    // the Warchief's charge ends against a wall: he's stunned (always - his stun resistance doesn't count here)
    void CheckWarchiefWall(Collision2D collision)
    {
        if (type != FoeType.Warchief || bossMove != BossMove.Charge || windingUp || chargeT <= 0f || dead) return;
        if (RoomDirector.State != GState.Playing || !RoomDirector.Instance.IsDungeonWall(collision.collider)) return;
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (Vector2.Dot(lockedAim, collision.GetContact(i).normal) >= -0.05f) continue;
            EndMove();
            stunT = WcWallStun;
            frozenLook = false;
            rb.linearVelocity = Vector2.zero;
            GameSfx.Play(SoundCue.WarchiefWall);
            HudView.Float(transform.position + Vector3.up * (radius + 0.9f), "STUNNED!", new Color(1f, 0.85f, 0.2f));
            return;
        }
    }

    // Called by the hero's functions. attrs decide whether this hit exploits a weakness.
    // melee = true for hits from the hero's melee functions (Arc / Thrust): only those interrupt a Mage's cast
    public void Damage(float dmg, List<Attr> attrs, bool melee = false)
    {
        if (dead || RoomDirector.State != GState.Playing) return;

        Vector3 above = transform.position + Vector3.up * (radius + 0.5f);

        if (invuln > 0f)
        {
            HudView.Float(above, "SHIELDED", Color.gray);
            return;
        }

        float[] m = Mods();
        float mult = 0f;
        foreach (Attr a in attrs) mult = Mathf.Max(mult, m[(int)a]);   // best attribute counts
        if (attrs.Count == 0) mult = 1f;

        // Shield Orc: Slash / Puncture from the front hits the shield (a weakness - Poison - still gets through)
        bool blocked = mult < 1.9f && ShieldBlocks(attrs);
        if (blocked)
        {
            mult = Mathf.Min(mult, ShieldBlock);
            if (blockFxCd <= 0f)
            {
                blockFxCd = 0.25f;
                ExtraFx.Play("parry", (Vector2)transform.position + shieldFacing * radius, Vector2.one * 0.7f, 0f, 19, false);
            }
        }

        // a frozen enemy struck by an Impact weapon shatters: double damage and the ice breaks;
        // a brittle one (ice axe) takes +50% from the next hit
        // a block of ice (ice sword) breaks on the next hit, whatever it is: x3
        if (iceBlock && Frozen)
        {
            mult = Mathf.Max(mult, 1f) * IceBlockMul; stunT = 0f;
            HudView.Float(above + Vector3.up * 0.35f, "SHATTER!", CombatData.AttrColor(Attr.Frozen));
            BreakIce();
        }
        bool shatter = Frozen && attrs.Contains(Attr.Impact);
        if (shatter) { mult = Mathf.Max(mult, 1f) * 2f; stunT = 0f; }
        if (brittleT > 0f) { mult *= 1.5f; brittleT = 0f; shatter = true; }
        if (shatter) ExtraFx.Play("shatter", transform.position, Vector2.one * Mathf.Max(0.5f, radius), 0f, 19, false);

        float final = dmg * mult;
        if (hero != null) final *= hero.damageMul;      // reward damage buffs
        if (hero != null && hero.lifeSteal > 0f) hero.hp = Mathf.Min(hero.maxHp, hero.hp + final * hero.lifeSteal);     // life steal ring: % of the damage dealt
        if (curseT > 0f) final *= 1f + (curseIce ? IceCurseBonus : CurseBonus);
        flash = 0.08f;

        if (mult >= 1.9f)
        {
            HudView.Float(above, "WEAK! " + Mathf.RoundToInt(final), new Color(1f, 0.85f, 0.2f));
            // the flash points the way the blow came from (away from the hero)
            Vector2 hd = hero != null ? (Vector2)(transform.position - hero.transform.position) : Vector2.right;
            float ha = hd.sqrMagnitude > 0.0001f ? Mathf.Atan2(hd.y, hd.x) * Mathf.Rad2Deg : 0f;
            if (critFxCd <= 0f && ExtraFx.Play("crit", transform.position, Vector2.one * Mathf.Max(1f, radius * 2.2f), ha, 19, false) != null)
                critFxCd = 0.3f;          // a weak-spot hit flashes (not more than ~3 times a second per enemy)
        }
        else if (blocked) HudView.Float(above, "BLOCKED " + Mathf.RoundToInt(final), new Color(0.75f, 0.8f, 0.9f));
        else if (mult <= 0.5f) HudView.Float(above, "TOUGH " + Mathf.RoundToInt(final), new Color(0.7f, 0.7f, 0.75f));
        else HudView.Float(above, Mathf.RoundToInt(final).ToString(), Color.white);

        // feedback #15: a melee hit cancels the Mage's charged orb
        if (melee && type == FoeType.Mage && windingUp)
        {
            windingUp = false;
            castRing.enabled = false;
            shootT = 1.4f;
            HudView.Float(above + Vector3.up * 0.4f, "INTERRUPTED!", new Color(1f, 0.85f, 0.2f));
        }
        // a Shock hit breaks the Necromancer's summoning spell
        if (type == FoeType.Necromancer && windingUp && attrs.Contains(Attr.Shock))
        {
            windingUp = false;
            castRing.enabled = false;
            if (sigil != null) Destroy(sigil.gameObject);
            shootT = 2f;
            HudView.Float(above + Vector3.up * 0.4f, "INTERRUPTED!", ElementProcs.ShockColor);
        }
        // a Frozen hit puts the Bomb Goblin's fuse out: the bomb it holds up is wasted
        if (type == FoeType.Goblin && windingUp && attrs.Contains(Attr.Frozen))
        {
            windingUp = false;
            if (heldBomb != null) heldBomb.enabled = false;
            shootT = GoblinThrowCd;
            HudView.Float(above + Vector3.up * 0.4f, "FIZZLED!", CombatData.AttrColor(Attr.Frozen));
        }

        // element special effects
        if (attrs.Contains(Attr.Frozen)) Chill(CombatData.SlowTime, true);               // Frozen = slows the target (the boss resists repeats)
        if (attrs.Contains(Attr.Fire)) Ignite();   // Fire = burns
        ElementProcs.OnHit(this, dmg, attrs);      // Shock / Poison / Void (ElementFx.cs)

        ShareLinkedDamage(final);
        if (ApplyDamage(final)) return;
        if (final > 0f) GameSfx.Play(SoundCue.Impact);
        if (type == FoeType.Imp) ImpReact(attrs);
    }

    // Removes hp, handles death and boss phases. Returns true if this foe died.
    bool ApplyDamage(float final)
    {
        if (dead) return true;
        hp -= final;

        if (hp <= 0f)
        {
            dead = true;
            GameSfx.Play(SoundCue.Defeat);
            if (hero != null) hero.OnFoeKilled(this);       // Soul Banner: souls + ice thralls
            PassCurse();
            PassLink();
            if (PixelFx.Available) PixelFx.DustPuff(transform.position, radius * 2.8f);
            else FadeSprite.Spawn(transform.position, Vector2.one * radius * 2.4f, new Color(baseColor.r, baseColor.g, baseColor.b, 0.7f), 0.35f, true);
            if (type == FoeType.Slime) SplitOrShatter();    // before FoeDied: the halves must count before the room checks if it's clear
            Loot.Drop(transform.position, type);        // enemy drops (health orb / chest; strong enemies: function chest)
            if (dropsBalance) Chest.Spawn(transform.position, Tier.Balance, Tier.Balance);
            RoomDirector.Instance.FoeDied(this);
            Destroy(gameObject);
            return true;
        }

        // boss phases: every phase has a different weakness
        if (IsBoss)
        {
            float ratio = hp / maxHp;
            int np = ratio > 0.66f ? 0 : (ratio > 0.33f ? 1 : 2);
            if (np > phase)
            {
                phase = np;
                invuln = 1f;
                HudView.Float(transform.position + Vector3.up * 2.4f,
                    "PHASE " + (phase + 1) + "! Weak to " + BossWeak[phase].ToString().ToUpper(), CombatData.AttrColor(BossWeak[phase]));
                // queued, not done here: this runs inside a hit, and many attacks loop over the enemy list while they hit
                if (type == FoeType.Boss) phaseRingPending = true;             // 12 bones, after a 0.6 s wind-up
                if (type == FoeType.Warchief && phase == 2) cryPending = true; // calls his Brutes
                if (type == FoeType.Lich) phaseRingPending = true;             // a burst of 12 shadow bolts
            }
        }
        return false;
    }
}

// The Lich's line of shadow spikes: they burst up one after another from the Lich outward (the ice-spike art, tinted
// purple). Each line hurts the hero at most once.
public class LichSpikes : MonoBehaviour
{
    Vector2 from, dir; float len, width, dmg, t, laid; bool hitHero;
    FoeController owner;
    const float Step = 0.55f, Speed = 16f;

    public static void Run(Vector2 from, Vector2 dir, float len, float width, float dmg, FoeController owner)
    {
        LichSpikes s = new GameObject("LichSpikes").AddComponent<LichSpikes>();
        s.from = from; s.dir = dir.normalized; s.len = len; s.width = width; s.dmg = dmg; s.owner = owner;
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        float reach = Mathf.Min(len, t * Speed);
        while (laid <= reach)
        {
            Vector2 p = from + dir * laid;
            SpriteRenderer sr = ExtraFx.Play("icespk", p, Vector2.one * Random.Range(0.6f, 0.75f), 0f, 14, false);
            if (sr != null) sr.color = FoeController.ShadowColor;
            HeroController h = RoomDirector.Instance != null ? RoomDirector.Instance.Hero : null;
            if (!hitHero && h != null && Vector2.Distance(h.transform.position, p) < width * 0.5f + 0.35f)
            {
                hitHero = true;
                h.Hit(dmg, p, owner);
            }
            laid += Step;
        }
        if (laid > len) Destroy(gameObject);
    }
}

// One of the Lich's graves: a red circle on the floor, then shadow spikes burst out of it.
public class LichGrave : MonoBehaviour
{
    float r, warn, dmg, t;
    FoeController owner;
    SpriteRenderer mark;

    public static void Spawn(Vector2 pos, float r, float warn, float dmg, FoeController owner)
    {
        LichGrave g = new GameObject("LichGrave").AddComponent<LichGrave>();
        g.transform.position = pos;
        g.r = r; g.warn = warn; g.dmg = dmg; g.owner = owner;
        g.mark = SpriteFactory.Make("Mark", SpriteFactory.Circle, new Color(1f, 0.25f, 0.3f, 0.25f), Vector2.one * r * 2f, 7, g.transform)
                              .GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        if (mark != null) mark.color = new Color(1f, 0.25f, 0.3f, 0.2f + 0.3f * Mathf.Abs(Mathf.Sin(t * 12f)));
        if (t < warn) return;
        GameSfx.Play(SoundCue.LichGraveBurst);
        Vector2 p = transform.position;
        SpriteRenderer sr = ExtraFx.Play("icespk", p, Vector2.one * 0.95f, 0f, 14, false);
        if (sr != null) sr.color = FoeController.ShadowColor;
        HeroController h = RoomDirector.Instance != null ? RoomDirector.Instance.Hero : null;
        if (h != null && Vector2.Distance(h.transform.position, p) < r) h.Hit(dmg, p, owner);
        Destroy(gameObject);
    }
}
