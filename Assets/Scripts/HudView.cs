using System.Collections.Generic;
using UnityEngine;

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
    float s = 1f;      // GUI scale (layout is designed for 720 px tall)
    float vw = 1280f;  // virtual width
    Camera cam;
    Texture2D triUp, triDown, triLeft, triRight;

    static readonly Color Gold = new Color(1f, 0.85f, 0.25f);
    static readonly Color Dim = new Color(0.62f, 0.65f, 0.72f);
    static readonly Color BoxFill = new Color(0.09f, 0.10f, 0.13f);
    static readonly Color BoxLine = new Color(0.42f, 0.44f, 0.52f);
    static readonly Color PanelBg = new Color(0.07f, 0.08f, 0.11f, 0.97f);

    const int MaxWeaponsPerClass = 3;   // design target: 3 weapons per class (unknown ones show as ???)

    void Update()
    {
        float dt = Time.deltaTime;
        for (int i = floats.Count - 1; i >= 0; i--)
        {
            floats[i].t += dt;
            if (floats[i].t > 1f) floats.RemoveAt(i);
        }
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
    void WeaponIcon(Rect r, string weaponName, Color tint)
    {
        Sprite sp = PixelDraw.Icon(weaponName);                  // sword, axe, dagger, hammer
        if (sp == null) sp = PixelFx.WeaponIcon(weaponName);
        if (sp == null) sp = SpriteFactory.Tile(SpriteFactory.WeaponTile(weaponName));
        DrawIcon(r, sp, tint);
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

        Txt(new Rect(16f, 650f, 326f, 60f),
            "Attacks fire <b>automatically</b> at the nearest enemy (gold marker).\nYou just move: <b>" + HeroController.Move.Keys() + "</b>.",
            12, Dim, TextAnchor.UpperLeft, false, true);

        DrawEquipment(h, Mathf.Max(356f, pw - 16f - 904f));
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
        const float W = 904f, BW = 84f, BH = 32f, G = 4f;
        Box(new Rect(ex, 530f, W, 184f), new Color(0.06f, 0.07f, 0.09f), new Color(0.3f, 0.32f, 0.4f), 2f, 10f);
        Txt(new Rect(ex + 14f, 534f, 200f, 16f), "EQUIPMENT", 12, Dim, TextAnchor.MiddleLeft, true, false);

        float cx = ex + W / 2f;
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

        // ---- cards ----
        DrawWeaponCard(new Rect(ex + 12f, 552f, 196f, 136f), h, 0);
        DrawWeaponCard(new Rect(ex + W - 12f - 196f, 552f, 196f, 136f), h, 1);
    }

    void DrawWeaponCard(Rect r, HeroController h, int slot)
    {
        string role = slot == 0 ? "PRIMARY" : "SECONDARY";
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
        WeaponIcon(new Rect(r.xMax - 46f, r.y + 6f, 34f, 34f), ow.Def.name, active ? Color.white : new Color(0.6f, 0.6f, 0.6f));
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
        Box(area, new Color(0.1f, 0.11f, 0.15f, 0.95f), Color.clear, 0f, 8f);
        Txt(new Rect(area.x + 16f, area.y + 8f, 300f, 24f), "CONTROLS", 18, Gold, TextAnchor.MiddleLeft, true, false);

        string[,] rows =
        {
            { HeroController.Move.Keys(), "Move  (that's all your left hand does, plus " + HeroController.Ability.Keys() + ")" },
            { "(automatic)", "Attacks fire on their own at the nearest enemy in range" },
            { HeroController.PrevWeapon.Keys() + " / " + HeroController.NextWeapon.Keys(), "Switch weapon  (primary / secondary)" },
            { HeroController.NextElement.Keys() + " / " + HeroController.PrevElement.Keys(), "Switch element  (none / the ones you have earned)" },
            { HeroController.Ability.Keys(), "Character ability  (Vanguard: Dash, Ember: Roll, Sorcerer: Blink)" },
            { HeroController.Special.Keys(), "Special  (Ember: Rapid Fire / Soul Banner: Soul Burst / Homerun: charge)" },
            { RoomDirector.Pause.Keys(), "Pause" }
        };

        for (int i = 0; i < rows.GetLength(0); i++)
        {
            float y = area.y + 40f + i * 24f;
            Txt(new Rect(area.x + 16f, y, 190f, 24f), rows[i, 0], 15, Color.white, TextAnchor.MiddleLeft, true, false);
            Txt(new Rect(area.x + 210f, y, area.width - 226f, 24f), rows[i, 1], 14, Dim, TextAnchor.MiddleLeft, false, false);
        }
    }

    void DrawTitle(RoomDirector rd)
    {
        Fill(new Rect(0f, 0f, vw, 720f), new Color(0.05f, 0.05f, 0.08f, 1f));
        Txt(new Rect(0f, 18f, vw, 52f), "WARDEN'S KEEP", 42, Color.white, TextAnchor.MiddleCenter, true, false);

        if (RoomDirector.State == GState.WeaponPick) { DrawWeaponPick(rd); return; }

        Txt(new Rect(0f, 70f, vw, 24f), "Step 1 of 2  -  choose a hero", 15, Dim, TextAnchor.MiddleCenter, false, false);

        int nh = CombatData.Roster.Length;
        float cw = nh > 2 ? 300f : 400f, gap = 20f;
        float x0 = vw / 2f - (nh * cw + (nh - 1) * gap) / 2f;
        for (int i = 0; i < nh; i++)
        {
            CharacterDef c = CombatData.Roster[i];
            Rect r = new Rect(x0 + i * (cw + gap), 110f, cw, 150f);
            bool sel = (i == rd.SelectedChar);
            Box(r, new Color(0.12f, 0.13f, 0.18f), sel ? Gold : BoxLine, sel ? 3f : 1f, 10f);
            Txt(new Rect(r.x + 14f, r.y + 6f, cw - 28f, 34f), "[" + ChoiceKey(i) + "]  " + c.name, 24, c.color, TextAnchor.MiddleLeft, true, false);
            Txt(new Rect(r.x + 14f, r.y + 44f, cw - 28f, 100f), c.blurb, 13, Color.white, TextAnchor.UpperLeft, false, true);
        }

        DrawControls(new Rect(vw / 2f - 410f, 280f, 820f, 210f));

        Txt(new Rect(0f, 520f, vw, 36f), "Press " + RoomDirector.Confirm.Keys() + " to choose this hero    (" + RoomDirector.Choice1.Keys() + " / " + RoomDirector.Choice2.Keys() + (nh > 2 ? " / " + RoomDirector.Choice3.Keys() : "") + " or " + RoomDirector.MenuPrev.Keys() + " / " + RoomDirector.MenuNext.Keys() + " to switch)    " + RoomDirector.OpenKeybindsKey.Keys() + " = keybinds", 22, Color.white, TextAnchor.MiddleCenter, true, false);
        Txt(new Rect(0f, 572f, vw, 24f), "Rooms stay locked until every enemy is dead. Every enemy has a strength and a weakness - read the labels!", 14, Dim, TextAnchor.MiddleCenter, false, false);
        Txt(new Rect(0f, 598f, vw, 24f), "Clear rooms to earn an ACTION (room 1) and ELEMENTS (rooms 2 and 3). Beat the boss for a second weapon.", 14, Dim, TextAnchor.MiddleCenter, false, false);
        Txt(new Rect(0f, 630f, vw, 24f), "Attributes:  <color=#d9f2ff>SLASH</color>   <color=#80e08c>PUNCTURE</color>   <color=#ff9a3d>FIRE</color> (burns)   <color=#8fd4ff>FROZEN</color> (slows)   <color=#d9b380>IMPACT</color> (blunt)", 14, Color.white, TextAnchor.MiddleCenter, false, false);
    }

    void DrawWeaponPick(RoomDirector rd)
    {
        CharacterDef c = CombatData.Roster[rd.SelectedChar];
        Txt(new Rect(0f, 70f, vw, 24f), "Step 2 of 2  -  choose " + c.name + "'s primary weapon", 15, Dim, TextAnchor.MiddleCenter, false, false);

        int nw = c.weapons.Length;
        float cw = nw > 2 ? 300f : 400f, gap = 20f;
        float x0 = vw / 2f - (nw * cw + (nw - 1) * gap) / 2f;
        for (int i = 0; i < nw; i++)
        {
            WeaponDef w = CombatData.Weapons[c.weapons[i]];
            FunctionDef f = w.actions[0];
            Rect r = new Rect(x0 + i * (cw + gap), 110f, cw, 190f);
            bool sel = (i == rd.SelectedWeapon);
            Box(r, new Color(0.12f, 0.13f, 0.18f), sel ? Gold : BoxLine, sel ? 3f : 1f, 10f);
            Txt(new Rect(r.x + 14f, r.y + 6f, cw - 28f, 34f), "[" + ChoiceKey(i) + "]  " + w.name, 24, c.color, TextAnchor.MiddleLeft, true, false);
            WeaponIcon(new Rect(r.xMax - 54f, r.y + 4f, 40f, 40f), w.name, Color.white);
            Txt(new Rect(r.x + 14f, r.y + 44f, cw - 28f, 64f), w.blurb, nw > 2 ? 12 : 14, Color.white, TextAnchor.UpperLeft, false, true);
            Txt(new Rect(r.x + 14f, r.y + 112f, cw - 28f, 18f), "Starts with:  <b>" + f.name + "</b>", 14, Color.white, TextAnchor.MiddleLeft, false, false);
            Txt(new Rect(r.x + 14f, r.y + 134f, cw - 28f, 18f), CombatData.StatLine(f), 13, Dim, TextAnchor.MiddleLeft, true, false);
            string attrs = "";
            foreach (Attr a in f.attrs) attrs += "<color=#" + CombatData.AttrHex(a) + ">" + a.ToString().ToUpper() + "</color>  ";
            if (attrs == "" && f.arcane) attrs = "<color=#bf73ff>ARCANE</color>  (no attribute - add elements to hit weaknesses)";
            Txt(new Rect(r.x + 14f, r.y + 156f, cw - 28f, 18f), attrs, 13, Color.white, TextAnchor.MiddleLeft, true, false);
        }

        DrawControls(new Rect(vw / 2f - 410f, 320f, 820f, 210f));

        Txt(new Rect(0f, 550f, vw, 36f), "Press " + RoomDirector.Confirm.Keys() + " to start    (" + RoomDirector.Choice1.Keys() + " / " + RoomDirector.Choice2.Keys() + " or " + RoomDirector.MenuPrev.Keys() + " / " + RoomDirector.MenuNext.Keys() + " to switch)", 22, Color.white, TextAnchor.MiddleCenter, true, false);
        Txt(new Rect(0f, 594f, vw, 24f), RoomDirector.Back.Keys() + " = back to hero select.  The other weapon can be earned as your secondary weapon after the stage boss.", 14, Dim, TextAnchor.MiddleCenter, false, false);
    }

    void DrawReward(RoomDirector rd)
    {
        Fill(new Rect(0f, 0f, vw, 720f), new Color(0f, 0f, 0f, 0.8f));
        Txt(new Rect(0f, 110f, vw, 50f), rd.RewardTitle, 34, Gold, TextAnchor.MiddleCenter, true, false);
        Txt(new Rect(0f, 162f, vw, 26f), rd.RewardSub, 17, Color.white, TextAnchor.MiddleCenter, false, false);

        int n = rd.RewardOptions.Count;
        float cw = 320f, gap = 24f;
        float x0 = vw / 2f - (n * cw + (n - 1) * gap) / 2f;
        for (int i = 0; i < n; i++)
        {
            RoomDirector.RewardOption o = rd.RewardOptions[i];
            Rect r = new Rect(x0 + i * (cw + gap), 220f, cw, 190f);
            bool sel = (i == rd.RewardSel);
            Box(r, new Color(0.11f, 0.12f, 0.17f), sel ? Gold : BoxLine, sel ? 3f : 1f, 10f);
            Txt(new Rect(r.x + 14f, r.y + 8f, cw - 28f, 34f), "[" + ChoiceKey(i) + "]  " + o.title, 22, sel ? Gold : Color.white, TextAnchor.MiddleLeft, true, false);
            WeaponIcon(new Rect(r.xMax - 54f, r.y + 4f, 40f, 40f), o.title, Color.white);
            Txt(new Rect(r.x + 14f, r.y + 50f, cw - 28f, 130f), o.desc, 14, Color.white, TextAnchor.UpperLeft, false, true);
        }

        string keys = n > 1 ? RoomDirector.Choice1.Keys() + " / " + RoomDirector.Choice2.Keys() + (n > 2 ? " / " + RoomDirector.Choice3.Keys() : "")
                             + " or " + RoomDirector.MenuPrev.Keys() + " / " + RoomDirector.MenuNext.Keys() + " to choose    |    " : "";
        Txt(new Rect(0f, 440f, vw, 30f), keys + RoomDirector.ConfirmReward.Keys() + " to confirm", 20, Color.white, TextAnchor.MiddleCenter, true, false);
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