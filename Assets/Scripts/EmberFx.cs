using System.Collections.Generic;
using UnityEngine;

// Ember weapon x element specials (DESIGN.md §7). Batch 1: the Bow (Piercing Shot / Triple Shot / Arrow Rain).
// Rule: Ember weapons never leave the generic poison pool or black hole - their own effects replace them
// (BoltProjectile.noPlace / AreaStrike.noPlace). The generic shock chain still happens unless a special says otherwise.
// All numbers are first-pass (tune in play); they are the constants at the top.
public static class EmberFx
{
    // ---------------- Piercing Shot ----------------
    const float PierceFireLife = 2f, PierceFireDps = 6f;            // burning line along the arrow's path
    const float PierceFireSize = 0.6f;                              // the line's width (x a normal fire patch: radius 0.25)
    const float ElemArrowScale = 1.2f;                              // fire / void Piercing Shot arrows are this much bigger
    const float ArrowTail = 0.56f;                                  // arrow picture: fletching this far behind the tip (x picture scale)
    const float PierceShockSpeed = 1.6f;                            // shock: the arrow flies 1.6x faster, the lightning follows it
    const float PierceFreeze = 1f;                                  // the last enemy pierced is frozen in a block of ice this long
    const float PierceStreakLife = 0.08f;                           // shock: the white streak (the sword's is 0.15 s)
    const float PierceBoltDmg = 0.7f, PierceBoltWidth = 0.45f;      // shock: lightning down the line (x arrow damage, half-width)
    const float PierceChainDmg = 0.35f, PierceChainReach = 2.5f;    // shock: each enemy on the line chains once
    const float PierceCloudRadius = 1.4f, PierceCloudLife = 3f, PierceCloudDps = 5f;
    const float SkewerCarry = 2.5f;                                 // void: pierced enemies are carried this far along the arrow
    const float SkewerHole = 1.4f;                                  // void: the swirling hole on the arrow's tip, units across

    // ---------------- Triple Shot ----------------
    const float TripleBlastRadius = 1.4f, TripleBlastDmg = 0.4f;    // fire: blast on hit (x arrow damage); was r 0.9
    const float ShardDmg = 0.4f, ShardSpread = 15f, ShardSpeed = 11f, ShardLife = 0.35f;   // ice: 3 shards fly on in a cone
    const float ShardSize = 0.7f;                                   // ice: the shard picture (ice-shard-637598), units long
    public const float ClawReach = 5f, ClawHalfAngle = 40f, ClawDmg = 1.5f;   // shock: lightning claw instead of arrows (x arrow damage = 9); fan was +-24
    public const int ClawMaxTargets = 5;
    const int TripleVenom = 2;                                      // poison: venom stacks per arrow
    // void: the arrows fly out, curve together, and burst in a big shadow explosion where they meet (no black hole)
    public const float GatherTurn = 2f, GatherMinDist = 3f, GatherMaxTime = 1.2f;
    public const float GatherBurstRadius = 2.5f, GatherBurstDmg = 4.5f;   // burst damage = 4.5x arrow damage (27)
    public const float GatherBurstScale = 1.9f;                           // the darkboom picture (Arcane Barrage's is ~0.9)

    // ---------------- Arrow Rain ----------------
    const float StormLife = 3f, StormDmg = 8f, StormSize = 1.7f;    // shock: storm cloud (1.7x the normal one), one strike every 0.6 s
    const int AcidVenom = 1;                                        // poison: venom stacks per tick
    const float PillarRadius = 1.1f, PillarDmgMul = 2.5f;           // void: smaller area (normal 1.9), 2.5x damage per tick

    static readonly List<Attr> FrozenA = new List<Attr> { Attr.Frozen };

    public static bool IsEmber(string weapon) { return weapon == "Bow" || weapon == "Dagger" || weapon == "Firearms"; }

