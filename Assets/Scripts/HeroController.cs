using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// The player. Handles movement, AUTO-ATTACKING the nearest enemy, weapon / element switching,
// and the character ability. The right hand only needs the arrow keys:
//   Left / Right = switch weapon (primary / secondary),  Up / Down = switch element (none / Ignite / Chill).
public class HeroController : MonoBehaviour
{
    // ---------------------------------------------------------------- keys (leased from KeyBinds, rebindable)
    // All in the Gameplay key state, so they're off on every other screen.
    public static readonly InputAction Move = KeyBinds.LeaseAxis("Move", "<Keyboard>/w", "<Keyboard>/s", "<Keyboard>/a", "<Keyboard>/d").In(RoomDirector.GameplayKeys);
    public static readonly InputAction NextWeapon = KeyBinds.Lease("NextWeapon", "<Keyboard>/rightArrow").In(RoomDirector.GameplayKeys);
    public static readonly InputAction PrevWeapon = KeyBinds.Lease("PrevWeapon", "<Keyboard>/leftArrow").In(RoomDirector.GameplayKeys);
    public static readonly InputAction NextElement = KeyBinds.Lease("NextElement", "<Keyboard>/upArrow").In(RoomDirector.GameplayKeys);
    public static readonly InputAction PrevElement = KeyBinds.Lease("PrevElement", "<Keyboard>/downArrow").In(RoomDirector.GameplayKeys);
    public static readonly InputAction Ability = KeyBinds.Lease("Ability", "<Keyboard>/space").In(RoomDirector.GameplayKeys);
    public static readonly InputAction Special = KeyBinds.Lease("Special", "<Keyboard>/e").In(RoomDirector.GameplayKeys);
    public static readonly InputAction UseItem = KeyBinds.Lease("UseItem", "<Keyboard>/q").In(RoomDirector.GameplayKeys);    // single-use item (Items.cs)   // weapon special (Soul Banner: Soul Burst)

    // A weapon the hero owns, with the progress made on it this run.
    public class OwnedWeapon
    {
        public int id;                                    // index into CombatData.Weapons
        public int action;                                // chosen action (0 = default)
        public readonly List<int> elements = new List<int>();   // unlocked elements, in the order they were earned
        public int elementSlot;                           // 0 = no element, 1.. = elements[elementSlot - 1]

        public WeaponDef Def { get { return CombatData.Weapons[id]; } }
        public int SlotCount { get { return 1 + elements.Count; } }
        public int ElementAt(int slot) { return slot <= 0 ? -1 : elements[slot - 1]; }
        public FunctionDef Resolve() { return CombatData.Resolve(id, action, ElementAt(elementSlot)); }

        // label for a slot on the Up / Down strip
        public string SlotName(int slot)
        {
            return slot <= 0 ? Def.actions[action].name : CombatData.ElementNames[elements[slot - 1]];
        }
    }

    public float maxHp = 100f;
    public float damageMul = 1f;      // reward buffs: 1 = normal, 1.2 = +20% damage
    public int RingSlots { get { return Character != null ? Character.ringSlots : 3; } }         // rings you can wear at once (per class)
    public int BalanceSlots { get { return Character != null ? Character.balanceSlots : 3; } }   // balance items you can hold (per class)
    public readonly List<Wearable> Rings = new List<Wearable>();     // rings you are wearing (see Ring.cs)
    public readonly List<Wearable> Balance = new List<Wearable>();   // balance items you are wearing (BalanceItems.cs)
    public float speedBonus = 0f;     // all speed % added up: 0.2 = 20% faster, -0.05 = 5% slower (applied once to moveSpeed)
    public float thorns = 0f;         // share of melee damage taken that hits the attacker back (0.25 = 25%)
    public float intervalBonus = 0f;  // all attack interval % added up: 0.3 = attacks take 30% longer (Heavy Weapons)
    public float hpDrain = 0f;        // health lost per second (stops at 1 HP)
    [System.NonSerialized] public Consumable Item;           // single-use item in the ITEM slot (null = none)
    public int ItemCount;             // how many of it you hold
    public readonly Dictionary<int, int> FunctionOffers = new Dictionary<int, int>();   // weapon id -> function rewards offered (function chests cycle weapons)
    public float dropBonus = 0f;      // enemy drops more likely: 0.1 = +10%
    public float lifeSteal = 0f;          // reward buffs: share of hit damage returned as health (0.03 = 3%)
    public float moveSpeed = 7f;      // was 5.5: the bigger rooms need a faster hero
    public const float SurgeRate = 1.5f;   // attack-speed multiplier while Surge is active (was 1.7, feedback #2)

    public float hp;
    public HeroAbility ability;
    public string heroName;
    public Color heroColor;
    Color bodyTint;               // what the body sprite is multiplied by (white when it has real pixel art)
    public CharacterDef Character { get; private set; }

    public readonly List<OwnedWeapon> Weapons = new List<OwnedWeapon>();
    public int WeaponSlot { get; private set; }
    public OwnedWeapon Equipped { get { return Weapons[WeaponSlot]; } }

    public int DashCharges { get; private set; }
    public float SurgeLeft { get; private set; }
    public float SurgeCooldown { get; private set; }
    public float SinceDash { get; private set; }
    public float BlinkCooldown { get; private set; }
    public const float BlinkCd = 3f;
    const float BlinkDist = 3.5f;
    const float HeroRadius = 0.4f;      // the hero's body collider
    public Vector2 Face { get; private set; }
    public FoeController Target { get; private set; }
    public Vector2 Velocity { get { return rb != null ? rb.linearVelocity : Vector2.zero; } }

    Rigidbody2D rb;
    SpriteRenderer bodySr;
    Transform aimPivot;
    GameObject held, heldPointer;
    Transform heldPivot;
    bool heldHasSprite;
    float heldBaseRot = -45f;
    // held-weapon animation: 1 = sweep (swing), 2 = thrust, 3 = recoil (shots)
    int animKind; float animT, animDur, animArc, animDir, animReach, heldHideT;
    SpriteRenderer heldSr;
    string heldName;

    float cd;
    float invuln, flash;

    // Sorcerer: Beam (channel on one enemy) and Arcane Barrage (orbs gathering around the hero)
    FoeController beamTarget;
    float beamTime;
    SpriteRenderer beamSr;
    BeamFx beamFx;                     // pixel energy beam (null = old flat line)
    bool beamFxTried;
    float heldScaleMul = 1f;        // pixel weapons are drawn at their own size
    readonly List<SpriteRenderer> barrageOrbs = new List<SpriteRenderer>();
    // Staff Deflect: a GUARD swing turns toward an incoming shot and blocks it (own cooldown).
    // Every BlocksToReflect blocked shots charge it; the next swing that catches shots sends them back.
    public int DeflectCount { get; private set; }    // shots blocked since the last reflect
    public const int BlocksToReflect = 3;
    public float GuardCooldown { get; private set; }
    public const float GuardCd = 1.5f;
    public bool DeflectCharged { get { return DeflectCount >= BlocksToReflect; } }

    // Hammer Homerun
    HomerunBall ball;
    float ballRespawn;
    float batCd;                                  // close-range bat swing while the ball is out
    const float BatReach = 1.5f, BatDamage = 6f, BatCooldown = 0.6f, BatKnockback = 3f;
    static readonly List<Attr> BatAttrs = new List<Attr> { Attr.Impact };
    SpriteRenderer chargeArt;     // charged Homerun: a golden charge swirls on the hammer head
    public int HomerunCharge { get; private set; }        // bases spent with E; the next catch fires the special
    public bool HomerunCharged { get { return HomerunCharge > 0; } }
    public int HomerunCombo { get { return ball != null ? ball.Combo : 0; } }
    public int ConsumeHomerunCharge() { int c = HomerunCharge; HomerunCharge = 0; return c; }

    // Firearms Revolver: the drum next to the hero shows the bullets
    public int Ammo { get; private set; } = 6;
    RevolverDrum drum;
    int drumMask = 0x3F;           // bit i = chamber i loaded
    int drumSteps;                 // 60-degree turns so far; the chamber at the top is drumSteps % 6
    bool reloading;
    const float CockTime = 0.3f;          // after a reload: pulling back the hammer before the first shot
    int reloadLoaded;
    float reloadDur;
    const float DrainShieldRate = 0.4f;   // Soul Drain: share of the damage that becomes shield

    // Soul Banner: souls from kills, a shield from Soul Drain
    // souls are never spent automatically: each one makes the banner's action stronger (see SoulBonus)
    public const int MaxSouls = 5;
    public const float SoulDamageBonus = 0.08f;  // Drain / Soldiers: +8% damage per soul
    public const float SoulCurseTime = 0.6f;     // Curse: +0.6s per soul
    public const float BurstDamage = 15f, BurstFullDamage = 25f, BurstRange = 9f;   // Soul Burst: per soul; more per soul when released full
    public int Souls { get; private set; }
    readonly List<SpriteRenderer> soulWisps = new List<SpriteRenderer>();   // one ghost flame circling the hero per soul
    public float Shield { get; private set; }
    public float ShieldCap { get { return 20f + 10f * Souls; } }
    const float ShieldDecay = 4f;            // per second while not draining
    bool shieldBurns;                        // shield came from a Fire Soul Drain: attackers that hit it are set on fire
    bool drainingThisFrame;
    SpriteRenderer bubble, bubbleRim;        // the shield drawn around the hero
    SpriteRenderer shieldArt, drainArt;      // pixfang: divine shield bubble, soul-drain stream
    bool shieldArtTried, drainArtTried;

    // the color an element paints effects with (white = keep the art's own color)
    static Color ElementTint(FunctionDef f)
    {
        if (f.element < 0) return Color.white;
        Color c = CombatData.AttrColor(CombatData.ElementAttrs[f.element]);
        return Color.Lerp(c, Color.white, 0.25f);
    }
    float bubbleFlash;
    FoeController drainTarget;
    public float WailCooldown { get; private set; }  // Soul Banner passive: scares off enemies that get too close
    public const float WailCd = 5f, WailRadius = 2.5f, WailFear = 1f;
    float drainTime;                         // seconds on the same enemy (Ice Soul Drain freezes at 2s)
    float dashT, dashRefill;
    Vector2 dashDir;

    // Ember: Roll (ability key) + Rapid Fire (E). Dagger with Black Hole: every 4 dagger attacks charge a
    // Void Mark; the next roll becomes a warp to the safest spot nearby that leaves a black hole behind.
    public const float RollCd = 1.2f, RollTime = 0.22f, RollSpeed = 13f;
    public const int VoidHitsNeeded = 4;
    public float RollCooldown { get; private set; }
    public int VoidHits { get; private set; }
    public bool VoidMark { get; private set; }
    float rollT, afterT;
    Vector2 rollDir;
    SpriteRenderer voidMarkSr;
    int swingDir = 1;     // swings alternate left->right / right->left

    public void Setup(CharacterDef c, int primaryWeaponId)
    {
        Character = c;
        heroName = c.name;
        heroColor = c.color;
        ability = c.ability;

        Weapons.Clear();
        AddWeapon(primaryWeaponId);
        WeaponSlot = 0;

        hp = maxHp;
        DashCharges = 2;
        SinceDash = 99f;
        Face = Vector2.right;

        rb = gameObject.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        CircleCollider2D col = gameObject.AddComponent<CircleCollider2D>();
        col.radius = HeroRadius;

        int tileId = heroName == "Ember" ? SpriteFactory.TileEmber
                   : heroName == "Sorcerer" ? SpriteFactory.TileSorcerer : SpriteFactory.TileVanguard;
        Sprite heroTile = SpriteFactory.Tile(tileId);
        bodySr = SpriteFactory.Make("Body", heroTile != null ? heroTile : SpriteFactory.Circle, heroColor,
                                    heroTile != null ? new Vector2(1.5f, 1.5f) : new Vector2(0.8f, 0.8f), 10, transform)
                              .GetComponent<SpriteRenderer>();
        // Pixel Crawler sprite (animated); stays white so the art keeps its own colors. No atlas file = old look.
        bodyTint = PixelArt.DressHero(bodySr, heroName) ? Color.white : heroColor;

        // small pointer that shows where the auto-attack is aimed
        aimPivot = new GameObject("Aim").transform;
        aimPivot.SetParent(transform, false);
        GameObject pointer = SpriteFactory.Make("Pointer", SpriteFactory.Square, Color.white, new Vector2(0.45f, 0.14f), 11, aimPivot);
        pointer.transform.localPosition = new Vector3(0.5f, 0f, 0f);
        heldPointer = pointer;

        // the weapon the hero is actually holding (Kenney tile); the white pointer is only the fallback
        heldPivot = new GameObject("HeldPivot").transform;      // rotates around the hero during a swing
        heldPivot.SetParent(aimPivot, false);
        held = SpriteFactory.Make("Held", SpriteFactory.Square, Color.white, Vector2.one, 12, heldPivot);
        held.transform.localPosition = new Vector3(0.75f, 0f, 0f);
        held.transform.localRotation = Quaternion.Euler(0f, 0f, -45f);   // Kenney weapons point up-right; turn the tip to face forward
        heldSr = held.GetComponent<SpriteRenderer>();
        heldName = null;
        UpdateHeldWeapon();
    }

    // shows the sprite of the currently equipped weapon (called every frame; only swaps when the weapon changed)
    void UpdateHeldWeapon()
    {
        if (held == null) return;
        string wn = Equipped.Def.name;
        FnKind act = Equipped.Resolve().kind;
        string key = wn == "Firearms" ? wn + act : wn;      // the Firearms hand changes with the action: revolver / bomb / radio
        if (key == heldName) return;
        heldName = key;

        float pixelRot, pixelScale;
        Sprite pixelSp = PixelDraw.Held(wn, act, out pixelRot, out pixelScale);    // sword, axe, dagger, bow, hammer, bomb, radio
        if (pixelSp == null) pixelSp = PixelFx.HeldWeapon(wn, out pixelRot, out pixelScale);     // staff, tome, banner, revolver
        heldScaleMul = pixelSp != null ? pixelScale : 1f;
        Sprite sp = pixelSp != null ? pixelSp : SpriteFactory.Tile(SpriteFactory.WeaponTile(wn));
        heldHasSprite = sp != null;
        held.SetActive(heldHasSprite);
        heldPointer.SetActive(!heldHasSprite);
        if (sp == null) return;
        heldSr.sprite = sp;
        heldSr.color = Color.white;
        heldBaseRot = pixelSp != null ? pixelRot : (wn == "Bow") ? 45f : -45f;     // the bow's belly faces forward; blades point their tip forward
        held.transform.localRotation = Quaternion.Euler(0f, 0f, heldBaseRot);
        held.transform.localScale = Vector3.one * 1.3f * heldScaleMul;
    }

    void StartWeaponAnim(int kind, float dur, float arc, float dir, float reach)
    {
        animKind = kind; animT = 0f; animDur = dur; animArc = arc; animDir = dir; animReach = reach;
    }

