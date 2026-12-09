using System.Collections.Generic;
using UnityEngine;

public class Solid { public float x0, x1, z0, z1, h; }
public class Plat { public float x0, x1, z0, z1, h0, h1; public int ax; } // ax: 0 flat, 1 slopes along x, 2 along z
public class Spot { public float x, z; public string name, item; public Spot(float x, float z, string n = null, string i = null) { this.x = x; this.z = z; name = n; item = i; } }
public class Face { public Vector2 n; public float fp, ep, c; public bool alongZ; }
public class Hazard { public float x, z, r, cd; public Vector2 dir; }
public class Lane { public bool alongZ; public float c; }

/// Procedural Midtown Manhattan with Times Square as the cornerstone.
/// Grid: avenues run along z at x = k*P, streets run along x at z = k*P.
public static class City
{
    public const float P = 80, S = 24, BI = 4, BS = 56;
    public const int N = 6;
    public static readonly Vector2Int PL = new Vector2Int(2, 3), PK = new Vector2Int(4, 1); // Times Square block, park block
    public static readonly string[] AV = { "9 Av", "8 Av", "7 Av", "6 Av", "5 Av", "Madison Av", "Park Av" };
    public static readonly string[] ST = { "W 57 St", "W 54 St", "W 51 St", "W 48 St", "W 45 St", "W 42 St", "W 39 St" };

    public static readonly List<Solid> solids = new List<Solid>();
    public static readonly List<Plat> plats = new List<Plat>();
    public static readonly List<Spot> spots = new List<Spot>(), rests = new List<Spot>(), drops = new List<Spot>(), tsDrops = new List<Spot>();
    public static readonly List<Spot> carts = new List<Spot>(), stations = new List<Spot>();
    public static readonly List<Hazard> potholes = new List<Hazard>(), ramps = new List<Hazard>(), stacks = new List<Hazard>(), trash = new List<Hazard>(), trees = new List<Hazard>();
    public static readonly List<Lane> lanes = new List<Lane>();
    public static readonly List<Renderer> adPanels = new List<Renderer>();
    public static readonly List<Material> adMats = new List<Material>();
    public static TextMesh ticker;
    public static Transform root;
    static readonly HashSet<int> used = new HashSet<int>();

    public static float Px0 => PL.x * P + S / 2;
    public static float Pz0 => PL.y * P + S / 2;
    public static string Cross(float x, float z) => AV[Mathf.Clamp(Mathf.RoundToInt(x / P), 0, N)] + " & " + ST[Mathf.Clamp(Mathf.RoundToInt(z / P), 0, N)];
    public static bool InTimesSquare(float x, float z) => x > Px0 && x < Px0 + BS && z > Pz0 && z < Pz0 + BS;
    public static bool OnBroadway(float x, float z)
    {
        float ax = PL.x * P, az = PL.y * P, t = ((x - ax) + (z - az)) / (2 * P);
        return t >= 0 && t <= 1 && Mathf.Abs((x - ax) - (z - az)) / 1.4142f < 7.5f;
    }
    public static bool OnLane(float x, float z) { foreach (var l in lanes) if (Mathf.Abs((l.alongZ ? x : z) - l.c) < 1.8f) return true; return false; }

    public static Face[] Faces(int i, int j)
    {
        float x0 = i * P + S / 2, z0 = j * P + S / 2, m = BS / 2;
        return new[] {
            new Face{ n=new Vector2(-1,0), fp=x0+BI, ep=x0, alongZ=true, c=z0+m },
            new Face{ n=new Vector2(1,0), fp=x0+BS-BI, ep=x0+BS, alongZ=true, c=z0+m },
            new Face{ n=new Vector2(0,-1), fp=z0+BI, ep=z0, alongZ=false, c=x0+m },
            new Face{ n=new Vector2(0,1), fp=z0+BS-BI, ep=z0+BS, alongZ=false, c=x0+m } };
    }
    /// Point offset `o` along a face, `d` out from its plane (or from `basePlane`).
    public static Vector2 At(Face f, float o, float d, float? basePlane = null)
    {
        float b = basePlane ?? f.fp;
        return f.alongZ ? new Vector2(b + f.n.x * d, f.c + o) : new Vector2(f.c + o, b + f.n.y * d);
    }
    static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

