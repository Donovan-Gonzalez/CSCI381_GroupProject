using System.Collections.Generic;
using UnityEngine;

// Small pixel sprites drawn in code (no image files): held weapons that the art atlas doesn't have
// (sword, axe, dagger, bow, hammer, bomb, radio), the thrown axe / dagger, the Homerun meteor,
// the Soul Banner ghosts (wailing ghost, flaming skull, ice wraith) and the Black Hole bone hands.
// Each picture is a text grid: one character = one pixel, '.' = transparent. 16 pixels = 1 world unit.
// Generated from a preview script; edit the grids here directly if you want to tweak a picture.
public static class PixelDraw
{
    const float PixelsPerUnit = 16f;
    static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();

    static readonly Dictionary<char, Color32> Pal = new Dictionary<char, Color32>
    {
        { 'k', new Color32(28, 24, 36, 255) },
        { 'S', new Color32(240, 245, 255, 255) },
        { 's', new Color32(196, 206, 222, 255) },
        { 'd', new Color32(120, 130, 150, 255) },
        { 'D', new Color32(84, 92, 110, 255) },
        { 'b', new Color32(118, 76, 46, 255) },
        { 'B', new Color32(160, 108, 64, 255) },
        { 'g', new Color32(236, 196, 72, 255) },
        { 'G', new Color32(176, 132, 40, 255) },
        { 'r', new Color32(176, 52, 46, 255) },
        { 'R', new Color32(214, 84, 64, 255) },
        { 'w', new Color32(236, 226, 200, 255) },
        { 'n', new Color32(58, 58, 70, 255) },
        { 'N', new Color32(92, 94, 108, 255) },
        { 'o', new Color32(255, 150, 40, 255) },
        { 'O', new Color32(255, 96, 32, 255) },
        { 'y', new Color32(255, 232, 120, 255) },
        { 'a', new Color32(214, 130, 52, 255) },
        { 'A', new Color32(120, 70, 34, 255) },
        { 'W', new Color32(236, 240, 246, 255) },
        { 'V', new Color32(150, 158, 172, 255) },
        { 'M', new Color32(128, 134, 150, 255) },
        { 'm', new Color32(70, 72, 86, 255) },
        { 'z', new Color32(44, 44, 56, 255) },
        { 'T', new Color32(200, 124, 72, 255) },
        { 'h', new Color32(244, 196, 116, 255) },
        { 'X', new Color32(240, 236, 220, 255) },
        { 'Y', new Color32(176, 168, 150, 255) },
        { 'Z', new Color32(30, 10, 45, 255) },
        { 'H', new Color32(90, 40, 150, 255) },
        { 'F', new Color32(170, 110, 240, 255) },
        { 'l', new Color32(150, 226, 118, 255) },
        { 'L', new Color32(78, 148, 70, 255) },
        { 'x', new Color32(255, 70, 60, 255) },
        { 'p', new Color32(214, 232, 236, 255) },
        { 'P', new Color32(160, 186, 198, 255) },
        { 'q', new Color32(100, 126, 144, 255) },
        { 'Q', new Color32(52, 68, 88, 255) },
        { 'e', new Color32(34, 40, 58, 255) },
        { 'u', new Color32(232, 224, 200, 255) },
        { 'U', new Color32(178, 168, 146, 255) },
        { 'v', new Color32(110, 100, 86, 255) },
        { 'c', new Color32(255, 120, 30, 255) },
        { 'i', new Color32(206, 240, 255, 255) },
        { 'I', new Color32(130, 196, 236, 255) },
        { 'j', new Color32(70, 130, 190, 255) },
        { 'J', new Color32(30, 60, 110, 255) },
        { 't', new Color32(120, 255, 255, 255) },
    };

    // the frames of a picture: "ghost" -> ghost_0, ghost_1 ...; "sword" -> just sword
    public static Sprite[] Frames(string name)
    {
        Sprite[] got;
        if (cache.TryGetValue(name, out got)) return got;
        List<Sprite> list = new List<Sprite>();
        string[] one;
        if (Maps.TryGetValue(name, out one)) list.Add(Build(name, one));
        for (int i = 0; Maps.TryGetValue(name + "_" + i, out one); i++) list.Add(Build(name + "_" + i, one));
        got = list.Count > 0 ? list.ToArray() : null;
        cache[name] = got;
        return got;
    }

