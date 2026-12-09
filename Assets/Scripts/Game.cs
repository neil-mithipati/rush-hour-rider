using System.Collections.Generic;
using UnityEngine;

public class Order
{
    public int phase; // 0 pickup, 1 drop
    public Spot r, d;
    public bool ts;
    public string dname;
    public float tipMax, tip, decay, cond = 100, style;
}

/// Shift state, orders, garage, subway, popups and the OnGUI HUD.
/// Boots itself: no scene setup needed, any empty scene works.
public class Game : MonoBehaviour
{
    public static Game I;
    public const float SHIFT = 180;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { if (!I) new GameObject("Rush Hour Rider").AddComponent<Game>(); }

    static Material beaconMat;
    public static Material BeaconMat
    {
        get
        {
            if (!beaconMat) beaconMat = new Material(Shader.Find("RHR/UnlitAlpha")) { color = new Color(.49f, 1, .6f, .22f) };
            return beaconMat;
        }
    }

    // ---- state ----
    enum Screen { Start, Play, Subway, End }
    Screen screen = Screen.Start;
    public Order order;
    public float time, cash, style, shake, closeT;
    public int deliv, failed, chain = 1, best = 1, stunts;
    public bool Running => screen == Screen.Play;
    Transform world, ring;
    CameraRig rig;
    List<Spot> subOpts = new List<Spot>();
    float hintT;

    static readonly string[] DROPS = { "Penthouse, 54th floor", "Ad agency, 3rd floor", "Stage door, 45th St", "Hotel lobby, confused tourist", "Law firm, 40th floor", "Walk-up, 5th floor, no elevator", "Studio apt, buzzer broken", "Startup office, \"just leave it\"" };

    // ---- garage (persists across shifts) ----
    class Item { public string id, name, tier, desc; public int price; }
    static readonly Item[] SHOP = {
        new Item { id = "nitro", name = "Nitrous tank", price = 25, tier = "Early", desc = "Q for a burst of speed. Stunts refill the tank." },
        new Item { id = "glider", name = "Pizza-box glider", price = 35, tier = "Early", desc = "Hold Space while falling after a wall ride, jump or swing." },
        new Item { id = "swing", name = "Swing-line wrist", price = 150, tier = "Late", desc = "Hold F to swing from buildings. Let go to fling." } };
    float Bank { get => PlayerPrefs.GetFloat("rhr-bank", 0); set { PlayerPrefs.SetFloat("rhr-bank", value); PlayerPrefs.Save(); } }
    bool All { get => PlayerPrefs.GetInt("rhr-all", 0) == 1; set { PlayerPrefs.SetInt("rhr-all", value ? 1 : 0); PlayerPrefs.Save(); } }
    bool Owns(string id) => PlayerPrefs.GetInt("rhr-own-" + id, 0) == 1;
    public bool Has(string id) => All || Owns(id);
    void Buy(Item it)
    {
        if (Bank < it.price || Has(it.id)) return;
        Bank -= it.price; PlayerPrefs.SetInt("rhr-own-" + it.id, 1); PlayerPrefs.Save();
    }

    void Awake()
    {
        I = this;
        Application.targetFrameRate = 60;
        // Environment: sky, fog, light. Matches the browser build's palette.
        var cam = Camera.main;
        if (!cam) { cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>(); cam.gameObject.AddComponent<AudioListener>(); }
        // Art direction: flat / minimalist. Gradient sky, fog that fades into the horizon tone,
        // one fixed key light and a cool fill shading every face a single tone, no cast shadows.
        cam.clearFlags = CameraClearFlags.Skybox; cam.backgroundColor = U.Hex(0xfbe3cf);
        cam.nearClipPlane = .5f; cam.farClipPlane = 700; cam.fieldOfView = 66;
        RenderSettings.skybox = new Material(Shader.Find("RHR/SkyGradient"));
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = U.Hex(0xf8e6e6);
        RenderSettings.fogStartDistance = 90; RenderSettings.fogEndDistance = 300;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = U.Hex(0xf3e8ff) * .46f;
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) Destroy(l.gameObject);
        // Horizontal direction toward the key light in world space (browser +x,+z, mirrored on x).
        Shader.SetGlobalVector("_RHRLightXZ", new Vector4(-.848f, .53f, 0, 0));
        QualitySettings.shadows = ShadowQuality.Disable;

