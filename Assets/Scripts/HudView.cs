using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// All on-screen UI, drawn with Unity's immediate-mode GUI so there is no Canvas to set up:
//   title / character select, weapon select, reward screens, in-game controls screen, HUD (portrait + health,
//   ability block, cross-shaped equipment block), enemy health bars + WEAK/TOUGH labels, floating combat text,
//   pause, win, game over.
// A teammate can later replace this with a proper UGUI Canvas - the data it reads is all public.
public class HudView : MonoBehaviour
{
    class FloatText
    {
        public Vector3 pos;
        public string text;
        public Color color;
        public float t;
        public int size = 17;
    }

    static readonly List<FloatText> floats = new List<FloatText>();

    public static void Float(Vector3 pos, string text, Color color)
    {
        FloatText f = new FloatText();
        f.pos = pos; f.text = text; f.color = color;
        floats.Add(f);
    }

    // a big one for special moments (HOME RUN!!)
    public static void FloatBig(Vector3 pos, string text, Color color, int size)
    {
        FloatText f = new FloatText();
        f.pos = pos; f.text = text; f.color = color; f.size = size;
        floats.Add(f);
    }

    public static void ClearFloats() { floats.Clear(); }

    GUIStyle label;
    // ring slots (placed by DrawPanel; RoomDirector.SlotPick redraws them on top of the reward screen)
    const int MaxRingSlots = 8;                              // most ring slots any class can have (HUD rect buffer)
    readonly Rect[] ringRects = new Rect[MaxRingSlots];
    Rect ringArea;
    readonly Rect[] balanceRects = new Rect[MaxRingSlots];  // balance slots (same buffer size)
    Rect balanceArea;
    Matrix4x4 panelMatrix = Matrix4x4.identity;
    float panelK = 1f;
    Vector2 lastRingMouse;
    int hoverRing = -1;     // ring slot under the mouse (-1 = none)
    float s = 1f;      // GUI scale (layout is designed for 720 px tall)
    float vw = 1280f;  // virtual width
    Camera cam;
    Texture2D triUp, triDown, triLeft, triRight;

    static readonly Color Gold = new Color(1f, 0.85f, 0.25f);
    static readonly Color Dim = new Color(0.62f, 0.65f, 0.72f);
    static readonly Color BoxFill = new Color(0.09f, 0.10f, 0.13f);
    static readonly Color BoxLine = new Color(0.42f, 0.44f, 0.52f);
    static readonly Color PanelBg = new Color(0.07f, 0.08f, 0.11f, 0.97f);

    const float EquipW = 704f;          // equipment block width: weapon card + weapon / element cross + item slot
    const int MaxWeaponsPerClass = 3;   // design target: 3 weapons per class (unknown ones show as ???)

    void Update()
    {
        float dt = Time.deltaTime;
        for (int i = floats.Count - 1; i >= 0; i--)
        {
            floats[i].t += dt;
            if (floats[i].t > 1f) floats.RemoveAt(i);
        }
        UpdateMenuMouse();
        UpdateRingMouse();
    }

    // ------------------------------------------------------------------ helpers
    // the key that picks card i on the hero / weapon / reward screens (follows rebinds)
    static string ChoiceKey(int i)
    {
        if (i == 0) return RoomDirector.Choice1.Keys();
        if (i == 1) return RoomDirector.Choice2.Keys();
        if (i == 2) return RoomDirector.Choice3.Keys();
        return (i + 1).ToString();
    }