    static Sprite Build(string name, string[] rows)
    {
        int h = rows.Length, w = rows[0].Length;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = x < rows[y].Length ? rows[y][x] : '.';
                Color32 col;
                px[(h - 1 - y) * w + x] = c != '.' && Pal.TryGetValue(c, out col) ? col : new Color32(0, 0, 0, 0);
            }
        tex.SetPixels32(px);
        tex.Apply();
        Sprite sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
        sp.name = name;
        return sp;
    }

    // puts the picture on a sprite renderer, `size` world units across its longest side; animates if it has frames
    public static bool Dress(SpriteRenderer sr, string name, float size, float fps)
    {
        Sprite[] f = Frames(name);
        if (sr == null || f == null) return false;
        sr.sprite = f[0];
        float natural = Mathf.Max(f[0].rect.width, f[0].rect.height) / PixelsPerUnit;
        float k = size / natural;
        sr.transform.localScale = new Vector3(k, k, 1f);
        if (fps > 0f && f.Length > 1)
        {
            FxLoop loop = sr.gameObject.GetComponent<FxLoop>();
            if (loop == null) loop = sr.gameObject.AddComponent<FxLoop>();
            loop.Setup(f, fps);
        }
        return true;
    }

    // icon for menus / the equipment panel (null = use the atlas or the old tile)
    public static Sprite Icon(string weaponName)
    {
        float r, m;
        if (weaponName == "Firearms") return null;          // the revolver from the art atlas
        return Held(weaponName, FnKind.Projectile, out r, out m);
    }

    // the picture in the hero's hand. action matters for Firearms (revolver / bomb / radio)
    public static Sprite Held(string weaponName, FnKind action, out float baseRot, out float scaleMul)
    {
        baseRot = 0f; scaleMul = 1f;
        string n = null;
        switch (weaponName)
        {
            case "Sword": n = "sword"; baseRot = -45f; break;                  // drawn tip up-right
            case "Dagger": n = "dagger"; baseRot = -45f; scaleMul = 0.85f; break;
            case "Axe": n = "axe"; baseRot = -90f; scaleMul = 0.8f; break;     // double-bit axe, drawn standing up, head on top
            case "Bow": n = "bow"; baseRot = -135f; scaleMul = 0.8f; break;   // drawn curving up-left, string down-right
            case "Hammer": n = "hammer"; baseRot = -90f; scaleMul = 0.62f; break;  // long war hammer (32 px tall)
            case "Firearms":
                if (action == FnKind.Bomb) { n = "bomb"; scaleMul = 0.75f; }
                else if (action == FnKind.Bomber) { n = "radio"; scaleMul = 0.8f; }
                break;
        }
        if (n == null) return null;
        Sprite[] f = Frames(n);
        return f != null ? f[0] : null;
    }

    static readonly Dictionary<string, string[]> Maps = new Dictionary<string, string[]>
    {
        { "sword", new[] {
            "..............kk",
            ".............kSk",
            "............kSsk",
            "...........kSsk.",
            "..........kSsk..",
            ".........kSsk...",
            "........kSsk....",
            ".......kSsk.....",
            "..kk..kSsk......",
            "..kgkkSsk.......",
            "...kgGsk........",
            "....kGgk........",
            "...kbkkgk.......",
            "..kbk..kgk......",
            ".kgk....kk......",
            ".kk.............",
        } },
        { "axe", new[] {
            "..........kk..........",
            "...kk....kSsk....kk...",
            "..kSdk...ksdk...kDSk..",
            ".kSsdk...ksdk...kDdSk.",
            ".kSssdk..kNnk..kDdsSk.",
            "kSssssdkkksdkkkDdsssSk",
            "kSssssssdksdkDdsssssSk",
            "kSsssssssssdddssssssSk",
            "kSssssssdksdkDdsssssSk",
            "kSssssdkkksdkkkDdsssSk",
            ".kSssdk..kNnk..kDdsSk.",
            ".kSsdk...ksdk...kDdSk.",
            "..kSdk...ksdk...kDSk..",
            "...kk....ksdk....kk...",
            ".........kbBk.........",
            ".........kAak.........",
            ".........kbBk.........",
            ".........kAak.........",
            ".........kbBk.........",
            ".........kbBk.........",
            ".........kAak.........",
            ".........kbBk.........",
            ".........ksSk.........",
            "..........kk..........",
        } },
        { "hammer", new[] {
            "..kkkkkkkkkkkkkk..",
            ".kMgMMMMMMMMMMgMk.",
            "kmggmmWWWWWWmmggmk",
            "kmggmmWddddVmmggmk",
            "kmggmmWddddVmmggmk",
            "kmGGmmWddddVmmGGmk",
            "kmGGmmWddddVmmGGmk",
            "kmGGmmWVVVVVmmGGmk",
            ".kmGzzzzzzzzzzGmk.",
            "..kkkkkkkkkkkkkk..",
            "......kgGGgk......",
            ".......kgGk.......",
            ".......kbBk.......",
            ".......kbBk.......",
            ".......kbBk.......",
            ".......kbBk.......",
            ".......kbBk.......",
            ".......kgGk.......",
            ".......kbBk.......",
            ".......kbBk.......",
            ".......kbBk.......",
            ".......kbBk.......",
            ".......kbBk.......",
            ".......kbBk.......",
            ".......kgGk.......",
            ".......kAAk.......",
            ".......kbAk.......",
            ".......kAAk.......",
            "......kgGGgk......",
            ".......kbBk.......",
            "......kGggGk......",
            ".......kkkk.......",
        } },
        { "dagger", new[] {
            "................",
            "................",
            "...........kkk..",
            "..........kSSSk.",
            ".........kSSsdk.",
            "........kSSsdk..",
            "...kkk.kSssdk...",
            "...kgGkkSsdk....",
            "....kgGkddk.....",
            ".....kgGGk......",
            "....kbkGgGk.....",
            "...kbBk.kgGk....",
            "..kbBk...kGgk...",
            ".kgGk.....kkk...",
            ".kGgk...........",
            "..kk............",
        } },
        { "bow", new[] {
            "...................k..",
            "..............kkkkkbk.",
            "..........kkkkbbbTTTbk",
            ".........kbbTTTTTbbbk.",
            ".......kkbTTTbbkkkhk..",
            "......kbTTbkkkk.khk...",
            ".....kbTbbk....khk....",
            "....kQqQkk....khk.....",
            "....kPQk.....khk......",
            "...kQqk.....khk.......",
            "..kbTQk....khk........",
            "..kbTk....khk.........",
            "..kTbk...khk..........",
            "..kTbk..khk...........",
            ".kbTk..khk............",
            ".kbTk.khk.............",
            ".kTbkkhk..............",
            ".kTbkhk...............",
            ".kTbhk................",
            "kbTbk.................",
            ".kbk..................",
            "..k...................",
        } },
        { "bomb", new[] {
            "..........y.....",
            ".........yoy....",
            "..........O.....",
            ".........kk.....",
            "........kbk.....",
            "......kkkkk.....",
            "....kknnnnnkk...",
            "...knnNSNnnnnk..",
            "..knnNSNnnnnnnk.",
            "..knnnNnnnnnnnk.",
            "..knnnnnnnnnnnk.",
            "..knnnnnnnnnnnk.",
            "..knnnnnnnnnnDk.",
            "...knnnnnnnnDk..",
            "....kknnnDDkk...",
            "......kkkkk.....",
        } },
        { "radio", new[] {
            "....kk..........",
            "....kxk.........",
            "....kNk.........",
            "....kNk.........",
            "....kNk.........",
            "...kkkkkkkk.....",
            "..kLLLLLLLLk....",
            "..kLkkkkkkLk....",
            "..kLklllxkLk....",
            "..kLkkkkkkLk....",
            "..kLnLnLnLLk....",
            "..kLLnLnLnLk....",
            "..kLnLnLnLLk....",
            "..kLLLLLLLLk....",
            "..kLLkkkkLLk....",
            "...kkkkkkkk.....",
        } },
        { "ghost_0", new[] {
            ".....kkkkk......",
            "...kkpppppkk....",
            "..kpppppppppk...",
            ".kpppppppppPPk..",
            ".kppkkppppkkPk..",
            ".kpkeekppkeekPk.",
            ".kpkeeepkeeekPk.",
            ".kppkeekpkeePPk.",
            ".kppppppppppPPk.",
            ".kppppkeekpPPPk.",
            "kPpppkeeeekPPPk.",
            "kPkppkeeeekPPkPk",
            "kPkkppkeeekPPkPk",
            "kqkkpppkkkpPPkqk",
            "kk.kppppppPPPkkk",
            "...kPpppPPPqk...",
            "...kqPpPPqqk....",
            "....kqPPqqk.....",
            ".....kqPqk......",
            "......kqk.......",
            ".......kk.......",
        } },
        { "ghost_1", new[] {
            ".....kkkkk......",
            "...kkpppppkk....",
            "..kpppppppppk...",
            ".kpppppppppPPk..",
            ".kppkkppppkkPk..",
            ".kpkeekppkeekPk.",
            ".kpkeeepkeeekPk.",
            ".kppkeekpkeePPk.",
            ".kppppppppppPPk.",
            ".kppppkeekpPPPk.",
            "kPpppkeeeekPPPk.",
            "kPkppkeeeekPPkPk",
            "kPkkppkeeekPPkPk",
            "kqkkpppkkkpPPkqk",
            "kk.kppppppPPPkkk",
            "...kPpppPPPqk...",
            "..kqPpPPqqk.....",
            "..kqPPqqk.......",
            ".kqPqk..........",
            ".kqk............",
            ".kk.............",
        } },
        { "skull_0", new[] {
            "...o....O...o...",
            "..oO.y.oOo.Oo...",
            "..OyOoyOyOoyO.o.",
            ".oOyyOyyOyyOOoO.",
            ".o..kkkkkkk...OO",
            ".O.kuuuuuuuk...o",
            ".okuuuuuuuuUk.OO",
            ".OkuuuuuuuuUk..o",
            ".okueeuuuueeUkOO",
            ".OkueeeuueeeUk.o",
            ".okuecekkeceUkOO",
            "..kUueeuueeuUk..",
            "...kUuukkuuUk...",
            "....kuwuwuwk....",
            "....kvkvkvkk....",
            ".....kkkkkk.....",
        } },
        { "skull_1", new[] {
            "....O..o....O...",
            "..o.Oo.Oy..oO...",
            ".oOoyOoyOOoyOo..",
            ".OyyOyyOyyOyyO..",
            ".O..kkkkkkk....o",
            ".o.kuuuuuuuk..OO",
            ".OkuuuuuuuuUk..o",
            ".okuuuuuuuuUk.OO",
            ".OkueeuuuueeUk.o",
            ".okueeeuueeeUkOO",
            ".OkuecekkeceUk.o",
            "..kUueeuueeuUk..",
            "...kUuukkuuUk...",
            "....kuwuwuwk....",
            "....kvkvkvkk....",
            ".....kkkkkk.....",
        } },
        { "skull_2", new[] {
            "..o....O..o.....",
            "..Oo..oOy.oO..o.",
            ".oOyOoyOyOoyOoO.",
            "..OyyOyyOyyOyOo.",
            ".o..kkkkkkk...OO",
            ".O.kuuuuuuuk...o",
            ".okuuuuuuuuUk.OO",
            ".OkuuuuuuuuUk..o",
            ".okueeuuuueeUkOO",
            ".OkueeeuueeeUk.o",
            ".okuecekkeceUkOO",
            "..kUueeuueeuUk..",
            "...kUuukkuuUk...",
            "....kuwuwuwk....",
            "....kvkvkvkk....",
            ".....kkkkkk.....",
        } },
        { "ice_0", new[] {
            "..k...k..k...k..",
            "..kk.kik.kik.kk.",
            "..kikIIkkIikiIk.",
            ".kiiIiiIiiIiIIk.",
            ".kiiiiiiiiiiIIk.",
            ".kikkiiiikkiIIk.",
            ".kkttkiikttkIIk.",
            ".kiktkiiiktkIIk.",
            ".kiiiiiiiiiiIIk.",
            ".kiiiikjjkiIIIk.",
            "kIiiikjJJjkIIIk.",
            "kIkiikjJJjkIIkIk",
            "kIkkiikjjkIIIkIk",
            "kjkkiiikkiiIIkjk",
            "kjk.kiiiiiiIIkjk",
            "kk..kiiiiiIIIk.k",
            ".....kk.....kk..",
            "....kIiiIIjjk...",
            ".....kIjjjjk....",
            ".....kjk.kjk....",
            "......k...k.....",
        } },
        { "ice_1", new[] {
            "..k...k..k...k..",
            "..kk.kik.kik.kk.",
            "..kikIIkkIikiIk.",
            ".kiiIiiIiiIiIIk.",
            ".kiiiiiiiiiiIIk.",
            ".kikkiiiikkiIIk.",
            ".kkttkiikttkIIk.",
            ".kiktkiiiktkIIk.",
            ".kiiiiiiiiiiIIk.",
            ".kiiiikjjkiIIIk.",
            "kIiiikjJJjkIIIk.",
            "kIkiikjJJjkIIkIk",
            "kIkkiikjjkIIIkIk",
            "kjkkiiikkiiIIkjk",
            "kjk.kiiiiiiIIkjk",
            "kk..kiiiiiIIIk.k",
            ".....kk.....kk..",
            "....kIiiIIjjk...",
            "....kIjjjjk.....",
            "...kjk..kjk.....",
            "....k....k......",
        } },
        { "meteor_0", new[] {
            "................",
            ".......y........",
            ".......yo.......",
            "................",
            "................",
            ".......OyO......",
            "......OyyoO.....",
            "......OoyoO.....",
            ".......oyo......",
            "......oyyOO.....",
            "....OOyyyoO.....",
            "....OoyyyooO....",
            "....Ooyyyoo.....",
            ".....Oyyyoo.....",
            ".....oyyyooO....",
            "....OooNNyooO...",
            "...OONNNnnnooO..",
            "...ONNNnnznnOO..",
            "...ONNznnnnnk...",
            "..kNNnnnnnnzzk..",
            "..kNnnnnnnzzzk..",
            "..OknznnnzzzkO..",
            "...knnnnzzzzk...",
            "....knnzzzzk....",
            ".....kkzzkk.....",
            ".......kk.......",
        } },
        { "meteor_1", new[] {
            "................",
            ".......y........",
            ".......O........",
            "................",
            "......OoyO......",
            "......OoyO......",
            ".......oy.......",
            ".......yy.......",
            ".....OOyyoO.....",
            ".....OyyyoO.....",
            "....Ooyyyo......",
            ".....OoyyoO.....",
            ".....ooyyoo.....",
            "....OOoyyyoOO...",
            "....OoyyyyooOO..",
            "....OooNNyooOO..",
            "....ONNNnnnO....",
            "...ONNNnnznnk...",
            ".OOoNNznnnnnOO..",
            ".OONNnnnnnnzzO..",
            "..kNnnnnnnzzzk..",
            "..Oknznnnzzzk...",
            "...knnnnzzzzk...",
            "....knnzzzzk....",
            ".....kkzzkk.....",
            ".......kk.......",
        } },
        { "meteor_2", new[] {
            "................",
            "................",
            "................",
            ".......oyO......",
            ".......oy.......",
            "........O.......",
            ".......Oy.......",
            ".....OoyyO......",
            ".....OyyyoO.....",
            ".....Ooyyo......",
            "......oyyoO.....",
            ".....Ooyyo......",
            "....OOoyyyoO....",
            "....OooyyyooO...",
            "....OooyyyoO....",
            ".....ooNNyoO....",
            "...OoNNNnnnO....",
            "...oNNNnnznnO...",
            ".OOoNNznnnnnO...",
            "..ONNnnnnnnzzk..",
            "..kNnnnnnnzzzk..",
            "..OknznnnzzzkO..",
            "...knnnnzzzzk...",
            "....knnzzzzk....",
            ".....kkzzkk.....",
            ".......kk.......",
        } },
        { "hand_0", new[] {
            "...X.X.X.X......",
            "..kYkYkYkYk.....",
            "..kXkXkXkXk.....",
            "..kXkXkXkXk.X...",
            "..kYkYkYkYkkYk..",
            "..kXkXkXkXkXk...",
            "..kXkXkXkXkXk...",
            "..kXXXXXXXXXk...",
            "..kXkXkXkXkXk...",
            "..kXkXkXkXkXk...",
            "...kXXXXXXXk....",
            "....kXYXYXk.....",
            "....kYXYXYk.....",
            "..HHHkXYXkHHH...",
            ".HFFFFkXkFFFFH..",
            "HFFZZZZZZZZZFFHH",
            ".HZZZZZZZZZZZZH.",
            "..HHHHHHHHHHHH..",
        } },
        { "hand_1", new[] {
            "................",
            "..kk.kk.kk.kk...",
            "..kXYkXYkXYkXk..",
            "...kXkkXkkXkkYk.",
            "..kYkYkYkYkkXk..",
            "..kXkXkXkXkXk...",
            "..kXkXkXkXkXk...",
            "..kXXXXXXXXXk...",
            "..kXkXkXkXkXk...",
            "..kXkXkXkXkXk...",
            "...kXXXXXXXk....",
            "....kXYXYXk.....",
            "....kYXYXYk.....",
            "..HHHkXYXkHHH...",
            ".HFFFFkXkFFFFH..",
            "HFFZZZZZZZZZFFHH",
            ".HZZZZZZZZZZZZH.",
            "..HHHHHHHHHHHH..",
        } },
    };
}