    // a single 16x16 picture (Resources/Pixel/Extra/pic_<name>.bytes, a PNG renamed), 1 unit across at scale 1
    static readonly Dictionary<string, Sprite> pics = new Dictionary<string, Sprite>();
    public static Sprite Pic(string name)
    {
        Sprite sp;
        if (pics.TryGetValue(name, out sp)) return sp;
        pics[name] = null;
        TextAsset png = Resources.Load<TextAsset>("Pixel/Extra/pic_" + name);
        if (png == null) return null;
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(png.bytes)) return null;
        tex.filterMode = FilterMode.Point;
        sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width, 0, SpriteMeshType.FullRect);
        pics[name] = sp;
        return sp;
    }

    // ================================================================ Piercing Shot
    public static void PiercingShot(FunctionDef f, BoltProjectile shot, Vector2 origin, Vector2 face)
    {
        Attr e;
        if (shot == null || !KnightFx.Element(f.attrs, out e)) return;
        shot.noPlace = true;
        switch (e)
        {
            case Attr.Fire:     // a bigger, burning arrow; a thin fire line grows behind its tail and follows it
                {
                    shot.ScaleVisual(ElemArrowScale);
                    float tail = ArrowTail * BoltProjectile.ArrowScale * ElemArrowScale;
                    float gap = KnightFx.TightGap * PierceFireSize;
                    Vector2 last = origin;
                    shot.onFly = (b, dt) =>
                    {
                        Vector2 end = (Vector2)b.transform.position - face * tail;          // the arrow's tail
                        if (Vector2.Dot(end - origin, face) <= 0f) return;                 // not past the bow yet
                        while (Vector2.Distance(end, last) >= gap)
                        {
                            last = Vector2.MoveTowards(last, end, gap);
                            GroundPatch.Spawn(last, GroundPatch.Kind.Fire, PierceFireLife, PierceFireDps, true, PierceFireSize);
                        }
                    };
                    break;
                }
            case Attr.Frozen:   // the last enemy it goes through is frozen in a block of ice (the sword's ice block)
                {
                    FoeController lastHit = null;
                    shot.onHitFoe = (b, foe) => lastHit = foe;            // the arrow's last hit ends it -> onEnd right after
                    shot.onEnd = b =>
                    {
                        if (lastHit == null || lastHit.IsDead) return;
                        lastHit.IceBlock(PierceFreeze);
                        PixelFx.Frost(lastHit.transform.position, 8, lastHit.radius);
                    };
                    break;
                }
            case Attr.Shock:    // a fast arrow; where it stops, a white streak runs back along its path, then lightning cracks down it
                {
                    shot.noProcs = true;                                   // the line does the chaining
                    shot.SetSpeed(shot.Speed * PierceShockSpeed);
                    float dmg = f.damage;
                    shot.onEnd = sb => Lightning(origin, sb.transform.position, face, dmg);
                    break;
                }
            case Attr.Poison:   // bursts into a toxic cloud on the first enemy it touches (or where it stops, if it hits none)
                {
                    bool burst = false;
                    shot.onHitFoe = (b, foe) =>
                    {
                        burst = true;
                        ToxicCloud.Spawn(foe.transform.position, PierceCloudRadius, PierceCloudLife, PierceCloudDps);
                        b.End();
                    };
                    shot.onEnd = b => { if (!burst) ToxicCloud.Spawn(b.transform.position, PierceCloudRadius, PierceCloudLife, PierceCloudDps); };
                    break;
                }
            case Attr.Void:     // a bigger arrow with a swirling hole on its tip: it skewers what it goes through and carries it along
                {
                    shot.ScaleVisual(ElemArrowScale);
                    ExtraFx.Play("hole2", shot.transform.position, Vector2.one * SkewerHole / 0.97f, 0f, 14, true, shot.transform);
                    Dictionary<FoeController, float> carried = new Dictionary<FoeController, float>();   // enemy -> distance carried so far
                    shot.onHitFoe = (b, foe) => { if (!carried.ContainsKey(foe)) carried[foe] = 0f; };
                    shot.onFly = (b, dt) =>
                    {
                        if (carried.Count == 0) return;
                        Vector2 p = b.transform.position;
                        float step = b.Velocity.magnitude * dt;
                        foreach (FoeController foe in new List<FoeController>(carried.Keys))
                        {
                            if (foe == null || foe.IsDead || carried[foe] >= SkewerCarry) { carried.Remove(foe); continue; }
                            carried[foe] += step;
                            foe.Pull(p, step * 1.3f);                      // keeps up with the arrow (a boss only half: it slides off)
                            if (Random.value < 0.4f)
                                PixelFx.Dot(foe.transform.position, Random.insideUnitCircle * 0.8f, 0f, 0.25f, ElementProcs.VoidColor,
                                            new Color(0.3f, 0.1f, 0.5f, 0f), 0.1f, 0.03f);
                        }
                    };
                    break;
                }
        }
    }

    // shock Piercing Shot: white streak from the bow to where the arrow stopped, then lightning down the same line
    static void Lightning(Vector2 a, Vector2 far, Vector2 dir, float dmg)
    {
        float len = Vector2.Dot(far - a, dir);
        if (len < 0.5f) return;
        far = a + dir * len;
        KnightFx.Streak(a, far, PierceStreakLife);
        KnightFx.After(PierceStreakLife + 0.02f, () =>
        {
            if (!BeamFx.Flash(a, far, ElementProcs.ShockColor, BeamStyle.Bolt, 0.2f, 1f))
                Zap.Spawn(a, far, ElementProcs.ShockColor);
            foreach (FoeController o in KnightFx.Near((a + far) * 0.5f, len * 0.5f + 1f))
            {
                Vector2 rel = (Vector2)o.transform.position - a;
                float along = Vector2.Dot(rel, dir), side = Mathf.Abs(dir.x * rel.y - dir.y * rel.x);
                if (along < -o.radius || along > len + o.radius || side > PierceBoltWidth + o.radius) continue;
                o.TickDamage(dmg * PierceBoltDmg, Attr.Shock, ElementProcs.ShockColor);
                if (!o.IsDead) KnightFx.Chain(o.transform.position, o, dmg * PierceChainDmg, 1, PierceChainReach);
            }
        });
    }

    // ================================================================ Triple Shot
    public static void TripleShot(FunctionDef f, List<BoltProjectile> shots, Vector2 origin, Vector2 face, FoeController target)
    {
        Attr e;
        if (shots.Count == 0 || !KnightFx.Element(f.attrs, out e)) return;
        foreach (BoltProjectile b in shots) if (b != null) b.noPlace = true;
        switch (e)
        {
            case Attr.Fire:     // each arrow pops a small fiery blast where it hits
                foreach (BoltProjectile b in shots)
                    if (b != null) b.onHitFoe = (s, foe) => KnightFx.Explode(s.transform.position, TripleBlastRadius, f.damage * TripleBlastDmg);
                break;
            case Attr.Frozen:   // the arrow shatters into 3 ice shards that fly on in a small cone
                foreach (BoltProjectile b in shots)
                    if (b != null) b.onHitFoe = (s, foe) => Shards(s.transform.position, s.Velocity, foe, f.damage * ShardDmg);
                break;
            case Attr.Poison:   // venom stacks
                foreach (BoltProjectile b in shots)
                    if (b != null) b.onHitFoe = (s, foe) => foe.AddBeamVenom(TripleVenom);
                break;
            case Attr.Void:     // like the void Arcane Barrage: fly out, curve together, a black hole pulls, then a shadow explosion
                {
                    Vector2 point = target != null && !target.IsDead ? (Vector2)target.transform.position : origin + face * 5f;
                    float d = Vector2.Distance(origin, point);
                    if (d < GatherMinDist) point = origin + (d > 0.01f ? (point - origin) / d : face) * GatherMinDist;
                    ArrowGather.Begin(shots, origin, point, f.damage * GatherBurstDmg);
                    break;
                }
        }
    }

    // shock Triple Shot: no arrows - a forked lightning claw sprays out of the bow instead (true when it did)
    public static bool TripleClaw(FunctionDef f, Vector2 origin, Vector2 face)
    {
        Attr e;
        if (!KnightFx.Element(f.attrs, out e) || e != Attr.Shock) return false;
        LightningClaw.Cast(origin, face, f.damage * ClawDmg, f.attrs);
        return true;
    }

    static void Shards(Vector2 at, Vector2 vel, FoeController broke, float dmg)
    {
        Vector2 dir = vel.sqrMagnitude > 0.0001f ? vel.normalized : Vector2.right;
        PixelFx.Frost(at, 4, 0.3f);
        for (int i = -1; i <= 1; i++)
        {
            Vector2 d = Quaternion.Euler(0f, 0f, i * ShardSpread) * dir;
            BoltProjectile s = BoltProjectile.Create(at, d, ShardSpeed, dmg, FrozenA, 0.1f, true, CombatData.AttrColor(Attr.Frozen), 0, 0f, ShotLook.Orb);
            s.Restyle(Pic("iceshard"), ShardSize, 90f);            // the picture points down: turn it to point where it flies
            s.Ignore(broke);
            s.noPlace = true;
            s.noProcs = true;
            s.SetLife(ShardLife);
        }
    }

    // ================================================================ Arrow Rain
    // returns true when the element version replaced the normal rain (the storm cloud)
    public static bool ArrowRain(FunctionDef f, Vector2 at, Color col)
    {
        Attr e;
        if (!KnightFx.Element(f.attrs, out e)) return false;
        switch (e)
        {
            case Attr.Fire:
                AreaStrike.Spawn(at, f.aoe, f.duration, f.tick, f.damage, f.attrs, col).SetStyle(AreaStrike.Style.Meteors).noPlace = true;
                return true;
            case Attr.Frozen:
                AreaStrike.Spawn(at, f.aoe, f.duration, f.tick, f.damage, f.attrs, col).SetStyle(AreaStrike.Style.Hail).noPlace = true;
                return true;
            case Attr.Shock:    // a storm cloud over the spot that keeps striking
                StormCloud.Spawn(at, StormLife, StormDmg, StormSize);
                return true;
            case Attr.Poison:
                {
                    AreaStrike a = AreaStrike.Spawn(at, f.aoe, f.duration, f.tick, f.damage, f.attrs, col).SetStyle(AreaStrike.Style.Acid);
                    a.noPlace = true;
                    a.venom = AcidVenom;
                    return true;
                }
            case Attr.Void:     // smaller, focused, much harder: a pillar of dark light
                AreaStrike.Spawn(at, PillarRadius, f.duration, f.tick, f.damage * PillarDmgMul, f.attrs, col).SetStyle(AreaStrike.Style.Pillar).noPlace = true;
                return true;
        }
        return false;
    }

    // ================================================================ DAGGER (batch 2)
    // Swing
    const float SwingIceChilledMul = 1.5f, SwingIceFrozenMul = 2.5f;   // ice: crit on a chilled / a frozen enemy (frozen: it's cracked out)
    const int SwingShockEvery = 5;                                      // shock: every 5th swing that connects releases a chain
    const float SwingChainDmg = 1.2f, SwingChainReach = 3.5f;           //   (x swing damage per hop, 3 hops)
    const int SwingChainHops = 3, SwingVenom = 1;                       // poison: venom stacks per hit
    const float SwingPullTo = 1.1f;                                     // void: hit enemies are yanked to this far in front of you
    // Stab
    const float StabBurningMul = 1.5f;                                  // fire: x1.5 on a burning enemy
    const float BlinkCd = 1f, BlinkBehind = 0.7f, BlinkLineDmg = 0.8f, BlinkLineWidth = 0.5f;   // shock: blink stab (at most once a second)
    const int StabVenom = 3;                                            // poison: injection
    const int VoidMarksNeeded = 3;                                      // void: the 3rd mark yanks every marked enemy together
    const float YankTime = 0.25f, YankDmg = 1.5f, YankRadius = 1.6f;    //   (x stab damage, burst radius)
    // Knife Throw
    const float KnifeBlastRadius = 1.2f, KnifeBlastDmg = 1.2f;          // fire: explodes where it lands (x knife damage)
    const int KnifeBounces = 3;                                         // shock: ricochets on to 3 more enemies
    const float KnifeBounceReach = 5f;
    const float KnifeCloudRadius = 1.3f, KnifeCloudLife = 3f, KnifeCloudDps = 5f;
    const float KnifeRiftLife = 1.5f, KnifeRiftDps = 6f, KnifeRiftLen = 1.6f;   // void: a short rift across the throw, then the knife flies back
    const float KnifeReturnDmg = 0.6f;

    static int swingShockN;
    static float blinkReady;
    static readonly List<FoeController> voidMarked = new List<FoeController>();
    static readonly Dictionary<FoeController, SpriteRenderer> markArt = new Dictionary<FoeController, SpriteRenderer>();

    // damage multiplier for one Swing hit before it lands
    public static float SwingHitMul(FunctionDef f, FoeController foe)
    {
        Attr e;
        if (f.kind != FnKind.Arc || !KnightFx.Element(f.attrs, out e) || e != Attr.Frozen) return 1f;
        if (foe.IceBlocked) return 1f;                                  // the ice block's own x3 shatter handles that
        if (foe.Frozen)
        {
            ExtraFx.Play("shatter", foe.transform.position, Vector2.one * 0.7f, 0f, 19, false);
            HudView.Float(foe.transform.position + Vector3.up * (foe.radius + 0.7f), "CRIT!", CombatData.AttrColor(Attr.Frozen));
            foe.Thaw();
            return SwingIceFrozenMul;
        }
        if (foe.Chilled)
        {
            ExtraFx.Play("shatter", foe.transform.position, Vector2.one * 0.45f, 0f, 19, false);
            return SwingIceChilledMul;
        }
        return 1f;
    }

    public static void DaggerSwing(FunctionDef f, List<FoeController> hits, Vector2 pos, Vector2 face, int sweep)
    {
        Attr e;
        if (!KnightFx.Element(f.attrs, out e)) return;
        float faceDeg = Mathf.Atan2(face.y, face.x) * Mathf.Rad2Deg;
        switch (e)
        {
            case Attr.Fire:     // the sword's two-tone fire slash (SwingFx) with flames along the sweep
                KnightFx.FlameArc(pos, faceDeg, f.arc, f.reach, sweep);
                foreach (FoeController h in hits) if (h != null && !h.IsDead) h.Ignite(0.8f);
                break;
            case Attr.Shock:    // every 5th swing that connects: a chain from the first enemy cut
                if (hits.Count == 0 || ++swingShockN < SwingShockEvery) break;
                swingShockN = 0;
                {
                    FoeController first = hits[0];
                    if (first != null) KnightFx.Chain(first.transform.position, first, f.damage * SwingChainDmg, SwingChainHops, SwingChainReach);
                }
                break;
            case Attr.Poison:
                foreach (FoeController h in hits) if (h != null && !h.IsDead) h.AddBeamVenom(SwingVenom);
                break;
            case Attr.Void:     // the enemies cut are yanked in front of you
                {
                    Vector2 to = pos + face * SwingPullTo;
                    foreach (FoeController h in hits)
                    {
                        if (h == null || h.IsDead) continue;
                        Vector2 from = h.transform.position;
                        h.Pull(to, Vector2.Distance(from, to));
                        for (int i = 0; i < 4; i++)
                            PixelFx.Dot(Vector2.Lerp(from, to, Random.value), Random.insideUnitCircle * 0.6f, 0f, 0.3f, ElementProcs.VoidColor,
                                        new Color(0.2f, 0.05f, 0.35f, 0f), 0.12f, 0.03f);
                    }
                    break;
                }
        }
    }

    // damage multiplier for one Stab hit before it lands
    public static float StabHitMul(FunctionDef f, FoeController foe)
    {
        Attr e;
        if (f.kind != FnKind.Thrust || !KnightFx.Element(f.attrs, out e) || e != Attr.Fire || !foe.Burning) return 1f;
        PixelFx.Embers(foe.transform.position, 4, 0.3f);
        return StabBurningMul;
    }

    public static void DaggerStab(HeroController hero, FunctionDef f, List<FoeController> hits, Vector2 pos, Vector2 face)
    {
        Attr e;
        if (!KnightFx.Element(f.attrs, out e)) return;
        switch (e)
        {
            case Attr.Frozen:   // the sword thrust's rule: 3 stabs freeze an enemy in a block of ice; the next hit shatters it (x3)
                foreach (FoeController h in hits)
                {
                    if (h == null || h.IsDead) continue;
                    int n = h.AddSwordIce();
                    if (n > 0) PixelFx.Frost(h.transform.position, 2, h.radius);
                    if (n >= 3) h.IceBlock();
                }
                break;
            case Attr.Shock:    // blink stab: dash through to the far side of the target, a lightning line left behind
                {
                    if (hits.Count == 0 || Time.time < blinkReady || hero == null) break;
                    FoeController t = hits[0];
                    if (t == null) break;
                    blinkReady = Time.time + BlinkCd;
                    Vector2 from = hero.transform.position;
                    Vector2 to = (Vector2)t.transform.position + face * (t.radius + BlinkBehind);
                    hero.WarpTo(to, 0.2f);
                    to = hero.transform.position;
                    if (!BeamFx.Flash(from, to, ElementProcs.ShockColor, BeamStyle.Bolt, 0.25f, 1f)) Zap.Spawn(from, to, ElementProcs.ShockColor);
                    ExtraFx.Play("blinkout", from, Vector2.one * 0.5f, 0f, 18, false);
                    Vector2 d = to - from;
                    float len = d.magnitude;
                    if (len < 0.1f) break;
                    Vector2 dir = d / len;
                    foreach (FoeController o in KnightFx.Near((from + to) * 0.5f, len * 0.5f + 1f))
                    {
                        Vector2 rel = (Vector2)o.transform.position - from;
                        float along = Vector2.Dot(rel, dir), side = Mathf.Abs(dir.x * rel.y - dir.y * rel.x);
                        if (along < -o.radius || along > len + o.radius || side > BlinkLineWidth + o.radius) continue;
                        o.TickDamage(f.damage * BlinkLineDmg, Attr.Shock, ElementProcs.ShockColor);
                    }
                    break;
                }
            case Attr.Poison:   // injection
                foreach (FoeController h in hits) if (h != null && !h.IsDead) h.AddBeamVenom(StabVenom);
                break;
            case Attr.Void:     // each stab marks what it hits; the 3rd mark yanks every marked enemy together, then a dark burst
                {
                    voidMarked.RemoveAll(m => m == null || m.IsDead);
                    int placed = 0;
                    foreach (FoeController h in hits)
                    {
                        if (h == null || h.IsDead) continue;
                        voidMarked.Add(h);
                        placed++;
                        SpriteRenderer art;
                        if (!markArt.TryGetValue(h, out art) || art == null)
                        {
                            art = ExtraFx.Play("bicon_void", (Vector2)h.transform.position + Vector2.up * (h.radius + 0.45f), Vector2.one * 0.4f, 0f, 22, true, h.transform);
                            if (art != null) markArt[h] = art;
                        }
                    }
                    if (placed > 0) HudView.Float(hits[0].transform.position + Vector3.up * (hits[0].radius + 0.9f),
                                                  "MARK " + Mathf.Min(voidMarked.Count, VoidMarksNeeded) + "/" + VoidMarksNeeded, ElementProcs.VoidColor);
                    if (voidMarked.Count < VoidMarksNeeded) break;
                    List<FoeController> group = new List<FoeController>();
                    foreach (FoeController m in voidMarked) if (!group.Contains(m)) group.Add(m);
                    voidMarked.Clear();
                    foreach (FoeController m in group)
                    {
                        SpriteRenderer art;
                        if (markArt.TryGetValue(m, out art) && art != null) Object.Destroy(art.gameObject);
                        markArt.Remove(m);
                    }
                    Yank.Begin(group, f.damage * YankDmg, YankTime, YankRadius);
                    break;
                }
        }
    }

    public static void KnifeThrow(FunctionDef f, BoltProjectile knife, Transform hero)
    {
        if (knife == null) return;
        knife.noPlace = true;                                           // Ember: no generic poison pool / black hole
        Attr e;
        if (!KnightFx.Element(f.attrs, out e)) return;
        switch (e)
        {
            case Attr.Fire:     // explodes where it lands
                knife.onEnd = b => KnightFx.Explode(b.transform.position, KnifeBlastRadius, f.damage * KnifeBlastDmg);
                break;
            case Attr.Frozen:   // breaks into 3 ice shards that fly on
                knife.onHitFoe = (b, foe) => Shards(b.transform.position, b.Velocity, foe, f.damage * ShardDmg);
                break;
            case Attr.Shock:    // ricochets on to the nearest enemy it hasn't hit, 3 times
                {
                    int bounces = 0;
                    HashSet<FoeController> done = new HashSet<FoeController>();
                    knife.TurnWithFlight();                             // the knife points where it ricochets
                    knife.onHitFoe = (b, foe) =>
                    {
                        done.Add(foe);
                        if (bounces >= KnifeBounces) return;
                        FoeController next = null; float best = KnifeBounceReach;
                        foreach (FoeController o in FoeController.All)
                        {
                            if (o == null || o.IsDead || done.Contains(o)) continue;
                            float d = Vector2.Distance(foe.transform.position, o.transform.position);
                            if (d < best) { best = d; next = o; }
                        }
                        if (next == null) return;
                        bounces++;
                        b.SetPierce(b.PierceLeft + 1);                  // keeps flying after this hit
                        b.SetHoming(next);
                        b.Steer((Vector2)next.transform.position - (Vector2)b.transform.position);
                        PixelFx.Dot(b.transform.position, Vector2.zero, 0f, 0.15f, Color.white, new Color(0.5f, 0.7f, 1f, 0f), 0.5f, 0.05f);
                    };
                    break;
                }
            case Attr.Poison:   // a toxic cloud where it lands
                knife.onEnd = b => ToxicCloud.Spawn(b.transform.position, KnifeCloudRadius, KnifeCloudLife, KnifeCloudDps);
                break;
            case Attr.Void:     // a small rift opens across the throw where it lands (pulls in), and the knife flies back to you
                knife.onEnd = b =>
                {
                    Vector2 p = b.transform.position, v = b.Velocity;
                    Vector2 across = v.sqrMagnitude > 0.0001f ? new Vector2(-v.y, v.x).normalized : Vector2.up;
                    for (int i = -1; i <= 1; i++)
                        GroundPatch.Spawn(p + across * (i * KnifeRiftLen / 3f), GroundPatch.Kind.Rift, KnifeRiftLife, KnifeRiftDps);
                    if (hero == null) return;
                    Vector2 home = (Vector2)hero.position - p;
                    BoltProjectile back = BoltProjectile.Create(p, home, f.speed, f.damage * KnifeReturnDmg, f.attrs, f.radius, true,
                                                                ElementProcs.VoidColor, 99, 0f, ShotLook.Knife);
                    back.noPlace = true;
                    back.ReturnTo(hero);
                };
                break;
        }
    }

    // ================================================================ FIREARMS (batch 3)
    // Revolver (the 6th shot already does x2)
    const float SixthBlastRadius = 1f, SixthBlastDmg = 0.6f;            // fire: the 6th shot explodes (x its damage)
    const float SixthFreeze = 1f;                                       // ice: the 6th shot freezes (ice block)
    const float RailDmg = 1.5f, RailWidth = 0.35f;                      // shock: the 6th shot is a railgun line across the room
    public const float PlagueTime = 2f, PlagueReach = 4f, PlagueCloudRadius = 1.3f, PlagueCloudLife = 3f, PlagueCloudDps = 5f;
    public const int PlagueJumps = 3;                                   // poison: a plague jumps on at most 3 times
    public const float SunRadius = 1.5f, SunLife = 3f, SunDps = 6f;     // void: a dark sunburst stuck on the enemy
    // Explode
    public const float MineDmg = 1.5f, MineRadius = 2.2f, MineLife = 10f, MineArm = 0.4f, MineTrigger = 0.8f;   // radius was 1.8
    public const int MineMax = 3;                                       // fire: landmines (the oldest goes off when a 4th is laid)
    public const float MineSpacing = 1.2f;                              // fire: a new mine only once you've walked this far from the last one
    public const float MineBoomScale = 1.2f, MinePillarScale = 1.2f;    // the big explosion / flame pillar pictures (were 0.8 / 0.9)
    const float GrenadeFreeze = 1.2f, GrenadeStun = 0.8f;
    const float GasRadius = 1.8f, GasLife = 4f, GasDps = 6f;
    const float SingRadius = 1.8f, SingTime = 1.2f, SingPull = 4f, SingDmg = 1.5f;
    const float SingBurstRadius = 2.2f, SingBurstScale = 1.8f;          // the final shadow explosion (was r 1.8, picture 1.1)
    // Bomber
    const float LineLife = 3f, LineFireDps = 6f, LineFrostDps = 3f, LineHalf = 0.6f;   // fire / ice: a burning / frozen line under the bombs
    const float BomberStormLife = 3f, BomberStormDmg = 10f, BomberStormSize = 1.8f, BomberStormGap = 0.3f, BomberStormTravel = 2.4f;
    public const float ThornsDmg = 10f, ThornsPoison = 4f, ThornsWidth = 1.3f;        // poison: thorns along the row - first hit, then poisoned (width was 0.7)
    public const float ThornsExtend = 1f, ThornsThick = 1.6f;                         //   the row reaches 1 unit past the end bombs; the thorns are drawn 1.6x taller
    public const float ThornsLife = 4f, ThornsDps = 8f;                               //   they stay 4 s, hurting (8 dps) and poisoning what stands in them
    public const float CrashDmg = 2.5f, CrashRadius = 2.2f;                            // void: the airship's crash (x bomb damage)

    static readonly List<Attr> ShockOnly = new List<Attr> { Attr.Shock };

    public static void RevolverShot(FunctionDef f, BoltProjectile b, bool sixth)
    {
        if (b == null) return;
        b.noPlace = true;                                               // Ember: no generic poison pool / black hole
        Attr e;
        if (!sixth || !KnightFx.Element(f.attrs, out e)) return;        // shots 1-5: the element itself (burn / chill / ...) is enough
        switch (e)
        {
            case Attr.Fire:
                b.onEnd = s => KnightFx.Explode(s.transform.position, SixthBlastRadius, f.damage * SixthBlastDmg);
                break;
            case Attr.Frozen:
                b.onHitFoe = (s, foe) => foe.IceBlock(SixthFreeze);
                break;
            case Attr.Poison:   // plague round
                b.onHitFoe = (s, foe) => Plague.Infect(foe, PlagueJumps);
                break;
            case Attr.Void:     // a dark sunburst sticks to the enemy and hurts everything around it
                b.onHitFoe = (s, foe) => StuckSun.Stick(foe);
                break;
        }
    }

    // shock 6th shot: a railgun line from the muzzle to the wall (true when it fired)
    public static bool Railgun(FunctionDef f, Vector2 muzzle, Vector2 face)
    {
        Attr e;
        if (!KnightFx.Element(f.attrs, out e) || e != Attr.Shock) return false;
        Vector2 c = RoomDirector.Center;
        float hx = RoomDirector.RoomW / 2f, hy = RoomDirector.RoomH / 2f, len = 40f;
        if (Mathf.Abs(face.x) > 0.001f) len = Mathf.Min(len, ((face.x > 0f ? c.x + hx : c.x - hx) - muzzle.x) / face.x);
        if (Mathf.Abs(face.y) > 0.001f) len = Mathf.Min(len, ((face.y > 0f ? c.y + hy : c.y - hy) - muzzle.y) / face.y);
        len = Mathf.Max(1f, len);
        Vector2 end = muzzle + face * len;
        KnightFx.Streak(muzzle, end, 0.12f);
        if (!BeamFx.Flash(muzzle, end, ElementProcs.ShockColor, BeamStyle.Bolt, 0.3f, 1.4f)) Zap.Spawn(muzzle, end, ElementProcs.ShockColor);
        PixelFx.MuzzleFlash(muzzle, face);
        RoomDirector.Shake(0.08f, 0.12f);
        foreach (FoeController o in KnightFx.Near((muzzle + end) * 0.5f, len * 0.5f + 1f))
        {
            Vector2 rel = (Vector2)o.transform.position - muzzle;
            float along = Vector2.Dot(rel, face), side = Mathf.Abs(face.x * rel.y - face.y * rel.x);
            if (along < -o.radius || along > len + o.radius || side > RailWidth + o.radius) continue;
            o.TickDamage(f.damage * RailDmg, Attr.Shock, ElementProcs.ShockColor);
            ExtraFx.Play("zaphitv", o.transform.position, Vector2.one * 0.6f, 0f, 19, false);
        }
        return true;
    }

    // fire Explode: no throw - a landmine is laid under your feet (true = handled). Standing still lays no new one:
    // a mine only once you've walked 1.2 units from the last one, so they line the path you walk
    static Vector2 lastMine = new Vector2(1e6f, 1e6f);
    public static bool FootMine(FunctionDef f, Vector2 feet)
    {
        Attr e;
        if (!KnightFx.Element(f.attrs, out e) || e != Attr.Fire) return false;
        if (Vector2.Distance(feet, lastMine) < MineSpacing && Landmine.AnyLaid) return true;
        lastMine = feet;
        Landmine.Plant(feet, f.damage * MineDmg);
        return true;
    }

    // Explode: the grenade decides what happens when it lands
    public static void Grenade(FunctionDef f, BombThrow bt, Color col)
    {
        if (bt == null) return;
        bt.noPlace = true;
        Attr e;
        if (!KnightFx.Element(f.attrs, out e)) return;
        switch (e)
        {
            case Attr.Frozen:   // freeze grenade: everything in the blast is frozen
                bt.onLand = at =>
                {
                    Blast b = Blast.Spawn(at, f.aoe, f.delay, f.damage, f.attrs, col);
                    b.noPlace = true; b.freeze = GrenadeFreeze;
                    BombThrow.SitBomb(at, f.delay);
                    KnightFx.After(f.delay, () => PixelFx.Frost(at, 14, f.aoe));
                };
                break;
            case Attr.Shock:    // the shock chant's magic circle and lightning; everything in it is stunned
                bt.onLand = at =>
                {
                    Blast b = Blast.Spawn(at, f.aoe, Mathf.Max(f.delay, 0.4f), f.damage, ShockOnly, ElementProcs.ShockColor);
                    b.noPlace = true; b.stun = GrenadeStun;
                };
                break;
            case Attr.Poison:   // gas grenade
                bt.onLand = at =>
                {
                    Blast.Spawn(at, f.aoe, f.delay, f.damage, f.attrs, col).noPlace = true;
                    BombThrow.SitBomb(at, f.delay);
                    KnightFx.After(f.delay, () => ToxicCloud.Spawn(at, GasRadius, GasLife, GasDps));
                };
                break;
            case Attr.Void:     // singularity: pulls for 1.2 s, then bursts
                bt.onLand = at =>
                {
                    BlackHole.Spawn(at, SingRadius, SingTime, SingPull);
                    float dmg = f.damage * SingDmg;
                    KnightFx.After(SingTime, () =>
                    {
                        ExtraFx.Play("darkboom", at + Vector2.down * 0.45f * SingBurstScale, Vector2.one * SingBurstScale, 0f, 21, false);
                        RoomDirector.Shake(0.1f, 0.18f);
                        foreach (FoeController o in KnightFx.Near(at, SingBurstRadius)) o.TickDamage(dmg, Attr.Void, ElementProcs.VoidColor);
                    });
                };
                break;
        }
    }

    // void Bomber: the airship is the plane; shock Bomber: the cloud is called straight in - no plane shadow for either
    public static bool OwnPlane(FunctionDef f) { Attr e; return KnightFx.Element(f.attrs, out e) && (e == Attr.Void || e == Attr.Shock); }

    // Bomber: true when the element version replaced the row of bombs (shock / poison / void)
    public static bool Bomber(FunctionDef f, Vector2 rowA, Vector2 rowB, Vector2 flyFrom, Vector2 flyTo, Color col)
    {
        Attr e;
        if (!KnightFx.Element(f.attrs, out e)) return false;
        Vector2 d = rowB - rowA;
        Vector2 dir = d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.right;
        switch (e)
        {
            case Attr.Fire:     // the normal bombs, and a burning line grows under them as they go off
            case Attr.Frozen:   // the normal bombs, and an ice carpet
                {
                    GroundPatch.Kind k = e == Attr.Fire ? GroundPatch.Kind.Fire : GroundPatch.Kind.Frost;
                    float dps = e == Attr.Fire ? LineFireDps : LineFrostDps;
                    for (int i = 0; i < f.count; i++)
                    {
                        Vector2 c = rowA + dir * (f.spread * i);
                        KnightFx.After(f.delay + f.tick * i, () =>
                        {
                            for (float o = -LineHalf; o <= LineHalf + 0.01f; o += KnightFx.TightGap)
                                GroundPatch.Spawn(c + dir * o, k, LineLife, dps);
                        });
                    }
                    return false;
                }
            case Attr.Shock:    // a big storm cloud is called in right away and travels along the row, striking as it goes
                StormCloud.Spawn(rowA, BomberStormLife, BomberStormDmg, BomberStormSize).Travel(rowB, BomberStormTravel, BomberStormGap);
                return true;
            case Attr.Poison:   // the plane drops a seed pouch; poison thorns burst out along the row
                SeedDrop.Begin((rowA + rowB) * 0.5f, rowA, rowB, f.delay);
                return true;
            case Attr.Void:     // a black hole opens on the row; it closes early, the airship can't cross, crashes and explodes
                AirshipCrash.Begin(flyFrom, (rowA + rowB) * 0.5f, f.damage * CrashDmg);
                return true;
        }
        return false;
    }
}

