using UnityEngine;

/// Third-person chase camera with context shifts, ported from the browser build.
/// Math runs in game space; results are mirrored on x to match the mirrored world root.
public class CameraRig : MonoBehaviour
{
    Camera cam;
    Vector3 pos, look;
    public string mode = "chase";

    void Awake() { cam = GetComponent<Camera>(); }

    static Vector3 W(Vector3 p) => new Vector3(-p.x, p.y, p.z);

    public void Snap()
    {
        var B = Rider.I; float fx = Mathf.Sin(B.h), fz = Mathf.Cos(B.h);
        pos = new Vector3(B.x - fx * 12.5f, B.y + 6.5f, B.z - fz * 12.5f);
        look = new Vector3(B.x + fx * 16, B.y + .5f, B.z + fz * 16);
        Apply(0);
    }

    void LateUpdate()
    {
        var B = Rider.I; var G = Game.I; if (B == null || G == null) return;
        float dt = Mathf.Min(Time.deltaTime, .05f);
        float fx = Mathf.Sin(B.h), fz = Mathf.Cos(B.h), rx = -fz, rz = fx;
        float px0 = City.Px0, pz0 = City.Pz0, bs = City.BS;
        bool inPlaza = B.x > px0 - 4 && B.x < px0 + bs + 4 && B.z > pz0 - 4 && B.z < pz0 + bs + 4;
        mode = G.closeT > 0 && G.Running ? "close" : B.wall != null ? "wall" : B.swing != null ? "swing" : B.gliding ? "glide"
             : (!B.ground && B.air > .25f && B.y > 1.2f) ? "air" : inPlaza ? "top" : B.v > 21 ? "fast" : "chase";
        float bx = B.x, by = B.y, bz = B.z, fov; Vector3 p, l;
        switch (mode)
        {
            case "wall": { var n = B.wall.n; p = new Vector3(bx - fx * 8 + n.x * 3.5f, by + 2.8f, bz - fz * 8 + n.y * 3.5f); l = new Vector3(bx + fx * 9, by + 1, bz + fz * 9); fov = 74; break; }
            case "swing": p = new Vector3(bx - fx * 14, by + 6.5f, bz - fz * 14); l = new Vector3(bx + fx * 10, by, bz + fz * 10); fov = 78; break;
            case "glide": p = new Vector3(bx - fx * 12, by + 6, bz - fz * 12); l = new Vector3(bx + fx * 16, by - 1, bz + fz * 16); fov = 72; break;
            case "close": p = new Vector3(bx + fx * 4 + rx * 2.4f, by + 1.9f, bz + fz * 4 + rz * 2.4f); l = new Vector3(bx, by + 1.3f, bz); fov = 50; break;
            case "air": p = new Vector3(bx + rx * 9 - fx * 3, by + 2.6f, bz + rz * 9 - fz * 3); l = new Vector3(bx + fx * 2, by + 1, bz + fz * 2); fov = 62; break;
            case "top": p = new Vector3(bx - fx * 11, by + 13, bz - fz * 11); l = new Vector3(bx + fx * 12, by + 3, bz + fz * 12); fov = 74; break;
            case "fast": p = new Vector3(bx - fx * 14.5f, by + 7.5f, bz - fz * 14.5f); l = new Vector3(bx + fx * 20, by + .5f, bz + fz * 20); fov = 74; break;
            default: p = new Vector3(bx - fx * 12.5f, by + 6.5f, bz - fz * 12.5f); l = new Vector3(bx + fx * 16, by + .5f, bz + fz * 16); fov = 66; break;
        }
        if (B.nosOn) fov += 14;
        float k = 1 - Mathf.Exp(-dt * 5);
        pos = Vector3.Lerp(pos, p, k); look = Vector3.Lerp(look, l, k);
        cam.fieldOfView += (fov - cam.fieldOfView) * k;
        Apply(G.shake);
    }

    void Apply(float shake)
    {
        var jitter = new Vector3(U.R(-1, 1), U.R(-1, 1), U.R(-1, 1)) * shake * .5f;
        var wp = W(pos + jitter); var wl = W(look);
        transform.position = wp;
        if ((wl - wp).sqrMagnitude > .0001f) transform.rotation = Quaternion.LookRotation(wl - wp, Vector3.up);
    }
}
