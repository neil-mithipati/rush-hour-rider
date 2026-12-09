using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// Small helpers: materials, primitives, text, random. Everything in the game is built in code.
public static class U
{
    static readonly Dictionary<Color, Material> lit = new Dictionary<Color, Material>();
    static readonly Dictionary<Color, Material> unlit = new Dictionary<Color, Material>();
    static Font font;
    static Mesh cubeMesh, cylMesh, sphereMesh, quadMesh;

    public static Color Hex(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);
    public static float R(float a, float b) => Random.Range(a, b);
    public static T Pick<T>(T[] a) => a[Random.Range(0, a.Length)];
    public static T Pick<T>(List<T> a) => a[Random.Range(0, a.Count)];

    // ---- art direction: flat / minimalist ----
    // Every solid colour is softened (less saturation, lifted darks) so the city reads as calm colour fields.
    // Accent() skips this for the few things that stay loud: cabs, the courier, Times Square.
    public static Color Flat(Color c)
    {
        float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b)), l = (mx + mn) / 2, d = mx - mn, h = 0, s = 0;
        if (d > 1e-5f)
        {
            s = l > .5f ? d / (2 - mx - mn) : d / (mx + mn);
            if (mx == c.r) h = (c.g - c.b) / d + (c.g < c.b ? 6 : 0); else if (mx == c.g) h = (c.b - c.r) / d + 2; else h = (c.r - c.g) / d + 4;
            h /= 6;
        }
        s *= .85f; l = .12f + l * .85f;
        float q = l < .5f ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
        return new Color(Hue(p, q, h + 1 / 3f), Hue(p, q, h), Hue(p, q, h - 1 / 3f));
    }
    static float Hue(float p, float q, float t)
    {
        if (t < 0) t += 1; if (t > 1) t -= 1;
        if (t < 1 / 6f) return p + (q - p) * 6 * t; if (t < .5f) return q; if (t < 2 / 3f) return p + (q - p) * (2 / 3f - t) * 6; return p;
    }
    static Shader flat;
    static Shader FlatShader => flat ? flat : (flat = Shader.Find("RHR/Flat"));
    public static Material Mat(Color c) => Raw(Flat(c));
    public static Material Mat(int hex) => Mat(Hex(hex));
    public static Material Accent(int hex) => Raw(Hex(hex));
    static Material Raw(Color c)
    {
        if (lit.TryGetValue(c, out var m)) return m;
        m = new Material(FlatShader) { color = c };
        lit[c] = m; return m;
    }
    public static Material Glow(int hex)
    {
        var c = Hex(hex);
        if (unlit.TryGetValue(c, out var m)) return m;
        m = new Material(Shader.Find("Unlit/Color")) { color = c };
        unlit[c] = m; return m;
    }
    public static Material Tex(Texture t, Color tint)
    {
        var m = new Material(FlatShader) { mainTexture = t, color = tint };
        m.SetFloat("_Haze", .16f); return m; // buildings fade toward the haze colour near the ground
    }
    public static Material UnlitTex(Texture t) => new Material(Shader.Find("Unlit/Texture")) { mainTexture = t };

    static Mesh Prim(PrimitiveType t)
    {
        var g = GameObject.CreatePrimitive(t);
        var m = g.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(g);
        return m;
    }
    static GameObject Make(Mesh mesh, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool shadow, string name)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = scale;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return g;
    }
    public static GameObject Box(Transform p, Vector3 pos, Vector3 size, Material m, bool shadow = true)
    { if (!cubeMesh) cubeMesh = Prim(PrimitiveType.Cube); return Make(cubeMesh, p, pos, size, m, shadow, "box"); }
    public static GameObject Cyl(Transform p, Vector3 pos, float r, float h, Material m, bool shadow = true)
    { if (!cylMesh) cylMesh = Prim(PrimitiveType.Cylinder); return Make(cylMesh, p, pos, new Vector3(r * 2, h / 2, r * 2), m, shadow, "cyl"); }
    public static GameObject Ball(Transform p, Vector3 pos, float r, Material m, bool shadow = true)
    { if (!sphereMesh) sphereMesh = Prim(PrimitiveType.Sphere); return Make(sphereMesh, p, pos, Vector3.one * r * 2, m, shadow, "ball"); }
    /// Quad whose visible side faces direction `facing` (world xz).
    public static GameObject Quad(Transform p, Vector3 pos, float w, float h, Material m, Vector2 facing)
    {
        if (!quadMesh) quadMesh = Prim(PrimitiveType.Quad);
        var g = Make(quadMesh, p, pos, new Vector3(w, h, 1), m, false, "quad");
        g.transform.localRotation = FaceRot(facing); return g;
    }
    public static Quaternion FaceRot(Vector2 n) => Quaternion.LookRotation(new Vector3(-n.x, 0, -n.y));

    /// Box mesh with UVs scaled to world size, so window textures tile instead of stretch.
    public static GameObject TiledBox(Transform p, Vector3 pos, Vector3 size, Material m, float tileW, float tileH)
    {
        if (!cubeMesh) cubeMesh = Prim(PrimitiveType.Cube);
        var mesh = Object.Instantiate(cubeMesh);
        var uv = mesh.uv; var nrm = mesh.normals;
        for (int i = 0; i < uv.Length; i++)
        {
            var n = nrm[i]; Vector2 s;
            if (Mathf.Abs(n.x) > .5f) s = new Vector2(size.z / tileW, size.y / tileH);
            else if (Mathf.Abs(n.y) > .5f) s = new Vector2(size.x / tileW, size.z / tileH);
            else s = new Vector2(size.x / tileW, size.y / tileH);
            uv[i] = new Vector2(uv[i].x * s.x, uv[i].y * s.y);
        }
        mesh.uv = uv;
        return Make(mesh, p, pos, size, m, true, "building");
    }

    public static TextMesh Text(Transform p, string s, Vector3 pos, Vector2 facing, float charSize, Color c, int fontSize = 64)
    {
        if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var g = new GameObject("text");
        g.transform.SetParent(p, false);
        // The world root is mirrored on x (see Game.cs); flipping the text locally keeps it readable.
        g.transform.localPosition = pos; g.transform.localRotation = FaceRot(facing); g.transform.localScale = new Vector3(-1, 1, 1);
        var t = g.AddComponent<TextMesh>();
        t.font = font; t.text = s; t.fontSize = fontSize; t.characterSize = charSize;
        t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center; t.color = c; t.fontStyle = FontStyle.Bold;
        g.GetComponent<MeshRenderer>().sharedMaterial = TextMat();
        return t;
    }

    static Material textMat;
    /// Depth-tested text material (the default font material draws through walls).
    static Material TextMat()
    {
        if (textMat) return textMat;
        font.RequestCharactersInTexture(" ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.,!?'&*/-:()$", 64, FontStyle.Bold);
        textMat = new Material(Shader.Find("RHR/Text3D")) { mainTexture = font.material.mainTexture };
        Font.textureRebuilt += f => { if (f == font && textMat) textMat.mainTexture = f.material.mainTexture; };
        return textMat;
    }

    /// Minimal facade detail: a soft floor band and a thin highlight per storey, nothing else.
    /// Minimal facade detail: one small arched window slit and a faint trim line per storey tile.
    public static Texture2D WindowTex()
    {
        var t = new Texture2D(64, 64) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        var px = new Color[64 * 64]; var slit = new Color(.70f, .63f, .83f); var trim = new Color(.94f, .92f, .96f);
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
        {
            // texture y runs bottom to top: slit from y 24 to 48 with a rounded top at y 48
            float dx = x + .5f - 32, dy = y + .5f - 48;
            bool win = (Mathf.Abs(dx) < 4 && y >= 24 && y < 48) || (dx * dx + dy * dy < 16);
            px[y * 64 + x] = win ? slit : (y >= 60 && y < 62 ? trim : Color.white);
        }
        t.SetPixels(px); t.Apply(); return t;
    }
    public static Texture2D StripeTex()
    {
        var t = new Texture2D(64, 4) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
        for (int x = 0; x < 64; x++) for (int y = 0; y < 4; y++) t.SetPixel(x, y, (x % 16) < 9 ? new Color(.95f, .95f, .95f) : new Color(.2f, .21f, .24f));
        t.Apply(); return t;
    }
}