// Shock Triple Shot: a lightning claw. One thick trunk shoots out of the bow and forks into thin jagged branches, one
// reaching each enemy inside the fan (up to 5), plus 3 loose ones. Drawn as pixel art on the fly (16 px per unit,
// a 1-2 px blue-white core with a 1 px blue glow, like the chain lightning), redrawn 3 times in 0.25 s so it crackles. Each enemy in the fan
// takes one hit (Shock, so the generic chain still jumps on).
public class LightningClaw : MonoBehaviour
{
    const int PPU = 16, Frames = 3, Extra = 3;
    const float Life = 0.25f, Back = 0.3f;                       // picture: starts 0.3 units behind the bow
    static float Wide { get { return 2f * EmberFx.ClawReach * Mathf.Sin(EmberFx.ClawHalfAngle * Mathf.Deg2Rad) + 1.4f; } }   // tall enough for the fan
    static readonly Color32 Core = new Color32(235, 250, 255, 255), Glow = new Color32(80, 150, 255, 150), Clear = new Color32(0, 0, 0, 0);
    static readonly List<Attr> ShockA = new List<Attr> { Attr.Shock };

    readonly List<Vector2> targets = new List<Vector2>();        // enemies' positions in the claw's own frame (x = forward)
    SpriteRenderer sr;
    Texture2D tex;
    Color32[] px;
    int w, h, frame;
    float t;

