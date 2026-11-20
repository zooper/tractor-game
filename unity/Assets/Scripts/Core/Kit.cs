using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Backlot
{
    // The web version's little builders for code-made things: box(w, h, d, mat, x, y, z, parent) and
    // cyl(r, len, mat, parent, axis, seg), each a mesh object placed in its parent. Meshes are shared by size.
    public static class Kit
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();
        static Mesh Cached(string key, System.Func<MB, MB> make) { if (!cache.TryGetValue(key, out var m)) cache[key] = m = make(new MB()).Mesh(key); return m; }

        public static Transform Box(float w, float h, float d, Material mat, float x, float y, float z, Transform parent, bool shadows = true)
        {
            var m = Cached($"box{w:F3}_{h:F3}_{d:F3}", b => b.Box(w, h, d));
            var go = MB.Obj(m, mat, parent, "box", shadows); go.transform.localPosition = new Vector3(x, y, z); return go.transform;
        }
        // a cylinder along y (axis 'y'), x or z
        public static Transform Cyl(float r, float len, Material mat, Transform parent, char axis = 'y', int seg = 16, float? r2 = null)
        {
            var m = Cached($"cyl{r:F3}_{(r2 ?? r):F3}_{len:F3}_{seg}", b => b.Cyl(r, r2 ?? r, len, seg));
            var go = MB.Obj(m, mat, parent, "cyl");
            if (axis == 'x') go.transform.localRotation = U.Rz(Mathf.PI / 2); else if (axis == 'z') go.transform.localRotation = U.Rx(Mathf.PI / 2);
            return go.transform;
        }
        public static Transform Mesh(Mesh m, Material mat, Transform parent, float x = 0, float y = 0, float z = 0, bool shadows = true)
        {
            var go = MB.Obj(m, mat, parent, m.name, shadows); go.transform.localPosition = new Vector3(x, y, z); return go.transform;
        }
        // a textured board: a box whose front face (+z) shows tex and whose other faces are mat
        public static Transform Board(float w, float h, float d, Material side, Texture tex, float x, float y, float z, Transform parent)
        {
            var t = Box(w, h, d, side, x, y, z, parent);
            var face = new MB(); face.Plane(w, h);
            var f = MB.Obj(face.Mesh("face"), Mats.Std(0xffffff, 0.7f, 0, tex: tex), t, "face", false);
            f.transform.localPosition = new Vector3(0, 0, d / 2 + 0.003f);
            return t;
        }
        public static void Shadows(Transform t, bool cast)
        {
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
    }
}