    // plays the swing / thrust / recoil on the weapon in the hero's hand
    void AnimateHeld()
    {
        if (held == null || !heldHasSprite) return;
        float dt = Time.deltaTime;

        if (heldHideT > 0f) heldHideT -= dt;
        held.SetActive(heldHideT <= 0f);

        float x = 0.75f, scale = 1.3f, sweep = 0f;
        if (animKind != 0)
        {
            animT += dt;
            float p = Mathf.Clamp01(animT / animDur);
            if (animKind == 1)          // swing: sweep around the hero from one side of the fan to the other
            {
                float e = 1f - (1f - p) * (1f - p);
                sweep = animDir * animArc * (e - 0.5f);
                x = 0.95f; scale = 1.6f;
            }
            else if (animKind == 2)     // thrust: stab straight out and back
            {
                x = 0.75f + animReach * 0.55f * Mathf.Sin(p * Mathf.PI);
                scale = 1.5f;
            }
            else                        // recoil when shooting / throwing
            {
                x = 0.75f - 0.28f * Mathf.Sin(p * Mathf.PI);
            }
            if (p >= 1f) animKind = 0;
        }
        heldPivot.localRotation = Quaternion.Euler(0f, 0f, sweep);
        heldPivot.localScale = new Vector3(1f, Face.x < -0.05f ? -1f : 1f, 1f);     // facing left: mirror, so nothing is held upside down
        held.transform.localPosition = new Vector3(x, 0f, 0f);
        held.transform.localScale = Vector3.one * scale * heldScaleMul;
    }

    // ---------------- progression (called by RoomDirector rewards) ----------------
    public bool HasWeapon(int id)
    {
        foreach (OwnedWeapon w in Weapons) if (w.id == id) return true;
        return false;
    }

    // a new weapon starts with its default action, but keeps every element you have earned so far
    public void AddWeapon(int id)
    {
        if (HasWeapon(id)) return;
        OwnedWeapon added = new OwnedWeapon { id = id };
        foreach (OwnedWeapon w in Weapons)
            foreach (int e in w.elements)
                if (!added.elements.Contains(e)) added.elements.Add(e);
        Weapons.Add(added);
    }

    public void SetAction(int weaponSlot, int action)
    {
        Weapons[weaponSlot].action = action;
    }

    // an element is shared by ALL your weapons; it is equipped right away on the weapon in weaponSlot so the player sees it
    public void AddElement(int weaponSlot, int element)
    {
        foreach (OwnedWeapon o in Weapons)
            if (!o.elements.Contains(element)) o.elements.Add(element);
        OwnedWeapon w = Weapons[weaponSlot];
        w.elementSlot = w.elements.IndexOf(element) + 1;
    }

    // jump the hero to a spot in the room (the shock Dagger Stab's blink), briefly untouchable
    public void WarpTo(Vector2 to, float untouchable)
    {
        Vector2 c = RoomDirector.Center;
        float hx = RoomDirector.RoomW / 2f - 0.5f, hy = RoomDirector.RoomH / 2f - 0.5f;
        to.x = Mathf.Clamp(to.x, c.x - hx, c.x + hx);
        to.y = Mathf.Clamp(to.y, c.y - hy, c.y + hy);
        rb.position = to;
        transform.position = to;
        invuln = Mathf.Max(invuln, untouchable);
    }

    // ---------------- testing keys (RoomDirector: F9 / F10, editor / development builds only) ----------------
    // F9: every element at once (shared by all weapons, like a normal element reward); the current weapon gets Fire
    public void DebugAllElements()
    {
        for (int e = 0; e < CombatData.ElementAttrs.Length; e++) AddElement(WeaponSlot, e);
        Equipped.elementSlot = Equipped.elements.IndexOf(0) + 1;      // Fire first; Up / Down to switch
        HudView.Float(transform.position + Vector3.up * 1.1f, "ALL ELEMENTS", new Color(1f, 0.85f, 0.3f));
    }

    // F10: the current weapon's next action (Bow: Piercing Shot -> Triple Shot -> Arrow Rain -> ...)
    public void DebugNextAction()
    {
        OwnedWeapon w = Equipped;
        SetAction(WeaponSlot, (w.action + 1) % w.Def.actions.Length);
        HudView.Float(transform.position + Vector3.up * 1.1f, "ACTION: " + w.Def.actions[w.action].name, new Color(1f, 0.85f, 0.3f));
    }

    // ---------------- main loop ----------------
    void Update()
    {
        if (RoomDirector.State != GState.Playing || rb == null)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        float dt = Time.deltaTime;

        // ----- timers -----
        cd -= dt * (SurgeLeft > 0f ? SurgeRate : 1f) / Mathf.Max(0.25f, 1f + intervalBonus);     // intervalBonus: longer attack interval
        if (invuln > 0f) invuln -= dt;
        if (flash > 0f) flash -= dt;
        if (hpDrain > 0f && hp > 1f) hp = Mathf.Max(1f, hp - hpDrain * dt);     // Demonic Equipment (can't kill you by itself)
        SinceDash += dt;
        if (SurgeLeft > 0f) SurgeLeft -= dt;
        UpdateRageAura(dt);
        UpdateSpin(dt);
        if (SurgeCooldown > 0f) SurgeCooldown -= dt;
        if (BlinkCooldown > 0f) BlinkCooldown -= dt;
        if (RollCooldown > 0f) RollCooldown -= dt;
        if (GuardCooldown > 0f) GuardCooldown -= dt;
        drainingThisFrame = false;
        if (WailCooldown > 0f) WailCooldown -= dt;

        if (DashCharges < 2)
        {
            dashRefill -= dt;
            if (dashRefill <= 0f) { DashCharges++; dashRefill = 2.5f; }
        }

        // ----- equipment: left/right = weapon, up/down = element -----
        int nw = Weapons.Count;
        if (NextWeapon.WasPressedThisFrame()) WeaponSlot = (WeaponSlot + 1) % nw;
        if (PrevWeapon.WasPressedThisFrame()) WeaponSlot = (WeaponSlot + nw - 1) % nw;

        OwnedWeapon eq = Equipped;
        int ns = eq.SlotCount;
        if (NextElement.WasPressedThisFrame()) eq.elementSlot = (eq.elementSlot + 1) % ns;
        if (PrevElement.WasPressedThisFrame()) eq.elementSlot = (eq.elementSlot + ns - 1) % ns;

        // ----- movement -----
        Vector2 move = Move.ReadValue<Vector2>();
        if (move.sqrMagnitude > 1f) move.Normalize();

        // the frame a reward screen closes, its confirm key (Space) must not also fire the ability (feedback #1)
        if (Ability.WasPressedThisFrame() && Time.frameCount > RoomDirector.ResumeFrame) UseAbility(move);
        if (Special.WasPressedThisFrame()) UseSpecial();
        if (UseItem.WasPressedThisFrame() && Item != null && ItemCount > 0)
        {
            Item.Use(this);
            if (--ItemCount <= 0) Item = null;
        }

        if (dashT > 0f)
        {
            dashT -= dt;
            rb.linearVelocity = dashDir * 14f;
        }
        else if (rollT > 0f)
        {
            rollT -= dt;
            rb.linearVelocity = rollDir * RollSpeed;
            float spin = (1f - Mathf.Clamp01(rollT / RollTime)) * 360f * (rollDir.x >= 0f ? -1f : 1f);
            bodySr.transform.localRotation = Quaternion.Euler(0f, 0f, rollT > 0f ? spin : 0f);
            afterT -= dt;
            if (afterT <= 0f)
            {
                afterT = 0.04f;
                Afterimage.Spawn(bodySr, new Color(heroColor.r, heroColor.g, heroColor.b, 0.55f), 0.22f);
            }
        }
        else
        {
            rb.linearVelocity = move * moveSpeed * Mathf.Max(0.25f, 1f + speedBonus);     // speedBonus: every speed % added up
        }

        // ----- auto aim: nearest enemy, otherwise the way we're walking -----
        Target = FindTarget();
        Vector2 pos = transform.position;
        if (Target != null)
        {
            Vector2 to = (Vector2)Target.transform.position - pos;
            if (to.sqrMagnitude > 0.0001f) Face = to.normalized;
        }
        else if (move.sqrMagnitude > 0.01f)
        {
            Face = move.normalized;
        }
        aimPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(Face.y, Face.x) * Mathf.Rad2Deg);
        UpdateHeldWeapon();
        AnimateHeld();

        // ----- auto attack -----
        FunctionDef f = eq.Resolve();
        if (f.kind != FnKind.Barrage) ClearBarrage();     // switched away: the gathered orbs fade
        if (f.kind != FnKind.Beam && f.kind != FnKind.Drain) HideBeam();
        if (f.kind != FnKind.Homerun && ball != null) { Destroy(ball.gameObject); ball = null; }   // switched away: the ball is gone

        if (f.kind == FnKind.Revolver) UpdateDrum(f);
        else if (drum != null) drum.Show(false);

        if (f.kind == FnKind.Barrage) UpdateBarrage(f);
        else if (f.kind == FnKind.Beam) UpdateBeam(f, dt);
        else if (f.kind == FnKind.Drain) UpdateDrain(f, dt);
        else if (f.kind == FnKind.Soldiers) UpdateSoldiers(f);
        else if (f.kind == FnKind.Homerun) UpdateHomerun(f, dt);
        else if (cd <= 0f)
        {
            bool inRange = Target != null && Vector2.Distance(pos, Target.transform.position) <= f.EngageRange + Target.radius;
            if (inRange) Attack(f, Target);
        }
        if (eq.id == CombatData.SoulBanner) UpdateWail();     // Soul Banner passive, whatever action is on
        bool charged = f.kind == FnKind.Homerun && HomerunCharged;
        if (heldHasSprite)                                    // charged Homerun: the hammer glows gold
            heldSr.color = charged
                ? Color.Lerp(new Color(1f, 0.85f, 0.3f), Color.white, 0.25f + 0.25f * Mathf.Sin(Time.time * 10f))
                : Color.white;
        if (charged && chargeArt == null && heldSr != null)
            chargeArt = ExtraFx.Play("charge", heldSr.transform.position, Vector2.one, 0f, 22, true, heldSr.transform);
        if (chargeArt != null)
        {
            chargeArt.enabled = charged;
            float ps = Mathf.Max(0.01f, heldSr.transform.lossyScale.x);
            chargeArt.transform.localPosition = new Vector3(0f, 0.75f, 0f);                // the hammer head (the picture stands up)
            chargeArt.transform.localScale = Vector3.one * (1.1f / ps);                       // ~1.1 units across in the world
        }
        if (f.kind == FnKind.Deflect && GuardCooldown <= 0f)
        {
            BoltProjectile shot = IncomingShot(f.reach + 0.4f);   // same distance DeflectShots catches
            if (shot != null) Guard(f, shot);
        }

        // shield fades while not draining
        if (!drainingThisFrame && Shield > 0f)
        {
            Shield = Mathf.Max(0f, Shield - ShieldDecay * dt);
            if (Shield <= 0f) shieldBurns = false;
        }

        UpdateBubble(dt);
        UpdateVoidMark();
        UpdateSoulWisps(eq.id == CombatData.SoulBanner);