    public static void Cast(Vector2 origin, Vector2 face, float dmg, List<Attr> attrs)
    {
        face = face.sqrMagnitude > 0.0001f ? face.normalized : Vector2.right;
        float ang = Mathf.Atan2(face.y, face.x) * Mathf.Rad2Deg;
        LightningClaw c = new GameObject("LightningClaw").AddComponent<LightningClaw>();
        c.transform.position = origin;
        c.transform.rotation = Quaternion.Euler(0f, 0f, ang);

        // who is inside the fan: nearest first, up to 5
        List<FoeController> inFan = new List<FoeController>();
        foreach (FoeController f in FoeController.All)
        {
            if (f == null || f.IsDead) continue;
            Vector2 rel = (Vector2)f.transform.position - origin;
            if (rel.magnitude > EmberFx.ClawReach + f.radius) continue;
            if (Vector2.Angle(face, rel) > EmberFx.ClawHalfAngle + Mathf.Rad2Deg * Mathf.Atan2(f.radius, Mathf.Max(0.5f, rel.magnitude))) continue;
            inFan.Add(f);
        }
        inFan.Sort((a, b) => Vector2.Distance(origin, a.transform.position).CompareTo(Vector2.Distance(origin, b.transform.position)));
        if (inFan.Count > EmberFx.ClawMaxTargets) inFan.RemoveRange(EmberFx.ClawMaxTargets, inFan.Count - EmberFx.ClawMaxTargets);
        Quaternion toLocal = Quaternion.Euler(0f, 0f, -ang);
        foreach (FoeController f in inFan)
        {
            Vector2 local = toLocal * ((Vector2)f.transform.position - origin);
            local.x = Mathf.Min(local.x, EmberFx.ClawReach);
            local.y = Mathf.Clamp(local.y, -Wide / 2f + 0.2f, Wide / 2f - 0.2f);
            c.targets.Add(local);
        }

        c.Build();
        RoomDirector.Shake(0.04f, 0.08f);
        bool placeWas = ElementProcs.NoPlace;
        ElementProcs.NoPlace = true;                                   // Ember: no generic pool / black hole
        foreach (FoeController f in inFan) if (f != null && !f.IsDead) f.Damage(dmg, attrs != null ? attrs : ShockA);
        ElementProcs.NoPlace = placeWas;
    }

