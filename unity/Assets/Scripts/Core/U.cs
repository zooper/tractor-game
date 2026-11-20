using System;
using UnityEngine;

namespace Backlot
{
    // Small maths and colour helpers, written to read like the web version (index.html), which this port follows
    // closely. The game's coordinates are three.js's: y up, a heading (yaw) of 0 faces +z, local +x is the
    // machine's left. Unity's rotation matrices are numerically the same as three.js's, so positions and angles
    // carry over unchanged; only the picture would come out mirrored, and the camera flips it back (Cam.cs).
    public static class U
    {
        public const float PI = Mathf.PI;
        public static float clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float lerp(float a, float b, float t) => a + (b - a) * t;
        public static float sstep(float v) { v = clamp(v, 0, 1); return v * v * (3 - 2 * v); }
        public static float hypot(float a, float b) => Mathf.Sqrt(a * a + b * b);
        public static float hypot(float a, float b, float c) => Mathf.Sqrt(a * a + b * b + c * c);
        public static float wrap(float a) => Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a));
        public static float frac(float v) => v - Mathf.Floor(v);
        // three.js's ((Math.sin(k * a) * b) % 1 + 1) % 1, the per-cell hash the terrain colours use
        public static float hash(int k, float a, float b) { double s = Math.Sin(k * (double)a) * b; s %= 1; return (float)((s + 1) % 1); }

        static readonly System.Random rng = new System.Random(1234);
        public static float rnd() => (float)rng.NextDouble();

        // three.js Euler orders: 'XYZ' (the default) is Rx*Ry*Rz, 'YXZ' is Ry*Rx*Rz (= Unity's Quaternion.Euler)
        public static Quaternion XYZ(float x, float y, float z) =>
            Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward);
        public static Quaternion YXZ(float x, float y, float z) => Quaternion.Euler(x * Mathf.Rad2Deg, y * Mathf.Rad2Deg, z * Mathf.Rad2Deg);
        public static Quaternion Yaw(float y) => Quaternion.AngleAxis(y * Mathf.Rad2Deg, Vector3.up);
        public static Quaternion Rx(float a) => Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.right);
        public static Quaternion Ry(float a) => Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.up);
        public static Quaternion Rz(float a) => Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.forward);

        // colours: hex numbers and 0..1 triples in the web version were picked by eye in sRGB; the renderer is linear
        public static float lin(float v) => v <= 0 ? 0 : v * (v * (v * 0.305306011f + 0.682171111f) + 0.012522878f);
        public static Color Hex(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);
        public static Color Lin(int hex) => Hex(hex).linear;
        public static Color Lin(float r, float g, float b) => new Color(r, g, b).linear;

        public static float distSeg(float x, float z, float x0, float z0, float x1, float z1)
        {
            float dx = x1 - x0, dz = z1 - z0, l2 = dx * dx + dz * dz; if (l2 == 0) l2 = 1;
            float t = clamp(((x - x0) * dx + (z - z0) * dz) / l2, 0, 1);
            return hypot(x - x0 - dx * t, z - z0 - dz * t);
        }

        public static Transform Node(string name, Transform parent, float x = 0, float y = 0, float z = 0)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = new Vector3(x, y, z); return t;
        }
    }
}
