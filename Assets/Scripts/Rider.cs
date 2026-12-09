using UnityEngine;

public class WallFace { public float pos, lo, hi, d, t; public Vector2 n; public bool planeX; public int id; }
public class Swing { public Vector3 a, vis, vel, f0; public float t, L, target; }

/// The courier and the eBike: riding, stunts, wall rides, traversal tools, collisions.
/// Heading h: forward = (sin h, cos h) on x/z. Ported 1:1 from the browser prototype.
public class Rider : MonoBehaviour
{
    public static Rider I;
    public float x, z, y, vy, h, v, air, stun, bat = 100, sta = 100, groundT, noWall, nos = 100, stinkT;
    public bool ground = true, gliding, nosOn;
    public int flow, lastWall = -1;
    public Vehicle hitch, hide;
    public WallFace wall;
    public Swing swing;
    bool eHeld, jHeld, fHeld, nosWas, glideWas, laneWas, tsWas, bwWas;

    Transform bike, lean, glider, arrow, beacon;
    Transform[] wheels;
    LineRenderer web;
    const float P = City.P;

    void Awake() { I = this; }

    void Start()
    {
        bike = new GameObject("bike").transform; bike.SetParent(transform, false);
        lean = new GameObject("lean").transform; lean.SetParent(bike, false);
        var frame = U.Mat(0x1f8a70); var tire = U.Mat(0x161616);
        wheels = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            var w = U.Cyl(lean, new Vector3(0, .5f, i == 0 ? .8f : -.8f), .45f, .2f, tire).transform;
            w.localRotation = Quaternion.Euler(0, 0, 90); wheels[i] = w;
        }
        U.Box(lean, new Vector3(0, .85f, 0), new Vector3(.12f, .12f, 1.7f), frame);
        U.Box(lean, new Vector3(0, .95f, .7f), new Vector3(.12f, .7f, .12f), frame);
        U.Box(lean, new Vector3(0, 1.3f, .7f), new Vector3(.8f, .08f, .08f), U.Mat(0x2b2b2b));
        U.Box(lean, new Vector3(0, 1.55f, -.05f), new Vector3(.5f, .7f, .36f), U.Mat(0x2a7de1));
        U.Ball(lean, new Vector3(0, 2.08f, .05f), .22f, U.Mat(0xc68a5e));
        U.Ball(lean, new Vector3(0, 2.18f, .05f), .25f, U.Mat(0xffc72c));
        U.Box(lean, new Vector3(0, 1.75f, -.55f), new Vector3(.75f, .75f, .75f), U.Accent(0xe8452c));
        glider = new GameObject("pizza-box glider").transform; glider.SetParent(lean, false); glider.localPosition = new Vector3(0, 3, 0);
        U.Box(glider, Vector3.zero, new Vector3(2.9f, .14f, 2.9f), U.Mat(0xd8b07a)); U.Box(glider, new Vector3(0, .02f, 0), new Vector3(2.92f, .16f, .5f), U.Mat(0xc0392b));
        glider.gameObject.SetActive(false);
        arrow = U.Box(transform, Vector3.zero, Vector3.one * 1.3f, U.Glow(0x7dff9a), false).transform;
        arrow.GetComponent<MeshFilter>().sharedMesh = U.ArrowMesh(); arrow.name = "target arrow";
        beacon = U.Cyl(transform, Vector3.zero, 3, 60, Game.BeaconMat, false).transform;
        web = new GameObject("swing line").AddComponent<LineRenderer>(); web.transform.SetParent(transform, false);
        web.useWorldSpace = false; web.positionCount = 2; web.startWidth = web.endWidth = .06f; web.material = U.Glow(0xffffff); web.enabled = false;
    }

    public void ResetRider()
    {
        x = 2 * P + P / 2; z = P + 5; y = vy = v = air = stun = groundT = noWall = 0; h = Mathf.PI / 2;
        ground = true; bat = sta = nos = 100; hitch = hide = null; wall = null; swing = null; flow = 0; lastWall = -1;
    }

    Game G => Game.I;
    void Pop(string t, int kind = 0) => G.Pop(t, kind);

    // ---------- wall faces ----------
    WallFace NearFace(float maxD)
    {
        WallFace best = null;
        for (int k = 0; k < City.solids.Count; k++)
        {
            var s = City.solids[k];
            for (int q = 0; q < 4; q++)
            {
                float pos, lo, hi, d; Vector2 n; bool px;
                if (q == 0) { pos = s.x0; n = new Vector2(-1, 0); px = true; lo = s.z0; hi = s.z1; d = s.x0 - x; }
                else if (q == 1) { pos = s.x1; n = new Vector2(1, 0); px = true; lo = s.z0; hi = s.z1; d = x - s.x1; }
                else if (q == 2) { pos = s.z0; n = new Vector2(0, -1); px = false; lo = s.x0; hi = s.x1; d = s.z0 - z; }
                else { pos = s.z1; n = new Vector2(0, 1); px = false; lo = s.x0; hi = s.x1; d = z - s.z1; }
                float al = px ? z : x;
                if (d > -.6f && d < maxD && al > lo + 1 && al < hi - 1 && (best == null || d < best.d))
                    best = new WallFace { pos = pos, n = n, planeX = px, lo = lo, hi = hi, d = d, id = k * 4 + q };
            }
        }
        return best;
    }

    // ---------- swing line ----------
    void StartSwing()
    {
        float fx = Mathf.Sin(h), fz = Mathf.Cos(h), px = x + fx * 14, pz = z + fz * 14, bd = 26; Solid bs = null; float bx = 0, bz = 0;
        foreach (var s in City.solids)
        {
            if (!(s.h > 8)) continue;
            float cx = Mathf.Clamp(px, s.x0, s.x1), cz = Mathf.Clamp(pz, s.z0, s.z1), d = Mathf.Sqrt((cx - px) * (cx - px) + (cz - pz) * (cz - pz));
            if (d < bd && Mathf.Sqrt((cx - x) * (cx - x) + (cz - z) * (cz - z)) > 4) { bd = d; bs = s; bx = cx; bz = cz; }
        }
        if (bs == null) { Pop("NOTHING TO SWING FROM", 1); return; }
        float ay = Mathf.Min(bs.h - 1, y + 24); if (ay < Mathf.Max(y + 5, 11)) { Pop("TOO LOW TO SWING", 1); return; }
        float lat = (bx - x) * -fz + (bz - z) * fx;
        var a = new Vector3(bx + fz * lat, ay, bz - fx * lat);
        swing = new Swing { a = a, vis = new Vector3(bx, ay, bz), f0 = new Vector3(fx, 0, fz), vel = new Vector3(fx * Mathf.Max(v, 8), ground ? 7 : vy, fz * Mathf.Max(v, 8)) };
        swing.L = Vector3.Distance(a, new Vector3(x, y + 1.5f, z)); swing.target = Mathf.Min(swing.L, ay - 4);
        ground = false; wall = null; y = Mathf.Max(y, .5f); Pop("SWING!");
    }
    void SwingStep(float dt, bool hold, float steerIn)
    {
        var s = swing; float fx = Mathf.Sin(h), fz = Mathf.Cos(h); s.t += dt;
        float st = steerIn * 1.3f * dt;
        if (st != 0)
        {
            var rot = Quaternion.Euler(0, st * Mathf.Rad2Deg, 0); var c = new Vector3(x, 0, z);
            s.vel = rot * s.vel; s.a = c + rot * (s.a - c); s.f0 = rot * s.f0;
        }
        s.vel.y -= 24 * dt; s.vel.x += fx * 9 * dt; s.vel.z += fz * 9 * dt;
        var p = new Vector3(x, y + 1.5f, z) + s.vel * dt; var d = p - s.a; float len = d.magnitude;
        s.L = s.L > s.target ? Mathf.Max(s.target, s.L - 30 * dt) : Mathf.Max(5, s.L - 2 * dt);
        if (len > s.L) { d /= len; p = s.a + d * s.L; float vr = Vector3.Dot(s.vel, d); if (vr > 0) s.vel -= d * vr; }
        x = p.x; z = p.z; y = p.y - 1.5f; float hs = new Vector2(s.vel.x, s.vel.z).magnitude;
        if (hs > 1) h = Mathf.Atan2(s.vel.x, s.vel.z); v = hs; vy = s.vel.y; air += dt;
        G.order.style += 35 * dt; G.style += 35 * dt;
        float ahead = (x - s.a.x) * s.f0.x + (z - s.a.z) * s.f0.z; bool auto = ahead > s.L * .55f && s.vel.y > 0;
        if (!hold || auto || s.t > 2.6f || y < .2f)
        {
            swing = null; if (auto || !hold) { v += 6; h = Mathf.Atan2(s.vel.x, s.vel.z); }
            noWall = .2f;
            if (y < .2f) y = .01f; else { vy = s.vel.y + 4; flow++; G.AddStyle(Mathf.RoundToInt(20 + hs * 2), flow > 1 ? "SWING x" + flow : "SWING"); }
        }
    }

    // ---------- main simulation ----------
    public void Sim(float dt)
    {
        var o = G.order;
        float fx = Mathf.Sin(h), fz = Mathf.Cos(h);
        float thr = In.Held("w") ? 1 : 0, brk = In.Held("s") ? 1 : 0, steer = (In.Held("a") ? 1 : 0) - (In.Held("d") ? 1 : 0);
        if (stun > 0) { stun -= dt; thr = brk = steer = 0; }

        // E: truck hide, hitch, subway
        bool eNow = In.Held("e"), ePress = eNow && !eHeld;
        if (hide != null)
        {
            var c = hide; x = c.x; z = c.z; h = Mathf.Atan2(c.ux, c.uz); v = c.sp; y = 0; ground = true; eHeld = eNow;
            if (o.phase == 1) { o.cond = Mathf.Max(1, o.cond - 3.5f * dt); o.tip = Mathf.Max(0, o.tip - o.decay * dt); }
            stinkT -= dt; if (stinkT <= 0) { stinkT = 2; Pop(o.phase == 1 ? "EWW, FOOD -7%" : "SMELLS LIKE AUGUST", 1); World.I.Burst(new Vector3(x, 3.4f, z), U.Hex(0x8bc34a), 5, 1.5f); }
            if (ePress) { hide = null; c.hcd = c.ncd = 1.5f; y = 3.4f; vy = 9; ground = false; v = c.sp + 10; G.AddStyle(80, "TRASH TOSS"); }
            Visuals(dt); return;
        }
        if (hitch != null)
        {
            var c = hitch;
            if (!eNow) { hitch = null; v = c.sp + 12; G.AddStyle(60, "SLINGSHOT"); }
            else
            {
                float k = Mathf.Min(1, dt * 12); x += (c.x - c.ux * 3.8f - x) * k; z += (c.z - c.uz * 3.8f - z) * k;
                h = Mathf.LerpAngle(h * Mathf.Rad2Deg, Mathf.Atan2(c.ux, c.uz) * Mathf.Rad2Deg, Mathf.Min(1, dt * 8)) * Mathf.Deg2Rad;
                v = c.sp; o.style += 20 * dt; G.style += 20 * dt;
            }
        }
        else if (ePress)
        {
            Spot stn = City.stations.Find(s => (x - s.x) * (x - s.x) + (z - s.z) * (z - s.z) < 22);
            if (stn != null && Mathf.Abs(v) < 8) { eHeld = eNow; G.OpenSubway(stn); return; }
            if (ground)
                foreach (var c in World.I.cars)
                {
                    float ax = x - c.x, az = z - c.z, al = ax * c.ux + az * c.uz, ac = -ax * c.uz + az * c.ux;
                    if (c.truck && al < -2.8f && al > -8 && Mathf.Abs(ac) < 2.8f) { hide = c; stinkT = 0; Pop("HIDING IN THE TRASH"); break; }
                    if (!c.truck && !c.bus && al < -2.4f && al > -7 && Mathf.Abs(ac) < 2.4f) { hitch = c; Pop("HITCHED"); break; }
                }
        }
        eHeld = eNow;

        bool jNow = In.Held("space"), jPress = jNow && !jHeld; jHeld = jNow; noWall -= dt;
        if (ground) { groundT += dt; if (groundT > .6f && flow > 0) { if (flow > 1) Pop("FLOW ENDED"); flow = 0; } } else groundT = 0;
        float flowCap = Mathf.Min(14, flow * 3.5f);
        bool fNow = In.Held("f"), fPress = fNow && !fHeld; fHeld = fNow;
        nosOn = G.Has("nitro") && In.Held("q") && nos > 0 && wall == null && hitch == null;
        if (nosOn && !nosWas) Pop("NITROUS!"); nosWas = nosOn;
        if (nosOn) { nos = Mathf.Max(0, nos - 38 * dt); World.I.Burst(new Vector3(x - fx * 1.3f, y + .7f, z - fz * 1.3f), U.Hex(0x4fc3ff), 1, .5f); }
        if (fPress && G.Has("swing") && swing == null && hitch == null && stun <= 0) StartSwing();

        if (swing != null) SwingStep(dt, fNow, steer);
        else if (wall != null)
        {
            var w = wall; w.t += dt; float tx = -w.n.y, tz = w.n.x; if (tx * fx + tz * fz < 0) { tx = -tx; tz = -tz; }
            h = Mathf.LerpAngle(h * Mathf.Rad2Deg, Mathf.Atan2(tx, tz) * Mathf.Rad2Deg, Mathf.Min(1, dt * 12)) * Mathf.Deg2Rad;
            v = Mathf.Min(v + (thr > 0 ? 6 : 2) * dt, 40 + flowCap);
            x += tx * v * dt; z += tz * v * dt;
            if (w.planeX) x = w.pos + w.n.x * .45f; else z = w.pos + w.n.y * .45f;
            vy -= (jNow ? 5 : 8) * dt; y += vy * dt; air += dt;
            o.style += 45 * dt; G.style += 45 * dt;
            if (Random.value < dt * 20) World.I.Burst(new Vector3(x - w.n.x * .3f, y + .4f, z - w.n.y * .3f), U.Hex(0xffd34d), 1, 1.2f);
            float along = w.planeX ? z : x; bool off = along < w.lo - .5f || along > w.hi + .5f;
            if (jPress)
            {
                float c = Mathf.Cos(.87f), s = Mathf.Sin(.87f); h = Mathf.Atan2(tx * c + w.n.x * s, tz * c + w.n.y * s);
                v = Mathf.Min(v + 6, 44 + flowCap); vy = 9; wall = null; noWall = .3f; flow++; lastWall = w.id;
                G.AddStyle(30 + 20 * flow, flow > 1 ? "WALL JUMP x" + flow : "WALL JUMP");
            }
            else if (off || w.t > 1.9f || v < 9 || y < .25f) { wall = null; lastWall = w.id; noWall = .35f; if (y < .25f) y = 0; }
        }
        else if (hitch == null)
        {
            bool boosting = In.Held("shift") && bat > 0 && thr > 0, lane = ground && City.OnLane(x, z);
            if (lane && !laneWas) Pop("BIKE LANE", 2); laneWas = lane;
            float vmax = nosOn ? 54 : (boosting ? 38 : 26) * (sta < 25 ? .72f : 1) + flowCap + (lane ? 5 : 0);
            if (nosOn && v < vmax) v = Mathf.Min(vmax, v + 70 * dt);
            if (boosting) bat = Mathf.Max(0, bat - 16 * dt); else bat = Mathf.Min(100, bat + 3 * dt);
            if (thr > 0 && v < vmax) v = Mathf.Min(vmax, v + (boosting ? 30 : 20) * dt);
            if (brk > 0) v -= (v > 0 ? 40 : 12) * dt;
            if (thr == 0 && brk == 0 && ground) v -= Mathf.Sign(v) * Mathf.Min(Mathf.Abs(v), 7 * dt);
            if (v > vmax && ground) v = Mathf.Max(vmax, v - 25 * dt); v = Mathf.Max(v, -8);
            float grip = Mathf.Clamp01(Mathf.Abs(v) / 6) * (ground || gliding ? 1 : .55f);
            h += steer * 1.9f * grip * (v >= 0 ? 1 : -1) * dt / (1 + Mathf.Abs(v) / 55);
            x += Mathf.Sin(h) * v * dt; z += Mathf.Cos(h) * v * dt;
            if (!ground && noWall <= 0 && v > 10 && stun <= 0)
            {
                var f = NearFace(1.9f);
                if (f != null)
                {
                    float dn = Mathf.Sin(h) * f.n.x + Mathf.Cos(h) * f.n.y;
                    if (dn < .2f && Mathf.Abs(dn) < .85f && !(f.id == lastWall && noWall > -.4f))
                    {
                        wall = f; vy = Mathf.Max(vy, 4.5f) + 1.5f; y = Mathf.Max(y, .9f); flow++;
                        G.AddStyle(25 * flow, flow > 1 ? "WALL RIDE x" + flow : "WALL RIDE");
                    }
                }
            }
        }
        sta = Mathf.Max(0, sta - (Mathf.Abs(v) > 3 ? (In.Held("shift") ? 1.6f : .9f) : 0) * dt);

        // vertical, glide, platforms
        if (jPress && ground && hitch == null && stun <= 0) { vy = 8; ground = false; }
        gliding = G.Has("glider") && !ground && wall == null && swing == null && jNow && vy < 0 && y > 1.2f;
        if (gliding && !glideWas) Pop("GLIDE"); glideWas = gliding;
        float gy = City.GroundH(x, z, y);
        if (ground && wall == null && swing == null) { if (gy < y - .5f) { ground = false; vy = 0; } else { if (gy > .1f && y < .1f) Pop(City.InTimesSquare(x, z) ? "UP THE STEPS" : "SHED RIDE", 2); y = gy; } }
        if (!ground && wall == null && swing == null)
        {
            vy -= (flow > 0 ? 19 : 26) * dt; if (gliding) { vy = Mathf.Max(vy, -2.4f); o.style += 15 * dt; G.style += 15 * dt; }
            y += vy * dt; air += dt;
            if (y <= gy)
            {
                y = gy; ground = true; lastWall = -1;
                if (air > .7f) G.AddStyle(Mathf.RoundToInt(air * 90), "AIR " + air.ToString("0.0") + "s");
                air = 0; G.shake = Mathf.Max(G.shake, .25f);
            }
        }

        // buildings: graze at shallow angles, crash only head-on
        if (wall == null)
            foreach (var s in City.solids)
            {
                const float r = .9f;
                if (!(x > s.x0 - r && x < s.x1 + r && z > s.z0 - r && z < s.z1 + r)) continue;
                float[] pen = { x - (s.x0 - r), (s.x1 + r) - x, z - (s.z0 - r), (s.z1 + r) - z };
                int i = 0; for (int q = 1; q < 4; q++) if (pen[q] < pen[i]) i = q;
                var n = i == 0 ? new Vector2(-1, 0) : i == 1 ? new Vector2(1, 0) : i == 2 ? new Vector2(0, -1) : new Vector2(0, 1);
                x += n.x * pen[i]; z += n.y * pen[i];
                if (swing != null) { swing = null; vy = Mathf.Min(vy, 0); }
                float dn = Mathf.Sin(h) * n.x + Mathf.Cos(h) * n.y, vn = -dn * v;
                if (dn >= 0) { }
                else if (vn > 12) { G.Damage(vn * .7f, U.Pick(new[] { "WALL!", "SPLAT", "OOF" })); stun = .5f; v = -v * .25f; }
                else { float tx = -n.y, tz = n.x; if (tx * Mathf.Sin(h) + tz * Mathf.Cos(h) < 0) { tx = -tx; tz = -tz; } h = Mathf.Atan2(tx, tz); v *= 1 - .4f * Mathf.Abs(dn); }
                hitch = null;
            }
        float lo = -City.S / 2 - City.BI + .5f, hi = City.N * P + City.S / 2 + City.BI - .5f;
        x = Mathf.Clamp(x, lo, hi); z = Mathf.Clamp(z, lo, hi);

        // traffic
        foreach (var c in World.I.cars)
        {
            if (c == hitch) continue;
            float ax = x - c.x, az = z - c.z, al = ax * c.ux + az * c.uz, ac = -ax * c.uz + az * c.ux;
            if (Mathf.Abs(al) < c.hl && Mathf.Abs(ac) < c.hw)
            {
                if (y > c.ht) { if (c.ncd <= 0) { G.AddStyle(120, c.bus ? "OVER THE BUS" : "OVER THE CAB"); c.ncd = 2; } }
                else if (c.hcd <= 0)
                {
                    c.hcd = 1; G.Damage(14, U.Pick(new[] { "BONK!", "FUGGEDABOUTIT", "HONK HONK", "WATCH IT, PAL" })); stun = .7f;
                    float push = ac >= 0 ? 1 : -1; x += -c.uz * push * 2.5f; z += c.ux * push * 2.5f; v = -Mathf.Abs(v) * .3f; vy = 5; ground = false; hitch = null;
                }
            }
            else if (Mathf.Abs(al) < c.hl + .7f && Mathf.Abs(ac) < 3.3f && Mathf.Abs(v) > 16 && c.ncd <= 0 && c.hcd <= 0) { c.ncd = 2; G.AddStyle(40, "NEAR MISS"); }
        }
        // street hazards
        foreach (var p in City.potholes) { p.cd -= dt; if (ground && y < .5f && p.cd <= 0 && Sq(p.x, p.z) < p.r * p.r) { p.cd = 1.5f; v *= .5f; G.Damage(10, "POTHOLE!"); vy = 3; ground = false; } }
        foreach (var t in City.trash) { t.cd -= dt; if (y < 1 && t.cd <= 0 && Sq(t.x, t.z) < 2.6f) { t.cd = 2; v *= .6f; G.Damage(3, "TRASH BAGS"); } }
        foreach (var t in City.trees)
        {
            float dx = x - t.x, dz = z - t.z, d = Mathf.Sqrt(dx * dx + dz * dz), rr = t.r + .6f;
            if (y < (t.r > 1 ? 1 : 3) && d < rr && d > .001f) { x = t.x + dx / d * rr; z = t.z + dz / d * rr; if (Mathf.Abs(v) > 12 && stun <= 0) { G.Damage(8, t.r > 1 ? "FOUNTAIN!" : "TREE!"); stun = .4f; } v *= .5f; }
        }
        foreach (var r in City.ramps)
        {
            float ax = x - r.x, az = z - r.z, al = ax * r.dir.x + az * r.dir.y, ac = -ax * r.dir.y + az * r.dir.x;
            if (ground && Mathf.Abs(al) < 3.5f && Mathf.Abs(ac) < 3.2f && v > 10 && fx * r.dir.x + fz * r.dir.y > .6f) { vy = 7 + v * .24f; ground = false; Pop("SEND IT"); }
        }
        foreach (var s in City.stacks) { s.cd -= dt; if (ground && s.cd <= 0 && Sq(s.x, s.z) < 3.5f) { s.cd = 2; vy = 15; ground = false; Pop("STEAM LAUNCH"); World.I.Burst(new Vector3(s.x, 2.5f, s.z), Color.white, 8, 1, true); } }
        // crowds, Times Square, Broadway
        foreach (var p in World.I.peds)
        {
            var pp = p.tr.localPosition;
            if (p.cd <= 0 && y < 1 && Sq(pp.x, pp.z) < (p.costume ? 3.2f : 1.6f))
            {
                p.cd = 2; p.spin = 1; v *= .55f;
                if (p.costume) { G.Damage(6, U.Pick(new[] { "PHOTO? THAT'S $5", "YOU OWE ME A TIP", "HEY, NO PHOTOS FREE" })); G.cash = Mathf.Max(0, G.cash - 2); }
                else G.Damage(5, U.Pick(new[] { "SORRY! SORRY!", "EXCUSE ME!", "TOURIST DOWN" }));
            }
        }
        bool inTS = City.InTimesSquare(x, z); if (inTS && !tsWas) Pop("TIMES SQUARE", 3); tsWas = inTS;
        if (inTS && Mathf.Abs(v) > 10) { o.style += 14 * dt; G.style += 14 * dt; }
        bool bw = City.OnBroadway(x, z) && ground; if (bw && !bwWas) Pop("BROADWAY"); bwWas = bw;
        foreach (var p in World.I.pigeons)
        {
            var pp = p.tr.localPosition; float d2 = Sq(pp.x, pp.z);
            if (!p.fly && d2 < 90)
            {
                p.fly = true; p.t = 0; p.hit = false; bool toward = Random.value < .3f;
                p.v = new Vector3(toward ? fx * -6 + U.R(-2, 2) : U.R(-5, 5), U.R(toward ? 2 : 5, toward ? 4 : 9), toward ? fz * -6 + U.R(-2, 2) : U.R(-5, 5));
            }
            if (p.fly && !p.hit) { float dy = pp.y - (y + 1.6f); if (d2 + dy * dy < 2.6f) { p.hit = true; p.v *= -.5f; v *= .85f; G.Damage(3, "PIGEON'D"); } }
        }
        // food stops
        foreach (var c in City.carts)
        {
            float d2 = Sq(c.x, c.z);
            if (d2 < 30 && Mathf.Abs(v) < 5 && sta < 100) { if (c.name == null) { c.name = "paid"; G.cash = Mathf.Max(0, G.cash - 6); Pop("CHICKEN OVER RICE -$6", 2); } sta = Mathf.Min(100, sta + 45 * dt); }
            if (d2 > 60) c.name = null;
        }
        G.OrderStep(dt, x, z, v, hitch != null);
        Visuals(dt);
    }
    float Sq(float px, float pz) => (x - px) * (x - px) + (z - pz) * (z - pz);

    public void Visuals(float dt)
    {
        if (!bike) return;
        bike.localPosition = new Vector3(x, y + .3f, z); bike.localRotation = Quaternion.Euler(0, h * Mathf.Rad2Deg, 0);
        bike.gameObject.SetActive(hide == null);
        float steer = (In.Held("a") ? 1 : 0) - (In.Held("d") ? 1 : 0);
        // Same signs as the browser build: the world root is mirrored on x, so the right-handed math carries over 1:1.
        float lz = wall != null ? 1.05f * (wall.n.x * -Mathf.Cos(h) + wall.n.y * Mathf.Sin(h)) : -steer * Mathf.Clamp01(v / 20) * .4f;
        float lx = (ground || wall != null) ? 0 : Mathf.Clamp(-vy * .03f, -.4f, .4f);
        curLean = Mathf.Lerp(curLean, lz, Mathf.Min(1, dt * 10));
        lean.localRotation = Quaternion.Euler(-lx * Mathf.Rad2Deg, 0, curLean * Mathf.Rad2Deg);
        foreach (var w in wheels) w.Rotate(0, v * dt / .45f * Mathf.Rad2Deg, 0, Space.Self);
        glider.gameObject.SetActive(gliding);
        web.enabled = swing != null;
        if (swing != null) { web.SetPosition(0, new Vector3(x, y + 2.2f, z)); web.SetPosition(1, swing.vis); }
        var o = G.order; if (o == null) return;
        var t = o.phase == 0 ? o.r : o.d;
        arrow.localPosition = new Vector3(x, y + 3.4f + Mathf.Sin(Time.time * 5) * .15f, z);
        arrow.localRotation = Quaternion.Euler(-40, Mathf.Atan2(t.x - x, t.z - z) * Mathf.Rad2Deg, 0); // tipped up so the chase camera sees its face
        beacon.localPosition = new Vector3(t.x, 30, t.z);
        var col = o.phase == 0 ? U.Hex(0x7dff9a) : U.Hex(0xffc72c);
        Game.BeaconMat.color = new Color(col.r, col.g, col.b, .22f + Mathf.Sin(Time.time * 4) * .08f);
        arrow.GetComponent<Renderer>().sharedMaterial = U.Glow(o.phase == 0 ? 0x7dff9a : 0xffc72c);
    }
    float curLean;
}