    void Build()
    {
        w = Mathf.CeilToInt((EmberFx.ClawReach + Back + 0.7f) * PPU);
        h = Mathf.CeilToInt(Wide * PPU);
        px = new Color32[w * h];
        tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 19;
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(Back / (w / (float)PPU), 0.5f), PPU, 0, SpriteMeshType.FullRect);
        Draw();
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        if (t >= Life) { Destroy(gameObject); return; }
        int f = Mathf.Min(Frames - 1, (int)(t / (Life / Frames)));
        if (f != frame) { frame = f; Draw(); }
        Color c = sr.color; c.a = t > Life * 0.66f ? 0.6f : 1f; sr.color = c;     // the last frame is fainter
    }

    void OnDestroy() { if (sr != null && sr.sprite != null) Destroy(sr.sprite); if (tex != null) Destroy(tex); }

    // ---------------- drawing ----------------
    void Draw()
    {
        for (int i = 0; i < px.Length; i++) px[i] = Clear;
        List<KeyValuePair<List<Vector2>, int>> lines = new List<KeyValuePair<List<Vector2>, int>>();
        float len = EmberFx.ClawReach, half = EmberFx.ClawHalfAngle;

        // trunk: straight ahead, a little wandering, ~60% of the reach, 2 px thick
        List<Vector2> trunk = Jag(Vector2.zero, new Vector2(len * 0.62f, Random.Range(-0.2f, 0.2f)), 0.28f, 0.14f);
        lines.Add(new KeyValuePair<List<Vector2>, int>(trunk, 2));

        List<Vector2> ends = new List<Vector2>(targets);
        for (int i = 0; i < Extra; i++)
        {
            float a = Random.Range(-half, half) * Mathf.Deg2Rad, r = len * Random.Range(0.75f, 0.95f);
            ends.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
        }
        foreach (Vector2 e in ends)
        {
            // branches toward the sides leave the trunk earlier
            float side = Mathf.Abs(Mathf.Atan2(e.y, e.x) * Mathf.Rad2Deg);
            float frac = Mathf.Max(0.2f, 0.75f - side / half * 0.5f) + Random.Range(-0.1f, 0.1f);
            Vector2 s = At(trunk, frac);
            List<Vector2> br = Jag(s, e, 0.26f, 0.16f);
            lines.Add(new KeyValuePair<List<Vector2>, int>(br, 1));
            if (Random.value < 0.8f)    // a twig
            {
                Vector2 q = At(br, Random.Range(0.3f, 0.7f));
                float ba = Mathf.Atan2(e.y - s.y, e.x - s.x) + (Random.value < 0.5f ? -1f : 1f) * Random.Range(30f, 55f) * Mathf.Deg2Rad;
                lines.Add(new KeyValuePair<List<Vector2>, int>(Jag(q, q + new Vector2(Mathf.Cos(ba), Mathf.Sin(ba)) * Random.Range(0.4f, 0.9f), 0.2f, 0.08f), 1));
            }
        }
        Vector2 tip = trunk[trunk.Count - 1];                         // the trunk's end forks in two small prongs
        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            float ba = sgn * Random.Range(15f, 35f) * Mathf.Deg2Rad;
            lines.Add(new KeyValuePair<List<Vector2>, int>(Jag(tip, tip + new Vector2(Mathf.Cos(ba), Mathf.Sin(ba)) * Random.Range(0.6f, 1.1f), 0.2f, 0.08f), 1));
        }

        bool[] core = new bool[w * h];
        foreach (KeyValuePair<List<Vector2>, int> l in lines)
            for (int i = 1; i < l.Key.Count; i++) Line(core, l.Key[i - 1], l.Key[i], l.Value);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (core[i]) { px[i] = Core; continue; }
                if ((x > 0 && core[i - 1]) || (x < w - 1 && core[i + 1]) || (y > 0 && core[i - w]) || (y < h - 1 && core[i + w])) px[i] = Glow;
            }
        tex.SetPixels32(px);
        tex.Apply();
    }

    // a jagged line from a to b: points every `step` units, pushed sideways up to `amp`
    static List<Vector2> Jag(Vector2 a, Vector2 b, float step, float amp)
    {
        List<Vector2> pts = new List<Vector2> { a };
        Vector2 d = b - a;
        float L = d.magnitude;
        if (L < 0.01f) { pts.Add(b); return pts; }
        Vector2 n = new Vector2(-d.y, d.x) / L;
        int count = Mathf.Max(2, (int)(L / step));
        for (int i = 1; i < count; i++) pts.Add(a + d * (i / (float)count) + n * Random.Range(-amp, amp));
        pts.Add(b);
        return pts;
    }

    static Vector2 At(List<Vector2> pts, float frac)
    {
        int i = Mathf.Clamp((int)(frac * (pts.Count - 1)), 1, Mathf.Max(1, pts.Count - 2));
        return pts[Mathf.Min(i, pts.Count - 1)];
    }

    // a pixel line (Bresenham) in the claw's frame; width 2 also fills the pixel above
    void Line(bool[] core, Vector2 a, Vector2 b, int width)
    {
        int x0 = Mathf.RoundToInt((a.x + Back) * PPU), y0 = Mathf.RoundToInt(a.y * PPU + h / 2f);
        int x1 = Mathf.RoundToInt((b.x + Back) * PPU), y1 = Mathf.RoundToInt(b.y * PPU + h / 2f);
        int dx = Mathf.Abs(x1 - x0), dy = -Mathf.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy;
        while (true)
        {
            Plot(core, x0, y0);
            if (width > 1) Plot(core, x0, y0 + 1);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }

    void Plot(bool[] core, int x, int y) { if (x >= 0 && x < w && y >= 0 && y < h) core[y * w + x] = true; }
}