        // Everything game-side lives under a root mirrored on x. The browser build was written in
        // Three.js (right-handed); mirroring keeps every formula 1:1 and keeps Midtown's geography correct
        // (9 Av to the west, cars on the right, Broadway angling east as it heads downtown).
        world = new GameObject("Midtown (mirrored root)").transform;
        world.localScale = new Vector3(-1, 1, 1);
        City.Build(world);
        new GameObject("World").AddComponent<World>().transform.SetParent(world, false);
        new GameObject("Rider").AddComponent<Rider>().transform.SetParent(world, false);
        ring = U.Cyl(world, Vector3.zero, 4.5f, .08f, BeaconMat, false).transform;
        rig = cam.gameObject.AddComponent<CameraRig>();
    }

    void Start() { ResetShift(); }

    void ResetShift()
    {
        Rider.I.ResetRider();
        time = SHIFT; cash = 0; deliv = failed = stunts = 0; chain = best = 1; style = shake = closeT = 0;
        foreach (var c in City.carts) c.name = null;
        NewOrder();
        rig.Snap();
        Rider.I.Visuals(0);
    }

    void StartShift() { ResetShift(); screen = Screen.Play; hintT = 9; }

    void EndShift()
    {
        screen = Screen.End;
        float prev = PlayerPrefs.GetFloat("rhr-best", 0);
        if (cash > prev) PlayerPrefs.SetFloat("rhr-best", cash);
        bestEver = Mathf.Max(prev, cash);
        Bank += cash;
    }
    float bestEver;

    // ---- orders ----
    void NewOrder()
    {
        var r = U.Pick(City.rests); bool tsq = Random.value < .35f; Spot d; int n = 0;
        do { d = tsq ? U.Pick(City.tsDrops) : U.Pick(City.drops); n++; }
        while (Mathf.Abs(d.x - r.x) + Mathf.Abs(d.z - r.z) < (tsq ? 90 : 150) && n < 50);
        float dist = Mathf.Abs(d.x - r.x) + Mathf.Abs(d.z - r.z), tipMax = Mathf.Round((5 + dist / 30) * (tsq ? 1.7f : 1));
        order = new Order { phase = 0, r = r, d = d, ts = tsq, dname = tsq ? d.name + " (Times Sq, tip x1.7)" : U.Pick(DROPS), tipMax = tipMax, tip = tipMax, decay = tipMax / (dist / 15 + 10) };
    }

    public void OrderStep(float dt, float x, float z, float v, bool hitched)
    {
        var o = order;
        if (o.phase == 1) o.tip = Mathf.Max(0, o.tip - o.decay * dt * (hitched ? .7f : 1));
        var t = o.phase == 0 ? o.r : o.d;
        if ((x - t.x) * (x - t.x) + (z - t.z) * (z - t.z) < 26 && Mathf.Abs(v) < 9)
        {
            if (o.phase == 0) { o.phase = 1; Pop("GOT IT", 2); closeT = 1; }
            else
            {
                float mult = 1 + .25f * (chain - 1); int pay = Mathf.RoundToInt((4 + o.tip * o.cond / 100 + o.style / 40) * mult);
                cash += pay; deliv++;
                Pop("+$" + pay + (chain > 1 ? " (x" + mult.ToString("0.00") + ")" : ""), 3);
                if (o.tip / o.tipMax > .4f) { chain++; best = Mathf.Max(best, chain); } else chain = 1;
                closeT = 1; NewOrder();
            }
        }
    }

    public void Damage(float n, string txt)
    {
        shake = Mathf.Min(1, shake + n / 20); if (txt != null) Pop(txt, 1);
        if (order.phase != 1) return;
        order.cond = Mathf.Max(0, order.cond - n);
        var R = Rider.I;
        World.I.Burst(new Vector3(R.x, R.y + 1.6f, R.z), U.Hex(U.Pick(new[] { 0xf6c04a, 0xffffff, 0xc0392b, 0x6ab04c })), Mathf.RoundToInt(n / 2) + 3, 4);
        if (order.cond <= 0) { Pop("FOOD DESTROYED", 1, true); failed++; chain = 1; NewOrder(); }
    }

    public void AddStyle(int n, string txt)
    {
        if (Has("nitro")) Rider.I.nos = Mathf.Min(100, Rider.I.nos + n * .12f);
        order.style += n; style += n; stunts++;
        if (txt != null) Pop(txt + " +" + n);
    }

    // ---- subway ----
    public void OpenSubway(Spot st)
    {
        if (cash < 3) { Pop("NEED $3 FOR THE SUBWAY", 1); return; }
        var t = order.phase == 0 ? order.r : order.d;
        subOpts = City.stations.FindAll(s => s != st);
        subOpts.Sort((a, b) => Dist(a, t).CompareTo(Dist(b, t)));
        screen = Screen.Subway;
    }
    static float Dist(Spot a, Spot b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));
    void Ride(Spot s)
    {
        cash -= 3; time = Mathf.Max(1, time - 6);
        var R = Rider.I;
        R.x = s.x; R.z = s.z; R.v = R.vy = R.y = 0; R.ground = true; R.wall = null; R.swing = null; R.hitch = null;
        float gx = Mathf.Round(s.x / City.P) * City.P, gz = Mathf.Round(s.z / City.P) * City.P;
        R.h = Mathf.Abs(s.x - gx) < Mathf.Abs(s.z - gz) ? Mathf.Atan2(gx - s.x, 0) : Mathf.Atan2(0, gz - s.z);
        Pop("-$3, " + s.name.ToUpper(), 2);
        screen = Screen.Play; R.Visuals(0); rig.Snap();
    }

    // ---- popups ----
    class PopT { public string t; public int kind; public bool big; public float age; }
    readonly List<PopT> pops = new List<PopT>();
    /// kind: 0 normal, 1 bad, 2 good, 3 big good
    public void Pop(string t, int kind = 0, bool big = false)
    {
        pops.Add(new PopT { t = t, kind = kind, big = big || kind == 3 });
        if (pops.Count > 5) pops.RemoveAt(0);
    }

    // ---- loop ----
    readonly Dictionary<string, bool> was = new Dictionary<string, bool>();
    bool Press(string k) { bool now = In.Held(k); was.TryGetValue(k, out var w); was[k] = now; return now && !w; }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, .05f);
        bool enter = Press("enter"), esc = Press("esc"), k1 = Press("1"), k2 = Press("2"), k3 = Press("3");
        for (int i = pops.Count - 1; i >= 0; i--) { pops[i].age += Time.deltaTime; if (pops[i].age > 1.3f) pops.RemoveAt(i); }
        hintT -= dt;
        switch (screen)
        {
            case Screen.Start:
            case Screen.End:
                if (enter) StartShift();
                break;
            case Screen.Subway:
                if (esc) screen = Screen.Play;
                else if (k1 && subOpts.Count > 0) Ride(subOpts[0]);
                else if (k2 && subOpts.Count > 1) Ride(subOpts[1]);
                else if (k3 && subOpts.Count > 2) Ride(subOpts[2]);
                break;
            case Screen.Play:
                time -= dt; if (time <= 0) { time = 0; EndShift(); break; }
                Rider.I.Sim(dt);
                break;
        }
        closeT -= dt; shake = Mathf.Max(0, shake - dt * 2);
        if (order != null)
        {
            var t = order.phase == 0 ? order.r : order.d;
            ring.localPosition = new Vector3(t.x, .38f, t.z);
        }
    }

    // ================= HUD =================
    static Texture2D white, tri;
    GUIStyle sBig, sMid, sSmall, sLbl, sPop, sBtn, sCardTitle, sBody;
    const float REF_H = 720;
    static readonly Color Y = U.Hex(0xffc72c), K = U.Hex(0x2b2446), RED = U.Hex(0xe8452c), GREEN = U.Hex(0x7dff9a), BLUE = U.Hex(0x4fc3ff);
    Vector2 scroll;

    void Styles()
    {
        if (sBig != null) return;
        white = Texture2D.whiteTexture;
        tri = new Texture2D(16, 16) { filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
        {
            float half = (y + .5f) / 16f * 8; // GUI draws textures with y up: row 15 is the top, the tip
            bool inside = Mathf.Abs(x + .5f - 8) < 8 - half;
            tri.SetPixel(x, y, inside ? Color.white : Color.clear);
        }
        tri.Apply();
        sBig = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold };
        sMid = new GUIStyle(sBig) { fontSize = 17 };
        sSmall = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
        sLbl = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold }; sLbl.normal.textColor = new Color(1, 1, 1, .7f);
        sPop = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        sBtn = new GUIStyle(GUI.skin.button) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        sBtn.normal.background = sBtn.hover.background = sBtn.active.background = white;
        sBtn.normal.textColor = sBtn.hover.textColor = sBtn.active.textColor = K;
        sCardTitle = new GUIStyle(sBig) { fontSize = 44, wordWrap = true }; sCardTitle.normal.textColor = Y;
        sBody = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
    }

    void Fill(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = o; }
    void Bar(float x, float y, float w, float frac, Color c) { Fill(new Rect(x, y, w, 8), new Color(1, 1, 1, .15f)); Fill(new Rect(x, y, w * Mathf.Clamp01(frac), 8), c); }
    void Label(Rect r, string t, GUIStyle s, Color c) { var o = s.normal.textColor; s.normal.textColor = c; GUI.Label(r, t, s); s.normal.textColor = o; }
    bool Button(Rect r, string t, bool enabled = true)
    {
        var o = GUI.color; GUI.color = enabled ? Y : new Color(Y.r, Y.g, Y.b, .35f);
        bool hit = GUI.Button(r, t, sBtn) && enabled; GUI.color = o; return hit;
    }

    void OnGUI()
    {
        Styles();
        float s = UnityEngine.Screen.height / REF_H, sw = UnityEngine.Screen.width / s;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        var panel = new Color(K.r, K.g, K.b, .86f);
        var R = Rider.I; var o = order;

        if (screen == Screen.Play || screen == Screen.Subway)
        {
            // top-left: clock and cash
            int secs = Mathf.CeilToInt(time);
            Fill(new Rect(12, 12, 104, 62), panel); Label(new Rect(22, 16, 90, 16), "Shift", sLbl, Color.white);
            Label(new Rect(22, 30, 100, 40), secs / 60 + ":" + (secs % 60).ToString("00"), sBig, time < 20 ? RED : Y);
            Fill(new Rect(122, 12, 120, 62), panel); Label(new Rect(132, 16, 90, 16), "Earned", sLbl, Color.white);
            Label(new Rect(132, 30, 110, 40), "$" + cash.ToString("0"), sBig, Color.white);

            // top-center: order card
            float ow = Mathf.Min(380, sw - 520), ox = (sw - ow) / 2;
            if (ow < 260) { ow = sw - 24; ox = 12; }
            float oy = ow == sw - 24 ? 84 : 12;
            Fill(new Rect(ox, oy, ow, 112), panel);
            Label(new Rect(ox + 12, oy + 8, 200, 20), "Hungrr courier", sMid, Color.white);
            Fill(new Rect(ox + ow - 82, oy + 9, 70, 18), RED); Label(new Rect(ox + ow - 78, oy + 8, 70, 20), "Chain x" + chain, sLbl, Color.white);
            Label(new Rect(ox + 12, oy + 30, ow - 24, 22), o.phase == 0 ? "Pick up: " + o.r.name : "Drop off: " + o.dname, sMid, Y);
            string where = o.phase == 0 ? City.Cross(o.r.x, o.r.z) : o.ts ? "Times Square" : City.Cross(o.d.x, o.d.z);
            Label(new Rect(ox + 12, oy + 52, ow - 24, 20), where + ". " + o.r.item + (o.phase == 0 ? " (tip starts at pickup)" : ""), sSmall, new Color(1, 1, 1, .85f));
            float half = (ow - 34) / 2;
            Label(new Rect(ox + 12, oy + 74, half, 18), "Tip $" + o.tip.ToString("0.0"), sSmall, Color.white); Bar(ox + 12, oy + 94, half, o.tip / o.tipMax, Y);
            Label(new Rect(ox + 22 + half, oy + 74, half, 18), "Food " + Mathf.RoundToInt(o.cond) + "%", sSmall, Color.white); Bar(ox + 22 + half, oy + 94, half, o.cond / 100, o.cond < 40 ? RED : Y);

            // bottom-left: speed and meters
            bool nitro = Has("nitro"); float bh = nitro ? 168 : 138, by = REF_H - 12 - bh;
            Fill(new Rect(12, by, 220, bh), panel);
            Label(new Rect(22, by + 6, 120, 36), Mathf.RoundToInt(Mathf.Abs(R.v)).ToString(), sBig, Color.white);
            Label(new Rect(76, by + 20, 40, 18), "mph", sSmall, new Color(1, 1, 1, .7f));
            if (R.flow > 0) Label(new Rect(118, by + 16, 110, 22), "Flow x" + R.flow, sMid, GREEN);
            Label(new Rect(22, by + 42, 200, 18), City.Cross(R.x, R.z), sLbl, Y);
            Label(new Rect(22, by + 62, 200, 16), "Battery (boost)", sLbl, Color.white); Bar(22, by + 78, 200, R.bat / 100, Y);
            Label(new Rect(22, by + 90, 200, 16), "Stamina (eat to refill)", sLbl, Color.white); Bar(22, by + 106, 200, R.sta / 100, R.sta < 25 ? RED : GREEN);
            if (nitro) { Label(new Rect(22, by + 120, 200, 16), "Nitrous (Q, stunts refill)", sLbl, Color.white); Bar(22, by + 136, 200, R.nos / 100, BLUE); }

            Minimap(new Rect(sw - 12 - 172, REF_H - 12 - 172, 172, 172));

            // popups
            for (int i = 0; i < pops.Count; i++)
            {
                var p = pops[i]; float a = p.age < .15f ? p.age / .15f : 1 - Mathf.Clamp01((p.age - .35f) / .95f);
                sPop.fontSize = p.big ? 40 : 26;
                var c = p.kind == 1 ? RED : p.kind >= 2 ? GREEN : Y;
                float yy = REF_H * .3f + i * 34 - p.age * 46;
                Label(new Rect(0, yy + 3, sw, 44), p.t, sPop, new Color(0, 0, 0, a * .8f));
                Label(new Rect(0, yy, sw, 44), p.t, sPop, new Color(c.r, c.g, c.b, a));
            }
            if (hintT > 0)
                Label(new Rect(sw / 2 - 360, REF_H - 60, 720, 50), "W/S ride and brake, A/D steer, Shift boost, Space jump. Jump alongside a building to wall ride, Space again to wall jump. Hold E behind a cab to hitch. E at a garbage truck to hide, E at a green-globe subway ($3). Stop in the glowing beam to pick up and drop off.", sSmall, new Color(1, 1, 1, Mathf.Clamp01(hintT)));
        }

        if (screen == Screen.Subway) SubwayCard(sw);
        if (screen == Screen.Start) Card(sw, true);
        if (screen == Screen.End) Card(sw, false);
    }

    void Minimap(Rect r)
    {
        Fill(r, new Color(K.r, K.g, K.b, .86f));
        var m = new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 12);
        Fill(m, U.Hex(0x6c6a92));
        float W = City.N * City.P, Z = m.width / (W + City.S), off = City.S / 2;
        System.Func<float, float> tx = v => (v + off) * Z;
        Vector2 Pt(float x, float z) => new Vector2(m.x + tx(x), m.y + tx(z));
        for (int i = 0; i < City.N; i++) for (int j = 0; j < City.N; j++)
        {
            var c = (i == City.PL.x && j == City.PL.y) ? U.Hex(0xff3b7a) : (i == City.PK.x && j == City.PK.y) ? U.Hex(0x8fdccc) : U.Hex(0xf1dfc8);
            var p = Pt(i * City.P + City.S / 2, j * City.P + City.S / 2); Fill(new Rect(p.x, p.y, City.BS * Z, City.BS * Z), c);
        }
        for (int q = 0; q <= 16; q++) { var p = Pt((City.PL.x + q / 16f) * City.P, (City.PL.y + q / 16f) * City.P); Fill(new Rect(p.x - 2, p.y - 2, 4, 4), U.Hex(0x6c6a92)); }
        foreach (var l in City.lanes) { var p = Pt(l.c, l.c); if (l.alongZ) Fill(new Rect(p.x - 1, m.y, 2, m.height), U.Hex(0x2fa84f)); else Fill(new Rect(m.x, p.y - 1, m.width, 2), U.Hex(0x2fa84f)); }
        foreach (var c in World.I.cars) { var p = Pt(c.x, c.z); float sz = c.truck || c.bus ? 4 : 3; Fill(new Rect(p.x - sz / 2, p.y - sz / 2, sz, sz), c.truck || c.bus ? Color.white : Y); }
        foreach (var st in City.stations) { var p = Pt(st.x, st.z); Fill(new Rect(p.x - 3, p.y - 3, 6, 6), U.Hex(0x3ddc84)); }
        foreach (var c in City.carts) { var p = Pt(c.x, c.z); Fill(new Rect(p.x - 2.5f, p.y - 2.5f, 5, 5), U.Hex(0xd62828)); }
        var t = order.phase == 0 ? order.r : order.d; var tp = Pt(t.x, t.z);
        Fill(new Rect(tp.x - 6, tp.y - 6, 12, 12), K); Fill(new Rect(tp.x - 4.5f, tp.y - 4.5f, 9, 9), order.phase == 0 ? GREEN : Y);
        var R = Rider.I; var bp = Pt(R.x, R.z);
        var old = GUI.matrix;
        GUIUtility.RotateAroundPivot(180 - R.h * Mathf.Rad2Deg, bp);
        GUI.DrawTexture(new Rect(bp.x - 6, bp.y - 7, 12, 14), tri);
        GUI.matrix = old;
    }

    void SubwayCard(float sw)
    {
        float w = Mathf.Min(460, sw - 32), h = 120 + subOpts.Count * 50, x = (sw - w) / 2, y = (REF_H - h) / 2;
        Fill(new Rect(0, 0, sw, REF_H), new Color(K.r, K.g, K.b, .72f));
        Fill(new Rect(x - 3, y - 3, w + 6, h + 6), Y); Fill(new Rect(x, y, w, h), K);
        Label(new Rect(x + 20, y + 14, w - 40, 30), "Subway: $3, 6 seconds", sMid, Color.white);
        Label(new Rect(x + 20, y + 40, w - 40, 20), "Pick a stop. Keys 1 to 3, Esc to cancel.", sSmall, new Color(1, 1, 1, .8f));
        for (int i = 0; i < subOpts.Count; i++)
            if (Button(new Rect(x + 20, y + 68 + i * 50, w - 40, 42), (i + 1) + ". " + subOpts[i].name + (i == 0 ? " (closest to your order)" : ""))) { Ride(subOpts[i]); return; }
        var c = GUI.color; GUI.color = Color.white;
        if (GUI.Button(new Rect(x + 20, y + h - 46, 120, 34), "Cancel")) screen = Screen.Play;
        GUI.color = c;
    }

    void Card(float sw, bool start)
    {
        Fill(new Rect(0, 0, sw, REF_H), new Color(K.r, K.g, K.b, .72f));
        float w = Mathf.Min(560, sw - 32), h = REF_H - 48, x = (sw - w) / 2, y = 24;
        Fill(new Rect(x - 3, y - 3, w + 6, h + 6), Y); Fill(new Rect(x, y, w, h), K);
        GUILayout.BeginArea(new Rect(x + 24, y + 18, w - 48, h - 36));
        scroll = GUILayout.BeginScrollView(scroll);
        if (start)
        {
            GUILayout.Label("Rush Hour Rider", sCardTitle);
            GUILayout.Label("Midtown, 12:30 PM, lunch rush. You have one eBike, one thermal bag and three minutes. Grab orders, beat the tip timer, keep the food intact.", sBody);
        }
        else
        {
            GUILayout.Label("Shift over", sCardTitle);
            GUILayout.Label(cash < 25 ? "Your manager is \"concerned\". The pigeons are not." : cash < 70 ? "Respectable shift. The rats nod at you now." : "Legend of Midtown. The halal cart knows your order.", sBody);
            string[,] st = { { "Earned", "$" + cash.ToString("0") }, { "Delivered", deliv.ToString() }, { "Best chain", "x" + best }, { "Stunts", stunts.ToString() }, { "Food lost", failed.ToString() }, { "Personal best", "$" + bestEver.ToString("0") } };
            for (int i = 0; i < 6; i += 2)
            {
                GUILayout.BeginHorizontal();
                for (int k = 0; k < 2; k++) { GUILayout.Label(st[i + k, 0] + ":  ", sBody, GUILayout.Width(110)); var old = sMid.normal.textColor; sMid.normal.textColor = Y; GUILayout.Label(st[i + k, 1], sMid, GUILayout.Width(110)); sMid.normal.textColor = old; }
                GUILayout.EndHorizontal();
            }
        }
        GUILayout.Space(8);
        var c0 = GUI.color; GUI.color = Y;
        if (GUILayout.Button(start ? "Start shift  (Enter)" : "Ride again  (Enter)", sBtn, GUILayout.Height(46), GUILayout.Width(260))) { GUI.color = c0; GUILayout.EndScrollView(); GUILayout.EndArea(); StartShift(); return; }
        GUI.color = c0;
        GUILayout.Space(12);
        if (start)
        {
            string[,] keys = {
                { "W / S", "Ride, brake and reverse" }, { "A / D", "Steer" }, { "Shift", "Pedal-assist boost (drains battery)" }, { "Space", "Bunny hop (clear potholes, even cabs)" },
                { "Jump at a wall", "Wall ride. Space again to kick off. Chain walls for Flow, which raises top speed until you land" },
                { "Hold E", "Hitch behind a cab, let go to slingshot" }, { "Slow down", "at a halal cart to eat and refill stamina" },
                { "E at a truck", "Hide in a garbage truck. Safe, but your food gets dirty. E again to pop out" },
                { "E at a subway", "Green globes mark entrances. $3 and 6 seconds to jump across town" },
                { "Green lanes", "No traffic and a small speed bonus" }, { "Q", "Nitrous burst (Garage)" },
                { "Hold Space", "while falling: pizza-box glider (Garage)" }, { "Hold F", "Swing from buildings (Garage)" } };
            for (int i = 0; i < keys.GetLength(0); i++)
            {
                GUILayout.BeginHorizontal();
                var old = sLbl.normal.textColor; sLbl.normal.textColor = Y; GUILayout.Label(keys[i, 0], sLbl, GUILayout.Width(110)); sLbl.normal.textColor = old;
                GUILayout.Label(keys[i, 1], sSmall);
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(10);
        }
        // garage
        var oc = sMid.normal.textColor; sMid.normal.textColor = Y; GUILayout.Label("Garage", sMid); sMid.normal.textColor = oc;
        GUILayout.Label("Bank: $" + Mathf.Floor(Bank) + " (every shift's earnings carry over)", sSmall);
        foreach (var it in SHOP)
        {
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label(it.name + "   " + it.tier + " unlock", sMid);
            GUILayout.Label(it.desc, sSmall);
            GUILayout.EndVertical();
            if (Has(it.id)) { var g = sMid.normal.textColor; sMid.normal.textColor = GREEN; GUILayout.Label(Owns(it.id) ? "Owned" : "Test mode", sMid, GUILayout.Width(100)); sMid.normal.textColor = g; }
            else
            {
                bool can = Bank >= it.price; var c1 = GUI.color; GUI.color = can ? Y : new Color(Y.r, Y.g, Y.b, .35f);
                if (GUILayout.Button("$" + it.price, sBtn, GUILayout.Width(90), GUILayout.Height(38)) && can) Buy(it);
                GUI.color = c1;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
        }
        bool all = GUILayout.Toggle(All, "  Test mode: unlock everything");
        if (all != All) All = all;
        GUILayout.Space(8);
        GUILayout.Label("Unity web prototype. All brands are parodies.", sLbl);
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
