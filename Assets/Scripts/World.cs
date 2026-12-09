using System.Collections.Generic;
using UnityEngine;

public class Vehicle
{
    public int ix, iz, dx, dz;
    public float t, sp, x, z, ux, uz, hcd, ncd, hl, hw, ht;
    public bool truck, bus;
    public Transform tr;
}
public class Ped { public Transform tr; public float vx, vz, cd, spin; public bool costume; }
public class Pigeon { public Transform tr; public float hx, hz, t; public bool fly, hit; public Vector3 v; }

/// Traffic on the grid plus Broadway's diagonal, Times Square crowds, pigeons, and particle bits.
public class World : MonoBehaviour
{
    public static World I;
    public readonly List<Vehicle> cars = new List<Vehicle>();
    public readonly List<Ped> peds = new List<Ped>();
    public readonly List<Pigeon> pigeons = new List<Pigeon>();
    static readonly int[][] DIRS = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 }, new[] { 1, 1 }, new[] { -1, -1 } };
    const float P = City.P;

    class Bit { public Transform tr; public Vector3 v; public float life; public bool steam; }
    readonly List<Bit> bits = new List<Bit>();
    float steamT;

    void Awake() { I = this; }

    void Start()
    {
        for (int i = 0; i < 26; i++) Spawn(0);
        for (int i = 0; i < 4; i++) Spawn(1);
        for (int i = 0; i < 3; i++) Spawn(2);
        SpawnCrowd();
        Flock(City.Px0 + City.BS / 2, City.Pz0 + City.BS / 2, 12);
        Flock(City.PK.x * P + City.S / 2 + City.BS / 2, City.PK.y * P + City.S / 2 + City.BS / 2 + 8, 10);
    }

    static bool Ok(int ix, int iz, int dx, int dz)
    {
        if (dx != 0 && dz != 0)
            return (ix == City.PL.x && iz == City.PL.y && dx == 1 && dz == 1) || (ix == City.PL.x + 1 && iz == City.PL.y + 1 && dx == -1 && dz == -1);
        int nx = ix + dx, nz = iz + dz; return nx >= 0 && nx <= City.N && nz >= 0 && nz <= City.N;
    }

    void Spawn(int kind)
    {
        var v = new Vehicle { ix = Random.Range(0, City.N + 1), iz = Random.Range(0, City.N + 1), t = U.R(0, P) };
        var opts = new List<int[]>(); for (int k = 0; k < 4; k++) if (Ok(v.ix, v.iz, DIRS[k][0], DIRS[k][1])) opts.Add(DIRS[k]);
        var d = U.Pick(opts); v.dx = d[0]; v.dz = d[1];
        var g = new GameObject(kind == 0 ? "cab" : kind == 1 ? "garbage truck" : "bus").transform; g.SetParent(transform, false);
        var tire = U.Mat(0x161616); var glass = U.Mat(0x23303a);
        if (kind == 0)
        {
            v.sp = U.R(12, 18); v.hl = 2.9f; v.hw = 1.7f; v.ht = 1.9f;
            U.Box(g, new Vector3(0, .9f, 0), new Vector3(2.2f, 1.1f, 4.6f), U.Accent(0xffc72c));
            U.Box(g, new Vector3(0, 1.85f, -.2f), new Vector3(2, .8f, 2.3f), glass);
            U.Box(g, new Vector3(0, 2.4f, -.2f), new Vector3(.7f, .3f, .3f), U.Glow(0xffffff));
        }
        else if (kind == 1)
        {
            v.truck = true; v.sp = U.R(8, 11); v.hl = 4.2f; v.hw = 1.9f; v.ht = 3.3f;
            U.Box(g, new Vector3(0, 1.4f, 2.7f), new Vector3(2.6f, 2.2f, 2.2f), U.Mat(0x2e7d32));
            U.Box(g, new Vector3(0, 1.9f, -1.1f), new Vector3(2.7f, 3, 5), U.Mat(0xf4f4f4));
            U.Box(g, new Vector3(0, 1.9f, -3.65f), new Vector3(2.3f, 1.8f, .2f), U.Mat(0x2b2b2b));
        }
        else
        {
            v.bus = true; v.sp = U.R(9, 12); v.hl = 5.8f; v.hw = 1.9f; v.ht = 3.3f;
            U.Box(g, new Vector3(0, 1.8f, 0), new Vector3(2.7f, 2.9f, 11), U.Mat(0xf2f2f2));
            U.Box(g, new Vector3(0, 1.1f, 0), new Vector3(2.72f, .9f, 11.02f), U.Mat(0x1b5fb8));
            U.Box(g, new Vector3(0, 2.5f, .6f), new Vector3(2.74f, .9f, 9), glass);
        }
        float wz = kind == 2 ? 3.7f : kind == 1 ? 2.45f : 1.5f, wr = kind == 0 ? .4f : .55f;
        foreach (var w in new[] { new Vector2(1.15f, wz), new Vector2(-1.15f, wz), new Vector2(1.15f, -wz), new Vector2(-1.15f, -wz) })
            U.Cyl(g, new Vector3(w.x, wr, w.y), wr, .3f, tire).transform.localRotation = Quaternion.Euler(0, 0, 90);
        v.tr = g; cars.Add(v);
    }

    void StepCar(Vehicle c, float dt)
    {
        c.t += c.sp * dt; float Ls = P * Mathf.Sqrt(c.dx * c.dx + c.dz * c.dz);
        while (c.t >= Ls)
        {
            c.t -= Ls; c.ix += c.dx; c.iz += c.dz;
            var opts = new List<int[]>();
            foreach (var d in DIRS) if (Ok(c.ix, c.iz, d[0], d[1]) && !(d[0] == -c.dx && d[1] == -c.dz)) opts.Add(d);
            int[] diag = opts.Find(d => d[0] != 0 && d[1] != 0), st = opts.Find(d => d[0] == c.dx && d[1] == c.dz);
            var pick = diag != null && Random.value < .6f ? diag : st != null && Random.value < .55f ? st : U.Pick(opts);
            c.dx = pick[0]; c.dz = pick[1]; Ls = P * Mathf.Sqrt(c.dx * c.dx + c.dz * c.dz);
        }
        float hy = Mathf.Sqrt(c.dx * c.dx + c.dz * c.dz); c.ux = c.dx / hy; c.uz = c.dz / hy;
        c.x = c.ix * P + c.dx * P * (c.t / Ls) - c.uz * 5; c.z = c.iz * P + c.dz * P * (c.t / Ls) + c.ux * 5;
        c.tr.localPosition = new Vector3(c.x, 0, c.z);
        c.tr.localRotation = Quaternion.Slerp(c.tr.localRotation, Quaternion.Euler(0, Mathf.Atan2(c.dx, c.dz) * Mathf.Rad2Deg, 0), Mathf.Min(1, dt * 10));
        c.hcd -= dt; c.ncd -= dt;
    }

    void SpawnCrowd()
    {
        int[] cols = { 0xd94f70, 0x3aa0d8, 0xf2a541, 0x6ab04c, 0x9b59b6, 0xeeeeee }, skin = { 0xc68a5e, 0x8d5524, 0xf1c27d, 0xe0ac69, 0x5c3a21 };
        float px0 = City.Px0, pz0 = City.Pz0, bs = City.BS;
        for (int i = 0; i < 38; i++)
        {
            var g = new GameObject("tourist").transform; g.SetParent(transform, false);
            U.Box(g, new Vector3(0, 1.15f, 0), new Vector3(.6f, 1.1f, .4f), U.Mat(U.Pick(cols)));
            U.Box(g, new Vector3(0, .35f, 0), new Vector3(.5f, .6f, .3f), U.Mat(0x2b2b2b));
            U.Ball(g, new Vector3(0, 1.95f, 0), .22f, U.Mat(U.Pick(skin)));
            g.localPosition = new Vector3(px0 + U.R(3, bs - 3), .3f, pz0 + U.R(3, bs - 3));
            peds.Add(new Ped { tr = g, vx = U.R(-1.5f, 1.5f), vz = U.R(-1.5f, 1.5f) });
        }
        // costumed characters: bigger, slower, and they want a tip
        int[] cc = { 0x5fae9a, 0xb0bec5, 0x8d6e63, 0x1565c0, 0xffeb3b, 0x5fae9a };
        for (int i = 0; i < cc.Length; i++)
        {
            var g = new GameObject("costume").transform; g.SetParent(transform, false);
            U.Box(g, new Vector3(0, 1.3f, 0), new Vector3(.75f, 1.3f, .5f), U.Mat(cc[i]));
            U.Box(g, new Vector3(0, .4f, 0), new Vector3(.6f, .7f, .4f), U.Mat(cc[i]));
            U.Ball(g, new Vector3(0, 2.2f, 0), i == 2 || i == 4 ? .42f : .26f, U.Mat(i == 3 ? 0xc68a5e : cc[i]));
            if (i == 3) U.Box(g, new Vector3(0, 1.3f, -.3f), new Vector3(.7f, 1.2f, .06f), U.Mat(0xd32f2f));
            if (cc[i] == 0x5fae9a) for (int q = 0; q < 5; q++) { float an = q / 5f * Mathf.PI * 2; U.Box(g, new Vector3(Mathf.Sin(an) * .22f, 2.5f, Mathf.Cos(an) * .22f), new Vector3(.08f, .35f, .08f), U.Mat(cc[i])); }
            g.localScale = Vector3.one * (i == 2 || i == 4 ? 1.6f : 1.15f);
            g.localPosition = new Vector3(px0 + U.R(6, bs - 6), .3f, pz0 + U.R(6, bs - 6));
            peds.Add(new Ped { tr = g, vx = U.R(-.8f, .8f), vz = U.R(-.8f, .8f), costume = true });
        }
    }

    void Flock(float x, float z, int n)
    {
        for (int i = 0; i < n; i++)
        {
            var g = new GameObject("pigeon").transform; g.SetParent(transform, false);
            U.Box(g, new Vector3(0, .2f, 0), new Vector3(.35f, .3f, .55f), U.Mat(0x8a8f99), false);
            U.Box(g, new Vector3(0, .42f, .28f), new Vector3(.2f, .2f, .2f), U.Mat(0x4b5563), false);
            float hx = x + U.R(-4, 4), hz = z + U.R(-4, 4);
            g.localPosition = new Vector3(hx, .3f, hz); g.localRotation = Quaternion.Euler(0, U.R(0, 360), 0);
            pigeons.Add(new Pigeon { tr = g, hx = hx, hz = hz });
        }
    }

    public void Burst(Vector3 p, Color c, int n, float spd, bool steam = false)
    {
        for (int i = 0; i < n; i++)
        {
            var b = bits.Find(q => q.life <= 0);
            if (b == null) { b = new Bit { tr = U.Box(transform, Vector3.zero, Vector3.one * .22f, U.Glow(0xffffff), false).transform }; bits.Add(b); }
            b.tr.gameObject.SetActive(true); b.tr.localPosition = p; b.tr.localScale = Vector3.one * (steam ? .9f : .22f);
            b.tr.GetComponent<Renderer>().sharedMaterial = U.Mat(c);
            b.v = new Vector3(U.R(-1, 1) * spd, steam ? U.R(2, 4) : U.R(.6f, 1.6f) * spd, U.R(-1, 1) * spd);
            b.life = steam ? 1.6f : 1; b.steam = steam;
        }
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, .05f), now = Time.time;
        foreach (var c in cars) StepCar(c, dt);
        float px0 = City.Px0, pz0 = City.Pz0, bs = City.BS;
        foreach (var p in peds)
        {
            p.cd -= dt; var t = p.tr;
            if (p.spin > 0) { p.spin -= dt; t.Rotate(0, dt * 800, 0); }
            else
            {
                if (Random.value < dt * .4f) { float s = p.costume ? .8f : 1.6f; p.vx = U.R(-s, s); p.vz = U.R(-s, s); }
                t.localPosition += new Vector3(p.vx, 0, p.vz) * dt;
                if (Mathf.Abs(p.vx) + Mathf.Abs(p.vz) > .01f) t.localRotation = Quaternion.Euler(0, Mathf.Atan2(p.vx, p.vz) * Mathf.Rad2Deg, 0);
            }
            t.localPosition = new Vector3(Mathf.Clamp(t.localPosition.x, px0 + 1, px0 + bs - 1), .3f, Mathf.Clamp(t.localPosition.z, pz0 + 1, pz0 + bs - 1));
        }
        foreach (var p in pigeons)
        {
            if (p.fly)
            {
                p.t += dt; p.tr.localPosition += p.v * dt; p.v.y -= 1.5f * dt; p.tr.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(now * 25) * 30);
                if (p.t > 12) { p.fly = false; p.tr.localPosition = new Vector3(p.hx, .3f, p.hz); p.tr.localRotation = Quaternion.identity; }
            }
            else p.tr.localPosition = new Vector3(p.hx, .3f + Mathf.Abs(Mathf.Sin(now * 5.5f + p.hx)) * .05f, p.hz);
        }
        steamT -= dt;
        if (steamT <= 0) { steamT = .35f; foreach (var s in City.stacks) Burst(new Vector3(s.x, 2.6f, s.z), Color.white, 1, .3f, true); }
        foreach (var b in bits)
        {
            if (b.life <= 0) continue;
            if (!b.steam) b.v.y -= 14 * dt;
            b.tr.localPosition += b.v * dt; if (b.steam) b.tr.localScale *= 1 + dt * .8f;
            b.life -= dt; if (b.life <= 0) b.tr.gameObject.SetActive(false);
        }
        // Times Square: scroll the news zipper
        tickT -= dt;
        if (tickT <= 0 && City.ticker) { tickT = .12f; tick = (tick + 1) % TICK.Length; var s = TICK + TICK; City.ticker.text = s.Substring(tick, 60); }
    }
    float tickT; int tick;
    const string TICK = "RAT ELECTED MAYOR OF 42 ST  *  PIGEON STRIKE ENTERS DAY 3  *  COURIER BREAKS SOUND BARRIER ON 7 AV  *  HALAL CART LINE NOW VISIBLE FROM SPACE  *  ";
}