// Void Triple Shot: the arrows fly out normally, then curve in to one point. When they have all arrived (or after
// 1.2 s), a big shadow explosion bursts there.
public class ArrowGather : MonoBehaviour
{
    readonly List<BoltProjectile> arrows = new List<BoltProjectile>();
    Vector2 origin, point;
    float burstDmg, t;

    public static void Begin(List<BoltProjectile> shots, Vector2 origin, Vector2 point, float burstDmg)
    {
        ArrowGather g = new GameObject("ArrowGather").AddComponent<ArrowGather>();
        g.origin = origin; g.point = point; g.burstDmg = burstDmg;
        g.transform.position = point;
        foreach (BoltProjectile b in shots) if (b != null) { b.SetPierce(99); g.arrows.Add(b); }   // they go through enemies on the way
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;
        float turnAfter = Mathf.Min(EmberFx.GatherTurn, Vector2.Distance(origin, point) * 0.45f);
        bool flying = false;
        foreach (BoltProjectile b in arrows)
        {
            if (b == null) continue;
            Vector2 p = b.transform.position, to = point - p;
            if (to.magnitude < 0.4f) { b.End(); continue; }
            flying = true;
            if (Vector2.Distance(origin, p) < turnAfter) continue;                    // the straight part
            b.Steer(Vector2.Lerp(b.Velocity.normalized, to.normalized, Mathf.Clamp01(dt * 12f)));
        }
        if (flying && t < EmberFx.GatherMaxTime) return;

        foreach (BoltProjectile b in arrows) if (b != null) b.End();
        float k = EmberFx.GatherBurstScale;
        ExtraFx.Play("darkboom", point + Vector2.down * 0.6f * k, Vector2.one * k, 0f, 21, false);   // the picture's pivot is low
        RoomDirector.Shake(0.1f, 0.18f);
        foreach (FoeController f in KnightFx.Near(point, EmberFx.GatherBurstRadius)) f.TickDamage(burstDmg, Attr.Void, ElementProcs.VoidColor);
        Destroy(gameObject);
    }
}

// void Dagger Stab: every marked enemy is dragged to the group's middle for a moment, then a dark burst hits them all
public class Yank : MonoBehaviour
{
    List<FoeController> group;
    float dmg, time, radius, t;
    Vector2 center;