    void Fill(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    // rounded box: filled, with an optional border
    void Box(Rect r, Color fill, Color line, float lineW, float radius)
    {
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, fill, 0f, radius);
        if (lineW > 0f)
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, line, lineW, radius);
    }

    void Txt(Rect r, string text, int size, Color c, TextAnchor anchor, bool bold, bool wrap)
    {
        label.fontSize = size;
        label.alignment = anchor;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.wordWrap = wrap;
        label.normal.textColor = c;
        GUI.Label(r, text, label);
    }

    // draws a weapon icon with a dark plate behind it. Weapons with pixel art (staff, tome, banner, hammer, revolver)
    // use that; the others use their Kenney tile. Does nothing if neither exists.
    bool WeaponIcon(Rect r, string weaponName, Color tint)
    {
        Sprite sp = PixelDraw.Icon(weaponName);                  // sword, axe, dagger, hammer
        if (sp == null) sp = PixelFx.WeaponIcon(weaponName);
        if (sp == null) sp = SpriteFactory.Tile(SpriteFactory.WeaponTile(weaponName));
        DrawIcon(r, sp, tint);
        return sp != null;
    }

    // a picture from Resources/Pixel/Extra/pic_<name>.bytes on the same dark plate. false = no such picture.
    bool PicIcon(Rect r, string pic, Color tint)
    {
        float rot, mul;
        Sprite sp = string.IsNullOrEmpty(pic) ? null
                  : pic == "radio" ? PixelDraw.Held("Firearms", FnKind.Bomber, out rot, out mul)     // "radio" = the picture in his hand (PixelDraw), not a pic_ file
                  : EmberFx.Pic(pic);
        if (sp == null) return false;
        if (sp.texture.width > 64) sp.texture.filterMode = FilterMode.Bilinear;     // the big 512px pictures are drawn small: smooth (16/32px ones stay sharp)
        DrawIcon(r, sp, tint);
        return true;
    }

    // a weapon's icon, unless its current function has its own picture (Firearms: Explode shows the bomb, so a new player can see what changed)
    bool FunctionIcon(Rect r, string weaponName, string fnName, Color tint)
    {
        return PicIcon(r, FunctionReward.FnPic(weaponName, fnName), tint) || WeaponIcon(r, weaponName, tint);
    }

    // height a wrapped label needs at this width
    float TextHeight(string text, int size, bool bold, float width)
    {
        label.fontSize = size;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.wordWrap = true;
        return label.CalcHeight(new GUIContent(text), width);
    }

    void DrawIcon(Rect r, Sprite sp, Color tint)
    {
        if (sp == null) return;
        Box(r, new Color(0.04f, 0.05f, 0.07f), new Color(0.3f, 0.32f, 0.4f), 1.5f, 6f);
        Texture2D tex = sp.texture;
        Rect uv = new Rect(sp.rect.x / tex.width, sp.rect.y / tex.height, sp.rect.width / tex.width, sp.rect.height / tex.height);

        // fit inside the plate without squashing (a staff is tall and thin, a revolver is wide)
        float pad = r.width * 0.12f;
        float box = r.width - 2f * pad;
        float k = Mathf.Min(box / sp.rect.width, box / sp.rect.height);
        float w = sp.rect.width * k, h = sp.rect.height * k;
        GUI.color = tint;
        GUI.DrawTextureWithTexCoords(new Rect(r.x + (r.width - w) / 2f, r.y + (r.height - h) / 2f, w, h), tex, uv);
        GUI.color = Color.white;
    }

    float TextWidth(string text, int size, bool bold)
    {
        label.fontSize = size;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.wordWrap = false;
        return label.CalcSize(new GUIContent(text)).x;
    }

    Vector2 ToGui(Vector3 world)
    {
        Vector3 sp = cam.WorldToScreenPoint(world);
        return new Vector2(sp.x / s, (Screen.height - sp.y) / s);
    }

    // little triangle textures for the arrow hints (dir: 0 up, 1 down, 2 left, 3 right)
    static Texture2D MakeTri(int dir)
    {
        const int n = 32;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                // "along" goes from the base (0) to the tip (1); the triangle narrows toward the tip
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;   // v = 0 is the bottom row of the texture
                float along, across;
                switch (dir)
                {
                    case 0: along = v; across = u; break;            // tip at top
                    case 1: along = 1f - v; across = u; break;       // tip at bottom
                    case 2: along = 1f - u; across = v; break;       // tip at left
                    default: along = u; across = v; break;           // tip at right
                }
                bool inside = Mathf.Abs(across - 0.5f) <= 0.5f * (1f - along);
                px[y * n + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
        }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    void Tri(Rect r, int dir, Color c)
    {
        Texture2D t = dir == 0 ? triUp : dir == 1 ? triDown : dir == 2 ? triLeft : triRight;
        GUI.color = c;
        GUI.DrawTexture(r, t);
        GUI.color = Color.white;
    }

    // ------------------------------------------------------------------ main
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        RoomDirector rd = RoomDirector.Instance;
        if (rd == null) return;

        if (label == null)
        {
            label = new GUIStyle(GUI.skin.label);
            label.richText = true;
        }
        if (triUp == null) { triUp = MakeTri(0); triDown = MakeTri(1); triLeft = MakeTri(2); triRight = MakeTri(3); }
        if (glowTex == null) { glowTex = MakeRadial(false); vignetteTex = MakeRadial(true); }
        if (cam == null) cam = Camera.main;

        s = Screen.height / 720f;
        vw = Screen.width / s;
        Matrix4x4 baseM = Matrix4x4.Scale(new Vector3(s, s, 1f));
        GUI.matrix = baseM;

        GState st = RoomDirector.State;
        if (st == GState.Keybinds) { DrawKeybinds(rd); return; }
        if (st == GState.Title || st == GState.WeaponPick) { DrawTitle(rd); return; }

        DrawWorldLabels(rd);
        DrawTopBar(rd);
        if (st == GState.Playing) DrawTip(rd);

        // bottom HUD is laid out for 1280 wide; shrink it (anchored bottom-left) on narrower windows
        float k = Mathf.Min(1f, vw / 1280f);
        GUI.matrix = baseM * Matrix4x4.TRS(new Vector3(0f, 720f * (1f - k), 0f), Quaternion.identity, new Vector3(k, k, 1f));
        panelMatrix = GUI.matrix;
        panelK = k;
        DrawPanel(rd, vw / k);
        GUI.matrix = baseM;

        if (st == GState.Paused) DrawPause();
        else if (st == GState.Reward) DrawReward(rd);
        else if (st == GState.Win) DrawEnd(rd, true);
        else if (st == GState.Lose) DrawEnd(rd, false);
    }

    // ------------------------------------------------------------------ in-world labels
    void DrawWorldLabels(RoomDirector rd)
    {
        if (cam == null) return;
        HeroController h = rd.Hero;

        // enemy health bars + strength / weakness labels (the "clear visual cues")
        for (int i = 0; i < FoeController.All.Count; i++)
        {
            FoeController foe = FoeController.All[i];
            if (foe == null) continue;

            Vector2 p = ToGui(foe.transform.position + Vector3.up * (foe.radius + 0.35f));
            float w = foe.IsBoss ? 130f : 56f;
            float ratio = Mathf.Clamp01(foe.hp / foe.maxHp);

            Fill(new Rect(p.x - w / 2f, p.y - 4f, w, 7f), new Color(0f, 0f, 0f, 0.8f));
            Fill(new Rect(p.x - w / 2f + 1f, p.y - 3f, (w - 2f) * ratio, 5f), Color.Lerp(Color.red, Color.green, ratio));

            float[] m = foe.Mods();
            string weak = "";
            string tough = "";
            for (int a = 0; a < m.Length; a++)
            {
                string n = ((Attr)a).ToString().ToUpper();
                if (m[a] >= 1.9f) weak += (weak == "" ? "" : ", ") + n;
                if (m[a] <= 0.5f) tough += (tough == "" ? "" : ", ") + n;
            }
            if (weak != "") Txt(new Rect(p.x - 110f, p.y - 34f, 220f, 16f), "WEAK: " + weak, 12, Gold, TextAnchor.MiddleCenter, true, false);
            if (tough != "") Txt(new Rect(p.x - 110f, p.y - 20f, 220f, 16f), "TOUGH: " + tough, 11, Dim, TextAnchor.MiddleCenter, true, false);

            // auto-aim marker on the current target
            if (h != null && h.Target == foe)
            {
                Vector2 b = ToGui(foe.transform.position - Vector3.up * (foe.radius + 0.15f));
                Tri(new Rect(b.x - 7f, b.y, 14f, 10f), 0, new Color(1f, 0.85f, 0.25f, 0.9f));
            }
        }

        // floating combat text
        for (int i = 0; i < floats.Count; i++)
        {
            FloatText f = floats[i];
            Vector2 p = ToGui(f.pos + Vector3.up * (f.t * 0.9f));
            Color c = f.color;
            c.a = 1f - f.t;
            float w = 200f + (f.size - 17) * 12f, hgt = f.size + 8f;
            Txt(new Rect(p.x - w / 2f, p.y - hgt / 2f, w, hgt), f.text, f.size, c, TextAnchor.MiddleCenter, true, false);
        }
    }

    // ------------------------------------------------------------------ bottom HUD
    void DrawPanel(RoomDirector rd, float pw)
    {
        HeroController h = rd.Hero;
        if (h == null) return;

        Fill(new Rect(0f, 524f, pw, 196f), PanelBg);
        Fill(new Rect(0f, 524f, pw, 2f), new Color(0.3f, 0.32f, 0.4f));

        // ---- portrait + health ----
        Box(new Rect(16f, 538f, 92f, 104f), new Color(h.heroColor.r * 0.45f, h.heroColor.g * 0.45f, h.heroColor.b * 0.45f), h.heroColor, 2f, 8f);
        Sprite[] portrait = PixelArt.HeroFrames(h.heroName, false);
        if (portrait != null)
        {
            // the hero itself (idle animation, looking toward the health bar); the big letter is only the fallback
            Glow(62f, 580f, 96f, 96f, new Color(h.heroColor.r, h.heroColor.g, h.heroColor.b, 0.35f));
            Glow(62f, 608f, 56f, 12f, new Color(0f, 0f, 0f, 0.55f));
            DrawSprite(new Rect(62f - 29f, 538f, 58f, 72f), portrait[(int)(Time.time * 5f) % portrait.Length], true, Color.white);
        }
        else
            Txt(new Rect(16f, 540f, 92f, 76f), h.heroName.Substring(0, 1), 54, h.heroColor, TextAnchor.MiddleCenter, true, false);
        Txt(new Rect(16f, 612f, 92f, 24f), h.heroName, 14, Color.white, TextAnchor.MiddleCenter, true, false);

        Box(new Rect(120f, 540f, 222f, 22f), new Color(0.2f, 0.05f, 0.05f), Color.clear, 0f, 4f);
        if (h.hp > 0f) Box(new Rect(120f, 540f, 222f * (h.hp / h.maxHp), 22f), new Color(0.85f, 0.2f, 0.2f), Color.clear, 0f, 4f);
        if (h.Shield > 0f)      // Soul Drain shield: a bar along the top of the health bar
            Box(new Rect(120f, 540f, 222f * Mathf.Clamp01(h.Shield / h.maxHp), 5f), CombatData.SoulColor, Color.clear, 0f, 2f);
        Txt(new Rect(120f, 540f, 222f, 22f), "HEALTH  " + Mathf.CeilToInt(h.hp) + " / " + Mathf.CeilToInt(h.maxHp)
            + (h.Shield > 0f ? "   +" + Mathf.CeilToInt(h.Shield) + " SHIELD" : ""), 12, Color.white, TextAnchor.MiddleCenter, true, false);

        // ---- ability ----
        Box(new Rect(120f, 570f, 222f, 72f), new Color(0.12f, 0.13f, 0.18f), Color.clear, 0f, 6f);
        if (h.ability == HeroAbility.Dash)
        {
            Txt(new Rect(130f, 574f, 206f, 18f), "ABILITY  [" + HeroController.Ability.Keys() + "]  Dash", 13, Color.white, TextAnchor.MiddleLeft, true, false);
            for (int i = 0; i < 2; i++)
                Box(new Rect(130f + i * 26f, 600f, 20f, 20f), i < h.DashCharges ? h.heroColor : new Color(0.25f, 0.27f, 0.33f), Color.clear, 0f, 4f);
            string dnote = "Dash, then a melee hit = Dash Slash";
            if (h.Equipped.Resolve().kind == FnKind.Homerun)      // Homerun: bases + charge
                dnote = h.HomerunCharged ? "Hammer CHARGED x" + h.HomerunCharge + " - catch the ball!"
                      : "Bases " + h.HomerunCombo + "/" + HomerunBall.MaxCombo + "  [" + HeroController.Special.Keys() + "] charge";
            Txt(new Rect(186f, 594f, 150f, 44f), dnote, 11, h.HomerunCharged ? new Color(1f, 0.85f, 0.3f) : Dim, TextAnchor.MiddleLeft, false, true);
        }
        else if (h.ability == HeroAbility.Blink)
        {
            Txt(new Rect(130f, 574f, 206f, 18f), "ABILITY  [" + HeroController.Ability.Keys() + "]  Blink", 13, Color.white, TextAnchor.MiddleLeft, true, false);
            bool ready = h.BlinkCooldown <= 0f;
            Txt(new Rect(130f, 598f, 206f, 18f), ready ? "READY" : "Recharging  " + h.BlinkCooldown.ToString("0.0") + "s", 13,
                ready ? new Color(0.5f, 1f, 0.6f) : Dim, TextAnchor.MiddleLeft, true, false);
            string note = "Teleport the way you're moving";
            if (h.Equipped.id == CombatData.SoulBanner)
                note = "Souls " + h.Souls + "/" + HeroController.MaxSouls + (h.Souls >= HeroController.MaxSouls ? " FULL" : "") + " [" + HeroController.Special.Keys() + "]  Wail " + (h.WailCooldown > 0f ? h.WailCooldown.ToString("0") + "s" : "ready");
            if (h.Equipped.Resolve().kind == FnKind.Deflect)      // show the Deflect guard + charge here too
                note = "Guard " + (h.GuardCooldown > 0f ? h.GuardCooldown.ToString("0.0") + "s" : "ready")
                     + "   Reflect " + (h.DeflectCharged ? "READY" : h.DeflectCount + "/" + HeroController.BlocksToReflect);
            Txt(new Rect(130f, 616f, 206f, 18f), note, 11, Dim, TextAnchor.MiddleLeft, false, false);
        }
        else
        {
            // Ember: Roll on the ability key, Rapid Fire on E
            Color ok = new Color(0.5f, 1f, 0.6f);
            bool rollReady = h.RollCooldown <= 0f;
            Txt(new Rect(130f, 574f, 206f, 18f), "ABILITY  [" + HeroController.Ability.Keys() + "]  Roll", 13, Color.white, TextAnchor.MiddleLeft, true, false);
            Txt(new Rect(270f, 574f, 66f, 18f), rollReady ? "READY" : h.RollCooldown.ToString("0.0") + "s", 12, rollReady ? ok : Dim, TextAnchor.MiddleRight, true, false);
            string status;
            Color sc;
            if (h.SurgeLeft > 0f) { status = "ACTIVE  " + h.SurgeLeft.ToString("0.0") + "s"; sc = Gold; }
            else if (h.SurgeCooldown > 0f) { status = Mathf.CeilToInt(h.SurgeCooldown) + "s"; sc = Dim; }
            else { status = "READY"; sc = ok; }
            Txt(new Rect(130f, 596f, 206f, 18f), "[" + HeroController.Special.Keys() + "]  Rapid Fire", 13, Color.white, TextAnchor.MiddleLeft, true, false);
            Txt(new Rect(250f, 596f, 86f, 18f), status, 12, sc, TextAnchor.MiddleRight, true, false);
            string note = "Rapid Fire: much faster attacks for 4s";
            Color nc = Dim;
            if (h.Equipped.id == CombatData.Dagger && h.Equipped.Resolve().attrs.Contains(Attr.Void))
            {
                note = h.VoidMark ? "VOID MARK ready - roll to warp" : "Void Mark  " + h.VoidHits + "/" + HeroController.VoidHitsNeeded + " dagger hits";
                nc = h.VoidMark ? CombatData.AttrColor(Attr.Void) : Dim;
            }
            Txt(new Rect(130f, 618f, 206f, 18f), note, 11, nc, TextAnchor.MiddleLeft, false, false);
        }

        // rings: a row under the character card (in place of the old hint; the controls screen explains auto-attack)
        DrawRings(rd, h, new Rect(16f, 650f, 326f, 60f));

        float ex = Mathf.Max(560f, pw - 16f - EquipW);     // equipment block, anchored to the right edge
        const float bx = 356f;                             // balance slots fill the whole gap from the rings to the equipment block
        DrawBalance(rd, h, new Rect(bx, 538f, ex - 12f - bx, 172f));
        DrawEquipment(h, ex);

        // mouse over a worn ring during gameplay: show its buff
        if (!rd.SlotPick && hoverRing >= 0 && hoverRing < h.Rings.Count) DrawRingTip(h.Rings[hoverRing], ringArea);     // fixed spot over the ring row (same as the ring pick)
    }

    // Picks labels for the slots around the selected one, in priority order of the offsets.
    // Real items first (no repeats), then "???" for things not earned yet, then "" (empty).
    static string[] Carousel(int count, int cur, int maxCount, int[] offsets, System.Func<int, string> name)
    {
        string[] result = new string[offsets.Length];
        HashSet<int> shown = new HashSet<int> { cur };
        int unknown = Mathf.Max(0, maxCount - count);
        for (int i = 0; i < offsets.Length; i++)
        {
            int idx = ((cur + offsets[i]) % count + count) % count;
            if (!shown.Contains(idx)) { shown.Add(idx); result[i] = name(idx); }
            else if (unknown > 0) { unknown--; result[i] = "???"; }
            else result[i] = "";
        }
        return result;
    }

    void SlotBox(Rect r, string text)
    {
        if (text == "")
        {
            Box(r, new Color(0.08f, 0.09f, 0.11f, 0.6f), new Color(0.25f, 0.27f, 0.32f), 1f, 6f);
            return;
        }
        Box(r, BoxFill, BoxLine, 2f, 6f);
        Txt(r, text, 12, text == "???" ? Dim : Color.white, TextAnchor.MiddleCenter, true, false);
    }

    // The equipment block from the mockup:
    //   left card = PRIMARY weapon, right card = SECONDARY weapon,
    //   middle = a cross: Left / Right row = weapons, Up / Down column = action / elements of the equipped weapon.
    void DrawEquipment(HeroController h, float ex)
    {
        const float W = EquipW, BW = 84f, BH = 32f, G = 4f;
        Box(new Rect(ex, 530f, W, 184f), new Color(0.06f, 0.07f, 0.09f), new Color(0.3f, 0.32f, 0.4f), 2f, 10f);
        Txt(new Rect(ex + 14f, 534f, 200f, 16f), "EQUIPMENT", 12, Dim, TextAnchor.MiddleLeft, true, false);

        float cx = ex + 12f + 196f + 16f + 234f;      // the cross sits right of the weapon card (234 = half its width incl. arrows)
        float rowY = 622f;
        HeroController.OwnedWeapon eq = h.Equipped;

        // ---- vertical column: action (no element) / elements ----
        int[] vOff = { 1, -1, 2 };      // +1 and +2 go above, -1 below (up arrow = +1)
        string[] v = Carousel(eq.SlotCount, eq.elementSlot, 1 + CombatData.ElementNames.Length, vOff, eq.SlotName);
        SlotBox(new Rect(cx - BW / 2f, rowY - (BH + G), BW, BH), v[0]);
        SlotBox(new Rect(cx - BW / 2f, rowY + (BH + G), BW, BH), v[1]);
        SlotBox(new Rect(cx - BW / 2f, rowY - 2f * (BH + G), BW, BH), v[2]);
        Tri(new Rect(cx - 8f, rowY - 2f * (BH + G) - 14f, 16f, 10f), 0, Gold);
        Tri(new Rect(cx - 8f, rowY + 2f * (BH + G) - G + 4f, 16f, 10f), 1, Gold);

        // ---- horizontal row: weapons ----
        int[] hOff = { 1, -1, 2, -2 };
        int maxW = Mathf.Max(MaxWeaponsPerClass, h.Character.weapons.Length);
        string[] hw = Carousel(h.Weapons.Count, h.WeaponSlot, maxW, hOff, i => h.Weapons[i].Def.name);
        SlotBox(new Rect(cx - BW / 2f + (BW + G), rowY, BW, BH), hw[0]);
        SlotBox(new Rect(cx - BW / 2f - (BW + G), rowY, BW, BH), hw[1]);
        SlotBox(new Rect(cx - BW / 2f + 2f * (BW + G), rowY, BW, BH), hw[2]);
        SlotBox(new Rect(cx - BW / 2f - 2f * (BW + G), rowY, BW, BH), hw[3]);
        float edge = BW / 2f + 2f * (BW + G);
        Tri(new Rect(cx - edge - 16f, rowY + BH / 2f - 8f, 10f, 16f), 2, Gold);
        Tri(new Rect(cx + edge + 6f, rowY + BH / 2f - 8f, 10f, 16f), 3, Gold);

        // ---- center: the current weapon + action / element ----
        Rect c = new Rect(cx - BW / 2f - 3f, rowY - 3f, BW + 6f, BH + 6f);
        Box(c, new Color(0.26f, 0.21f, 0.07f), Gold, 3f, 7f);
        string sub = eq.elementSlot == 0 ? eq.SlotName(0) : CombatData.ElementNames[eq.ElementAt(eq.elementSlot)];
        Txt(c, eq.Def.name + "\n<color=#ffd84a>+ " + sub + "</color>", 11, Color.white, TextAnchor.MiddleCenter, true, false);

        // ---- single-use item slot: the empty corner right of the element column, above the weapon row ----
        Rect it = new Rect(cx + BW / 2f + 14f, 548f, ex + W - 12f - (cx + BW / 2f + 14f), 62f);
        Box(it, new Color(0.12f, 0.13f, 0.18f), BoxLine, 1f, 6f);
        Txt(new Rect(it.x + 8f, it.y + 4f, it.width - 16f, 14f), "ITEM", 11, Dim, TextAnchor.MiddleLeft, true, false);
        if (h.Item != null)
        {
            Sprite ip = h.Item.pic != null ? EmberFx.Pic(h.Item.pic) : null;
            float tx = 8f;
            if (ip != null)      // the item's picture on the left
            {
                ip.texture.filterMode = FilterMode.Bilinear;
                GUI.DrawTexture(new Rect(it.x + 6f, it.y + 18f, 40f, 40f), ip.texture, ScaleMode.ScaleToFit);
                tx = 52f;
            }
            Txt(new Rect(it.x + tx, it.y + 18f, it.width - tx - 8f, 20f), h.Item.title + "  x" + h.ItemCount, 14, Color.white, TextAnchor.MiddleLeft, true, false);
            Txt(new Rect(it.x + tx, it.y + 38f, it.width - tx - 8f, 18f), "[" + HeroController.UseItem.Keys() + "] use", 12, Gold, TextAnchor.MiddleLeft, true, false);
        }
        else Txt(new Rect(it.x + 8f, it.y + 20f, it.width - 16f, 36f), "(empty)", 12, Dim, TextAnchor.MiddleLeft, false, false);

        // ---- card: the weapon you have equipped ----
        DrawWeaponCard(new Rect(ex + 12f, 552f, 196f, 136f), h, h.WeaponSlot);
    }

    void DrawWeaponCard(Rect r, HeroController h, int slot)
    {
        string role = "EQUIPPED";
        bool owned = slot < h.Weapons.Count;
        bool active = owned && slot == h.WeaponSlot;

        Box(r, new Color(0.08f, 0.09f, 0.12f), active ? Gold : BoxLine, active ? 2.5f : 1.5f, 9f);
        float x = r.x + 12f, w = r.width - 24f;

        if (!owned)
        {
            Txt(new Rect(x, r.y + 8f, w, 18f), role + " · ???", 13, Dim, TextAnchor.MiddleLeft, true, false);
            Txt(new Rect(x, r.y + 40f, w, 60f), "Defeat the stage boss\nto earn a second weapon.", 13, Dim, TextAnchor.UpperLeft, false, true);
            return;
        }

        HeroController.OwnedWeapon ow = h.Weapons[slot];
        FunctionDef f = ow.Resolve();
        Color head = active ? Gold : Dim;
        Txt(new Rect(x, r.y + 8f, w, 18f), role + " · " + ow.Def.name, 13, head, TextAnchor.MiddleLeft, true, false);
        FunctionIcon(new Rect(r.xMax - 46f, r.y + 6f, 34f, 34f), ow.Def.name, f.name, active ? Color.white : new Color(0.6f, 0.6f, 0.6f));
        Txt(new Rect(x, r.y + 28f, w, 14f), "action:", 11, Dim, TextAnchor.MiddleLeft, false, false);
        Txt(new Rect(x, r.y + 42f, w + 6f, 24f), f.name, f.name.Length > 16 ? 15 : 17, active ? Color.white : Dim, TextAnchor.MiddleLeft, true, false);
        Txt(new Rect(x, r.y + 68f, w + 6f, 16f), CombatData.StatLine(f), 11, active ? Color.white : Dim, TextAnchor.MiddleLeft, true, false);
        Txt(new Rect(x, r.y + 88f, w, 14f), "attributes:", 11, Dim, TextAnchor.MiddleLeft, false, false);

        float cxp = x;
        foreach (Attr a in f.attrs)
        {
            string t = a.ToString();
            float tw = TextWidth(t, 11, true) + 16f;
            Color ac = CombatData.AttrColor(a);
            if (!active) ac = Color.Lerp(ac, new Color(0.3f, 0.3f, 0.3f), 0.5f);
            Box(new Rect(cxp, r.y + 106f, tw, 20f), ac, Color.clear, 0f, 10f);
            Txt(new Rect(cxp, r.y + 106f, tw, 20f), t, 11, new Color(0.1f, 0.08f, 0.05f), TextAnchor.MiddleCenter, true, false);
            cxp += tw + 6f;
        }
    }

    // ------------------------------------------------------------------ top bar + tip
    void DrawTopBar(RoomDirector rd)
    {
        Fill(new Rect(0f, 0f, vw, 40f), PanelBg);
        bool tutorial = rd.Stage == 1 && rd.RoomIndex == 0;       // the fixed first room of a run
        Txt(new Rect(16f, 8f, 420f, 24f), rd.Rooms[rd.RoomIndex].name + (tutorial ? "   <color=#ffd84a>TUTORIAL</color>" : ""), 18, Color.white, TextAnchor.MiddleLeft, true, false);


        Txt(new Rect(vw - 276f, 4f, 260f, 20f), "Enemies left: " + rd.Remaining, 16, Color.white, TextAnchor.MiddleRight, true, false);
        Txt(new Rect(vw - 276f, 22f, 260f, 16f), RoomDirector.Pause.Keys() + " = pause + controls", 11, Dim, TextAnchor.MiddleRight, false, false);

        if (rd.DoorOpen && RoomDirector.State == GState.Playing)
            Txt(new Rect(0f, 44f, vw, 24f), "DOOR UNLOCKED  -  follow the green arrows (side rooms and cleared rooms are open too)", 16, new Color(0.5f, 1f, 0.6f), TextAnchor.MiddleCenter, true, false);
        else if (tutorial && !rd.DoorOpen && RoomDirector.State == GState.Playing)
            Txt(new Rect(0f, 44f, vw, 24f), "Defeat all enemies to unlock the doors", 16, Gold, TextAnchor.MiddleCenter, true, false);

        DrawMiniMap(rd);
    }

    // the dungeon map in the top-right corner: rooms you've seen (and the ones next to them), joined by their doors
    void DrawMiniMap(RoomDirector rd)
    {
        int n = rd.Rooms.Length;
        int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
        for (int i = 0; i < n; i++)
        {
            minX = Mathf.Min(minX, rd.Rooms[i].gx); maxX = Mathf.Max(maxX, rd.Rooms[i].gx);
            minY = Mathf.Min(minY, rd.Rooms[i].gy); maxY = Mathf.Max(maxY, rd.Rooms[i].gy);
        }
        const float cw = 26f, ch = 16f, gx = 12f, gy = 10f;
        float mw = (maxX - minX) * (cw + gx) + cw, mh = (maxY - minY) * (ch + gy) + ch;
        float ox = vw - mw - 24f, oy = 52f;
        Fill(new Rect(ox - 8f, oy - 6f, mw + 16f, mh + 12f), new Color(0f, 0f, 0f, 0.55f));

        for (int pass = 0; pass < 2; pass++)           // pass 0: door lines, pass 1: rooms
        {
            for (int i = 0; i < n; i++)
            {
                RoomDirector.MapMarker marker = rd.MarkerFor(i);
                if (marker == RoomDirector.MapMarker.Hidden && i != rd.RoomIndex) continue;
                float rx = ox + (rd.Rooms[i].gx - minX) * (cw + gx);
                float ry = oy + (maxY - rd.Rooms[i].gy) * (ch + gy);      // north is up
                if (pass == 0)
                {
                    for (int j = i + 1; j < n; j++)
                    {
                        if (!rd.AreLinked(i, j) || (rd.MarkerFor(j) == RoomDirector.MapMarker.Hidden && j != rd.RoomIndex)) continue;
                        float jx = ox + (rd.Rooms[j].gx - minX) * (cw + gx);
                        float jy = oy + (maxY - rd.Rooms[j].gy) * (ch + gy);
                        Fill(new Rect(Mathf.Min(rx, jx) + cw / 2f - 1f, Mathf.Min(ry, jy) + ch / 2f - 1f,
                                      Mathf.Abs(rx - jx) + 2f, Mathf.Abs(ry - jy) + 2f), new Color(0.5f, 0.52f, 0.6f));
                    }
                    continue;
                }
                Color col = marker == RoomDirector.MapMarker.Cleared ? new Color(0.3f, 0.75f, 0.4f)
                          : marker == RoomDirector.MapMarker.Fighting ? new Color(0.85f, 0.3f, 0.3f)
                          : new Color(0.3f, 0.32f, 0.4f);
                if (rd.Rooms[i].side && marker != RoomDirector.MapMarker.Cleared) col = Color.Lerp(col, new Color(0.7f, 0.5f, 1f), 0.5f);
                if (i == rd.Rooms.Length - 1) col = Color.Lerp(col, new Color(1f, 0.5f, 0.2f), 0.5f);
                Fill(new Rect(rx, ry, cw, ch), col);
                if (i == rd.RoomIndex) Box(new Rect(rx - 2f, ry - 2f, cw + 4f, ch + 4f), Color.clear, Gold, 2f, 2f);
            }
        }

        // the stage + the seed of this run (same seed = same dungeons); the testing keys only exist in editor / development builds
        string seedText = "Stage " + rd.Stage + "/" + RoomDirector.StageCount + "    Seed " + rd.Seed + (Debug.isDebugBuild ? "\n F6 new run   F7 same run   F8 next stage" : "");
        Txt(new Rect(vw - 276f, oy + mh + 10f, 252f, 30f), seedText, 11, Dim, TextAnchor.MiddleRight, false, false);
    }

    void DrawTip(RoomDirector rd)
    {
        if (rd.RoomTime > 25f || rd.DoorOpen) return;
        Rect r = new Rect(vw / 2f - 420f, 70f, 840f, 44f);
        Fill(r, new Color(0f, 0f, 0f, 0.6f));
        Txt(new Rect(r.x + 10f, r.y, r.width - 20f, r.height), rd.Rooms[rd.RoomIndex].tip.Replace("{elementKeys}", HeroController.NextElement.Keys() + " / " + HeroController.PrevElement.Keys()), 14, Color.white, TextAnchor.MiddleCenter, false, true);
    }

    // ------------------------------------------------------------------ screens
    void DrawControls(Rect area)
    {
        string[,] rows =
        {
            { HeroController.Move.Keys(), "Move  (that's all your left hand does, plus " + HeroController.Ability.Keys() + ")" },
            { "(automatic)", "Attacks fire on their own at the nearest enemy in range" },
            { HeroController.PrevWeapon.Keys() + " / " + HeroController.NextWeapon.Keys(), "Switch weapon  (primary / secondary)" },
            { HeroController.NextElement.Keys() + " / " + HeroController.PrevElement.Keys(), "Switch element  (none / the ones you have earned)" },
            { HeroController.Ability.Keys(), "Character ability  (Vanguard: Dash, Ember: Roll, Sorcerer: Blink)" },
            { HeroController.Special.Keys(), "Special  (Ember: Rapid Fire / Soul Banner: Soul Burst / Homerun: charge)" },
            { HeroController.UseItem.Keys(), "Use your single-use item  (ITEM slot, e.g. Bomb)" },
            { RoomDirector.Pause.Keys(), "Pause" }
        };

        area.height = 40f + rows.GetLength(0) * 24f + 16f;          // the box grows with the number of rows
        Box(area, new Color(0.1f, 0.11f, 0.15f, 0.95f), Color.clear, 0f, 8f);
        Txt(new Rect(area.x + 16f, area.y + 8f, 300f, 24f), "CONTROLS", 18, Gold, TextAnchor.MiddleLeft, true, false);

        for (int i = 0; i < rows.GetLength(0); i++)
        {
            float y = area.y + 40f + i * 24f;
            Txt(new Rect(area.x + 16f, y, 190f, 24f), rows[i, 0], 15, Color.white, TextAnchor.MiddleLeft, true, false);
            Txt(new Rect(area.x + 210f, y, area.width - 226f, 24f), rows[i, 1], 14, Dim, TextAnchor.MiddleLeft, false, false);
        }
    }

    // ------------------------------------------------------------------ title / hero select
    Texture2D glowTex, vignetteTex;
    readonly Rect[] menuRects = new Rect[8];       // the cards drawn this frame (for the mouse)
    int menuCount;
    GState menuRectsState = GState.Playing;        // which screen those cards belong to
    Rect menuButton, menuBack;
    int hoverCard = -1;
    bool hoverButton, hoverBack;
    int lastSelChar = -1;
    float selChangedAt;
    int lastSelWeapon = -1;
    float weaponChangedAt;

    // a soft round blob (white, fades out toward the edge) or, for the vignette, black that fades IN toward the edge
    static Texture2D MakeRadial(bool vignette)
    {
        const int n = 64;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float e = Mathf.Clamp01((d - 0.45f) / 0.85f);                     // smoothstep from the middle out to the corners
                float a = vignette ? e * e * (3f - 2f * e) : Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                byte b = (byte)(Mathf.Clamp01(a) * 255f);
                px[y * n + x] = vignette ? new Color32(0, 0, 0, b) : new Color32(255, 255, 255, b);
            }
        }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    void Glow(float cx, float cy, float w, float h, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(new Rect(cx - w / 2f, cy - h / 2f, w, h), glowTex);
        GUI.color = Color.white;
    }

    static float Hash01(float x) { return Mathf.Abs(Mathf.Sin(x * 12.9898f) * 43758.5453f) % 1f; }

    // draws a pixel sprite (flipped if asked) stretched into r
    void DrawSprite(Rect r, Sprite sp, bool flipX, Color tint)
    {
        Texture2D tex = sp.texture;
        Rect uv = new Rect(sp.rect.x / tex.width, sp.rect.y / tex.height, sp.rect.width / tex.width, sp.rect.height / tex.height);
        if (flipX) { uv.x += uv.width; uv.width = -uv.width; }
        GUI.color = tint;
        GUI.DrawTextureWithTexCoords(r, tex, uv);
        GUI.color = Color.white;
    }

    // the dungeon behind the menus: dark stone floor, flickering torch light, drifting embers, dark corners
    void DrawBackdrop(float t)
    {
        Fill(new Rect(0f, 0f, vw, 720f), new Color(0.035f, 0.035f, 0.06f));

        Sprite probe = PixelArt.FloorTile(0);
        if (probe != null)
        {
            const float tile = 64f;
            for (float y = 0f; y < 720f; y += tile)
                for (float x = 0f; x < vw; x += tile)
                    DrawSprite(new Rect(x, y, tile, tile), PixelArt.FloorTile((int)(x / tile) * 7 + (int)(y / tile) * 13), false, new Color(0.34f, 0.36f, 0.47f));
        }

        float flick = 0.85f + 0.15f * Mathf.Sin(t * 9.3f) * Mathf.Sin(t * 5.1f + 1.3f);
        Glow(vw / 2f, 330f, 1000f, 620f, new Color(0.25f, 0.30f, 0.55f, 0.20f));
        Glow(70f, 330f, 520f, 520f, new Color(1f, 0.55f, 0.20f, 0.26f * flick));
        Glow(vw - 70f, 330f, 520f, 520f, new Color(1f, 0.55f, 0.20f, 0.26f * (1.7f - flick)));

        for (int i = 0; i < 36; i++)                       // embers floating up
        {
            float speed = 14f + Hash01(i * 3.1f) * 26f;
            float yy = 760f - (t * speed + Hash01(i * 7.7f) * 800f) % 800f;
            float xx = Hash01(i * 1.7f) * vw + Mathf.Sin(t * 0.7f + i) * 14f;
            float a = Mathf.Clamp01(yy / 200f) * Mathf.Clamp01((760f - yy) / 120f) * 0.8f;
            float sz = 2f + Hash01(i * 5.3f) * 3f;
            Fill(new Rect(xx, yy, sz, sz), new Color(1f, 0.5f + Hash01(i) * 0.3f, 0.15f, a));
        }

        GUI.DrawTexture(new Rect(0f, 0f, vw, 720f), vignetteTex);
    }

    void DrawTitle(RoomDirector rd)
    {
        float t = Time.unscaledTime;
        DrawBackdrop(t);

        Txt(new Rect(3f, 13f, vw, 64f), "WARDEN'S KEEP", 56, new Color(0f, 0f, 0f, 0.7f), TextAnchor.MiddleCenter, true, false);
        Txt(new Rect(0f, 10f, vw, 64f), "WARDEN'S KEEP", 56, Color.Lerp(Color.white, Gold, 0.3f + 0.25f * Mathf.Sin(t * 1.5f)), TextAnchor.MiddleCenter, true, false);
        Fill(new Rect(vw / 2f - 170f, 76f, 340f, 2f), new Color(Gold.r, Gold.g, Gold.b, 0.6f));

        if (RoomDirector.State == GState.WeaponPick) { DrawWeaponPick(rd, t); return; }
        DrawHeroSelect(rd, t);
    }

    void DrawHeroSelect(RoomDirector rd, float t)
    {
        Txt(new Rect(0f, 82f, vw, 24f), "Step 1 of 2  -  choose your hero", 16, Dim, TextAnchor.MiddleCenter, false, false);

        if (rd.SelectedChar != lastSelChar) { lastSelChar = rd.SelectedChar; selChangedAt = t; }
        lastSelWeapon = -1;                                    // so the weapon screen always starts with a little pop

        int nh = CombatData.Roster.Length;
        float gap = 24f;
        float cw = Mathf.Min(340f, (vw - 60f - (nh - 1) * gap) / nh);
        float x0 = vw / 2f - (nh * cw + (nh - 1) * gap) / 2f;
        const float top = 112f, ch = 422f, stageH = 262f;
        menuCount = nh;
        menuRectsState = GState.Title;

        for (int i = 0; i < nh; i++)
        {
            CharacterDef c = CombatData.Roster[i];
            Rect r = new Rect(x0 + i * (cw + gap), top, cw, ch);
            menuRects[i] = r;
            bool sel = (i == rd.SelectedChar), hov = (i == hoverCard);
            Box(r, sel ? new Color(0.13f, 0.14f, 0.21f, 0.94f) : new Color(0.08f, 0.09f, 0.13f, 0.86f), sel ? Gold : hov ? new Color(0.7f, 0.72f, 0.82f) : BoxLine, sel ? 3f : hov ? 2f : 1f, 12f);

            // the hero: the chosen one runs back and forth ("roaming"), the others stand and look at the chosen one
            float cx = r.x + cw / 2f, feetY = r.y + stageH - 24f;
            float roam = sel ? Mathf.Sin(t * 0.9f) * (cw / 2f - 105f) : 0f;
            if (sel) Glow(cx, feetY - 90f, cw * 0.95f, 270f, new Color(c.color.r, c.color.g, c.color.b, 0.34f + 0.10f * Mathf.Sin(t * 3f)));
            else if (hov) Glow(cx, feetY - 90f, cw * 0.8f, 230f, new Color(c.color.r, c.color.g, c.color.b, 0.16f));
            Glow(cx + roam, feetY, 150f, 30f, new Color(0f, 0f, 0f, 0.6f));

            Sprite[] frames = PixelArt.HeroFrames(c.name, sel);
            if (frames != null)
            {
                Sprite sp = frames[(int)(t * (sel ? 11f : 5f) + i) % frames.Length];
                bool faceRight = sel ? Mathf.Cos(t * 0.9f) > 0f : i < rd.SelectedChar;      // the art itself looks LEFT
                float pop = sel ? 1f + 0.18f * Mathf.Clamp01(1f - (t - selChangedAt) / 0.3f) : 1f;
                float w = 176f * pop, h = 220f * pop;
                Color tint = sel ? Color.white : hov ? new Color(0.85f, 0.85f, 0.92f) : new Color(0.55f, 0.55f, 0.62f);
                DrawSprite(new Rect(cx + roam - w / 2f, feetY - h + 6f, w, h), sp, faceRight, tint);
            }
            else
            {
                Glow(cx, feetY - 80f, 150f, 150f, c.color);                                  // no pixel art found: a glowing blob with the first letter
                Txt(new Rect(cx - 60f, feetY - 120f, 120f, 80f), c.name.Substring(0, 1), 60, Color.white, TextAnchor.MiddleCenter, true, false);
            }

            Txt(new Rect(r.x + 10f, r.y + 6f, 60f, 22f), "[" + ChoiceKey(i) + "]", 14, sel ? Gold : Dim, TextAnchor.MiddleLeft, true, false);
            Txt(new Rect(r.x, r.y + stageH, cw, 38f), c.name, sel ? 30 : 26, sel ? c.color : Color.Lerp(c.color, Dim, 0.45f), TextAnchor.MiddleCenter, true, false);

            // the three weapons of the class
            int nw = c.weapons.Length;
            float iw = 34f, ig = 8f, ix = cx - (nw * iw + (nw - 1) * ig) / 2f;
            for (int w2 = 0; w2 < nw; w2++)
                WeaponIcon(new Rect(ix + w2 * (iw + ig), r.y + stageH + 42f, iw, iw), CombatData.Weapons[c.weapons[w2]].name, sel ? Color.white : new Color(0.7f, 0.7f, 0.75f));

            string blurb = c.blurb;                                                          // the icons already show the weapons, so drop that first line
            int nl = blurb.IndexOf('\n');
            if (blurb.StartsWith("Weapons:") && nl >= 0) blurb = blurb.Substring(nl + 1);
            Txt(new Rect(r.x + 16f, r.y + stageH + 84f, cw - 32f, 74f), blurb, 13, sel ? Color.white : Dim, TextAnchor.UpperCenter, false, true);
        }

        // the big button (also clickable)
        CharacterDef cur = CombatData.Roster[rd.SelectedChar];
        string buttonText = "Choose " + cur.name + "     [" + RoomDirector.Confirm.Keys() + "]";
        float bw = Mathf.Max(400f, TextWidth(buttonText, 24, true) + 70f);          // grows with the text (the key list can be long)
        menuButton = new Rect(vw / 2f - bw / 2f, 546f, bw, 52f);
        Color bc = new Color(cur.color.r * 0.45f, cur.color.g * 0.45f, cur.color.b * 0.45f, 0.95f);
        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3f);
        Box(menuButton, hoverButton ? new Color(cur.color.r * 0.65f, cur.color.g * 0.65f, cur.color.b * 0.65f, 1f) : bc, Color.Lerp(BoxLine, Gold, hoverButton ? 1f : pulse), 3f, 12f);
        Txt(menuButton, buttonText, 24, Color.white, TextAnchor.MiddleCenter, true, false);

        Txt(new Rect(0f, 604f, vw, 22f), "Click a hero to select (click again to confirm)   |   " + RoomDirector.MenuPrev.Keys() + " / " + RoomDirector.MenuNext.Keys() + " or " + RoomDirector.Choice1.Keys() + " / " + RoomDirector.Choice2.Keys() + (nh > 2 ? " / " + RoomDirector.Choice3.Keys() : "") + " to switch   |   " + RoomDirector.OpenKeybindsKey.Keys() + " = keybinds", 15, Color.white, TextAnchor.MiddleCenter, false, false);
        Txt(new Rect(0f, 630f, vw, 22f), "Rooms stay locked until every enemy is dead. Every enemy has a strength and a weakness - read the labels!", 14, Dim, TextAnchor.MiddleCenter, false, false);
        Txt(new Rect(0f, 652f, vw, 22f), "Clear rooms to earn an ACTION (room 1) and ELEMENTS (rooms 2 and 3). Beat each stage's boss for a second weapon.", 14, Dim, TextAnchor.MiddleCenter, false, false);
        Txt(new Rect(0f, 678f, vw, 22f), "Attributes:  <color=#d9f2ff>SLASH</color>   <color=#80e08c>PUNCTURE</color>   <color=#ff9a3d>FIRE</color> (burns)   <color=#8fd4ff>FROZEN</color> (slows)   <color=#d9b380>IMPACT</color> (blunt)", 14, Color.white, TextAnchor.MiddleCenter, false, false);
    }

    // the hero you chose, holding the weapon you are looking at (it swaps with a little pop when you change weapon)
    void DrawWeaponStage(RoomDirector rd, CharacterDef c, float t, Rect st)
    {
        if (rd.SelectedWeapon != lastSelWeapon) { lastSelWeapon = rd.SelectedWeapon; weaponChangedAt = t; }
        float since = t - weaponChangedAt;
        float pop = Mathf.Clamp01(1f - since / 0.35f);                    // 1 right after a change, then fades to 0
        string wname = CombatData.Weapons[c.weapons[rd.SelectedWeapon]].name;

        Box(st, new Color(0.08f, 0.09f, 0.13f, 0.82f), BoxLine, 1f, 14f);
        float cx = st.x + st.width * 0.38f, feetY = st.y + 290f;
        float hop = -Mathf.Sin(Mathf.Clamp01(since / 0.35f) * Mathf.PI) * 14f;

        Glow(cx + 30f, feetY - 100f, st.width * 0.95f, 320f, new Color(c.color.r, c.color.g, c.color.b, 0.32f + 0.08f * Mathf.Sin(t * 3f)));
        Glow(cx, feetY, 160f, 32f, new Color(0f, 0f, 0f, 0.6f));

        Sprite[] frames = PixelArt.HeroFrames(c.name, false);
        if (frames != null)
            DrawSprite(new Rect(cx - 88f, feetY - 220f + 6f + hop, 176f, 220f), frames[(int)(t * 5f) % frames.Length], true, Color.white);   // faces right, toward the cards
        else
        {
            Glow(cx, feetY - 90f, 150f, 150f, c.color);
            Txt(new Rect(cx - 60f, feetY - 130f, 120f, 80f), c.name.Substring(0, 1), 60, Color.white, TextAnchor.MiddleCenter, true, false);
        }

        // the weapon floats next to the hero
        Sprite wsp = PixelDraw.Icon(wname);
        if (wsp == null) wsp = PixelFx.WeaponIcon(wname);
        if (wsp == null) wsp = SpriteFactory.Tile(SpriteFactory.WeaponTile(wname));
        if (wsp != null)
        {
            float wx = cx + st.width * 0.30f, wy = feetY - 130f + Mathf.Sin(t * 2f) * 6f;
            Glow(wx, wy, 190f, 190f, new Color(1f, 0.9f + 0.1f * pop, 0.7f + 0.3f * pop, 0.18f + 0.45f * pop));
            float box = 118f * (1f + 0.3f * pop);
            float k = Mathf.Min(box / wsp.rect.width, box / wsp.rect.height);
            Rect wr = new Rect(wx - wsp.rect.width * k / 2f, wy - wsp.rect.height * k / 2f, wsp.rect.width * k, wsp.rect.height * k);
            Matrix4x4 keep = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Sin(t * 1.4f) * 8f - pop * 40f, new Vector2(wx, wy));
            DrawSprite(wr, wsp, false, Color.white);
            GUI.matrix = keep;
        }

        Txt(new Rect(st.x, feetY + 22f, st.width, 36f), c.name, 28, c.color, TextAnchor.MiddleCenter, true, false);
        Txt(new Rect(st.x, feetY + 58f, st.width, 30f), wname, 22, Gold, TextAnchor.MiddleCenter, true, false);

        int nw = c.weapons.Length;                                        // one dot per weapon, the current one filled
        for (int i = 0; i < nw; i++)
            Fill(new Rect(st.x + st.width / 2f - (nw * 18f) / 2f + i * 18f + 4f, feetY + 98f, 10f, 10f), i == rd.SelectedWeapon ? Gold : new Color(0.35f, 0.37f, 0.45f));
    }

    void DrawWeaponPick(RoomDirector rd, float t)
    {
        CharacterDef c = CombatData.Roster[rd.SelectedChar];
        Txt(new Rect(0f, 82f, vw, 24f), "Step 2 of 2  -  choose " + c.name + "'s primary weapon", 16, Dim, TextAnchor.MiddleCenter, false, false);

        float leftW = Mathf.Min(330f, vw * 0.28f);
        DrawWeaponStage(rd, c, t, new Rect(40f, 112f, leftW, 422f));
        float rx = 40f + leftW + 24f, rw = vw - rx - 40f;                  // everything else lives to the right of the hero
        float rcx = rx + rw / 2f;

        int nw = c.weapons.Length;
        float gap = 16f;
        float cw = Mathf.Min(300f, (rw - (nw - 1) * gap) / nw);
        float x0 = rcx - (nw * cw + (nw - 1) * gap) / 2f;
        menuCount = Mathf.Min(nw, menuRects.Length);
        menuRectsState = GState.WeaponPick;
        for (int i = 0; i < nw; i++)
        {
            WeaponDef w = CombatData.Weapons[c.weapons[i]];
            FunctionDef f = w.actions[0];
            Rect r = new Rect(x0 + i * (cw + gap), 118f, cw, 190f);
            if (i < menuRects.Length) menuRects[i] = r;
            bool sel = (i == rd.SelectedWeapon), hov = (i == hoverCard);
            Box(r, sel ? new Color(0.13f, 0.14f, 0.21f, 0.94f) : new Color(0.10f, 0.11f, 0.16f, 0.88f), sel ? Gold : hov ? new Color(0.7f, 0.72f, 0.82f) : BoxLine, sel ? 3f : hov ? 2f : 1f, 10f);
            Txt(new Rect(r.x + 14f, r.y + 6f, cw - 28f, 34f), "[" + ChoiceKey(i) + "]  " + w.name, 24, c.color, TextAnchor.MiddleLeft, true, false);
            WeaponIcon(new Rect(r.xMax - 54f, r.y + 4f, 40f, 40f), w.name, Color.white);
            Txt(new Rect(r.x + 14f, r.y + 44f, cw - 28f, 64f), w.blurb, 12, Color.white, TextAnchor.UpperLeft, false, true);
            Txt(new Rect(r.x + 14f, r.y + 112f, cw - 28f, 18f), "Starts with:  <b>" + f.name + "</b>", 14, Color.white, TextAnchor.MiddleLeft, false, false);
            Txt(new Rect(r.x + 14f, r.y + 134f, cw - 28f, 18f), CombatData.StatLine(f), 13, Dim, TextAnchor.MiddleLeft, true, false);
            string attrs = "";
            foreach (Attr a in f.attrs) attrs += "<color=#" + CombatData.AttrHex(a) + ">" + a.ToString().ToUpper() + "</color>  ";
            if (attrs == "" && f.arcane) attrs = "<color=#bf73ff>ARCANE</color>  (no attribute - add elements to hit weaknesses)";
            Txt(new Rect(r.x + 14f, r.y + 156f, cw - 28f, 18f), attrs, 13, Color.white, TextAnchor.MiddleLeft, true, false);
        }

        DrawControls(new Rect(rx, 316f, rw, 220f));

        string startText = "Start     [" + RoomDirector.Confirm.Keys() + "]";
        float sw = Mathf.Max(400f, TextWidth(startText, 24, true) + 70f);
        menuButton = new Rect(rcx - sw / 2f, 550f, sw, 52f);
        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3f);
        Box(menuButton, hoverButton ? new Color(0.30f, 0.40f, 0.22f, 1f) : new Color(0.18f, 0.28f, 0.14f, 0.95f), Color.Lerp(BoxLine, Gold, hoverButton ? 1f : pulse), 3f, 12f);
        Txt(menuButton, startText, 24, Color.white, TextAnchor.MiddleCenter, true, false);
        Txt(new Rect(rx, 610f, rw, 22f), "Click a weapon to select (click again to start)   |   " + RoomDirector.Choice1.Keys() + " / " + RoomDirector.Choice2.Keys() + " or " + RoomDirector.MenuPrev.Keys() + " / " + RoomDirector.MenuNext.Keys() + " to switch", 15, Color.white, TextAnchor.MiddleCenter, false, false);
        Txt(new Rect(rx, 636f, rw, 24f), "The other weapons can be earned as your secondary weapon after a stage boss.", 14, Dim, TextAnchor.MiddleCenter, false, false);

        string backText = "<  Back  (" + RoomDirector.Back.Keys() + ")";
        menuBack = new Rect(16f, 16f, Mathf.Max(170f, TextWidth(backText, 20, true) + 44f), 48f);
        Box(menuBack, hoverBack ? new Color(0.22f, 0.24f, 0.32f) : new Color(0.10f, 0.11f, 0.16f, 0.9f), hoverBack ? Gold : BoxLine, 2f, 10f);
        Txt(menuBack, backText, 20, Color.white, TextAnchor.MiddleCenter, true, false);
    }

    // mouse: hover + click on the hero / weapon cards and the buttons (the cards are placed by DrawTitle, one frame behind)
    void UpdateMenuMouse()
    {
        hoverCard = -1; hoverButton = false; hoverBack = false;
        RoomDirector rd = RoomDirector.Instance;
        Mouse m = Mouse.current;
        GState st = RoomDirector.State;
        if (rd == null || m == null || (st != GState.Title && st != GState.WeaponPick) || menuRectsState != st) return;

        Vector2 p = m.position.ReadValue();
        Vector2 g = new Vector2(p.x / s, (Screen.height - p.y) / s);
        for (int i = 0; i < menuCount; i++) if (menuRects[i].Contains(g)) hoverCard = i;
        hoverButton = menuButton.Contains(g);
        hoverBack = st == GState.WeaponPick && menuBack.Contains(g);
        if (!m.leftButton.wasPressedThisFrame) return;

        if (st == GState.Title)
        {
            if (hoverCard >= 0) { if (hoverCard == rd.SelectedChar) rd.ConfirmHero(); else rd.PickHero(hoverCard); }
            else if (hoverButton) rd.ConfirmHero();
        }
        else
        {
            if (hoverBack) rd.BackToHeroSelect();
            else if (hoverCard >= 0) { if (hoverCard == rd.SelectedWeapon) rd.ConfirmWeapon(); else rd.PickWeapon(hoverCard); }
            else if (hoverButton) rd.ConfirmWeapon();
        }
    }

    // ring slots in a row under the character card; the selected one is outlined in gold while you pick a ring to take off
    void DrawRings(RoomDirector rd, HeroController h, Rect area)
    {
        ringArea = area;
        int n = Mathf.Min(h.RingSlots, MaxRingSlots);
        const float S = 44f, gap = 6f;                      // small square slots
        Txt(new Rect(area.x, area.y - 2f, area.width, 14f), "RINGS", 11, Dim, TextAnchor.MiddleLeft, true, false);
        float top = area.y + 14f;
        for (int i = 0; i < n; i++)
        {
            Rect r = new Rect(area.x + i * (S + gap), top, S, S);
            ringRects[i] = r;
            bool worn = i < h.Rings.Count;
            bool pick = rd.SlotPick && rd.Pending is Ring;
            bool sel = pick && i == rd.SlotSel;
            Box(r, new Color(0.12f, 0.13f, 0.18f), sel ? Gold : (pick ? Color.white : BoxLine), sel ? 3f : 1f, 6f);
            if (worn) RingIcon(new Rect(r.x + 7f, r.y + 7f, S - 14f, S - 14f), h.Rings[i]);
        }
    }

    // a ring icon (no art yet): a colored ring with the ring's initial in the middle
    void RingIcon(Rect r, Wearable ring)
    {
        Sprite p = ring.pic != null ? EmberFx.Pic(ring.pic) : null;
        if (p != null)      // its own picture
        {
            p.texture.filterMode = FilterMode.Bilinear;     // 512px picture drawn small: smooth
            GUI.DrawTexture(r, p.texture, ScaleMode.ScaleToFit);
            return;
        }
        Box(r, Color.clear, ring.color, 4f, r.width / 2f);
        Txt(r, ring.Initial, 13, ring.color, TextAnchor.MiddleCenter, true, false);
    }

    // balance item slots (stacked), between the rings and the equipment block: color bar, name, and its effect
    void DrawBalance(RoomDirector rd, HeroController h, Rect area)
    {
        balanceArea = area;
        int n = Mathf.Min(h.BalanceSlots, MaxRingSlots);
        const float gap = 4f;
        bool pick = rd.SlotPick && rd.Pending is BalanceItem;
        Txt(new Rect(area.x, area.y - 2f, area.width, 14f), "BALANCE", 11, Dim, TextAnchor.MiddleLeft, true, false);
        float top = area.y + 14f, hgt = (area.height - 14f + gap) / n - gap;
        for (int i = 0; i < n; i++)
        {
            Rect r = new Rect(area.x, top + i * (hgt + gap), area.width, hgt);
            balanceRects[i] = r;
            bool sel = pick && i == rd.SlotSel;
            Box(r, new Color(0.12f, 0.13f, 0.18f), sel ? Gold : (pick ? Color.white : BoxLine), sel ? 3f : 1f, 6f);
            if (i < h.Balance.Count)
            {
                Wearable b = h.Balance[i];
                Sprite bp = b.pic != null ? EmberFx.Pic(b.pic) : null;
                float tx = 16f;                                  // where the text starts
                if (bp != null)      // its own picture on the left
                {
                    float ic = Mathf.Min(r.height - 8f, 40f);
                    bp.texture.filterMode = FilterMode.Bilinear;
                    GUI.DrawTexture(new Rect(r.x + 6f, r.y + (r.height - ic) / 2f, ic, ic), bp.texture, ScaleMode.ScaleToFit);
                    tx = ic + 12f;
                }
                else Fill(new Rect(r.x + 6f, r.y + 6f, 4f, r.height - 12f), b.color);
                Txt(new Rect(r.x + tx, r.y + 3f, r.width - tx - 6f, 18f), b.title, 12, b.color, TextAnchor.MiddleLeft, true, false);
                Txt(new Rect(r.x + tx, r.y + 20f, r.width - tx - 6f, r.height - 22f), b.desc, 10, Color.white, TextAnchor.UpperLeft, false, true);
            }
            else Txt(new Rect(r.x + 16f, r.y, r.width - 22f, r.height), "(empty)", 11, Dim, TextAnchor.MiddleLeft, false, false);
        }
    }

    // ring pick: the reward card stays up; the ring slots are drawn again on top, highlighted, with the selected ring's buff
    void DrawRingPick(RoomDirector rd)
    {
        HeroController h = rd.Hero;
        if (h == null) return;
        bool bal = rd.Pending is BalanceItem;
        Txt(new Rect(0f, 476f, vw, 26f), (bal ? "BALANCE FULL  -  choose an item (" + RoomDirector.MenuUp.Keys() + " / " + RoomDirector.MenuDown.Keys() + ")" : "RINGS FULL  -  choose a ring") + " to take off (" + RoomDirector.ConfirmReward.Keys() + " or click)     "
            + RoomDirector.Back.Keys() + " = back", 17, Gold, TextAnchor.MiddleCenter, true, false);

        Matrix4x4 old = GUI.matrix;
        GUI.matrix = panelMatrix;
        if (bal) DrawBalance(rd, h, balanceArea);       // (balance rows already show each item's effect)
        else
        {
            DrawRings(rd, h, ringArea);
            if (rd.SlotSel < h.Rings.Count) DrawRingTip(h.Rings[rd.SlotSel], ringArea);     // centered over the whole ring row
        }
        GUI.matrix = old;
    }

    // a ring's name and buff in a box just above its slot
    void DrawRingTip(Wearable ring, Rect slot)
    {
        Rect tip = new Rect(slot.x, slot.y - 58f, Mathf.Max(240f, slot.width), 52f);
        Box(tip, new Color(0.08f, 0.09f, 0.12f), Gold, 2f, 8f);
        Txt(new Rect(tip.x + 10f, tip.y + 4f, tip.width - 20f, 20f), ring.title, 14, Gold, TextAnchor.MiddleLeft, true, false);
        Txt(new Rect(tip.x + 10f, tip.y + 24f, tip.width - 20f, 24f), ring.desc, 13, Color.white, TextAnchor.UpperLeft, false, true);
    }

    // mouse over the ring slots: during gameplay it shows the ring's buff (hoverRing);
    // during the ring pick, moving over a ring selects it and a click takes it off
    void UpdateRingMouse()
    {
        hoverRing = -1;
        RoomDirector rd = RoomDirector.Instance;
        Mouse m = Mouse.current;
        GState st = RoomDirector.State;
        if (rd == null || m == null || (st != GState.Playing && !(st == GState.Reward && rd.SlotPick))) return;
        Vector2 p = m.position.ReadValue();
        Vector2 g = new Vector2(p.x / s, (Screen.height - p.y) / s);
        g = new Vector2(g.x / panelK, (g.y - 720f * (1f - panelK)) / panelK);     // into the bottom panel's (scaled) space
        bool moved = p != lastRingMouse;
        lastRingMouse = p;
        bool bal = rd.SlotPick && rd.Pending is BalanceItem;      // picking a balance slot: use those rects instead
        Rect[] rects = bal ? balanceRects : ringRects;
        int count = rd.Hero == null ? 0 : (bal ? rd.Hero.BalanceSlots : rd.Hero.RingSlots);
        for (int i = 0; i < Mathf.Min(count, MaxRingSlots); i++)
        {
            if (!rects[i].Contains(g)) continue;
            if (!bal) hoverRing = i;
            if (!rd.SlotPick) continue;
            if (moved) rd.HoverSlot(i);
            if (m.leftButton.wasPressedThisFrame) rd.SwapSlot(i);
        }
    }

    void DrawReward(RoomDirector rd)
    {
        Fill(new Rect(0f, 0f, vw, 720f), new Color(0f, 0f, 0f, 0.8f));
        Txt(new Rect(0f, 84f, vw, 50f), rd.RewardTitle, 34, Gold, TextAnchor.MiddleCenter, true, false);
        // (the label already has rich text on, so the word "drawback" can be red)
        Txt(new Rect(0f, 136f, vw, 28f), rd.RewardSub.Replace("drawback", "<color=#ff5a5a><b>drawback</b></color>"), 19, Color.white, TextAnchor.MiddleCenter, false, false);

        int n = rd.RewardOptions.Count;
        float gap = 24f;
        float cw = Mathf.Min(400f, (vw - 80f - (n - 1) * gap) / n), ch = 262f, cy = 176f;
        float x0 = vw / 2f - (n * cw + (n - 1) * gap) / 2f;
        const float iconS = 84f;                       // picture plate (32px art shows at 2x)
        Color red = new Color(1f, 0.3f, 0.3f), redText = new Color(1f, 0.62f, 0.58f);
        for (int i = 0; i < n; i++)
        {
            RoomDirector.RewardOption o = rd.RewardOptions[i];
            Rect r = new Rect(x0 + i * (cw + gap), cy, cw, ch);
            bool sel = (i == rd.RewardSel);
            Box(r, new Color(0.11f, 0.12f, 0.17f), sel ? Gold : BoxLine, sel ? 3f : 1f, 10f);

            // picture of what you get (its own picture, else the weapon it is for)
            Color tint = o.dim ? new Color(0.5f, 0.5f, 0.55f) : Color.white;
            Rect ir = new Rect(r.xMax - iconS - 12f, r.y + 12f, iconS, iconS);
            bool hasIcon = PicIcon(ir, o.pic, tint) || (o.icon != null && WeaponIcon(ir, o.icon, tint));

            Txt(new Rect(r.x + 14f, r.y + 14f, cw - 28f - (hasIcon ? iconS + 6f : 0f), 40f), "[" + ChoiceKey(i) + "]  " + o.title, 26, sel ? Gold : Color.white, TextAnchor.MiddleLeft, true, false);

            float ty = r.y + (hasIcon ? 12f + iconS + 10f : 62f), tw = cw - 28f, avail = r.yMax - 12f - ty;
            int size = 19;                              // big text, but shrinks for the very long descriptions
            while (size > 13 && TextHeight(o.desc, size, false, tw) + (o.drawback != null ? 28f + TextHeight(o.drawback, size, false, tw) : 0f) > avail) size--;
            float dh = TextHeight(o.desc, size, false, tw) + 2f;
            Txt(new Rect(r.x + 14f, ty, tw, dh), o.desc, size, Color.white, TextAnchor.UpperLeft, false, true);
            if (o.drawback != null)                     // balance items: the bad part in red
            {
                Txt(new Rect(r.x + 14f, ty + dh + 6f, tw, 20f), "DRAWBACK", Mathf.Min(size, 17), red, TextAnchor.UpperLeft, true, false);
                Txt(new Rect(r.x + 14f, ty + dh + 26f, tw, TextHeight(o.drawback, size, false, tw) + 2f), o.drawback, size, redText, TextAnchor.UpperLeft, false, true);
            }
        }

        string keys = n > 1 ? RoomDirector.Choice1.Keys() + " / " + RoomDirector.Choice2.Keys() + (n > 2 ? " / " + RoomDirector.Choice3.Keys() : "")
                             + " or " + RoomDirector.MenuPrev.Keys() + " / " + RoomDirector.MenuNext.Keys() + " to choose    |    " : "";
        Txt(new Rect(0f, 442f, vw, 30f), keys + RoomDirector.ConfirmReward.Keys() + " to confirm", 20, Color.white, TextAnchor.MiddleCenter, true, false);
        if (rd.SlotPick) DrawRingPick(rd);
    }

    void DrawPause()
    {
        Fill(new Rect(0f, 0f, vw, 720f), new Color(0f, 0f, 0f, 0.75f));
        Txt(new Rect(0f, 70f, vw, 60f), "PAUSED", 44, Color.white, TextAnchor.MiddleCenter, true, false);
        DrawControls(new Rect(vw / 2f - 410f, 160f, 820f, 210f));
        Txt(new Rect(0f, 400f, vw, 30f), "Press " + RoomDirector.Pause.Keys() + " to resume     |     " + RoomDirector.OpenKeybindsKey.Keys() + " = keybinds", 20, Gold, TextAnchor.MiddleCenter, true, false);
        Txt(new Rect(0f, 440f, vw, 30f), RoomDirector.Retry.Keys() + " = restart run (same hero + weapon)     |     " + RoomDirector.ToTitle.Keys() + " = quit to main menu", 20, Color.white, TextAnchor.MiddleCenter, true, false);
    }

    void DrawKeybinds(RoomDirector rd)
    {
        Fill(new Rect(0f, 0f, vw, 720f), new Color(0.05f, 0.05f, 0.08f, 1f));
        Txt(new Rect(0f, 14f, vw, 44f), "KEYBINDS", 34, Color.white, TextAnchor.MiddleCenter, true, false);
        Txt(new Rect(0f, 56f, vw, 22f), "Up / Down: choose     Enter: rebind     Backspace: reset all     Esc: back", 15, Dim, TextAnchor.MiddleCenter, false, false);

        if (KeyBinds.Rows.Count == 0)
            Txt(new Rect(0f, 120f, vw, 30f), "No keys leased yet", 18, Dim, TextAnchor.MiddleCenter, false, false);

        // two columns so ~22 rows fit on a 720 px screen
        // two columns; rows shrink a bit when there are many keys, so everything stays on screen
        int perCol = Mathf.Max(12, Mathf.CeilToInt(KeyBinds.Rows.Count / 2f));
        float rowH = Mathf.Min(44f, (712f - 96f) / perCol);
        float colW = 400f;
        float x0 = vw / 2f - colW - 10f;
        for (int i = 0; i < KeyBinds.Rows.Count; i++)
        {
            KeyBinds.Row row = KeyBinds.Rows[i];
            float x = x0 + (i / perCol) * (colW + 20f);
            float y = 96f + (i % perCol) * rowH;
            Rect r = new Rect(x, y, colW, rowH - 6f);

            bool sel = (i == rd.KeybindSel);
            Fill(r, sel ? new Color(0.22f, 0.24f, 0.32f) : new Color(0.12f, 0.13f, 0.18f));
            if (sel) Fill(new Rect(r.x, r.y, 4f, r.height), Gold);

            string key = (sel && KeyBinds.IsRebinding) ? "Press a key...  (Esc cancels)" : KeyBinds.KeyText(row);
            Txt(new Rect(r.x + 14f, r.y, 180f, r.height), row.label, 15, Color.white, TextAnchor.MiddleLeft, true, false);
            Txt(new Rect(r.x + 190f, r.y, colW - 200f, r.height), key, 15, sel ? Gold : Dim, TextAnchor.MiddleRight, sel, false);
        }
    }

    void DrawEnd(RoomDirector rd, bool won)
    {
        Fill(new Rect(0f, 0f, vw, 720f), new Color(0f, 0f, 0f, 0.8f));
        if (won)
        {
            Txt(new Rect(0f, 180f, vw, 70f), "RUN COMPLETE!", 58, Gold, TextAnchor.MiddleCenter, true, false);
            Txt(new Rect(0f, 260f, vw, 30f), "You beat all " + RoomDirector.StageCount + " stages. The final boss is defeated!", 20, Color.white, TextAnchor.MiddleCenter, false, false);
            if (!string.IsNullOrEmpty(rd.EarnedWeapon))
                Txt(new Rect(0f, 294f, vw, 30f), "Secondary weapon earned: <b>" + rd.EarnedWeapon + "</b>", 18, Dim, TextAnchor.MiddleCenter, false, false);
        }
        else
        {
            Txt(new Rect(0f, 200f, vw, 70f), "GAME OVER", 58, new Color(1f, 0.35f, 0.35f), TextAnchor.MiddleCenter, true, false);
            Txt(new Rect(0f, 280f, vw, 30f), "You fell in  " + rd.Rooms[rd.RoomIndex].name, 20, Color.white, TextAnchor.MiddleCenter, false, false);
        }
        Txt(new Rect(0f, 360f, vw, 30f), "Press " + RoomDirector.Retry.Keys() + " to retry (same hero + weapon)     |     " + RoomDirector.ToTitle.Keys() + " for the title screen", 20, Color.white, TextAnchor.MiddleCenter, true, false);
    }
}