    public static float GroundH(float x, float z, float y)
    {
        float g = 0;
        foreach (var p in plats)
            if (x > p.x0 && x < p.x1 && z > p.z0 && z < p.z1)
            {
                float t = p.ax == 0 ? 1 : p.ax == 1 ? (x - p.x0) / (p.x1 - p.x0) : (z - p.z0) / (p.z1 - p.z0);
                float h = p.h0 + (p.h1 - p.h0) * t;
                if (h <= y + .8f && h > g) g = h;
            }
        return g;
    }

    static Spot FreeSpot() { int s; do { s = Random.Range(0, spots.Count); } while (used.Contains(s)); used.Add(s); return spots[s]; }
    static Hazard StreetPoint(float? off = null)
    {
        bool alongX = Random.value < .5f; int k = Random.Range(1, N);
        float t = (Random.Range(0, N) + U.R(.3f, .7f)) * P, o = off ?? U.R(-8, 8);
        return alongX ? new Hazard { x = t, z = k * P + o, dir = new Vector2(1, 0) } : new Hazard { x = k * P + o, z = t, dir = new Vector2(0, 1) };
    }

    public static void Build(Transform parent)
    {
        foreach (var l in new System.Collections.IList[] { solids, plats, spots, rests, drops, tsDrops, carts, stations, potholes, ramps, stacks, trash, trees, lanes, adPanels, adMats }) l.Clear();
        used.Clear();
        root = new GameObject("City").transform; root.SetParent(parent, false);
        float W = N * P;
        var asphalt = U.Mat(0x6c6a92); var yl = U.Glow(0xf2c200);
        U.Box(root, new Vector3(W / 2, -.05f, W / 2), new Vector3(W + 500, .1f, W + 500), asphalt, false);

        // ---- blocks and buildings ----
        var wtex = U.WindowTex();
        int[] bcols = { 0xf4b6c2, 0xf59a8b, 0xf8e2c0, 0xc8b4ec, 0x8fdccc, 0xf6c99a, 0xa8c8f0, 0xe8a5c8 };
        var bmats = new Material[bcols.Length]; for (int i = 0; i < bcols.Length; i++) bmats[i] = U.Tex(wtex, U.Hex(bcols[i]));
        var roof = U.Mat(0xf6e3c6); var wood = U.Mat(0x7b5b3e); var dark = U.Mat(0x2b2b2b);
        for (int i = -1; i <= N; i++) for (int j = -1; j <= N; j++)
        {
            float x0 = i * P + S / 2, z0 = j * P + S / 2;
            bool isPl = i == PL.x && j == PL.y, isPk = i == PK.x && j == PK.y;
            U.Box(root, new Vector3(x0 + BS / 2, .15f, z0 + BS / 2), new Vector3(BS, .3f, BS), U.Mat(isPl ? 0xf8ead6 : isPk ? 0x5f9e48 : 0xf1dfc8), false);
            if (isPl || isPk) continue;
            float fx = x0 + BI, fz = z0 + BI, fs = BS - 2 * BI;
            bool edge = i < 0 || j < 0 || i >= N || j >= N, near = Mathf.Abs(i - PL.x) + Mathf.Abs(j - PL.y) == 1;
            float cx = Mathf.Abs(i + .5f - N / 2f) + Mathf.Abs(j + .5f - N / 2f);
            float bse = edge ? U.R(30, 55) : near ? U.R(44, 60) : 18 + Mathf.Max(0, 5 - cx) * 9 + U.R(0, 14);
            int nx = Random.value < .5f ? 1 : 2, nz = Random.value < .5f ? 1 : 2; float mh = 1e9f;
            for (int a = 0; a < nx; a++) for (int b = 0; b < nz; b++)
            {
                float w = fs / nx, d = fs / nz, h = Mathf.Max(12, bse * U.R(.75f, 1.25f)); mh = Mathf.Min(mh, h);
                float bx = fx + a * w, bz = fz + b * d;
                var bm = U.Pick(bmats);
                // Setback tiers (art pass): tall towers step in like Manhattan zoning, each step capped by a cream cornice.
                float baseH = h, tw = w, td = d, top = h;
                if (h > 30 && Random.value < .75f)
                {
                    baseH = h * U.R(.5f, .6f); mh = Mathf.Min(mh, baseH);
                    U.TiledBox(root, new Vector3(bx + w / 2, baseH / 2, bz + d / 2), new Vector3(w, baseH, d), bm, 7, 6);
                    U.Box(root, new Vector3(bx + w / 2, baseH + .4f, bz + d / 2), new Vector3(w + .6f, .8f, d + .6f), roof);
                    float y0 = baseH + .8f; tw = w * .72f; td = d * .72f;
                    float midH = h > 44 ? (h - y0) * .6f : h - y0;
                    U.TiledBox(root, new Vector3(bx + w / 2, y0 + midH / 2, bz + d / 2), new Vector3(tw, midH, td), bm, 7, 6);
                    top = y0 + midH;
                    if (h > 44)
                    {
                        U.Box(root, new Vector3(bx + w / 2, top + .4f, bz + d / 2), new Vector3(tw + .6f, .8f, td + .6f), roof);
                        float y1 = top + .8f, th = h - y1; tw *= .7f; td *= .7f;
                        U.TiledBox(root, new Vector3(bx + w / 2, y1 + th / 2, bz + d / 2), new Vector3(tw, th, td), bm, 7, 6);
                        top = y1 + th;
                    }
                }
                else U.TiledBox(root, new Vector3(bx + w / 2, h / 2, bz + d / 2), new Vector3(w, h, d), bm, 7, 6);
                U.Box(root, new Vector3(bx + w / 2, top + .4f, bz + d / 2), new Vector3(tw + .6f, .8f, td + .6f), roof);
                if (Random.value < .4f)
                {
                    var tp = new Vector3(bx + w / 2 + tw * U.R(-.2f, .2f), top + .8f, bz + d / 2 + td * U.R(-.2f, .2f));
                    foreach (var o in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                        U.Box(root, tp + new Vector3(o.x, 1, o.y), new Vector3(.2f, 2, .2f), dark);
                    U.Cyl(root, tp + new Vector3(0, 3.5f, 0), 1.6f, 3, wood);
                }
            }
            solids.Add(new Solid { x0 = fx, x1 = fx + fs, z0 = fz, z1 = fz + fs, h = mh });
            if (!edge) { float m = BS / 2; spots.Add(new Spot(x0 + m, z0 + 2)); spots.Add(new Spot(x0 + m, z0 + BS - 2)); spots.Add(new Spot(x0 + 2, z0 + m)); spots.Add(new Spot(x0 + BS - 2, z0 + m)); }
        }
        // ---- road markings ----
        for (int k = 0; k <= N; k++) foreach (var o in new[] { -.35f, .35f })
        {
            U.Box(root, new Vector3(W / 2, .02f, k * P + o), new Vector3(W + S, .04f, .18f), yl, false);
            U.Box(root, new Vector3(k * P + o, .02f, W / 2), new Vector3(.18f, .04f, W + S), yl, false);
        }
        var stripe = U.UnlitTex(U.StripeTex()); stripe.mainTextureScale = new Vector2(3f, 1);
        for (int a = 0; a <= N; a++) for (int b = 0; b <= N; b++)
        {
            float cx = a * P, cz = b * P, e = S / 2 + 1.6f;
            U.Quad(root, new Vector3(cx, .04f, cz - e), 19, 3, stripe, Vector2.up).transform.localRotation = Quaternion.Euler(90, 0, 0);
            U.Quad(root, new Vector3(cx, .04f, cz + e), 19, 3, stripe, Vector2.up).transform.localRotation = Quaternion.Euler(90, 0, 0);
            U.Quad(root, new Vector3(cx - e, .04f, cz), 19, 3, stripe, Vector2.up).transform.localRotation = Quaternion.Euler(90, 90, 0);
            U.Quad(root, new Vector3(cx + e, .04f, cz), 19, 3, stripe, Vector2.up).transform.localRotation = Quaternion.Euler(90, 90, 0);
        }
        // ---- green bike lanes with double-parked vans ----
        lanes.Add(new Lane { alongZ = true, c = P + 9.5f }); lanes.Add(new Lane { alongZ = true, c = 4 * P - 9.5f });
        lanes.Add(new Lane { alongZ = false, c = 2 * P + 9.5f }); lanes.Add(new Lane { alongZ = false, c = 5 * P - 9.5f });
        foreach (var l in lanes)
        {
            U.Box(root, l.alongZ ? new Vector3(l.c, .03f, W / 2) : new Vector3(W / 2, .03f, l.c), l.alongZ ? new Vector3(3, .05f, W + S) : new Vector3(W + S, .05f, 3), U.Mat(0x2fa84f), false);
            float t = (Random.Range(0, N) + .5f) * P, vx = l.alongZ ? l.c : t, vz = l.alongZ ? t : l.c, w = l.alongZ ? 2.4f : 6, d = l.alongZ ? 6 : 2.4f;
            U.Box(root, new Vector3(vx, 1.5f, vz), new Vector3(w, 2.6f, d), U.Mat(0xf2f2f2));
            solids.Add(new Solid { x0 = vx - w / 2, x1 = vx + w / 2, z0 = vz - d / 2, z1 = vz + d / 2, h = 3 });
        }

        BuildDetail();
        BuildTimesSquare();
        BuildProps();
        // Merge static geometry per material ourselves. Unity's static batching bakes the mirrored
        // root into the vertices and can flip triangle winding, which culled the near faces of buildings
        // (invisible walls) and made the bases flicker. U.Merge keeps the mirror on the parent instead.
        U.Merge(root);
    }

    static List<Vector2Int> Interior()
    {
        var l = new List<Vector2Int>();
        for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) if (!(i == PL.x && j == PL.y) && !(i == PK.x && j == PK.y)) l.Add(new Vector2Int(i, j));
        return l;
    }

