using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Backlot
{
    // Builds meshes the way three.js lays out its geometries (BoxGeometry, CylinderGeometry, ...), in the game's
    // coordinates and with three.js's winding (counter-clockwise seen from outside: (b-a)x(c-a) points out).
    // The game's shaders cull the other side to match the mirrored camera. A builder can take many shapes, each
    // placed with its own matrix and colour, and becomes one mesh: that is how props are merged per material.
    public class MB
    {
        public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
        public readonly List<Color> C = new List<Color>();
        public readonly List<Vector2> UV = new List<Vector2>();
        public readonly List<int> T = new List<int>();
        public Matrix4x4 M = Matrix4x4.identity;
        public Color Col = UnityEngine.Color.white;
        public int Count => V.Count;

        public MB At(Vector3 p, Quaternion? r = null, Vector3? s = null) { M = Matrix4x4.TRS(p, r ?? Quaternion.identity, s ?? Vector3.one); return this; }
        public MB At(float x, float y, float z) => At(new Vector3(x, y, z));
        public MB Tint(Color c) { Col = c; return this; }

        int Vert(Vector3 p, Vector3 n, Vector2 uv)
        {
            V.Add(M.MultiplyPoint3x4(p)); N.Add(M.MultiplyVector(n).normalized); C.Add(Col); UV.Add(uv); return V.Count - 1;
        }
        public void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }
        // a quad a-b-c-d counter-clockwise seen from the side the normal points to
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            int i = Vert(a, n, new Vector2(0, 0)); Vert(b, n, new Vector2(1, 0)); Vert(c, n, new Vector2(1, 1)); Vert(d, n, new Vector2(0, 1));
            Tri(i, i + 1, i + 2); Tri(i, i + 2, i + 3);
        }

        // BoxGeometry(w, h, d), centred
        public MB Box(float w, float h, float d)
        {
            float x = w / 2, y = h / 2, z = d / 2;
            Quad(new Vector3(x, -y, z), new Vector3(x, -y, -z), new Vector3(x, y, -z), new Vector3(x, y, z), Vector3.right);
            Quad(new Vector3(-x, -y, -z), new Vector3(-x, -y, z), new Vector3(-x, y, z), new Vector3(-x, y, -z), Vector3.left);
            Quad(new Vector3(-x, y, z), new Vector3(x, y, z), new Vector3(x, y, -z), new Vector3(-x, y, -z), Vector3.up);
            Quad(new Vector3(-x, -y, -z), new Vector3(x, -y, -z), new Vector3(x, -y, z), new Vector3(-x, -y, z), Vector3.down);
            Quad(new Vector3(-x, -y, z), new Vector3(x, -y, z), new Vector3(x, y, z), new Vector3(-x, y, z), Vector3.forward);
            Quad(new Vector3(x, -y, -z), new Vector3(-x, -y, -z), new Vector3(-x, y, -z), new Vector3(x, y, -z), Vector3.back);
            return this;
        }
        public MB Box(float w, float h, float d, float px, float py, float pz) { var m = M; M = m * Matrix4x4.Translate(new Vector3(px, py, pz)); Box(w, h, d); M = m; return this; }

        // CylinderGeometry(rTop, rBottom, height, segments), along y and centred; open leaves the ends off
        public MB Cyl(float rt, float rb, float h, int seg = 16, bool open = false, float a0 = 0, float arc = 2 * Mathf.PI)
        {
            float hy = h / 2, slope = (rb - rt) / h;
            int start = V.Count;
            for (int s = 0; s <= seg; s++)
            {
                float a = a0 + arc * s / seg, sx = Mathf.Sin(a), cz = Mathf.Cos(a);
                var n = new Vector3(sx, slope, cz).normalized;
                Vert(new Vector3(rt * sx, hy, rt * cz), n, new Vector2((float)s / seg, 1));
                Vert(new Vector3(rb * sx, -hy, rb * cz), n, new Vector2((float)s / seg, 0));
            }
            for (int s = 0; s < seg; s++) { int a = start + s * 2; Tri(a, a + 1, a + 3); Tri(a, a + 3, a + 2); }
            if (!open)
            {
                for (int cap = 0; cap < 2; cap++)
                {
                    float y = cap == 0 ? hy : -hy, r = cap == 0 ? rt : rb; if (r <= 0) continue;
                    var n = cap == 0 ? Vector3.up : Vector3.down;
                    int c = Vert(new Vector3(0, y, 0), n, new Vector2(0.5f, 0.5f)), r0 = V.Count;
                    for (int s = 0; s <= seg; s++) { float a = a0 + arc * s / seg; Vert(new Vector3(r * Mathf.Sin(a), y, r * Mathf.Cos(a)), n, new Vector2(0.5f + 0.5f * Mathf.Sin(a), 0.5f + 0.5f * Mathf.Cos(a))); }
                    for (int s = 0; s < seg; s++) { if (cap == 0) Tri(c, r0 + s, r0 + s + 1); else Tri(c, r0 + s + 1, r0 + s); }
                }
            }
            return this;
        }
        // a cylinder lying along x (axis 'x') or z ('z') instead of y
        public MB CylX(float r, float len, int seg = 16) { var m = M; M = m * Matrix4x4.Rotate(U.Rz(Mathf.PI / 2)); Cyl(r, r, len, seg); M = m; return this; }
        public MB CylZ(float r, float len, int seg = 16) { var m = M; M = m * Matrix4x4.Rotate(U.Rx(Mathf.PI / 2)); Cyl(r, r, len, seg); M = m; return this; }
        public MB Cone(float r, float h, int seg = 12) => Cyl(0, r, h, seg);

        // SphereGeometry(r, wSeg, hSeg), optionally only part of it (theta from the top)
        public MB Sphere(float r, int ws = 16, int hs = 10, float th0 = 0, float thLen = Mathf.PI)
        {
            int start = V.Count;
            for (int y = 0; y <= hs; y++)
                for (int x = 0; x <= ws; x++)
                {
                    float u = (float)x / ws, v = (float)y / hs, th = th0 + v * thLen, ph = u * 2 * Mathf.PI;
                    var n = new Vector3(-Mathf.Cos(ph) * Mathf.Sin(th), Mathf.Cos(th), Mathf.Sin(ph) * Mathf.Sin(th));
                    Vert(n * r, n, new Vector2(u, 1 - v));
                }
            for (int y = 0; y < hs; y++)
                for (int x = 0; x < ws; x++)
                {
                    int a = start + y * (ws + 1) + x + 1, b = start + y * (ws + 1) + x, c = start + (y + 1) * (ws + 1) + x, d = start + (y + 1) * (ws + 1) + x + 1;
                    if (y != 0 || th0 > 0) Tri(a, b, d);
                    if (y != hs - 1 || th0 + thLen < Mathf.PI) Tri(b, c, d);
                }
            return this;
        }
        // a flat rectangle on the ground (three.js PlaneGeometry rotated -90° about x): w along x, d along z, facing up
        public MB Ground(float w, float d) { float x = w / 2, z = d / 2; Quad(new Vector3(-x, 0, z), new Vector3(x, 0, z), new Vector3(x, 0, -z), new Vector3(-x, 0, -z), Vector3.up); return this; }
        // PlaneGeometry(w, h) as three.js has it: in the xy plane, facing +z
        public MB Plane(float w, float h) { float x = w / 2, y = h / 2; Quad(new Vector3(-x, -y, 0), new Vector3(x, -y, 0), new Vector3(x, y, 0), new Vector3(-x, y, 0), Vector3.forward); return this; }

        // every triangle its own vertices and face normal (three.js's flatShading)
        public MB Flat()
        {
            var v = new List<Vector3>(V); var c = new List<Color>(C); var uv = new List<Vector2>(UV); var t = new List<int>(T);
            V.Clear(); N.Clear(); C.Clear(); UV.Clear(); T.Clear();
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], d = v[t[i + 2]]; var n = Vector3.Cross(b - a, d - a).normalized;
                for (int q = 0; q < 3; q++) { V.Add(v[t[i + q]]); N.Add(n); C.Add(c[t[i + q]]); UV.Add(uv[t[i + q]]); T.Add(V.Count - 1); }
            }
            return this;
        }
        public MB Append(MB o)
        {
            int b = V.Count; V.AddRange(o.V); N.AddRange(o.N); C.AddRange(o.C); UV.AddRange(o.UV);
            foreach (var t in o.T) T.Add(b + t); return this;
        }
        public Mesh Mesh(string name = "mesh")
        {
            var m = new Mesh { name = name };
            if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(V); m.SetNormals(N); m.SetColors(C); m.SetUVs(0, UV); m.SetTriangles(T, 0);
            m.RecalculateBounds();
            return m;
        }
        public static GameObject Obj(Mesh mesh, Material mat, Transform parent, string name = null, bool shadows = true)
        {
            var go = new GameObject(name ?? mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = true;
            return go;
        }
        public GameObject Obj(Material mat, Transform parent, string name = "mesh", bool shadows = true) => Obj(Mesh(name), mat, parent, name, shadows);
    }
}