        // ----- color feedback -----
        bodySr.color = flash > 0f ? Color.white : (invuln > 0f ? Color.Lerp(bodyTint, Color.red, 0.5f) : bodyTint);
    }

    FoeController FindTarget()
    {
        FoeController best = null;
        float bestD = float.MaxValue;
        Vector2 pos = transform.position;
        foreach (FoeController foe in FoeController.All)
        {
            if (foe == null || foe.IsDead) continue;
            float d = ((Vector2)foe.transform.position - pos).sqrMagnitude;
            if (d < bestD) { bestD = d; best = foe; }
        }
        return best;
    }

    // ---------------- abilities ----------------
    void UseAbility(Vector2 move)
    {
        if (ability == HeroAbility.Dash)
        {
            if (DashCharges <= 0 || dashT > 0f) return;
            if (DashCharges == 2) dashRefill = 2.5f;
            DashCharges--;
            dashDir = move.sqrMagnitude > 0.01f ? move.normalized : Face;
            dashT = 0.14f;
            invuln = Mathf.Max(invuln, 0.22f);
            SinceDash = 0f;
            GameSfx.Play(SoundCue.Dodge);
            if (!PixelFx.Play(Fx.Dust, transform.position, 1.1f, new Color(1f, 1f, 1f, 0.8f), 14f, 9))
                FadeSprite.Spawn(transform.position, new Vector2(1f, 1f), new Color(heroColor.r, heroColor.g, heroColor.b, 0.5f), 0.25f, true);
        }
        else if (ability == HeroAbility.Blink)
        {
            // teleport a short way (through enemies). Walls, pillars and locked doors stop it; an open door's
            // blocker is switched off, so the hero can blink through an open doorway into the corridor.
            if (BlinkCooldown > 0f) return;
            Vector2 from = transform.position;
            Vector2 d = move.sqrMagnitude > 0.01f ? move.normalized : Face;
            float go = BlinkTravel(from, d);
            Vector2 to = from + d * go;
            if (go < 0.3f || InsideWall(to, HeroRadius - 0.1f)) return;     // blocked, or nowhere safe to land: no blink, no cooldown
            rb.position = to;
            transform.position = to;
            invuln = Mathf.Max(invuln, 0.25f);
            BlinkCooldown = BlinkCd;
            GameSfx.Play(SoundCue.Blink);
            if (Equipped.Resolve().attrs.Contains(Attr.Void)) BlackHole.Spawn(from, 2f, 1.2f, 3.5f);   // Black Hole: catches whoever chased you
            Color bc = new Color(heroColor.r, heroColor.g, heroColor.b, 0.6f);
            Color bpx = new Color(heroColor.r, heroColor.g, heroColor.b, 0.95f);
            if (ExtraFx.Play("blinkout", from, Vector2.one * 0.5f, 0f, 18, false) != null)
                ExtraFx.Play("blinkin", to, Vector2.one * 0.55f, 0f, 18, false);
            else if (PixelFx.Play(Fx.MagicBurst, from, 1.5f, bpx, 18f, 18) == null)
            {
                FadeSprite.Spawn(from, new Vector2(1.1f, 1.1f), bc, 0.3f, true);
                FadeSprite.Spawn(to, new Vector2(1.4f, 1.4f), bc, 0.3f, true);
            }
            else
            {
                PixelFx.Play(Fx.MagicBurst, to, 1.9f, bpx, 18f, 18);
                PixelFx.Frost(to, 4, 1f);        // sparkles where you land
            }
        }
        else if (ability == HeroAbility.Roll)
        {
            if (RollCooldown > 0f || rollT > 0f) return;
            RollCooldown = RollCd;
            if (VoidMark && Equipped.id == CombatData.Dagger)
            {
                GameSfx.Play(SoundCue.Blink);
                VoidWarp();
                return;
            }
            rollDir = move.sqrMagnitude > 0.01f ? move.normalized : -Face;     // standing still: roll away from the target
            rollT = RollTime;
            GameSfx.Play(SoundCue.Dodge);
            afterT = 0f;
            invuln = Mathf.Max(invuln, RollTime + 0.08f);
            if (!PixelFx.Play(Fx.Dust, transform.position, 1f, new Color(1f, 1f, 1f, 0.8f), 14f, 9))
                FadeSprite.Spawn(transform.position, new Vector2(0.9f, 0.9f), new Color(heroColor.r, heroColor.g, heroColor.b, 0.4f), 0.2f, true);
        }
        else RapidFire();
    }

    // ================= Vanguard weapon x element specials (pieces in KnightFx.cs) =================
    readonly List<FoeController> arcHits = new List<FoeController>(), thrustHits = new List<FoeController>();
    readonly List<int> arcKills = new List<int>();          // per kill: -1 = it was poisoned
    readonly List<Vector2> arcKillPos = new List<Vector2>();
    int axeShockN;
    float pillarReady;

    // damage multiplier for one arc hit before it lands (axe + ice: chilled / frozen enemies take +50%)
    float ArcHitMul(FunctionDef f, FoeController foe)
    {
        Attr e;
        if (Equipped.Def.name == "Axe" && f.arc < 360f && KnightFx.Element(f.attrs, out e) && e == Attr.Frozen && foe.Chilled)
        {
            ExtraFx.Play("shatter", foe.transform.position, Vector2.one * 0.5f, 0f, 19, false);
            return 1.5f;
        }
        if (Equipped.Def.name == "Dagger") return EmberFx.SwingHitMul(f, foe);        // ice Dagger Swing: crit on frozen / chilled
        return 1f;
    }

    // after a swing (sword Swing / axe Swing)
    void ArcElement(FunctionDef f)
    {
        Attr e;
        if (f.arc >= 360f || !KnightFx.Element(f.attrs, out e)) return;
        Vector2 pos = transform.position;
        string w = Equipped.Def.name;
        if (w == "Sword")
        {
            switch (e)
            {
                case Attr.Fire:     // the usual (fire-tinted) slash, with tongues of flame bursting up along its sweep and embers flying off
                    KnightFx.FlameArc(pos, Angle(Face), f.arc, f.reach, -swingDir);
                    foreach (FoeController h in arcHits) h.Ignite(0.8f);
                    break;
                case Attr.Frozen:   // a wide arc of ice spikes bursts up along and beyond the blade's sweep
                    KnightFx.IceSpikeArc(pos, Angle(Face), f.arc + 50f, f.reach, f.damage * 0.6f, -swingDir);
                    break;
                case Attr.Shock:    // a bolt from the sky on the first enemy cut, jumping to two more
                    if (arcHits.Count > 0) KnightFx.Strike(arcHits[0].transform.position, f.damage * 0.6f, 2);
                    break;
                case Attr.Poison:   // the swept fan is left full of toxic fog
                    ToxicCloud.Spawn(pos + Face * f.reach * 0.55f, f.reach * 0.6f, 2f, 5f);
                    break;
                case Attr.Void:     // a black hole torn open past the blade's reach: it pulls and hurts, and holds them away from you
                    {
                        BlackHole bh = BlackHole.Spawn(pos + Face * (f.reach + 1.1f), 1.2f, 1.6f, 2.5f);
                        if (bh != null) bh.dps = 8f;
                        break;
                    }
            }
        }
        else if (w == "Axe")
        {
            switch (e)
            {
                case Attr.Fire:     // the sword's flaming swing (two-tone slash + flames along the arc), and what it kills explodes
                    KnightFx.FlameArc(pos, Angle(Face), f.arc, f.reach, -swingDir);
                    foreach (FoeController h in arcHits) h.Ignite(0.8f);
                    foreach (Vector2 kp in arcKillPos) KnightFx.Explode(kp, 1.3f, 14f);
                    break;
                case Attr.Shock:    // every 4th swing that connects calls lightning on the first enemy hit
                    if (arcHits.Count > 0 && ++axeShockN >= 4)
                    {
                        axeShockN = 0;
                        KnightFx.Strike(arcHits[0].transform.position, f.damage * 0.8f, 2, 0.5f);
                    }
                    break;
                case Attr.Poison:   // a poisoned enemy cut down bursts into fog and passes the poison on
                    for (int i = 0; i < arcKills.Count; i++)
                    {
                        if (arcKills[i] != -1) continue;
                        ToxicCloud.Spawn(arcKillPos[i], 1.3f, 2.5f, 4f);
                        foreach (FoeController n in KnightFx.Near(arcKillPos[i], 1.6f)) n.Poison(3f);
                    }
                    break;
                case Attr.Void:     // gravity cut: whoever is hit is yanked in front of you and held a moment
                    foreach (FoeController h in arcHits)
                    {
                        if (h == null || h.IsDead) continue;
                        Vector2 hp = h.transform.position;
                        Vector2 spot = pos + (hp - pos).normalized * 1f;
                        h.Pull(spot, Vector2.Distance(hp, spot));
                        h.Root(0.5f);
                        ExtraFx.Play("tendrils", spot, Vector2.one * 0.55f, 0f, 12, false);
                    }
                    break;
            }
        }
    }

    // after a sword Thrust
    void ThrustElement(FunctionDef f)
    {
        Attr e;
        if (Equipped.Def.name != "Sword" || !KnightFx.Element(f.attrs, out e)) return;
        Vector2 pos = transform.position, tip = pos + Face * f.reach;
        switch (e)
        {
            case Attr.Fire:     // a pillar of fire bursts up at the point of the blade (at most one every 0.9s)
                if (Time.time < pillarReady) break;
                pillarReady = Time.time + 0.9f;
                ExtraFx.Play("flamepillar", tip, Vector2.one * 1.05f, 0f, 21, false);
                foreach (FoeController h in KnightFx.Near(tip, 1.1f)) { h.TickDamage(f.damage * 0.9f, Attr.Fire, CombatData.AttrColor(Attr.Fire)); h.Ignite(1.2f); }
                break;
            case Attr.Frozen:   // each stab leaves one ice shard on the enemy; the 3rd freezes it solid in a block (next hit shatters it, x3)
                foreach (FoeController h in thrustHits)
                {
                    if (h == null || h.IsDead) continue;
                    int n = h.AddSwordIce();
                    if (n > 0) PixelFx.Frost(h.transform.position, 2, h.radius);
                    if (n >= 3) h.IceBlock();
                }
                break;
            case Attr.Shock:    // a white streak shoots out and closes up; once it's gone, lightning cracks down the same line
                {
                    Vector2 a = pos + Face * 0.3f, far = pos + Face * f.reach * 1.7f, dir = Face;
                    float dmg = f.damage, width = f.width;
                    KnightFx.Streak(a, far);
                    KnightFx.After(KnightFx.StreakLife + 0.02f, () =>
                    {
                        if (!BeamFx.Flash(a, far, ElementProcs.ShockColor, BeamStyle.Bolt, 0.2f, 1f))
                            Zap.Spawn(a, far, ElementProcs.ShockColor);
                        float len = Vector2.Distance(a, far);
                        foreach (FoeController o in KnightFx.Near((a + far) * 0.5f, len * 0.5f + 1f))
                        {
                            Vector2 rel = (Vector2)o.transform.position - a;
                            float along = Vector2.Dot(rel, dir), side = Mathf.Abs(dir.x * rel.y - dir.y * rel.x);
                            if (along < -o.radius || along > len + o.radius || side > width + o.radius) continue;
                            o.TickDamage(dmg * 0.7f, Attr.Shock, ElementProcs.ShockColor);
                            if (!o.IsDead) KnightFx.Chain(o.transform.position, o, dmg * 0.35f, 1, 2.2f);
                        }
                    });
                    break;
                }
            case Attr.Poison:   // 5 venom stacks on one enemy burst
                foreach (FoeController h in thrustHits)
                {
                    if (h == null || h.IsDead || ++h.venom < 5) continue;
                    h.venom = 0;
                    Vector2 hp = h.transform.position;
                    HudView.Float(hp + Vector2.up * (h.radius + 0.8f), "TOXIC BURST!", CombatData.AttrColor(Attr.Poison));
                    for (int i = 0; i < 12; i++)
                        PixelFx.Dot(hp, Random.insideUnitCircle.normalized * Random.Range(1.5f, 3f), 0f, 0.4f, new Color(0.75f, 1f, 0.45f), new Color(0.3f, 0.7f, 0.1f, 0f), 0.16f, 0.05f);
                    foreach (FoeController n in KnightFx.Near(hp, 1.3f)) n.TickDamage(26f, Attr.Poison, CombatData.AttrColor(Attr.Poison));
                }
                break;
            case Attr.Void:     // a black line that closes in on its middle, dragging everyone along it into one spot
                KnightFx.VoidLine(pos + Face * 0.3f, pos + Face * f.reach * 1.5f, f.width + 0.35f, f.damage * 0.6f);
                break;
        }
    }

    // a Sword Wave carrying an element
    void WaveElement(FunctionDef f, BoltProjectile shot)
    {
        Attr e;
        if (shot == null || !KnightFx.Element(f.attrs, out e)) return;
        shot.noProcs = true;                                 // the wave's own element effects replace the generic ones
        if (e == Attr.Fire || e == Attr.Frozen || e == Attr.Void)
        {
            // a wall of fire / a run of ice spikes / a void rift left along the wave's path
            GroundPatch.Kind k = e == Attr.Fire ? GroundPatch.Kind.Fire : e == Attr.Frozen ? GroundPatch.Kind.Frost : GroundPatch.Kind.Rift;
            float dps = e == Attr.Fire ? 8f : 6f, life = e == Attr.Frozen ? 3f : 2f;
            float gap = e == Attr.Void ? KnightFx.PatchGap : KnightFx.TightGap;
            Vector2 last = shot.transform.position;
            bool art = e != Attr.Void;
            RiftLine rift = e == Attr.Void ? RiftLine.Begin(last, Face, f.range, life) : null;    // the void draws one long tear
            GroundPatch.Spawn(last, k, life, dps, art);
            shot.onFly = (b, dt) =>
            {
                Vector2 p = b.transform.position;
                while (Vector2.Distance(p, last) >= gap)
                {
                    last = Vector2.MoveTowards(last, p, gap);
                    GroundPatch.Spawn(last, k, life, dps, art);
                }
                if (rift != null) rift.Reach(p);
            };
            if (rift != null) shot.onEnd = b => rift.Stop(b.transform.position);
        }
        else if (e == Attr.Shock)
        {
            // every enemy it passes arcs to a neighbour; every 2nd enemy it goes through, a clap of thunder there
            float dmg = f.damage;
            int n = 0;
            shot.onHitFoe = (b, foe) =>
            {
                KnightFx.Chain(foe.transform.position, foe, dmg * 0.5f, 1, 2.5f);
                if (++n % 2 != 0) return;
                Vector2 p = foe.transform.position;
                ExtraFx.Play("thunderclap", p, Vector2.one * 2.4f, 0f, 9, false);
                foreach (FoeController o in KnightFx.Near(p, 1.3f)) o.TickDamage(dmg * 0.6f, Attr.Shock, ElementProcs.ShockColor);
            };
        }
        else if (e == Attr.Poison)
        {
            // a toxic cloud bursts out where it hits an enemy (not twice in the same spot)
            Vector2 lastCloud = new Vector2(1e6f, 1e6f);
            shot.onHitFoe = (b, foe) =>
            {
                Vector2 p = foe.transform.position;
                if (Vector2.Distance(p, lastCloud) < 1.5f) return;
                lastCloud = p;
                ToxicCloud.Spawn(p, 1.5f, 3f, 5f);
            };
        }
    }

    // an Axe Throw carrying an element
    void ThrowElement(FunctionDef f, BoltProjectile axe)
    {
        Attr e;
        if (axe == null || !KnightFx.Element(f.attrs, out e)) return;
        switch (e)
        {
            case Attr.Fire:     // doesn't come back: where it stops, a ring of fire burns for a while
                axe.onTurn = b =>
                {
                    AreaStrike.SpawnFire(b.transform.position, 1.4f, 3f, 0.4f, 5f, new List<Attr> { Attr.Fire });
                    heldHideT = 0f;
                    b.End();
                };
                break;
            case Attr.Frozen:   // hit by the axe going out AND coming back: frozen, then brittle (+50% next hit)
                {
                    HashSet<FoeController> outHit = new HashSet<FoeController>();
                    axe.onHitFoe = (b, foe) =>
                    {
                        if (!b.Returning) { outHit.Add(foe); return; }
                        if (!outHit.Contains(foe)) return;
                        foe.Stun(1f, true);
                        foe.Brittle(3f);
                        PixelFx.Frost(foe.transform.position, 6, foe.radius * 2f);
                    };
                    break;
                }
            case Attr.Shock:    // a storm cloud is left where it turns
                axe.onTurn = b => StormCloud.Spawn(b.transform.position, 3.5f, 7f);
                break;
            case Attr.Poison:   // a trail of poison along the flight
                {
                    Vector2 last = axe.transform.position;
                    axe.onFly = (b, dt) =>
                    {
                        Vector2 p = b.transform.position;
                        if (Vector2.Distance(p, last) < 0.7f) return;
                        last = p;
                        PoisonPool.Spawn(p, 0.5f, 2.5f);
                    };
                    break;
                }
            case Attr.Void:     // on the way back it drags enemies along with it
                axe.onFly = (b, dt) =>
                {
                    if (!b.Returning) return;
                    Vector2 p = b.transform.position;
                    foreach (FoeController n in KnightFx.Near(p, 0.9f)) n.Pull(p, 9f * dt);
                };
                break;
        }
    }

    // ---- Axe Spin: now a 1.5s whirl that hits around you every 0.3s; the element decides what happens ----
    FunctionDef spinF; Color spinCol;
    float spinT, spinTickT, spinFxT, spinExtraT;
    const float SpinTime = 1.5f, SpinTick = 0.3f, SpinShare = 0.45f;

    void StartSpin(FunctionDef f, Color col)
    {
        spinF = f; spinCol = col;
        spinT = SpinTime; spinTickT = 0f; spinFxT = 0f; spinExtraT = 0f;
        cd += SpinTime;                                     // the cooldown starts when the whirl ends
    }

    void UpdateSpin(float dt)
    {
        if (spinT <= 0f || spinF == null) return;
        FunctionDef f = spinF;
        Vector2 pos = transform.position;
        Attr e; bool el = KnightFx.Element(f.attrs, out e);
        spinT -= dt;

        if ((spinFxT -= dt) <= 0f)
        {
            spinFxT = 0.22f;
            SwingFx.Spawn(transform, Random.value * 360f, 360f, f.reach, new Color(spinCol.r, spinCol.g, spinCol.b, 0.55f), 1, f.attrs);
            StartWeaponAnim(1, 0.22f, 360f, 1, f.reach);
        }
        if ((spinTickT -= dt) <= 0f)
        {
            spinTickT = SpinTick;
            foreach (FoeController foe in KnightFx.Near(pos, f.reach))
            {
                ElementProcs.Suppress = el;                  // the spin's own element effects replace the generic pool / black hole / chain
                foe.Damage(f.damage * SpinShare, f.attrs, true);
                ElementProcs.Suppress = false;
            }
        }

        if (el && (spinExtraT -= dt) <= 0f)
        {
            switch (e)
            {
                case Attr.Shock:    // a human tesla coil: arcs to random enemies around
                    {
                        spinExtraT = 0.3f;
                        List<FoeController> near = KnightFx.Near(pos, 3.5f);
                        if (near.Count > 0)
                        {
                            FoeController z = near[Random.Range(0, near.Count)];
                            Zap.Spawn(pos, z.transform.position, ElementProcs.ShockColor);
                            z.TickDamage(6f, Attr.Shock, ElementProcs.ShockColor);
                        }
                        break;
                    }
                case Attr.Poison:   // flinging green venom off the blades: each glob arcs out and splats into a little pool
                    {
                        spinExtraT = 0.2f;
                        float a = Random.value * Mathf.PI * 2f;
                        VenomSpit.Throw(pos, pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(1.4f, 2.8f), 0.5f, 2.5f);
                        break;
                    }
                case Attr.Void:     // a vortex: drags everything near onto a ring at the blades' edge (not onto you)
                    spinExtraT = 0f;
                    foreach (FoeController n in KnightFx.Near(pos, f.reach + 1.6f))
                    {
                        Vector2 off = (Vector2)n.transform.position - pos;
                        if (off.sqrMagnitude < 0.0001f) off = Face;
                        n.Pull(pos + off.normalized * f.reach * 0.8f, 3f * dt);
                    }
                    break;
                default: spinExtraT = 99f; break;
            }
        }

        if (spinT > 0f) return;
        // the whirl ends
        spinF = null;
        if (!el) return;
        FoeController aim = KnightFx.Nearest(pos, 9f);
        switch (e)
        {
            case Attr.Fire: Tornado.Spawn(pos + Face * 0.6f, false, 3.5f, 10f); break;           // a slow fire tornado set loose
            case Attr.Frozen:                                                                     // a frost nova, then ice spikes at up to 3 enemies
                KnightFx.FrostNova(pos, 2.4f, 15f);
                {
                    int n = 0;
                    foreach (FoeController t in KnightFx.Near(pos, 6f))
                    {
                        Vector2 d = ((Vector2)t.transform.position - pos).normalized;
                        KnightFx.IceSpikeLine(pos + d * 1f, pos + d * 4.5f, 10f);
                        if (++n >= 3) break;
                    }
                }
                break;
            case Attr.Void:                                                                       // ... and flings them all back out
                {
                    // the blast is drawn rising from its base: drop it so it bursts around the hero
                    ExtraFx.Play("darkboom", pos + Vector2.down * 0.9f, Vector2.one * 1.5f, 0f, 21, false);
                    float dmg = f.damage, r = f.reach + 1.2f;
                    KnightFx.After(0.26f, () =>                   // hit when the picture actually bursts
                    {
                        Vector2 c = transform.position;
                        RoomDirector.Shake(0.08f, 0.14f);
                        foreach (FoeController n in KnightFx.Near(c, r))
                        {
                            n.TickDamage(dmg, Attr.Void, ElementProcs.VoidColor);
                            n.Knockback((Vector2)n.transform.position - c, 9f);
                        }
                    });
                }
                break;
        }
    }

    // Rapid Fire: a red rage aura at the hero's feet with embers rising off him while it lasts
    SpriteRenderer rageAura, rageGlow;
    float rageEmberT;
    void UpdateRageAura(float dt)
    {
        bool on = SurgeLeft > 0f;
        if (on && rageAura == null)
        {
            rageAura = ExtraFx.Play("rage", (Vector2)transform.position + Vector2.down * 0.45f, Vector2.one * 1.8f, 0f, 9, true, transform);
            rageGlow = SpriteFactory.Make("RageGlow", SpriteFactory.Circle, new Color(1f, 0.25f, 0.1f, 0.3f), Vector2.one * 1.6f, 8, transform).GetComponent<SpriteRenderer>();
        }
        if (rageAura != null && !on)
        {
            Destroy(rageAura.gameObject); rageAura = null;
            if (rageGlow != null) { Destroy(rageGlow.gameObject); rageGlow = null; }
        }
        if (!on) return;
        if (rageGlow != null) rageGlow.color = new Color(1f, 0.25f, 0.1f, 0.22f + 0.12f * Mathf.Sin(Time.time * 12f));   // a hot pulsing glow
        if ((rageEmberT -= dt) <= 0f)
        {
            rageEmberT = 0.03f;
            PixelFx.Dot((Vector2)transform.position + new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(-0.4f, 0.2f)), new Vector2(0f, 1.2f), 0f, 0.45f,
                        new Color(1f, 0.55f, 0.2f), new Color(0.8f, 0.1f, 0.1f, 0f), 0.08f, 0.03f);
        }
    }

    // Ember E (the old Surge): 4s of much faster attacks, 12s cooldown
    void RapidFire()
    {
        if (SurgeCooldown > 0f || SurgeLeft > 0f) return;
        SurgeLeft = 4f;
        SurgeCooldown = 12f;
        GameSfx.Play(SoundCue.Power);
        HudView.Float(transform.position + Vector3.up * 0.9f, "RAPID FIRE!", new Color(1f, 0.75f, 0.2f));
    }

    // Dagger + Black Hole: warp to the safest spot within ~4 (farthest from every enemy, inside the room)
    // and leave a black hole where you were, so the enemies that were crowding you get pulled together.
    void VoidWarp()
    {
        Vector2 from = transform.position;
        Vector2 c = RoomDirector.Center;
        float hx = RoomDirector.RoomW / 2f - 0.6f, hy = RoomDirector.RoomH / 2f - 0.6f;
        Vector2 best = from;
        float bestScore = -1f;
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI / 8f;
            for (int r = 3; r <= 4; r++)
            {
                Vector2 p = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                p.x = Mathf.Clamp(p.x, c.x - hx, c.x + hx);
                p.y = Mathf.Clamp(p.y, c.y - hy, c.y + hy);
                float near = 99f;
                foreach (FoeController f in FoeController.All)
                    if (f != null && !f.IsDead) near = Mathf.Min(near, Vector2.Distance(p, f.transform.position));
                if (near > bestScore) { bestScore = near; best = p; }
            }
        }
        VoidMark = false;
        VoidHits = 0;
        rb.position = best;
        transform.position = best;
        invuln = Mathf.Max(invuln, 0.3f);
        BlackHole.Spawn(from, 2.5f, 1.5f, 4f);
        Color v = ElementProcs.VoidColor;
        if (PixelFx.Play(Fx.MagicBurst, from, 1.4f, v, 18f, 18) != null) PixelFx.Play(Fx.MagicBurst, best, 1.6f, v, 18f, 18);
        else { FadeSprite.Spawn(from, Vector2.one * 1.2f, new Color(v.r, v.g, v.b, 0.6f), 0.3f, true); FadeSprite.Spawn(best, Vector2.one * 1.4f, new Color(v.r, v.g, v.b, 0.6f), 0.3f, true); }
        HudView.Float(best + Vector2.up * 1f, "WARP!", v);
    }

    // every dagger attack with Black Hole on counts toward the next Void Mark
    void CountVoidHit(FunctionDef f)
    {
        if (Equipped.id != CombatData.Dagger || !f.attrs.Contains(Attr.Void) || VoidMark) return;
        if (++VoidHits < VoidHitsNeeded) return;
        VoidMark = true;
        HudView.Float(transform.position + Vector3.up * 1.1f, "VOID MARK - roll to warp", ElementProcs.VoidColor);
    }

    void UpdateVoidMark()
    {
        bool show = VoidMark && Equipped.id == CombatData.Dagger;
        if (show && voidMarkSr == null)
            voidMarkSr = SpriteFactory.Make("VoidMark", SpriteFactory.Circle, ElementProcs.VoidColor, Vector2.one * 0.22f, 13, transform).GetComponent<SpriteRenderer>();
        if (voidMarkSr == null) return;
        voidMarkSr.enabled = show;
        if (!show) return;
        voidMarkSr.transform.localPosition = new Vector3(0f, 0.95f + 0.06f * Mathf.Sin(Time.time * 6f), 0f);
        voidMarkSr.transform.localScale = Vector3.one * 0.22f * (1f + 0.2f * Mathf.Sin(Time.time * 12f));
    }

    // ---------------- attacks ----------------
    void Attack(FunctionDef f, FoeController target)
    {
        GameSfx.Play(AttackCue(f, Equipped.id));
        CountVoidHit(f);
        // special from an ability: Dash + a melee hit = Dash Slash
        if (ability == HeroAbility.Dash && f.IsMelee && SinceDash < 0.5f)
        {
            f = f.Clone();
            f.damage *= 1.5f;
            f.reach *= 1.25f;
            if (f.kind == FnKind.Arc) f.arc = Mathf.Max(f.arc, 150f);
            SinceDash = 99f;
            HudView.Float(transform.position + Vector3.up * 0.9f, "DASH SLASH!", new Color(1f, 0.85f, 0.3f));
            if (target != null && ExtraFx.Play("xslash", target.transform.position, Vector2.one * 1.4f, Random.Range(-20f, 20f), 22, false) != null)
                RoomDirector.Shake(0.08f, 0.14f);
        }

        cd = f.cooldown;
        // Black Hole Chant / Black Hole staff shot: hits much harder, but 3x the cooldown
        if ((f.kind == FnKind.Chant || IsStaffOrb(f)) && f.attrs.Contains(Attr.Void)) cd *= VoidCdMul;
        else if (f.kind == FnKind.Chant && f.attrs.Contains(Attr.Poison)) cd *= PoisonChantMul;   // the skull cloud: slower, hits harder
        float tcd, tdmg;
        KnightFx.Tune(Equipped.Def.name, f, out tcd, out tdmg);
        if (tcd != 1f || tdmg != 1f) { cd *= tcd; f = f.Clone(); f.damage *= tdmg; }
        Color col = AttackColor(f);

        switch (f.kind)
        {
            case FnKind.Arc:
                if (Equipped.Def.name == "Axe" && f.arc >= 360f) { StartSpin(f, col); break; }
                DoArc(f, col);
                break;
            case FnKind.Thrust: DoThrust(f, col); break;
            case FnKind.Projectile:
                if (!StaffElementShot(f, target, col))
                {
                    BoltProjectile shot = Shoot(f, Face, col);
                    if (Equipped.Def.name == "Bow") EmberFx.PiercingShot(f, shot, (Vector2)transform.position + Face * 0.6f, Face);
                    if (Equipped.Def.name == "Dagger") EmberFx.KnifeThrow(f, shot, transform);
                    if (f.look == ShotLook.Crescent && shot != null)
                    {
                        Attr we;
                        shot.WaveSkin(KnightFx.Element(f.attrs, out we) ? CombatData.AttrColor(we) : new Color(0.9f, 0.95f, 1f), f.radius / 0.45f);
                    }
                    if (f.look == ShotLook.Crescent && Equipped.Def.name == "Sword") WaveElement(f, shot);
                }
                if (f.look == ShotLook.Crescent)
                {
                    // Sword Wave: a real swing (blade + slash) sends the crescent off
                    SwingFx.Spawn(transform, Angle(Face), 110f, 1.1f, new Color(col.r, col.g, col.b, 0.75f), swingDir, f.attrs);
                    StartWeaponAnim(1, 0.16f, 110f, swingDir, 1.1f);
                    swingDir = -swingDir;
                }
                else StartWeaponAnim(3, 0.16f, 0f, 0f, 0f);
                break;
            case FnKind.Volley:
                {
                    if (Equipped.Def.name == "Bow" && EmberFx.TripleClaw(f, (Vector2)transform.position + Face * 0.6f, Face))
                    {
                        StartWeaponAnim(3, 0.16f, 0f, 0f, 0f);         // shock: a lightning claw instead of arrows
                        break;
                    }
                    List<BoltProjectile> volley = new List<BoltProjectile>();
                    for (int i = 0; i < f.count; i++)
                    {
                        float a = (i - (f.count - 1) * 0.5f) * f.spread;
                        volley.Add(Shoot(f, Quaternion.Euler(0f, 0f, a) * Face, col));
                    }
                    if (Equipped.Def.name == "Bow") EmberFx.TripleShot(f, volley, (Vector2)transform.position + Face * 0.6f, Face, target);
                    StartWeaponAnim(3, 0.16f, 0f, 0f, 0f);
                    break;
                }
            case FnKind.Boomerang:
                BoltProjectile axe = BoltProjectile.SpawnBoomerang((Vector2)transform.position + Face * 0.6f, Face, f.speed, f.damage, f.attrs,
                                              f.radius, col, f.range, transform);
                if (Equipped.Def.name == "Axe") ThrowElement(f, axe);
                StartWeaponAnim(3, 0.16f, 0f, 0f, 0f);
                heldHideT = f.cooldown * 0.85f;     // the axe is out of your hand until it comes back
                break;
            case FnKind.Rain:
                {
                    // aim a little ahead of a moving target
                    Rigidbody2D trb = target.GetComponent<Rigidbody2D>();
                    Vector2 lead = trb != null ? trb.linearVelocity * 0.3f : Vector2.zero;
                    Vector2 at = (Vector2)target.transform.position + lead;
                    if (Equipped.Def.name == "Bow" && EmberFx.ArrowRain(f, at, col)) break;     // element version (DESIGN.md §7)
                    AreaStrike.Spawn(at, f.aoe, f.duration, f.tick, f.damage, f.attrs, col);
                    break;
                }
            case FnKind.Chant:
                {
                    // circle where the target will be when it bursts
                    Rigidbody2D trb = target.GetComponent<Rigidbody2D>();
                    Vector2 lead = trb != null ? trb.linearVelocity * f.delay * 0.6f : Vector2.zero;
                    float chantDmg = f.damage * (f.attrs.Contains(Attr.Poison) && !f.attrs.Contains(Attr.Void) ? PoisonChantMul : 1f);
                    Blast.Spawn((Vector2)target.transform.position + lead, f.aoe, f.delay, chantDmg, f.attrs, col);
                    StartWeaponAnim(3, 0.2f, 0f, 0f, 0f);
                    break;
                }
            case FnKind.Deflect:
                // a normal swing at an enemy also blocks (or, when charged, reflects) shots in front of it
                DoArc(f, DeflectCharged ? new Color(1f, 0.85f, 0.3f) : col);
                DeflectShots(f, col);
                break;
            case FnKind.Shockwave:
                // a ring spreads out from the hero; StartWeaponAnim = the hammer comes down
                ShockRing ring = ShockRing.Spawn(transform.position, f.reach, 0.25f, f.damage, f.attrs, f.stun, 0f, col, true);
                // Black Hole / Poison: one big hole / pool around the hero instead of one on every enemy hit
                if (ring != null && (f.attrs.Contains(Attr.Void) || f.attrs.Contains(Attr.Poison)))
                {
                    ring.centerProcs = true;
                    if (f.attrs.Contains(Attr.Void)) BlackHole.Spawn(transform.position, f.reach, 1.2f, 3.5f);
                    if (f.attrs.Contains(Attr.Poison)) PoisonPool.Spawn(transform.position, f.reach * 0.75f, 3f);
                }
                // Shock: a ring of thunder (pixfang thunderclap, redrawn round); otherwise the ground slam
                if (f.attrs.Contains(Attr.Shock) && ExtraFx.Play("thunderclap", transform.position, Vector2.one * f.reach * 2f, 0f, 9, false) != null)
                    RoomDirector.Shake(0.09f, 0.16f);
                else
                {
                    ExtraFx.Play("slam", transform.position, Vector2.one * f.reach * 2f / 1.46f * 0.8f, 0f, 9, false);
                    RoomDirector.Shake(0.05f, 0.1f);
                }
                StartWeaponAnim(2, 0.2f, 0f, 0f, 0.3f);
                break;
            case FnKind.RockSpike:
                {
                    // the crack runs from the hero to just in front of the enemy, where the pillar bursts up
                    Vector2 from = transform.position;
                    Vector2 tp = target.transform.position;
                    Vector2 dir = (tp - from).sqrMagnitude > 0.0001f ? (tp - from).normalized : Face;
                    float dist = Vector2.Distance(from, tp);
                    float stop = Mathf.Max(1.2f, dist - target.radius - 0.55f);
                    Fissure.Spawn(from + dir * 0.4f, from + dir * stop, f.crack, f.damage, f.stun, f.aoe, f.duration, f.attrs);
                    StartWeaponAnim(2, 0.2f, 0f, 0f, 0.3f);
                    break;
                }
            case FnKind.Revolver:
                {
                    // 6 quick shots; the last one crits, then the reload is the cooldown (so Surge speeds it up too)
                    bool last = Ammo <= 1;
                    FunctionDef shot = f;
                    if (last) { shot = f.Clone(); shot.damage *= 2f; }
                    Vector2 muzzle = (Vector2)transform.position + Face * 0.6f;
                    if (!(last && EmberFx.Railgun(shot, muzzle, Face)))      // shock: the 6th shot is a railgun line instead of a bullet
                        EmberFx.RevolverShot(shot, Shoot(shot, Face, last ? new Color(1f, 0.85f, 0.3f) : col), last);
                    StartWeaponAnim(3, 0.1f, 0f, 0f, 0f);
                    Ammo--;
                    drumMask &= ~(1 << (drumSteps % 6));     // the chamber at the top is now empty; the drum turns
                    drumSteps++;
                    if (Ammo <= 0)
                    {
                        reloading = true;
                        reloadLoaded = 0;
                        reloadDur = f.duration;
                        cd = f.duration;
                        HudView.Float(transform.position + Vector3.up * 0.9f, "RELOAD", new Color(0.8f, 0.8f, 0.85f));
                    }
                    break;
                }
            case FnKind.Bomb:
                {
                    Rigidbody2D trb = target.GetComponent<Rigidbody2D>();
                    Vector2 lead = trb != null ? trb.linearVelocity * (f.flight + f.delay) * 0.6f : Vector2.zero;
                    Vector2 at = (Vector2)target.transform.position + lead;
                    if (Equipped.Def.name == "Firearms" && EmberFx.FootMine(f, transform.position))   // fire: a landmine under your feet, not thrown
                    {
                        StartWeaponAnim(3, 0.16f, 0f, 0f, 0f);
                        break;
                    }
                    BombThrow bt = BombThrow.Spawn((Vector2)transform.position + Face * 0.4f, at, f.flight, f.delay, f.damage, f.aoe, f.attrs, col);
                    EmberFx.Grenade(f, bt, col);                     // landmine / freeze / shock / gas / singularity
                    StartWeaponAnim(3, 0.16f, 0f, 0f, 0f);
                    break;
                }
            case FnKind.Bomber:
                {
                    // shadow glides over the line; each explosion's circle shows, then they go off one after another
                    // the row of blasts is centered on the enemy (but never closer than 1.5 to the hero)
                    Vector2 from = transform.position;
                    Vector2 dir = Face;
                    float dist = target != null ? Vector2.Distance(from, target.transform.position) : f.range * 0.6f;
                    float first = Mathf.Max(1.5f, dist - f.spread * (f.count - 1) * 0.5f);
                    Vector2 start = from + dir * (first - f.spread);
                    Vector2 end = from + dir * (first + f.spread * f.count);
                    if (!EmberFx.OwnPlane(f)) BomberShadow.Spawn(start, end, f.delay + f.tick * f.count);
                    Vector2 rowA = from + dir * first, rowB = from + dir * (first + f.spread * (f.count - 1));
                    if (EmberFx.Bomber(f, rowA, rowB, start, end, col)) { StartWeaponAnim(3, 0.25f, 0f, 0f, 0f); break; }   // storm / seeds / airship
                    for (int i = 0; i < f.count; i++)
                        Blast.Spawn(from + dir * (first + f.spread * i), f.aoe, f.delay + f.tick * i, f.damage, f.attrs, col).noPlace = true;
                    StartWeaponAnim(3, 0.25f, 0f, 0f, 0f);         // raises the radio
                    break;
                }
            case FnKind.Curse:
                {
                    // prefer an enemy in range that isn't cursed yet; souls make it last longer (+1s each, max 3)
                    FoeController pick = target;
                    float best = float.MaxValue;
                    foreach (FoeController foe in FoeController.All)
                    {
                        if (foe == null || foe.IsDead || foe.IsCursed) continue;
                        float d = Vector2.Distance(transform.position, foe.transform.position);
                        if (d <= f.range + foe.radius && d < best) { best = d; pick = foe; }
                    }
                    pick.Damage(f.damage, f.attrs);
                    pick.Curse(f.duration + SoulCurseTime * Souls, f.attrs.Contains(Attr.Fire), f.attrs.Contains(Attr.Frozen), f.dot);
                    Vector2 from = transform.position;
                    Vector2 to = (Vector2)pick.transform.position - from;
                    Color cc = col; cc.a = 0.7f;
                    if (!BeamFx.Flash(from, pick.transform.position, col, BeamFx.StyleOf(f.attrs, true), 0.35f, 0.4f))
                        FadeSprite.Spawn(from + to / 2f, new Vector2(to.magnitude, 0.1f), cc, 0.25f, false, Angle(to));
                    StartWeaponAnim(3, 0.2f, 0f, 0f, 0f);
                    break;
                }
            case FnKind.Link:
                {
                    // no projectile: a chain snaps from the hero to the target, then links its neighbours
                    FoeController.LinkAround(target, f.links, f.duration, f.dot, f.damage, f.attrs);
                    Vector2 from = transform.position;
                    Vector2 to = (Vector2)target.transform.position - from;
                    Color cc = col; cc.a = 0.9f;
                    if (!BeamFx.Flash(from, target.transform.position, col, BeamFx.StyleOf(f.attrs, false), 0.4f, 0.6f))
                        FadeSprite.Spawn(from + to / 2f, new Vector2(to.magnitude, 0.18f), cc, 0.3f, false, Angle(to));
                    StartWeaponAnim(3, 0.2f, 0f, 0f, 0f);
                    break;
                }
        }
    }

    static SoundCue AttackCue(FunctionDef f, int weaponId)
    {
        switch (weaponId)
        {
            case CombatData.Bow: return SoundCue.Arrow;
            case CombatData.Sword: return SoundCue.SwordSwing;
            case CombatData.Axe: return SoundCue.AxeSwing;
            case CombatData.Staff: return f.IsMelee ? SoundCue.Swing : SoundCue.StaffCast;
            case CombatData.Tome: return SoundCue.TomeCast;
        }

        if (f.kind == FnKind.Revolver) return SoundCue.Gunshot;
        if (f.kind == FnKind.Shockwave) return SoundCue.Crash;
        if (f.IsMelee || f.kind == FnKind.Bomb || f.look == ShotLook.Knife)
            return SoundCue.Swing;
        return SoundCue.Magic;
    }

    static Color AttackColor(FunctionDef f)
    {
        if (f.attrs.Count > 0) return CombatData.AttrColor(f.attrs[f.attrs.Count - 1]);
        if (f.kind == FnKind.Drain || f.kind == FnKind.Soldiers) return CombatData.SoulColor;
        return f.arcane ? CombatData.Arcane : Color.white;
    }

    static float Angle(Vector2 v) { return Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg; }

    // fan (or full circle when arc >= 360)
    void DoArc(FunctionDef f, Color col)
    {
        Vector2 pos = transform.position;
        int blunts = 0;
        arcHits.Clear(); arcKills.Clear(); arcKillPos.Clear();
        foreach (FoeController foe in new List<FoeController>(FoeController.All))
        {
            if (foe == null || foe.IsDead) continue;
            Vector2 to = (Vector2)foe.transform.position - pos;
            if (to.magnitude > f.reach + foe.radius) continue;
            if (f.arc < 360f && Vector2.Angle(Face, to) > f.arc * 0.5f) continue;
            float hitMul = ArcHitMul(f, foe);
            bool wasPoisoned = foe.Poisoned;
            Attr swe;
            ElementProcs.Suppress = (Equipped.Def.name == "Sword" || Equipped.Def.name == "Axe") && f.arc < 360f && KnightFx.Element(f.attrs, out swe);
            bool placeWas = ElementProcs.NoPlace;
            ElementProcs.NoPlace = placeWas || Equipped.Def.name == "Dagger";      // Ember: no generic poison pool / black hole
            foe.Damage(f.damage * hitMul, f.attrs, true);
            ElementProcs.NoPlace = placeWas;
            ElementProcs.Suppress = false;
            if (f.knockback > 0f) foe.Knockback(to, f.knockback);
            arcHits.Add(foe);
            if (foe.IsDead) arcKills.Add(wasPoisoned ? -1 : 1);
            if (foe.IsDead) arcKillPos.Add(foe.transform.position);
            if (Equipped.Def.name == "Hammer" && blunts++ < 3) ExtraFx.Play("blunt", foe.transform.position, Vector2.one * 0.8f, 0f, 19, false);
        }

        // blade sweep from one side of the fan to the other; consecutive swings alternate direction
        col.a = f.arc >= 360f ? 0.55f : 0.75f;
        int sd = f.arc >= 360f ? 1 : swingDir;
        SwingFx.Spawn(transform, Angle(Face), f.arc, f.reach, col, sd, f.attrs, Equipped.Def.name == "Sword" || Equipped.Def.name == "Axe" || Equipped.Def.name == "Dagger");
        StartWeaponAnim(1, f.arc >= 360f ? 0.22f : 0.16f, f.arc, sd, f.reach);
        swingDir = -swingDir;
        ArcElement(f);
        if (Equipped.Def.name == "Dagger") EmberFx.DaggerSwing(f, arcHits, pos, Face, sd);
    }

    // straight line that pierces every enemy in it
    void DoThrust(FunctionDef f, Color col)
    {
        Vector2 pos = transform.position;
        thrustHits.Clear();
        Attr se;
        bool swordSpecial = Equipped.Def.name == "Sword" && KnightFx.Element(f.attrs, out se);
        foreach (FoeController foe in new List<FoeController>(FoeController.All))
        {
            if (foe == null || foe.IsDead) continue;
            Vector2 rel = (Vector2)foe.transform.position - pos;
            float along = Vector2.Dot(rel, Face);
            float side = Mathf.Abs(Face.x * rel.y - Face.y * rel.x);
            if (along < -foe.radius || along > f.reach + foe.radius) continue;
            if (side > f.width + foe.radius) continue;
            ElementProcs.Suppress = swordSpecial;
            bool placeWas = ElementProcs.NoPlace;
            ElementProcs.NoPlace = placeWas || Equipped.Def.name == "Dagger";      // Ember: no generic poison pool / black hole
            float stabMul = Equipped.Def.name == "Dagger" ? EmberFx.StabHitMul(f, foe) : 1f;   // fire Stab: x1.5 on a burning enemy
            foe.Damage(f.damage * stabMul, f.attrs, true);
            ElementProcs.NoPlace = placeWas;
            ElementProcs.Suppress = false;
            if (f.knockback > 0f) foe.Knockback(Face, f.knockback);
            thrustHits.Add(foe);
        }
        ThrustElement(f);
        if (Equipped.Def.name == "Dagger") EmberFx.DaggerStab(this, f, thrustHits, pos, Face);

        // sharp spike shooting out from the hero toward the target (wide at the base, needle tip at full reach)
        StartWeaponAnim(2, 0.22f, 0f, 0f, f.reach);
        col.a = 0.85f;
        // pixfang: a stab streak for the sword, a flurry of little cuts for the dagger (grey copy tinted by an element)
        bool elem = ExtraFx.Elemental(f.attrs);
        string tk = Equipped.Def.name == "Dagger" ? "flurry" : "thrust";
        if (elem && ExtraFx.Get(tk + "g") != null) tk += "g";
        if (ExtraFx.Get(tk) != null)
        {
            float off = tk.StartsWith("flurry") ? 0.55f : 0.35f;       // starts a little in front of the hero, ends at the reach
            float s = Mathf.Max(0.3f, f.reach - off) / ExtraFx.Reach(tk);
            SpriteRenderer th = ExtraFx.Play(tk, pos + Face * off, new Vector2(s, Mathf.Clamp(s, 0.6f, 1.1f)), Angle(Face), 20, false);
            if (th != null && elem) th.color = Color.Lerp(new Color(col.r, col.g, col.b, 1f), Color.white, 0.25f);
        }
        else if (!BeamFx.Flash(pos + Face * 0.3f, pos + Face * f.reach, col, BeamFx.StyleOf(f.attrs, false), 0.16f, 0.2f))      // a pixel streak shooting out
            FadeSprite.Spawn(pos + Face * f.reach * 0.5f, new Vector2(f.reach, f.width * 2.6f), col, 0.14f,
                             SpriteFactory.Spike, Angle(Face), true);
    }

    const float VoidCdMul = 3f, VoidOrbMul = 4f, VoidOrbRadius = 1.5f, PoisonChantMul = 1.5f;
    static bool IsStaffOrb(FunctionDef f) { return f.kind == FnKind.Projectile && f.look == ShotLook.Orb && f.growth > 1f; }

    // the Staff's orb takes the shape of its element: Fire = fireball (as before), Ice = ice spike, Poison = a dripping
    // venom glob that leaves a pool, Shock = an instant lightning bolt, Black Hole = a slow black ball that swallows
    // what it touches. Returns false when the normal shot should be fired.
    bool StaffElementShot(FunctionDef f, FoeController target, Color col)
    {
        if (!IsStaffOrb(f)) return false;
        Vector2 origin = (Vector2)transform.position + Face * 0.6f;
        if (f.attrs.Contains(Attr.Void))
            return VoidOrb.Spawn(origin, target, f.damage * VoidOrbMul, f.attrs, VoidOrbRadius) != null;
        Attr e = Attr.Slash;
        for (int i = f.attrs.Count - 1; i >= 0; i--)
        {
            Attr a = f.attrs[i];
            if (a == Attr.Fire || a == Attr.Frozen || a == Attr.Shock || a == Attr.Poison) { e = a; break; }
        }
        if (e == Attr.Shock && target != null)
        {
            // a bolt of lightning straight from the staff: lands instantly; farther targets still take more (like the orb)
            Vector2 tp = target.transform.position;
            float k = Mathf.Clamp01(Vector2.Distance(origin, tp) / Mathf.Max(0.1f, f.range));
            float dmg = f.damage * (1f + (f.growth - 1f) * k);
            Zap.Spawn(origin, tp, ElementProcs.ShockColor);
            target.Damage(dmg, f.attrs);
            foreach (FoeController o in new List<FoeController>(FoeController.All))
                if (o != null && o != target && !o.IsDead && Vector2.Distance(tp, o.transform.position) <= f.splashRadius + o.radius)
                    o.Damage(dmg * f.splash, f.attrs);
            return true;
        }
        if (e == Attr.Frozen || e == Attr.Poison)
        {
            BoltProjectile b = Shoot(f, Face, col);
            ExtraFx.Sheet art = ExtraFx.Get(e == Attr.Frozen ? "icespike" : "venomglob");
            if (art != null) b.Restyle(art.frames[0], e == Attr.Frozen ? 0.95f : 0.8f, e == Attr.Frozen ? -90f : 0f);
            if (e == Attr.Poison) b.SetVenom(1.1f, 3f);
            return true;
        }
        return false;
    }

    BoltProjectile Shoot(FunctionDef f, Vector2 dir, Color col)
    {
        Vector2 origin = (Vector2)transform.position + dir.normalized * 0.6f;
        ShotLook look = f.kind == FnKind.Revolver ? ShotLook.Bullet : f.look;      // the revolver fires real bullets
        if (f.kind == FnKind.Revolver) PixelFx.MuzzleFlash(origin, dir);
        BoltProjectile b = BoltProjectile.Create(origin, dir, f.speed, f.damage, f.attrs, f.radius, true, col, f.pierce, f.aoe, look);
        if (f.growth > 1f) b.SetGrowth(f.growth, f.range);
        if (f.splash > 0f) b.SetSplash(f.splash, f.splashRadius, col);
        if (f.falloff > 0f) b.SetFalloff(f.falloff);
        return b;
    }

    // ---------------- Sorcerer: Staff ----------------
    // the closest enemy shot within `dist` (null if none)
    BoltProjectile IncomingShot(float dist)
    {
        Vector2 pos = transform.position;
        BoltProjectile best = null;
        float bestD = dist;
        foreach (BoltProjectile b in FindObjectsByType<BoltProjectile>())
        {
            if (b.Friendly) continue;
            float d = Vector2.Distance(pos, b.transform.position);
            if (d <= bestD) { bestD = d; best = b; }
        }
        return best;
    }

    // GUARD: swing toward the incoming shot (it can also hit enemies in that direction). Own cooldown, so
    // one shooter is easy to block but several at once will get some shots through.
    void Guard(FunctionDef f, BoltProjectile shot)
    {
        GuardCooldown = GuardCd;
        Vector2 keepFace = Face;
        Vector2 to = (Vector2)shot.transform.position - (Vector2)transform.position;
        if (to.sqrMagnitude > 0.0001f) Face = to.normalized;
        Color col = AttackColor(f);
        DoArc(f, DeflectCharged ? new Color(1f, 0.85f, 0.3f) : col);
        DeflectShots(f, col);
        Face = keepFace;
    }

    // Deflect: enemy shots inside the swing's fan are blocked (destroyed) and charge it. When charged,
    // they're sent back at the nearest enemy for 1.5x the swing's damage instead. Shots from behind get through.
    void DeflectShots(FunctionDef f, Color col)
    {
        Vector2 pos = transform.position;
        bool charged = DeflectCharged;
        int n = 0;
        foreach (BoltProjectile b in FindObjectsByType<BoltProjectile>())
        {
            if (b.Friendly) continue;
            Vector2 bp = b.transform.position;
            Vector2 rel = bp - pos;
            if (rel.magnitude > f.reach + 0.4f) continue;
            if (Vector2.Angle(Face, rel) > f.arc * 0.5f) continue;

            n++;
            if (!charged)
            {
                if (ExtraFx.Play("parry", bp, Vector2.one * 0.9f, 0f, 18, false) == null && PixelFx.Play(Fx.HitSpark, bp, 1.3f, Color.white, 18f, 18) == null)
                    FadeSprite.Spawn(bp, Vector2.one * 0.5f, new Color(1f, 1f, 1f, 0.7f), 0.15f, true);
                Destroy(b.gameObject);
                DeflectCount = Mathf.Min(DeflectCount + 1, BlocksToReflect);
                continue;
            }

            FoeController aim = null;
            float best = float.MaxValue;
            foreach (FoeController foe in FoeController.All)
            {
                if (foe == null || foe.IsDead) continue;
                float d = Vector2.Distance(bp, foe.transform.position);
                if (d < best) { best = d; aim = foe; }
            }
            Vector2 dir = aim != null ? (Vector2)aim.transform.position - bp : bp - pos;
            b.Reflect(dir, aim, f.damage * 1.5f, f.attrs, col);
            ExtraFx.Play("parry", bp, Vector2.one * 1.1f, 0f, 18, false);
        }
        if (charged && n > 0) DeflectCount = 0;
        if (n > 0)
            HudView.Float(transform.position + Vector3.up * 0.9f, charged ? (n > 1 ? "DEFLECT x" + n + "!" : "DEFLECT!") : "BLOCK",
                          charged ? new Color(1f, 0.85f, 0.3f) : Color.white);
    }

    // Beam: a ray to the target that ticks every f.tick; damage ramps 1x -> 3x over f.duration while it stays on the same enemy
    void UpdateBeam(FunctionDef f, float dt)
    {
        Vector2 pos = transform.position;
        bool ok = Target != null && Vector2.Distance(pos, Target.transform.position) <= f.range + Target.radius;
        if (!ok) { HideBeam(); beamTarget = null; beamTime = 0f; return; }

        if (Target != beamTarget)
        {
            GameSfx.Play(SoundCue.StaffCast);
            beamTarget = Target; beamTime = 0f; frostT = 0f;
        }
        beamTime += dt;
        float ramp = Mathf.Clamp01(beamTime / f.duration);

        // Ice: frost builds up on the enemy while the ray stays on it; at full build-up it freezes solid (then builds again)
        if (f.attrs.Contains(Attr.Frozen))
        {
            frostT += dt;
            if (frostT >= f.duration)
            {
                frostT = -1f;
                Target.Stun(FrostRayFreeze, true);
                PixelFx.Frost(Target.transform.position, 6, Target.radius * 2f);
            }
        }

        bool poisonBeam = f.attrs.Contains(Attr.Poison), fireBeam = f.attrs.Contains(Attr.Fire);
        if (cd <= 0f)
        {
            cd = f.tick;
            float dmg = f.damage * (1f + 2f * ramp);
            ElementProcs.Suppress = poisonBeam;              // the poison beam stacks venom instead of leaving pools
            Target.Damage(dmg, f.attrs);
            ElementProcs.Suppress = false;
            // Fire: it's a breath of flame - everything else caught in the cone burns too
            if (fireBeam) BreathSweep(pos, Target, dmg, f);
        }
        // Poison: one more venom stack every 0.3 s the beam stays on the enemy
        if (poisonBeam && (venomStackT += dt) >= VenomStackTime) { venomStackT = 0f; Target.AddBeamVenom(); }

        if (ShowPixelBeam(pos + Face * 0.6f, Target.transform.position, AttackColor(f), BeamFx.StaffStyle(f.attrs), ramp)) return;   // hotter the longer it stays locked on

        if (beamSr == null)
            beamSr = SpriteFactory.Make("Beam", SpriteFactory.Square, Color.white, Vector2.one, 14, null).GetComponent<SpriteRenderer>();
        Vector2 to = (Vector2)Target.transform.position - pos;
        beamSr.enabled = true;
        beamSr.transform.position = pos + to / 2f;
        beamSr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg);
        beamSr.transform.localScale = new Vector3(to.magnitude, 0.08f + 0.14f * ramp + 0.03f * Mathf.Sin(Time.time * 40f), 1f);
        Color c = AttackColor(f);
        c.a = 0.55f + 0.4f * ramp;
        beamSr.color = c;
    }

    float frostT, venomStackT;
    const float FrostRayFreeze = 1f, VenomStackTime = 0.3f;
    const float BreathHalfAngle = 22f, BreathExtra = 0.8f;      // the fire beam's cone: +-22 degrees, a bit past the target

    // the fire beam hits every enemy in the flame cone between the hero and (just past) its target
    void BreathSweep(Vector2 pos, FoeController main, float dmg, FunctionDef f)
    {
        Vector2 aim = (Vector2)main.transform.position - pos;
        float reach = aim.magnitude + BreathExtra;
        foreach (FoeController o in new List<FoeController>(FoeController.All))
        {
            if (o == null || o == main || o.IsDead) continue;
            Vector2 to = (Vector2)o.transform.position - pos;
            if (to.magnitude > reach + o.radius) continue;
            if (Vector2.Angle(aim, to) > BreathHalfAngle + Mathf.Rad2Deg * Mathf.Atan2(o.radius, Mathf.Max(0.5f, to.magnitude))) continue;
            o.Damage(dmg, f.attrs);
        }
    }
    BeamStyle tetherStyle = BeamStyle.Soul;

    // pixel beam shared by Beam and Soul Drain (they never run together). false = no pixel art, draw the old line
    bool ShowPixelBeam(Vector2 a, Vector2 b, Color color, BeamStyle style, float intensity)
    {
        if (beamFx == null && !beamFxTried) { beamFx = BeamFx.Create(null); beamFxTried = true; }
        if (beamFx == null) return false;
        beamFx.Show(a, b, color, style, intensity);
        return true;
    }

    void HideBeam()
    {
        if (beamFx != null) beamFx.Hide();
        if (beamSr != null) beamSr.enabled = false;
        if (drainArt != null) drainArt.enabled = false;
    }

    // ---------------- Sorcerer: Tome ----------------
    // Arcane Barrage: one orb gathers every f.cooldown (up to f.count) and circles the hero;
    // when all are there and an enemy is in range, they all fly at random nearby enemies
    void UpdateBarrage(FunctionDef f)
    {
        Color col = AttackColor(f);
        Attr el;
        bool elemental = KnightFx.Element(f.attrs, out el);
        string icon = elemental ? BarrageFx.IconFor(el) : null;
        if (icon != null && ExtraFx.Get(icon) == null) icon = null;
        if (cd <= 0f && barrageOrbs.Count < f.count)
        {
            cd = f.cooldown;
            // children of the hero, so they move with it instead of trailing behind.
            // With an element: that element's icon (fire / ice shard / spark / poison drop / void); without: a round arcane orb.
            SpriteRenderer o = icon != null
                ? ExtraFx.Play(icon, transform.position, Vector2.one * IconScale, 0f, 13, true, transform)
                : ExtraFx.Play(PlainArcane(f) ? (ExtraFx.Get("mmorb") != null ? "mmorb" : "orbc") : "orbg", transform.position, Vector2.one * OrbScale, 0f, 13, true, transform);
            if (o == null)
            {
                o = SpriteFactory.Make("Orb", SpriteFactory.Circle, col, Vector2.one * f.radius * 2.2f, 13, transform).GetComponent<SpriteRenderer>();
                PixelFx.Dress(o, Fx.Orb, f.radius * 5f, 10f);         // glowing pixel orb
            }
            barrageOrbs.Add(o);
        }

        // each orb has its own corner of a hexagon around the hero; the whole ring turns slowly
        Vector2 pos = transform.position;
        float spin = Time.time * 1.2f;
        for (int i = 0; i < barrageOrbs.Count; i++)
        {
            float a = spin + i * Mathf.PI * 2f / f.count;
            barrageOrbs[i].transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 1.1f;
            barrageOrbs[i].color = icon != null || PlainArcane(f) ? Color.white : Color.Lerp(col, Color.white, 0.2f);
        }

        if (barrageOrbs.Count < f.count) return;

        List<FoeController> near = new List<FoeController>();
        foreach (FoeController foe in FoeController.All)
            if (foe != null && !foe.IsDead && Vector2.Distance(pos, foe.transform.position) <= f.range + foe.radius) near.Add(foe);
        if (near.Count == 0) return;

        GameSfx.Play(SoundCue.TomeCast);
        if (elemental && el == Attr.Shock)
        {
            // Shock: the orbs don't fly - they burst into a lightning storm around the hero, one bolt per orb
            ShockStorm.Run(transform, barrageOrbs.Count, f.damage * 1.3f, Mathf.Min(f.range, 5f));
            ClearBarrage();
            cd = f.cooldown;
            StartWeaponAnim(3, 0.2f, 0f, 0f, 0f);
            return;
        }

        VoidGather gather = elemental && el == Attr.Void ? VoidGather.Begin(barrageOrbs.Count, f.damage * 0.8f) : null;
        bool[] vinesDone = { false };
        foreach (SpriteRenderer orb in barrageOrbs)
        {
            FoeController t = near[Random.Range(0, near.Count)];
            Vector2 op = orb.transform.position;
            Vector2 toT = (Vector2)t.transform.position - op;
            Vector2 launch = SprayDir(op - pos, toT);
            // feedback: with the hero against a wall, orbs on the wall side flew straight into it.
            // An orb inside a wall, or with a wall right in front, heads straight for its target instead;
            // if even that way is blocked, it leaves from the hero.
            if (InsideWall(op, f.radius) || WallAhead(op, launch, f.radius, 1.6f))
            {
                // an orb circling inside the wall slides back out on the hero's side, so it leaves from about where
                // you saw it (it used to jump into the hero, which looked like it vanished)
                if (InsideWall(op, f.radius)) op = OutOfWall(op, f.radius, pos);
                launch = (Vector2)t.transform.position - op;
                if (InsideWall(op, f.radius) || WallAhead(op, launch, f.radius, Mathf.Min(launch.magnitude, 1.6f)))
                {
                    launch = (Vector2)t.transform.position - pos;
                    op = pos + launch.normalized * 0.3f;
                }
            }
            BoltProjectile b = BoltProjectile.Create(op, launch, f.speed, f.damage, f.attrs, f.radius, true, col, 0, 0f, ShotLook.Orb);
            b.SetHoming(t);
            if (elemental && el == Attr.Fire && ExtraFx.Get("fireballf") != null) b.Reskin("fireballf", 0.85f, Color.white);
            else if (elemental && el == Attr.Frozen && ExtraFx.Get("icelance") != null) b.Reskin("icelance", 0.85f, Color.white);
            else if (PlainArcane(f)) b.Reskin("plasmac", PlasmaScale, Color.white);        // flies off as a plasma shot, tail and all
            else b.Reskin("plasma", PlasmaScale, Color.Lerp(col, Color.white, 0.2f));

            if (elemental && el == Attr.Poison)
            {
                // the first enemy this volley hits gets vines whipping out from under it
                b.noProcs = true;
                float vineDmg = f.damage * 1.5f;
                b.onHitFoe = (shot, foe) =>
                {
                    if (vinesDone[0]) return;
                    vinesDone[0] = true;
                    VineWhip.Spawn((Vector2)foe.transform.position + Vector2.down * foe.radius * 0.6f, vineDmg);
                };
            }
            else if (gather != null)
            {
                // the orb doesn't just vanish: it drifts to the gathering point
                b.noProcs = true;
                b.onHitFoe = (shot, foe) => gather.Hit(shot.transform.position);
                b.onEnd = shot => gather.OrbDone();
            }
            Destroy(orb.gameObject);
        }
        barrageOrbs.Clear();
        cd = f.cooldown;
        StartWeaponAnim(3, 0.2f, 0f, 0f, 0f);
    }

    const float IconScale = 0.6f;

    // a wall (or pillar) within `dist` along `dir` from p, for a shot of radius r
    static bool WallAhead(Vector2 p, Vector2 dir, float r, float dist)
    {
        if (dir.sqrMagnitude < 0.0001f) return false;
        RaycastHit2D[] hits = Physics2D.CircleCastAll(p, r, dir.normalized, dist);
        foreach (RaycastHit2D h in hits)
        {
            Collider2D c = h.collider;
            if (c != null && !c.isTrigger && c.GetComponent<FoeController>() == null && c.GetComponent<HeroController>() == null
                && c.GetComponent<RockPillar>() == null) return true;
        }
        return false;
    }

    const float PlasmaScale = 0.85f, OrbScale = 0.75f;

    // true when a solid (non-trigger) collider that isn't an enemy or the hero overlaps p - a wall or a pillar
    static bool InsideWall(Vector2 p, float r)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(p, r + 0.05f);
        if (hits == null) return false;
        foreach (Collider2D c in hits)
            if (c != null && !c.isTrigger && c.GetComponent<FoeController>() == null && c.GetComponent<HeroController>() == null) return true;
        return false;
    }
    // p (a shot of radius r) is inside a wall: move it out of each wall box it overlaps, onto the face the hero is
    // standing on (walls and doors are axis-aligned boxes). Still stuck after that (a pillar, a corner): p unchanged.
    static Vector2 OutOfWall(Vector2 p, float r, Vector2 hero)
    {
        float m = r + 0.08f;
        for (int pass = 0; pass < 3; pass++)
        {
            bool moved = false;
            foreach (Collider2D c in Physics2D.OverlapCircleAll(p, r + 0.05f))
            {
                if (c == null || c.isTrigger || c.GetComponent<FoeController>() != null || c.GetComponent<HeroController>() != null) continue;
                if (!(c is BoxCollider2D)) return p;
                Bounds b = c.bounds;
                if (hero.x < b.min.x) p.x = b.min.x - m;
                else if (hero.x > b.max.x) p.x = b.max.x + m;
                else if (hero.y < b.min.y) p.y = b.min.y - m;
                else if (hero.y > b.max.y) p.y = b.max.y + m;
                else return p;
                moved = true;
            }
            if (!moved) break;
        }
        return p;
    }

    // A homing orb sprayed outward turns only so fast: with its target behind it, it first flew 2-3 units the
    // wrong way (straight behind: it never turned at all) and died on a wall further off than the 1.6 wall check.
    // Such an orb leaves sideways instead (the side its target is on), so it curves around within about 1.3.
    static Vector2 SprayDir(Vector2 outward, Vector2 toTarget)
    {
        if (outward.sqrMagnitude < 0.0001f || toTarget.sqrMagnitude < 0.0001f) return toTarget.sqrMagnitude > 0.0001f ? toTarget : outward;
        Vector2 o = outward.normalized, tt = toTarget.normalized;
        if (Vector2.Dot(o, tt) >= 0f) return outward;                  // target ahead or to the side: spray as usual
        Vector2 side = o - Vector2.Dot(o, tt) * tt;                       // the part of the outward push across the target line
        if (side.sqrMagnitude < 0.0001f) side = Vector2.Perpendicular(tt);
        return side.normalized * outward.magnitude;
    }

    // the attrs without the five elements (Soul Burst flames hit as plain soul damage)
    static List<Attr> NoElements(List<Attr> attrs)
    {
        List<Attr> l = new List<Attr>();
        if (attrs == null) return l;
        foreach (Attr a in attrs)
            if (a != Attr.Fire && a != Attr.Frozen && a != Attr.Shock && a != Attr.Poison && a != Attr.Void) l.Add(a);
        return l;
    }

    // how far a blink can go from p along dir before the hero's body would hit something solid
    // (wall, pillar, locked door - not enemies, not the hero, not triggers); stops a little short of it
    static float BlinkTravel(Vector2 p, Vector2 dir)
    {
        float stop = BlinkDist;
        RaycastHit2D[] hits = Physics2D.CircleCastAll(p, HeroRadius, dir, BlinkDist);
        foreach (RaycastHit2D h in hits)
        {
            Collider2D c = h.collider;
            if (c == null || c.isTrigger || c.GetComponent<FoeController>() != null || c.GetComponent<HeroController>() != null) continue;
            if (h.distance <= 0f)
            {
                // already touching it: only a wall in front blocks (one beside or behind doesn't)
                Vector2 toC = c.ClosestPoint(p) - p;
                if (toC.sqrMagnitude > 0.0001f && Vector2.Dot(toC, dir) <= 0f) continue;
                return 0f;
            }
            stop = Mathf.Min(stop, h.distance - 0.1f);
        }
        return Mathf.Max(0f, stop);
    }

    // no element on it: show the pixfang art in its own colors (brighter than a tinted grey copy)
    static bool PlainArcane(FunctionDef f)
    {
        foreach (Attr a in f.attrs)
            if (a == Attr.Fire || a == Attr.Frozen || a == Attr.Shock || a == Attr.Poison || a == Attr.Void) return false;
        return true;
    }

    void ClearBarrage()
    {
        if (barrageOrbs.Count == 0) return;
        foreach (SpriteRenderer orb in barrageOrbs) if (orb != null) Destroy(orb.gameObject);
        barrageOrbs.Clear();
    }

    // ---------------- Special key (E) ----------------
    float noSpecialMsgT;
    void UseSpecial()
    {
        if (Equipped.id == CombatData.SoulBanner) { SoulBurst(); return; }
        if (Equipped.Resolve().kind == FnKind.Homerun) { ChargeHammer(); return; }
        if (ability == HeroAbility.Roll) { RapidFire(); return; }
        if (Time.time > noSpecialMsgT)
        {
            noSpecialMsgT = Time.time + 1f;
            HudView.Float(transform.position + Vector3.up * 1.1f, "No special for the " + Equipped.Def.name, new Color(0.7f, 0.7f, 0.75f));
        }
    }

    // Soul Burst: every soul flies off as a homing ghost flame (15 each; 25 each if released at full souls)
    void SoulBurst()
    {
        if (Souls <= 0)
        {
            HudView.Float(transform.position + Vector3.up * 1.1f, "No souls", new Color(0.7f, 0.7f, 0.75f));
            return;
        }
        Vector2 pos = transform.position;
        List<FoeController> near = new List<FoeController>();
        foreach (FoeController foe in FoeController.All)
            if (foe != null && !foe.IsDead && Vector2.Distance(pos, foe.transform.position) <= BurstRange + foe.radius) near.Add(foe);
        if (near.Count == 0)
        {
            HudView.Float(transform.position + Vector3.up * 1.1f, "No target", new Color(0.7f, 0.7f, 0.75f));
            return;
        }

        bool full = Souls >= MaxSouls;
        float dmg = full ? BurstFullDamage : BurstDamage;
        List<Attr> attrs = NoElements(Equipped.Resolve().attrs);     // the flames carry no element (fire, ice, shock, poison, void)
        Color col = full ? Color.Lerp(CombatData.SoulColor, Color.white, 0.35f) : CombatData.SoulColor;
        for (int i = 0; i < Souls; i++)
        {
            float a = Time.time * 1.4f + i * Mathf.PI * 2f / MaxSouls;
            Vector2 from = pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.25f;
            FoeController target = near[i % near.Count];
            Vector2 launch = SprayDir(from - pos, (Vector2)target.transform.position - from);
            float r = full ? 0.28f : 0.2f;
            // next to a wall, flames on the wall side spawned inside it and vanished: those leave from
            // right beside the hero and head straight for their target instead (same check as the barrage)
            if (InsideWall(from, r) || WallAhead(from, launch, r, 1.6f))
            {
                if (InsideWall(from, r)) from = OutOfWall(from, r, pos);       // slide out of the wall on the hero's side
                launch = (Vector2)target.transform.position - from;
                if (InsideWall(from, r) || WallAhead(from, launch, r, Mathf.Min(launch.magnitude, 1.6f)))
                {
                    launch = (Vector2)target.transform.position - pos;
                    from = pos + launch.normalized * 0.3f;
                }
            }
            BoltProjectile b = BoltProjectile.Create(from, launch, 10f, dmg, attrs, r, true, col, 0, 0f, ShotLook.Orb);
            b.SetHoming(target);
        }
        if (PixelFx.Play(Fx.MagicBurst, pos, 3.2f, new Color(col.r, col.g, col.b, 0.95f), 14f, 18) == null)
            FadeSprite.Spawn(pos, Vector2.one * 3f, new Color(col.r, col.g, col.b, 0.45f), 0.35f, SpriteFactory.Circle, 0f, true);
        HudView.Float(transform.position + Vector3.up * 1.4f, full ? "SOUL BURST!!" : "Soul Burst x" + Souls, col);
        Souls = 0;
    }

    // ---------------- souls you can see ----------------
    // one ghost flame per soul circling the hero (only while the banner is in hand); all brighter + pulsing when full
    bool wispArt;
    void UpdateSoulWisps(bool show)
    {
        int want = show ? Souls : 0;
        while (soulWisps.Count < want)
        {
            SpriteRenderer w = SpriteFactory.Make("Soul", SpriteFactory.Circle, CombatData.SoulColor, Vector2.one * 0.22f, 13, transform)
                                            .GetComponent<SpriteRenderer>();
            wispArt = PixelFx.Dress(w, Fx.Wisp, 0.55f, 9f);       // a flickering pixel soul
            soulWisps.Add(w);
        }
        while (soulWisps.Count > want)
        {
            SpriteRenderer w = soulWisps[soulWisps.Count - 1];
            soulWisps.RemoveAt(soulWisps.Count - 1);
            if (w != null) Destroy(w.gameObject);
        }
        if (want == 0) return;

        bool full = Souls >= MaxSouls;
        float spin = Time.time * (full ? 2.2f : 1.4f);
        for (int i = 0; i < soulWisps.Count; i++)
        {
            float a = spin + i * Mathf.PI * 2f / MaxSouls;
            float bob = 0.06f * Mathf.Sin(Time.time * 6f + i);
            soulWisps[i].transform.localPosition = new Vector3(Mathf.Cos(a) * 1.25f, Mathf.Sin(a) * 1.25f + bob, 0f);
            float pulse = full ? 0.75f + 0.25f * Mathf.Sin(Time.time * 8f) : 0.7f + 0.1f * Mathf.Sin(Time.time * 5f + i);
            float ws = wispArt ? (full ? 0.55f : 0.45f) : (full ? 0.3f : 0.22f);       // the pixel soul is ~0.8 units tall at 0.45
            soulWisps[i].transform.localScale = Vector3.one * ws * (0.9f + 0.2f * pulse);
            Color c = full ? Color.Lerp(CombatData.SoulColor, Color.white, 0.35f) : CombatData.SoulColor;
            c.a = pulse;
            soulWisps[i].color = c;
        }
    }

    // ---------------- Soul Drain shield bubble ----------------
    // more solid the fuller the shield; flashes when hit; Fire shield = orange-red with flickering flames
    float rimBase = 1.6f;      // scale that makes the shield rim 1.6 units across (smaller for the pixel ring picture)

    void UpdateBubble(float dt)
    {
        if (bubble == null)
        {
            bubbleRim = SpriteFactory.Make("ShieldRim", SpriteFactory.Circle, Color.clear, Vector2.one * 1.6f, 11, transform).GetComponent<SpriteRenderer>();
            bubble = SpriteFactory.Make("Shield", SpriteFactory.Circle, Color.clear, Vector2.one * 1.4f, 11, transform).GetComponent<SpriteRenderer>();
            if (PixelFx.Dress(bubbleRim, Fx.Ring, 1.6f, 0)) rimBase = 0.4f;      // the shield edge is a pixel ring
        }
        if (bubbleFlash > 0f) bubbleFlash -= dt;
        bool on = Shield > 0f;
        if (shieldArt == null && !shieldArtTried)
        {
            shieldArtTried = true;
            shieldArt = ExtraFx.Play("shield", transform.position, Vector2.one * 1.45f, 0f, 12, true, transform);
        }
        if (shieldArt != null)
        {
            shieldArt.enabled = on;
            bubble.enabled = bubbleRim.enabled = false;
            if (!on) return;
            // tinted by the element (none = its own violet); a hit flashes it white; it grows a little with the shield
            Color st = ElementTint(Equipped.Resolve());
            float sk = Mathf.Clamp01(Shield / Mathf.Max(1f, ShieldCap));
            if (bubbleFlash > 0f) st = Color.Lerp(st, Color.white, 0.7f);
            st.a = 0.65f + 0.35f * sk;
            shieldArt.color = st;
            shieldArt.transform.localPosition = Vector3.zero;
            shieldArt.transform.localScale = Vector3.one * (1.3f + 0.25f * sk);
            if (shieldBurns && Random.value < 0.25f) PixelFx.Embers(transform.position, 1, 0.8f);
            else if (Equipped.Resolve().attrs.Contains(Attr.Frozen) && Random.value < 0.15f) PixelFx.Frost(transform.position, 1, 0.8f);
            else if (Equipped.Resolve().attrs.Contains(Attr.Shock) && Random.value < 0.05f)
                Zap.Spawn((Vector2)transform.position + Random.insideUnitCircle.normalized * 0.7f, (Vector2)transform.position + Random.insideUnitCircle.normalized * 0.7f, ElementProcs.ShockColor);
            return;
        }
        bubble.enabled = bubbleRim.enabled = on;
        if (!on) return;

        float k = Mathf.Clamp01(Shield / Mathf.Max(1f, ShieldCap));
        Color c = shieldBurns ? new Color(1f, 0.45f, 0.2f) : CombatData.SoulColor;
        float pulse = 0.03f * Mathf.Sin(Time.time * 4f);
        Color fill = c; fill.a = 0.12f + 0.25f * k + pulse;
        Color rim = c; rim.a = 0.18f + 0.3f * k;
        if (shieldBurns)       // flames: the rim flickers and wobbles in size
        {
            rim.a *= 0.6f + 0.4f * Random.value;
            bubbleRim.transform.localScale = Vector3.one * (rimBase + 0.12f * rimBase / 1.6f * Random.value);
            if (Random.value < 0.25f) PixelFx.Embers(transform.position, 1, 0.8f);
        }
        else bubbleRim.transform.localScale = Vector3.one * rimBase;
        if (bubbleFlash > 0f) { fill = Color.Lerp(fill, Color.white, 0.6f); fill.a = 0.55f; }
        bubble.color = fill;
        bubbleRim.color = rim;
    }

    // the shield was knocked out: it bursts outward in pieces
    void ShatterBubble()
    {
        Vector2 p = transform.position;
        Color c = shieldBurns ? new Color(1f, 0.45f, 0.2f) : CombatData.SoulColor;
        if (PixelFx.Burst(shieldBurns ? new List<Attr> { Attr.Fire } : null, p, 1.2f, c))
        {
            HudView.Float(transform.position + Vector3.up * 1.4f, "SHIELD BROKEN", c);
            return;
        }
        FadeSprite.Spawn(p, Vector2.one * 2f, new Color(c.r, c.g, c.b, 0.5f), 0.3f, SpriteFactory.Circle, 0f, true);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f + Random.Range(-0.2f, 0.2f);
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            FadeSprite.Spawn(p + d * 0.9f, new Vector2(0.22f, 0.1f), new Color(c.r, c.g, c.b, 0.85f), 0.35f, false, a * Mathf.Rad2Deg);
        }
        HudView.Float(transform.position + Vector3.up * 1.4f, "SHIELD BROKEN", c);
    }

    // ---------------- Firearms: Revolver drum ----------------
    // during a reload one bullet goes in per 1/6 of the reload (the reload is the cooldown, so Surge speeds it up),
    // each one into the chamber at the top, then the drum turns to the next
    void UpdateDrum(FunctionDef f)
    {
        if (drum == null) drum = RevolverDrum.Create(transform);
        drum.Show(true);
        if (!reloading && Ammo < f.count && !AnyFoeAlive())     // room cleared with a half-empty drum: reload now
        {
            reloading = true;
            reloadLoaded = 0;
            reloadDur = f.duration;
            cd = f.duration;
            HudView.Float(transform.position + Vector3.up * 0.9f, "RELOAD", new Color(0.8f, 0.8f, 0.85f));
        }
        if (reloading)
        {
            int target = cd <= 0f ? f.count : Mathf.Clamp(Mathf.FloorToInt((1f - cd / reloadDur) * f.count), 0, f.count);
            while (reloadLoaded < target)
            {
                drumMask |= 1 << (drumSteps % 6);
                drumSteps++;
                reloadLoaded++;
            }
            if (cd <= 0f)
            {
                reloading = false;
                Ammo = f.count;
                cd = CockTime;            // cock the hammer before the next shot (Surge speeds this up too)
                drum.Kick();
            }
        }
        drum.Set(drumMask, drumSteps);
    }

    static bool AnyFoeAlive()
    {
        foreach (FoeController foe in FoeController.All) if (foe != null && !foe.IsDead) return true;
        return false;
    }

    // ---------------- Hammer: Homerun ----------------
    void UpdateHomerun(FunctionDef f, float dt)
    {
        Color col = AttackColor(f);
        UpdateBat(f, dt);
        if (ball != null) { ball.SetDef(f, col); return; }
        if (ballRespawn > 0f) { ballRespawn -= dt; return; }
        if (Target == null || Vector2.Distance(transform.position, Target.transform.position) > f.range + Target.radius) return;
        ball = HomerunBall.Spawn(this, f, col, Face);
        PlayBatSwing(Face);
    }

    // E with Homerun: spend the current bases to charge the hammer. The charge stays even if the ball is dropped;
    // the next time the hero bats the ball it becomes the special shot (HomerunSpecial).
    void ChargeHammer()
    {
        Vector3 above = transform.position + Vector3.up * 1.1f;
        if (HomerunCharged) { HudView.Float(above, "Already charged", new Color(1f, 0.85f, 0.3f)); return; }
        if (ball == null || ball.Combo <= 0) { HudView.Float(above, "No bases", new Color(0.7f, 0.7f, 0.75f)); return; }
        HomerunCharge = ball.Combo;
        ball.SpendCombo();
        HudView.Float(above, "CHARGED x" + HomerunCharge, new Color(1f, 0.85f, 0.3f));
        PixelFx.Play(Fx.Sparkle, (Vector2)transform.position + Face * 0.5f, 1.2f, new Color(1f, 0.85f, 0.3f), 14f, 18);
    }

    // enemies that get close while the ball is out take a light bat swing
    void UpdateBat(FunctionDef f, float dt)
    {
        if (batCd > 0f) { batCd -= dt; return; }
        Vector2 pos = transform.position;
        FoeController near = null;
        float best = float.MaxValue;
        foreach (FoeController foe in FoeController.All)
        {
            if (foe == null || foe.IsDead) continue;
            float d = Vector2.Distance(pos, foe.transform.position) - foe.radius;
            if (d <= BatReach && d < best) { best = d; near = foe; }
        }
        if (near == null) return;
        batCd = BatCooldown;
        Vector2 to = (Vector2)near.transform.position - pos;
        near.Damage(BatDamage, BatAttrs, true);          // the bat itself carries no element - only the ball does
        near.Knockback(to, BatKnockback);
        Color sc = AttackColor(f); sc.a = 0.6f;
        SwingFx.Spawn(transform, Angle(to), 120f, BatReach, sc, swingDir, BatAttrs);
        PlayBatSwing(to);
    }

    public void OnBallDropped()
    {
        ball = null;
        ballRespawn = Equipped.Resolve().cooldown;
    }

    public void PlayBatSwing(Vector2 dir)
    {
        GameSfx.Play(SoundCue.Swing);
        StartWeaponAnim(1, 0.16f, 120f, swingDir, 1.5f);
        swingDir = -swingDir;
    }

    // ---------------- Soul Banner ----------------
    // called by FoeController when an enemy dies
    public void OnFoeKilled(FoeController foe)
    {
        if (Weapons.Count == 0 || Equipped.id != CombatData.SoulBanner) return;
        if (Souls < MaxSouls)
        {
            Souls++;
            HudView.Float(foe.transform.position + Vector3.up * 0.6f, Souls >= MaxSouls ? "SOULS FULL!" : "+1 SOUL", CombatData.SoulColor);
            SoulPickup.Spawn(foe.transform.position, transform);     // a wisp flies from the body to the hero
        }

        // Ice Spirit Soldiers: the dead enemy rises as an ice thrall (free, max 4)
        FunctionDef f = Equipped.Resolve();
        if (f.kind == FnKind.Soldiers && f.attrs.Contains(Attr.Frozen) && SpiritGhost.Count(SpiritGhost.Kind.Thrall) < SpiritGhost.MaxThralls)
            SpiritGhost.Spawn(SpiritGhost.Kind.Thrall, foe.transform.position, f.damage, f.speed, f.duration, f.attrs, CombatData.AttrColor(Attr.Frozen));
    }

    // Soul Drain: tether to the nearest enemy, f.damage per second; half of it becomes a shield.
    // Fire: the shield burns attackers. Ice: 2s on the same enemy freezes it for 1s.
    void UpdateDrain(FunctionDef f, float dt)
    {
        Vector2 pos = transform.position;
        bool ok = Target != null && Vector2.Distance(pos, Target.transform.position) <= f.range + Target.radius;
        if (!ok) { HideBeam(); drainTarget = null; drainTime = 0f; return; }

        drainingThisFrame = true;
        if (Target != drainTarget)
        {
            GameSfx.Play(SoundCue.Magic);
            drainTarget = Target; drainTime = 0f;
        }
        drainTime += dt;

        if (cd <= 0f)
        {
            cd = f.tick;
            float dmg = f.damage * f.tick * (1f + SoulDamageBonus * Souls);
            Target.Damage(dmg, f.attrs);
            Shield = Mathf.Min(ShieldCap, Shield + dmg * DrainShieldRate);
            if (f.attrs.Contains(Attr.Fire)) shieldBurns = true;
        }

        if (f.attrs.Contains(Attr.Frozen) && drainTime >= 2f && !Target.IsDead)
        {
            Target.Stun(1f, true);
            HudView.Float(Target.transform.position + Vector3.up * (Target.radius + 0.6f), "FROZEN!", CombatData.AttrColor(Attr.Frozen));
            drainTime = -1f;            // the next freeze is 3s later (1s frozen + 2s draining)
        }

        tetherStyle = BeamFx.StyleOf(f.attrs, true);
        DrawTether(pos, Target.transform.position, AttackColor(f), 0.07f);
    }

    // Spirit Soldiers: one ghost every f.cooldown; max f.count alive, +1 per 2 souls; souls also add damage.
    // By element: wailing ghost / fire demon (explodes) / ice demon / viper / storm demon;
    // Black Hole: bone hands crawl through the ground and grab an enemy.
    void UpdateSoldiers(FunctionDef f)
    {
        if (cd > 0f || Target == null) return;
        cd = f.cooldown;
        SpiritGhost.Kind k = f.attrs.Contains(Attr.Fire) ? SpiritGhost.Kind.Bomber
                           : f.attrs.Contains(Attr.Frozen) ? SpiritGhost.Kind.Frost
                           : f.attrs.Contains(Attr.Poison) ? SpiritGhost.Kind.Viper
                           : f.attrs.Contains(Attr.Shock) ? SpiritGhost.Kind.Storm : SpiritGhost.Kind.Soldier;
        bool hands = f.attrs.Contains(Attr.Void);
        Color col = AttackColor(f);
        int alive = SpiritGhost.Count(SpiritGhost.Kind.Soldier) + SpiritGhost.Count(SpiritGhost.Kind.Bomber) + SpiritGhost.Count(SpiritGhost.Kind.Frost)
                  + SpiritGhost.Count(SpiritGhost.Kind.Viper) + SpiritGhost.Count(SpiritGhost.Kind.Storm) + VoidHands.Count;
        Vector2 pos = transform.position;
        int max = f.count + Souls / 2;
        if (alive >= max) return;
        GameSfx.Play(SoundCue.Magic);
        float dmg = f.damage * (1f + SoulDamageBonus * Souls);
        if (hands) VoidHands.Spawn(pos, Target, dmg * 1.5f, f.attrs);
        else SpiritGhost.Spawn(k, pos + Random.insideUnitCircle * 0.6f, dmg, f.speed, f.duration, f.attrs, col);
        StartWeaponAnim(3, 0.2f, 0f, 0f, 0f);
    }

    // Soul Banner passive: an enemy within WailRadius -> a ghostly wail scares everything close away (WailFear s)
    void UpdateWail()
    {
        if (WailCooldown > 0f) return;
        Vector2 pos = transform.position;
        bool close = false;
        foreach (FoeController foe in FoeController.All)
            if (foe != null && !foe.IsDead && Vector2.Distance(pos, foe.transform.position) <= WailRadius + foe.radius) { close = true; break; }
        if (!close) return;
        WailCooldown = WailCd;
        ShockRing.Spawn(pos, WailRadius, 0.2f, 0f, null, 0f, WailFear, CombatData.SoulColor, false);
        HudView.Float(transform.position + Vector3.up * 1.1f, "WAIL!", CombatData.SoulColor);
    }

    // a line from a to b (shared by Beam and Soul Drain)
    void DrawTether(Vector2 a, Vector2 b, Color c, float width)
    {
        if (drainArt == null && !drainArtTried)
        {
            drainArtTried = true;
            drainArt = ExtraFx.Play("drain", a, Vector2.one, 0f, 15, true, transform);
        }
        if (drainArt != null)
        {
            Vector2 d = b - a;
            drainArt.enabled = true;
            drainArt.transform.position = a;
            drainArt.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            float sx = d.magnitude / 1.02f;                       // the stream in the picture is ~1 unit long
            drainArt.transform.localScale = new Vector3(sx, Mathf.Clamp(sx, 0.7f, 1.2f), 1f);
            Color dc = ElementTint(Equipped.Resolve());
            dc.a = 0.9f;
            drainArt.color = dc;
        }
        if (ShowPixelBeam(a, b, c, tetherStyle, Mathf.Clamp01(drainTime / 2f))) return;
        if (beamSr == null)
            beamSr = SpriteFactory.Make("Beam", SpriteFactory.Square, Color.white, Vector2.one, 14, null).GetComponent<SpriteRenderer>();
        Vector2 to = b - a;
        beamSr.enabled = true;
        beamSr.transform.position = a + to / 2f;
        beamSr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg);
        beamSr.transform.localScale = new Vector3(to.magnitude, width + 0.02f * Mathf.Sin(Time.time * 20f), 1f);
        c.a = 0.75f;
        beamSr.color = c;
    }

    void OnDestroy()
    {
        if (ball != null) Destroy(ball.gameObject);
        if (drum != null) Destroy(drum.gameObject);
        ClearBarrage();
        if (beamSr != null) Destroy(beamSr.gameObject);
    }

    // ---------------- taking damage ----------------
    // attacker = the enemy that hit (contact) or fired the shot; used by the Fire Soul Drain shield
    public void Hit(float dmg, Vector2 sourcePos, FoeController attacker = null)
    {
        if (invuln > 0f || RoomDirector.State != GState.Playing) return;

        invuln = 0.5f;

        // the Soul Drain shield takes the hit first
        if (Shield > 0f)
        {
            float absorbed = Mathf.Min(Shield, dmg);
            Shield -= absorbed;
            dmg -= absorbed;
            HudView.Float(transform.position + Vector3.up * 1.2f, "-" + Mathf.RoundToInt(absorbed) + " SHIELD", CombatData.SoulColor);
            if (shieldBurns && attacker != null) attacker.Ignite();      // Fire: the shield burns whoever hit it
            bubbleFlash = 0.15f;
            if (Shield <= 0f) { ShatterBubble(); shieldBurns = false; }
            if (dmg <= 0f) { GameSfx.Play(SoundCue.Impact); return; }
        }

        HudView.Float(transform.position + Vector3.up * 0.9f, "-" + Mathf.RoundToInt(dmg), new Color(1f, 0.35f, 0.35f));

        hp -= dmg;
        if (hp <= 0f)
        {
            hp = 0f;
            RoomDirector.Instance.PlayerDied();
        }
        else GameSfx.Play(SoundCue.Hurt);
    }

    public void Heal(float amount)
    {
        hp = Mathf.Min(maxHp, hp + amount);
        HudView.Float(transform.position + Vector3.up * 0.9f, "+" + Mathf.RoundToInt(amount) + " HP", new Color(0.5f, 1f, 0.6f));
    }
}