    static void BuildDetail()
    {
        var interior = Interior();
        string[] shops = { "DELI GROCERY", "PIZZA", "BAGELS", "PHARMACY", "DRY CLEANERS", "COFFEE", "NAILS", "PHONE REPAIR", "HALAL FOOD", "DUMPLINGS", "DINER", "FLOWERS" };
        int[] shopC = { 0xd9706a, 0x5b86c9, 0x4f9a7a, 0x5a587a, 0xd99a4a, 0x9a7466, 0xd47a9a, 0x3f9c96, 0x9474c4, 0xe07a5f, 0x5f6f8f, 0xc46a92 };
        int[] awnC = { 0xe8857a, 0x6fb8a8, 0x7d7fc4, 0xe8b86a, 0xc77aa0, 0x6f9fd8 };
        var win = U.Mat(0x9a9ad6); var pole = U.Mat(0x2d3436); var hyd = U.Mat(0xc0392b); var bag = U.Mat(0x1c1c1e);
        foreach (var b in interior) foreach (var f in Faces(b.x, b.y))
        {
            // storefronts
            foreach (var o in new[] { -12f, 12f })
            {
                int k = Random.Range(0, shops.Length);
                U.Quad(root, V(At(f, o, .06f), 1.7f), 9, 2.6f, win, f.n);
                var aw = U.Box(root, V(At(f, o, .95f), 3.05f), new Vector3(9.2f, .12f, 1.9f), U.Mat(U.Pick(awnC)));
                aw.transform.localRotation = U.FaceRot(-f.n) * Quaternion.Euler(18, 0, 0);
                U.Quad(root, V(At(f, o, .08f), 4.15f), 8.4f, 1.6f, U.Mat(shopC[k]), f.n);
                U.Text(root, shops[k], V(At(f, o, .12f), 4.15f), f.n, .11f, Color.white);
            }
            // lamps and hydrants
            foreach (var o in new[] { -20f, 0f, 20f })
            {
                U.Cyl(root, V(At(f, o, -.7f, f.ep), 2.6f), .1f, 5.2f, pole);
                U.Box(root, V(At(f, o, -1.4f, f.ep), 5.1f), f.alongZ ? new Vector3(1.6f, .25f, .4f) : new Vector3(.4f, .25f, 1.6f), U.Mat(0x5a587a));
            }
            if (Random.value < .6f) U.Cyl(root, V(At(f, U.R(-16, 16), -.8f, f.ep), .75f), .24f, .9f, hyd);
        }
        // traffic lights and street signs at every intersection
        for (int a = 0; a <= N; a++) for (int b = 0; b <= N; b++)
        {
            float x = a * P + S / 2 + .8f, z = b * P + S / 2 + .8f;
            U.Cyl(root, new Vector3(x, 3, z), .11f, 6, U.Mat(0x37474f));
            U.Box(root, new Vector3(x - .6f, 5.6f, z - .6f), new Vector3(.5f, 1.4f, .5f), U.Mat(0x263238));
            U.Ball(root, new Vector3(x - .6f, 5.9f, z - 1.05f), .16f, U.Glow(Random.value < .5f ? 0xff3b30 : 0x30d158), false);
            U.Box(root, new Vector3(x + .1f, 4.4f, z), new Vector3(3.4f, .6f, .05f), U.Mat(0x3f8f6a), false);
            U.Text(root, AV[a], new Vector3(x + .1f, 4.4f, z - .05f), new Vector2(0, -1), .06f, Color.white);
            U.Box(root, new Vector3(x, 3.85f, z + .1f), new Vector3(.05f, .6f, 3.4f), U.Mat(0x3f8f6a), false);
            U.Text(root, ST[b], new Vector3(x - .05f, 3.85f, z + .1f), new Vector2(-1, 0), .06f, Color.white);
        }
        // trash piles
        for (int n = 0; n < 26; n++)
        {
            var b = U.Pick(interior); var f = U.Pick(Faces(b.x, b.y)); var c = At(f, U.R(-22, 22), -1.1f, f.ep);
            trash.Add(new Hazard { x = c.x, z = c.y });
            for (int q = 0; q < 4; q++) U.Ball(root, new Vector3(c.x + U.R(-.7f, .7f), .55f, c.y + U.R(-.7f, .7f)), U.R(.4f, .55f), bag);
        }
        // the park
        float pkx = PK.x * P + S / 2, pkz = PK.y * P + S / 2, pc = BS / 2;
        U.Box(root, new Vector3(pkx + pc, .33f, pkz + pc), new Vector3(BS - 6, .05f, 3), U.Mat(0xcdbfa6), false);
        U.Box(root, new Vector3(pkx + pc, .33f, pkz + pc), new Vector3(3, .05f, BS - 6), U.Mat(0xcdbfa6), false);
        U.Cyl(root, new Vector3(pkx + pc, .6f, pkz + pc), 3.1f, .8f, U.Mat(0x9e9e9e));
        trees.Add(new Hazard { x = pkx + pc, z = pkz + pc, r = 3.4f });
        for (int n = 0; n < 22; n++)
        {
            float x = pkx + U.R(4, BS - 4), z = pkz + U.R(4, BS - 4);
            if (Mathf.Abs(x - pkx - pc) < 3.5f || Mathf.Abs(z - pkz - pc) < 3.5f) continue;
            trees.Add(new Hazard { x = x, z = z, r = .8f });
            U.Cyl(root, new Vector3(x, 1.6f, z), .3f, 3.2f, U.Mat(0x6d4c41));
            U.Ball(root, new Vector3(x, 4.4f, z), U.R(2f, 2.6f), U.Mat(U.Pick(new[] { 0x3e7d32, 0x4c8c3a, 0x2f6b2a })));
        }
        // sidewalk sheds you can ride on top of, each with a plywood ramp
        var shed = U.Mat(0x1f5130); var ply = U.Mat(0xc8a165);
        for (int n = 0; n < 12; n++)
        {
            var b = U.Pick(interior); var f = U.Pick(Faces(b.x, b.y));
            float L = 30, wd = Mathf.Abs(f.ep - f.fp) - .3f, mid = (f.fp + f.ep) / 2;
            float cx = f.alongZ ? mid : f.c, cz = f.alongZ ? f.c : mid;
            U.Box(root, new Vector3(cx, 3.4f, cz), f.alongZ ? new Vector3(wd, .35f, L) : new Vector3(L, .35f, wd), shed);
            for (float q = -L / 2; q <= L / 2; q += 6)
                U.Box(root, f.alongZ ? new Vector3(f.ep - f.n.x * .25f, 1.65f, cz + q) : new Vector3(cx + q, 1.65f, f.ep - f.n.y * .25f), new Vector3(.18f, 3.3f, .18f), shed);
            const float RL = 8;
            var rc = f.alongZ ? new Vector3(cx, 1.65f, cz - L / 2 - RL / 2) : new Vector3(cx - L / 2 - RL / 2, 1.65f, cz);
            var rmp = U.Box(root, rc, new Vector3(wd, .3f, Mathf.Sqrt(RL * RL + 3.3f * 3.3f)), ply);
            rmp.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(3.3f, RL) * Mathf.Rad2Deg, f.alongZ ? 0 : 90, 0);
            if (f.alongZ)
            {
                plats.Add(new Plat { x0 = cx - wd / 2, x1 = cx + wd / 2, z0 = cz - L / 2, z1 = cz + L / 2, h0 = 3.3f, h1 = 3.3f });
                plats.Add(new Plat { x0 = cx - wd / 2, x1 = cx + wd / 2, z0 = cz - L / 2 - RL, z1 = cz - L / 2, h0 = 0, h1 = 3.3f, ax = 2 });
            }
            else
            {
                plats.Add(new Plat { x0 = cx - L / 2, x1 = cx + L / 2, z0 = cz - wd / 2, z1 = cz + wd / 2, h0 = 3.3f, h1 = 3.3f });
                plats.Add(new Plat { x0 = cx - L / 2 - RL, x1 = cx - L / 2, z0 = cz - wd / 2, z1 = cz + wd / 2, h0 = 0, h1 = 3.3f, ax = 1 });
            }
        }
    }

    static readonly string[,] ADS = {
        {"HUNGRR","Hungry? Tap. Wait. Eat."},{"CATS ON ICE","Now on Broadway"},{"BAGEL BANK","Get that dough"},{"MEGA MART","Everything. Everywhere."},
        {"FIZZ POP","Tastes like Tuesday"},{"TACO TOWER","42 floors of tacos"},{"PHONE 99","Now with 99 cameras"},{"SNEAKER HEAT","Drop day, every day"},
        {"DINO!","The musical"},{"RENT IS DUE","A tragedy in 2 acts"},{"NYC LOTTO","You could be rich*"},{"CLOUD BANK","We hold your money. Probably."},
        {"RAT RACE","The board game"},{"SKY HIGH","Rooftop bar, 60th fl"},{"NOODLE KING","Slurp responsibly"},{"GLOW","Sleep is optional."} };
    static readonly int[] AD_BG = { 0xe8452c, 0x111111, 0xffc72c, 0x1b6fd1, 0xd6006f, 0xff7a00, 0x000000, 0x6a1b9a, 0x2e7d32, 0x212121, 0xffd600, 0x00acc1, 0x424242, 0x0d47a1, 0xb71c1c, 0x00e676 };

    static void AdWall(Face f, float w0, float w1, float yMax)
    {
        float y = 6.5f;
        while (y < yMax)
        {
            float hgt = U.R(5, 9), o = w0;
            while (o < w1 - 3)
            {
                float wd = Mathf.Min(w1 - o, U.Pick(new[] { 10f, 14f, 18f, 24f }));
                int k = Random.Range(0, AD_BG.Length);
                var c = At(f, o + wd / 2, .15f);
                var q = U.Quad(root, V(c, y + hgt / 2), wd - .6f, hgt - .6f, adMats[k], f.n);
                var dark = AD_BG[k] == 0xffc72c || AD_BG[k] == 0xffd600 || AD_BG[k] == 0x00e676;
                var col = dark ? Color.black : Color.white;
                U.Text(root, ADS[k, 0], V(At(f, o + wd / 2, .25f), y + hgt / 2 + .6f), f.n, Mathf.Min(wd, hgt * 2.2f) * .022f, col);
                U.Text(root, ADS[k, 1], V(At(f, o + wd / 2, .25f), y + hgt / 2 - 1.4f), f.n, Mathf.Min(wd, hgt * 2.2f) * .007f, col);
                o += wd;
            }
            y += hgt;
        }
    }

    static void BuildTimesSquare()
    {
        float px0 = Px0, pz0 = Pz0;
        // Broadway: the one diagonal street, 7 Av & W 48 St to 6 Av & W 45 St
        var a = new Vector2(PL.x * P, PL.y * P); var b = a + new Vector2(P, P); var mid = (a + b) / 2; float len = P * 1.4142f;
        var road = U.Box(root, new Vector3(mid.x, .33f, mid.y), new Vector3(15, .08f, len), U.Mat(0x34373c), false); road.transform.localRotation = Quaternion.Euler(0, 45, 0);
        foreach (var o in new[] { -.35f, .35f })
        { var l = U.Box(root, new Vector3(mid.x + o * .707f, .38f, mid.y - o * .707f), new Vector3(.18f, .05f, len), U.Glow(0xf2c200), false); l.transform.localRotation = Quaternion.Euler(0, 45, 0); }
        for (int q = 0; q < 10; q++)
            U.Box(root, new Vector3(px0 + U.R(6, BS - 6), .33f, pz0 + U.R(6, BS - 6)), new Vector3(U.R(4, 9), .04f, U.R(4, 9)), U.Mat(U.Pick(new[] { 0xb23a48, 0x2f6f9f, 0xd9a441 })), false);
        // billboard canyon
        foreach (var c in AD_BG) adMats.Add(U.Glow(c));
        AdWall(Faces(PL.x - 1, PL.y)[1], -24, 24, 34); AdWall(Faces(PL.x + 1, PL.y)[0], -24, 24, 34);
        AdWall(Faces(PL.x, PL.y - 1)[3], -24, 24, 34); AdWall(Faces(PL.x, PL.y + 1)[2], -24, 24, 34);
        // news zipper
        var zf = Faces(PL.x, PL.y + 1)[2];
        U.Quad(root, V(At(zf, 0, .3f), 5.2f), 48, 2.6f, U.Glow(0x111111), zf.n);
        ticker = U.Text(root, "", V(At(zf, 0, .4f), 5.2f), zf.n, .14f, U.Hex(0xff3b30));
        // red bleacher steps (generic), ride up and launch into the square
        float sx0 = px0 + BS - 24, sx1 = px0 + BS - 8, sz0 = pz0 + 1, sz1 = pz0 + 13;
        for (int q = 0; q < 6; q++) { float z0 = sz0 + q * 2, hh = (q + 1) * .75f; U.Box(root, new Vector3((sx0 + sx1) / 2, .3f + hh / 2, (z0 + sz1) / 2), new Vector3(sx1 - sx0, hh, sz1 - z0), U.Accent(0xd94a4a)); }
        plats.Add(new Plat { x0 = sx0, x1 = sx1, z0 = sz0, z1 = sz1, h0 = 0, h1 = 4.5f, ax = 2 });
        tsDrops.Add(new Spot(sx0 + 8, sz1 + 6, "Tourists at the red steps"));
        tsDrops.Add(new Spot(px0 + 12, pz0 + BS - 10, "Street performer, Broadway & 7 Av"));
        tsDrops.Add(new Spot(px0 + BS - 10, pz0 + BS - 14, "Billboard crew, W 46 St"));
        tsDrops.Add(new Spot(px0 + 16, pz0 + 18, "Musical cast, stage door"));
    }

    static void BuildProps()
    {
        for (int i = 0; i < 18; i++) { var p = StreetPoint(); p.r = U.R(1.2f, 1.8f); potholes.Add(p); U.Cyl(root, new Vector3(p.x, .02f, p.z), p.r, .04f, U.Mat(0x17181a), false); }
        for (int i = 0; i < 6; i++)
        {
            var p = StreetPoint(Random.value < .5f ? -5 : 5); if (Random.value < .5f) p.dir = -p.dir; ramps.Add(p);
            var m = U.Box(root, new Vector3(p.x, .85f, p.z), new Vector3(6, .4f, 7), U.Mat(0xe8742a));
            m.transform.localRotation = Quaternion.Euler(-14, Mathf.Atan2(p.dir.x, p.dir.y) * Mathf.Rad2Deg, 0);
        }
        for (int i = 0; i < 4; i++)
        {
            var p = StreetPoint(); stacks.Add(p);
            U.Cyl(root, new Vector3(p.x, 1.2f, p.z), .9f, 2.4f, U.Mat(0xff6a13));
            U.Cyl(root, new Vector3(p.x, .9f, p.z), .95f, .4f, U.Mat(0xf4f4f4)); U.Cyl(root, new Vector3(p.x, 1.8f, p.z), .95f, .4f, U.Mat(0xf4f4f4));
        }
        for (int i = 0; i < 3; i++)
        {
            var s = FreeSpot(); carts.Add(s);
            U.Box(root, new Vector3(s.x, 1.25f, s.z), new Vector3(2.6f, 1.5f, 1.6f), U.Mat(0xc9ccd1));
            U.Cyl(root, new Vector3(s.x, 2.9f, s.z), .05f, 2.2f, U.Mat(0x2b2b2b));
            U.Cyl(root, new Vector3(s.x, 4.1f, s.z), 2.2f, .3f, U.Mat(i % 2 == 0 ? 0xd62828 : 0xffc72c));
        }
        string[] stn = { "5 Av / 53 St", "42 St / Plaza", "34 St / Herald", "57 St / 7 Av" };
        foreach (var n in stn)
        {
            var s = FreeSpot(); stations.Add(new Spot(s.x, s.z, n));
            U.Box(root, new Vector3(s.x, .85f, s.z), new Vector3(3.4f, 1.1f, .2f), U.Mat(0x1f4d33));
            foreach (var o in new[] { -1.7f, 1.7f }) { U.Cyl(root, new Vector3(s.x + o, 1.6f, s.z), .08f, 2.6f, U.Mat(0x2b2b2b)); U.Ball(root, new Vector3(s.x + o, 3.05f, s.z), .38f, U.Glow(0x3ddc84), false); }
        }
        string[,] food = { { "Lucky Dragon Noodle", "pork soup dumplings x8" }, { "Big Apple Bagel Co.", "everything bagel, scallion schmear" }, { "Sal's Coal Oven Slices", "plain pie, extra cheese" },
            { "Uncle Ray's Deli", "chopped cheese on a hero" }, { "Seoul Kitchen 32", "bibimbap, extra egg" }, { "Taco Libre 9th Ave", "al pastor tacos x3" } };
        for (int i = 0; i < food.GetLength(0); i++) { var s = FreeSpot(); rests.Add(new Spot(s.x, s.z, food[i, 0], food[i, 1])); }
        for (int i = 0; i < spots.Count; i++) if (!used.Contains(i)) drops.Add(spots[i]);
    }
}