    public static void Begin(List<FoeController> group, float dmg, float time, float radius)
    {
        Yank y = new GameObject("VoidYank").AddComponent<Yank>();
        y.group = group; y.dmg = dmg; y.time = time; y.radius = radius;
        Vector2 sum = Vector2.zero; int n = 0;
        foreach (FoeController f in group) if (f != null && !f.IsDead) { sum += (Vector2)f.transform.position; n++; }
        y.center = n > 0 ? sum / n : Vector2.zero;
        if (n == 0) Destroy(y.gameObject);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;
        foreach (FoeController f in group)
        {
            if (f == null || f.IsDead) continue;
            f.Pull(center, 14f * dt);
            if (Random.value < 0.5f)
                PixelFx.Dot(f.transform.position, ((Vector2)center - (Vector2)f.transform.position) * 2f, 0f, 0.2f, ElementProcs.VoidColor,
                            new Color(0.2f, 0.05f, 0.35f, 0f), 0.12f, 0.03f);
        }
        if (t < time) return;
        ExtraFx.Play("darkboom", center + Vector2.down * 0.45f, Vector2.one * 0.8f, 0f, 21, false);
        RoomDirector.Shake(0.06f, 0.12f);
        foreach (FoeController f in KnightFx.Near(center, radius)) f.TickDamage(dmg, Attr.Void, ElementProcs.VoidColor);
        Destroy(gameObject);
    }
}

// ======================================================================== Firearms pieces

// poison Revolver: the plague round. 2 s after it is planted (or when the enemy dies first) the enemy bursts into a toxic
// cloud and the plague jumps to the nearest enemy that doesn't have it, up to 3 times.
public class Plague : MonoBehaviour
{
    static readonly HashSet<FoeController> sick = new HashSet<FoeController>();
    FoeController foe;
    int jumpsLeft;
    float t;
    Vector2 last;

    public static void Infect(FoeController foe, int jumpsLeft)
    {
        if (foe == null || foe.IsDead || sick.Contains(foe)) return;
        Plague p = new GameObject("Plague").AddComponent<Plague>();
        p.foe = foe; p.jumpsLeft = jumpsLeft; p.last = foe.transform.position;
        p.transform.position = p.last;                           // before the icon is attached, so it sits above the enemy
        sick.Add(foe);
        ExtraFx.Play("bicon_poison", (Vector2)foe.transform.position + Vector2.up * (foe.radius + 0.45f), Vector2.one * 0.4f, 0f, 22, true, p.transform);
        HudView.Float(foe.transform.position + Vector3.up * (foe.radius + 0.9f), "PLAGUE", CombatData.AttrColor(Attr.Poison));
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        bool alive = foe != null && !foe.IsDead;
        if (alive)
        {
            last = foe.transform.position;
            transform.position = last;
            foe.Poison(0.5f);
            if (Random.value < 0.25f)
                PixelFx.Dot(last + Random.insideUnitCircle * foe.radius, new Vector2(0f, -0.6f), 0f, 0.4f,
                            new Color(0.6f, 1f, 0.3f), new Color(0.3f, 0.6f, 0.1f, 0f), 0.08f, 0.04f);
            if (t < EmberFx.PlagueTime) return;
        }
        ToxicCloud.Spawn(last, EmberFx.PlagueCloudRadius, EmberFx.PlagueCloudLife, EmberFx.PlagueCloudDps);
        if (foe != null) sick.Remove(foe);
        if (jumpsLeft > 0)
        {
            FoeController next = null; float best = EmberFx.PlagueReach;
            foreach (FoeController o in FoeController.All)
            {
                if (o == null || o.IsDead || o == foe || sick.Contains(o)) continue;
                float d = Vector2.Distance(last, o.transform.position);
                if (d < best) { best = d; next = o; }
            }
            if (next != null)
            {
                PixelFx.Dot(last, ((Vector2)next.transform.position - last) * 3f, 0f, 0.3f, new Color(0.6f, 1f, 0.3f), new Color(0.3f, 0.6f, 0.1f, 0f), 0.14f, 0.05f);
                Infect(next, jumpsLeft - 1);
            }
        }
        Destroy(gameObject);
    }

    void OnDestroy() { if (foe != null) sick.Remove(foe); }
}

// void Revolver: a dark sunburst stuck on the enemy (it stays where the enemy died); hurts everything around it for 3 s
public class StuckSun : MonoBehaviour
{
    FoeController foe;
    float t, tickT;
    SpriteRenderer art;

    public static void Stick(FoeController foe)
    {
        if (foe == null) return;
        StuckSun s = new GameObject("StuckSun").AddComponent<StuckSun>();
        s.foe = foe;
        s.transform.position = foe.transform.position;
        s.art = ExtraFx.Play("sunburst", foe.transform.position, Vector2.one * (EmberFx.SunRadius * 2f / 2.47f), 0f, 18, true, s.transform);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;
        if (foe != null && !foe.IsDead) transform.position = foe.transform.position;
        if (art != null) art.color = new Color(1f, 1f, 1f, Mathf.Clamp01((EmberFx.SunLife - t) / 0.4f));
        if (t >= EmberFx.SunLife) { Destroy(gameObject); return; }
        if ((tickT -= dt) > 0f) return;
        tickT = 0.25f;
        foreach (FoeController f in KnightFx.Near(transform.position, EmberFx.SunRadius))
            f.TickDamage(EmberFx.SunDps * 0.25f, Attr.Void, ElementProcs.VoidColor);
    }
}

// fire Explode: a landmine. Armed after 0.4 s; an enemy stepping on it (or 10 s passing) sets it off: a big explosion
// and a pillar of flame. At most 3 lie around at once - laying a 4th sets off the oldest.
public class Landmine : MonoBehaviour
{
    static readonly List<Landmine> laid = new List<Landmine>();
    public static bool AnyLaid { get { laid.RemoveAll(x => x == null); return laid.Count > 0; } }
    float dmg, t;
    bool gone;
    SpriteRenderer sr, light;

    public static void Plant(Vector2 at, float dmg)
    {
        laid.RemoveAll(x => x == null);
        while (laid.Count >= EmberFx.MineMax) { Landmine old = laid[0]; laid.RemoveAt(0); if (old != null) old.Boom(); }
        Landmine m = new GameObject("Landmine").AddComponent<Landmine>();
        m.transform.position = at;
        m.dmg = dmg;
        m.sr = m.gameObject.AddComponent<SpriteRenderer>();
        m.sr.sprite = EmberFx.Pic("landmine");
        m.sr.sortingOrder = 4;
        m.transform.localScale = Vector3.one * 0.7f;
        if (m.sr.sprite == null) m.sr.sprite = SpriteFactory.Bomb;
        laid.Add(m);
        PixelFx.DustPuff(at, 0.6f);
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing || gone) return;
        t += Time.deltaTime;
        bool armed = t >= EmberFx.MineArm;
        sr.color = armed && Mathf.Repeat(t * 2f, 1f) < 0.15f ? new Color(1f, 0.55f, 0.55f) : Color.white;   // blinks once armed
        if (t >= EmberFx.MineLife) { Boom(); return; }
        if (!armed) return;
        foreach (FoeController f in FoeController.All)
            if (f != null && !f.IsDead && Vector2.Distance(transform.position, f.transform.position) <= EmberFx.MineTrigger + f.radius) { Boom(); return; }
    }

    void Boom()
    {
        if (gone) return;
        gone = true;
        Vector2 at = transform.position;
        ExtraFx.Play("bigboom", at, Vector2.one * EmberFx.MineBoomScale, 0f, 21, false);
        ExtraFx.Play("flamepillar", at, Vector2.one * EmberFx.MinePillarScale, 0f, 20, false);
        RoomDirector.Shake(0.12f, 0.2f);
        foreach (FoeController f in KnightFx.Near(at, EmberFx.MineRadius)) { f.TickDamage(dmg, Attr.Fire, CombatData.AttrColor(Attr.Fire)); f.Ignite(1f); }
        laid.Remove(this);
        Destroy(gameObject);
    }
}