/// Keyboard wrapper that works with either input backend.
public static class In
{
    public static bool Held(string k)
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current; if (kb == null) return false;
        switch (k)
        {
            case "w": return kb.wKey.isPressed || kb.upArrowKey.isPressed;
            case "s": return kb.sKey.isPressed || kb.downArrowKey.isPressed;
            case "a": return kb.aKey.isPressed || kb.leftArrowKey.isPressed;
            case "d": return kb.dKey.isPressed || kb.rightArrowKey.isPressed;
            case "shift": return kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            case "space": return kb.spaceKey.isPressed;
            case "e": return kb.eKey.isPressed;
            case "f": return kb.fKey.isPressed;
            case "q": return kb.qKey.isPressed;
            case "r": return kb.rKey.isPressed;
            case "enter": return kb.enterKey.isPressed;
            case "esc": return kb.escapeKey.isPressed;
            case "1": return kb.digit1Key.isPressed;
            case "2": return kb.digit2Key.isPressed;
            case "3": return kb.digit3Key.isPressed;
        }
        return false;
#else
        switch (k)
        {
            case "w": return Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
            case "s": return Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
            case "a": return Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
            case "d": return Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
            case "shift": return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            case "space": return Input.GetKey(KeyCode.Space);
            case "e": return Input.GetKey(KeyCode.E);
            case "f": return Input.GetKey(KeyCode.F);
            case "q": return Input.GetKey(KeyCode.Q);
            case "r": return Input.GetKey(KeyCode.R);
            case "enter": return Input.GetKey(KeyCode.Return);
            case "esc": return Input.GetKey(KeyCode.Escape);
            case "1": return Input.GetKey(KeyCode.Alpha1);
            case "2": return Input.GetKey(KeyCode.Alpha2);
            case "3": return Input.GetKey(KeyCode.Alpha3);
        }
        return false;
#endif
    }
}