// poison Bomber: the seed pouch falls out of the plane onto the middle of the row; thorns burst out both ways along it
// and stay for 4 s: the first hit hurts (10), then anything standing in them takes 8 dps and stays poisoned.
public class SeedDrop : MonoBehaviour
{
    const float Fall = 0.45f, Height = 2.2f, FirstHit = 0.35f, Tick = 0.5f;
    const int HoldFrame = 10;                                   // the thorns picture's fully-grown frame (0.67 s in)
    Vector2 at, rowA, rowB;
    float wait, t, tickT;
    bool landed, hit, holding;
    SpriteRenderer pouch;
    readonly List<SpriteRenderer> thorns = new List<SpriteRenderer>();

    public static void Begin(Vector2 at, Vector2 rowA, Vector2 rowB, float wait)
    {
        SeedDrop s = new GameObject("SeedDrop").AddComponent<SeedDrop>();
        Vector2 d = rowB - rowA;
        Vector2 dir = d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.right;
        s.at = at; s.rowA = rowA - dir * EmberFx.ThornsExtend; s.rowB = rowB + dir * EmberFx.ThornsExtend; s.wait = wait;
        s.transform.position = at;
        GameObject p = new GameObject("Pouch");
        p.transform.SetParent(s.transform, false);
        s.pouch = p.AddComponent<SpriteRenderer>();
        s.pouch.sprite = EmberFx.Pic("seedpouch");
        s.pouch.sortingOrder = 19;
        s.pouch.enabled = false;
        p.transform.localScale = Vector3.one * 0.8f;
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        t += dt;
        float ft = t - wait;
        if (ft < 0f) return;
        if (!landed)
        {
            pouch.enabled = pouch.sprite != null;
            float p = Mathf.Clamp01(ft / Fall);
            pouch.transform.localPosition = new Vector3(0f, Height * (1f - p * p), 0f);
            pouch.transform.localRotation = Quaternion.Euler(0f, 0f, 200f * p);
            if (p < 1f) return;
            landed = true;
            pouch.enabled = false;
            PixelFx.DustPuff(at, 0.7f);
            Grow(rowB);
            Grow(rowA);
            t = wait;                                             // restart the clock for the thorns
            return;
        }

        // fully grown: swap the animation for its grown frame and keep it there
        ExtraFx.Sheet sheet = ExtraFx.Get("thorns");
        if (!holding && sheet != null && ft >= HoldFrame / sheet.fps)
        {
            holding = true;
            foreach (SpriteRenderer sr in thorns)
            {
                if (sr == null) continue;
                FxLoop l = sr.GetComponent<FxLoop>();
                if (l != null) Destroy(l);
                sr.sprite = sheet.frames[Mathf.Min(HoldFrame, sheet.frames.Length - 1)];
            }
        }
        float fade = Mathf.Clamp01((EmberFx.ThornsLife - ft) / 0.5f);
        foreach (SpriteRenderer sr in thorns) if (sr != null) sr.color = new Color(1f, 1f, 1f, fade);
        if (ft >= EmberFx.ThornsLife)
        {
            foreach (SpriteRenderer sr in thorns) if (sr != null) Destroy(sr.gameObject);
            Destroy(gameObject);
            return;
        }

        if (!hit && ft >= FirstHit)
        {
            hit = true;
            tickT = Tick;
            foreach (FoeController f in InThorns()) { f.TickDamage(EmberFx.ThornsDmg, Attr.Poison, CombatData.AttrColor(Attr.Poison)); f.Poison(EmberFx.ThornsPoison); }
        }
        else if (hit && (tickT -= dt) <= 0f)
        {
            tickT = Tick;
            foreach (FoeController f in InThorns()) { f.TickDamage(EmberFx.ThornsDps * Tick, Attr.Poison, CombatData.AttrColor(Attr.Poison)); f.Poison(EmberFx.ThornsPoison); }
        }
    }

    List<FoeController> InThorns()
    {
        List<FoeController> list = new List<FoeController>();
        foreach (FoeController f in FoeController.All)
            if (f != null && !f.IsDead && DistToRow(f.transform.position) <= EmberFx.ThornsWidth + f.radius) list.Add(f);
        return list;
    }

    // the thorns picture grows to the right of its pivot: point it from the middle toward one end (mirrored for the left)
    void Grow(Vector2 end)
    {
        Vector2 d = end - at;
        float len = d.magnitude + 0.3f;
        if (len < 0.3f) return;
        float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        bool left = d.x < 0f;
        float k = len / 3.1f;                                     // the thorns picture is ~3.1 units long at scale 1
        float tall = Mathf.Clamp(k, 0.7f, 1.1f) * EmberFx.ThornsThick;
        SpriteRenderer sr = ExtraFx.Play("thorns", at, new Vector2(left ? -k : k, tall), left ? ang + 180f : ang, 18, false);
        if (sr == null) return;
        FxLoop l = sr.GetComponent<FxLoop>();
        if (l != null) l.once = false;                            // don't let it remove itself; it's held, then removed here
        thorns.Add(sr);
    }

    float DistToRow(Vector2 p)
    {
        Vector2 ab = rowB - rowA;
        float l2 = ab.sqrMagnitude;
        float u = l2 > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - rowA, ab) / l2) : 0f;
        return Vector2.Distance(p, rowA + ab * u);
    }
}

// void Bomber: an airship flies in toward the row; a black hole opens on the row and pulls; it closes just before the
// airship gets there, so the airship can't cross - it crashes on the spot and explodes.
public class AirshipCrash : MonoBehaviour
{
    const float FlyTime = 1f, Height = 1.3f, Fall = 0.35f, HoleOpen = 0.1f, HoleLife = 0.85f, HolePull = 4.5f, HoleRadius = 2f;
    Vector2 from, mid;
    float dmg, t;
    bool holeOut, crashed;
    Transform ship;
    SpriteRenderer shipSr, shadow;

    public static void Begin(Vector2 from, Vector2 mid, float dmg)
    {
        AirshipCrash a = new GameObject("AirshipCrash").AddComponent<AirshipCrash>();
        a.from = from; a.mid = mid; a.dmg = dmg;
        a.transform.position = from;
        a.shadow = SpriteFactory.Make("Shadow", SpriteFactory.Circle, new Color(0f, 0f, 0f, 0.35f), new Vector2(1.2f, 0.45f), 6, a.transform).GetComponent<SpriteRenderer>();
        GameObject s = new GameObject("Airship");
        s.transform.SetParent(a.transform, false);
        a.ship = s.transform;
        a.shipSr = s.AddComponent<SpriteRenderer>();
        a.shipSr.sprite = EmberFx.Pic("airship");
        a.shipSr.sortingOrder = 23;
        a.shipSr.flipX = mid.x > from.x;                          // the picture faces left
        s.transform.localScale = Vector3.one * 1.4f;
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        t += Time.deltaTime;
        if (!holeOut && t >= HoleOpen)
        {
            holeOut = true;
            ExtraFx.Play("darkboom", mid + Vector2.down * 0.4f, Vector2.one * 0.8f, 0f, 21, false);
            BlackHole.Spawn(mid, HoleRadius, HoleLife, HolePull);
        }
        if (t < FlyTime)
        {
            float p = t / FlyTime;
            transform.position = Vector2.Lerp(from, mid, p);
            ship.localPosition = new Vector3(0f, Height + Mathf.Sin(t * 9f) * 0.05f, 0f);
            return;
        }
        // the hole has closed: down it goes
        float c = Mathf.Clamp01((t - FlyTime) / Fall);
        transform.position = mid;
        ship.localPosition = new Vector3(0f, Height * (1f - c * c), 0f);
        ship.localRotation = Quaternion.Euler(0f, 0f, (shipSr.flipX ? -1f : 1f) * 70f * c);
        if (Random.value < 0.6f) PixelFx.Dot(ship.position, Random.insideUnitCircle * 0.5f, 0.5f, 0.4f, new Color(0.3f, 0.3f, 0.3f, 0.8f), new Color(0.1f, 0.1f, 0.1f, 0f), 0.14f, 0.3f);
        if (c < 1f || crashed) return;
        crashed = true;
        ExtraFx.Play("bigboom", mid, Vector2.one * 0.9f, 0f, 21, false);
        RoomDirector.Shake(0.14f, 0.25f);
        foreach (FoeController f in KnightFx.Near(mid, EmberFx.CrashRadius)) { f.TickDamage(dmg, Attr.Impact, new Color(1f, 0.6f, 0.3f)); f.Ignite(0.6f); }
        Destroy(gameObject);
    }
}
