using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // Customer vehicles: Blender tippers in three sizes and a car with a utility trailer.
    // Built when first needed, then reused. Each has a bed
    // (where clumps land: half-width, z range, floor height, floor area) and a collision box.
    public partial class Game
    {
        public struct Bed { public float hw, z0, z1, floor, area; }
        public struct ColBox { public float cz, hl, hw; }
        public class Body
        {
            public Transform g, fill, heap; public List<Transform> wheels = new List<Transform>();
            public List<Material> cabMats = new List<Material>(); public Material loadMat;
            public Bed bed; public ColBox col; public float speed; public string kind; public bool used;
            public void SetCabColor(int hex) { foreach (var m in cabMats) m.SetColor("_BaseColor", Hex(hex).linear); }
            public void Pose(float x, float y, float z, float yaw, float roll, float load, Color loadCol)
            {
                g.SetPositionAndRotation(new Vector3(x, y, z), U.Yaw(yaw));
                foreach (var w in wheels) w.localRotation *= U.Rx(roll / 0.62f);
                float hg = load / bed.area * 0.85f; bool on = load > 0.01f;
                fill.gameObject.SetActive(on); heap.gameObject.SetActive(on);
                if (on)
                {
                    loadMat.SetColor("_BaseColor", loadCol);
                    var s = fill.localScale; s.y = Mathf.Max(0.001f, Mathf.Min(hg, 0.9f)); fill.localScale = s;
                    var hp = heap.localPosition; hp.y = bed.floor + Mathf.Min(hg, 0.9f); heap.localPosition = hp;
                    heap.localScale = new Vector3(bed.hw * 0.9f, 0.35f * Mathf.Max(0, hg - 0.3f) + 0.03f, (bed.z1 - bed.z0) * 0.47f);
                }
            }
        }
        readonly Dictionary<string, List<Body>> pool = new Dictionary<string, List<Body>> { { "tipper", new List<Body>() }, { "small", new List<Body>() }, { "big", new List<Body>() }, { "car", new List<Body>() } };
        static readonly Dictionary<string, float> SPEEDS = new Dictionary<string, float> { { "tipper", 9 }, { "small", 10 }, { "big", 8 }, { "car", 12 } };

        Body buildBody(string k)
        {
            var b = k == "car" ? buildCarTrailer() : k == "small" ? buildTipper(3.0f, new[] { 2.3f, -1.05f }, "tipper_small") : k == "big" ? buildTipper(5.4f, new[] { 2.3f, -1.2f, -2.5f, -3.8f }, "tipper_big") : buildTipper(3.9f, new[] { 2.3f, -0.9f, -2.2f }, "dumptruck");
            b.speed = SPEEDS[k]; b.kind = k; b.g.gameObject.SetActive(false); pool[k].Add(b);
            return b;
        }
        internal Body TestCustomerBody(string key) => getBody(key);
        Bed bodyBed(string k) => (pool[k].Count > 0 ? pool[k][0] : buildBody(k)).bed;
        Body getBody(string k)
        {
            var b = pool[k].Find(o => !o.used) ?? buildBody(k);
            b.used = true; b.g.gameObject.SetActive(true); b.fill.gameObject.SetActive(false); b.heap.gameObject.SetActive(false);
            return b;
        }
        void freeBody(Veh V)
        {
            var b = V.body; b.used = false; b.g.gameObject.SetActive(false);
            foreach (var it in V.items) { Destroy(it.t.gameObject); pitItems.Remove(it); }
            V.items.Clear();
        }

        // the load: a box filling the bed and a low dome on top, in the load's colour
        void AddLoadMeshes(Body b, float w, float len, float bc)
        {
            b.loadMat = Mats.New(new Color(0.6f, 0.5f, 0.4f), 0.95f);
            var fb = new MB(); fb.At(0, 0.5f, 0).Box(w, 1, len);
            b.fill = Kit.Mesh(fb.Mesh("bedfill"), b.loadMat, b.g, 0, b.bed.floor, bc);
            var hb = new MB(); hb.Sphere(1, 16, 8, 0, Mathf.PI / 2);
            b.heap = Kit.Mesh(hb.Mesh("bedheap"), b.loadMat, b.g, 0, b.bed.floor, bc);
            b.fill.gameObject.SetActive(false); b.heap.gameObject.SetActive(false);
        }

        Body buildTipper(float L, float[] axles, string modelKey)
        {
            var b = new Body(); b.g = U.Node("tipper", world);
            float rear = 1.25f - L, bc = 1.25f - L / 2;
            b.bed = new Bed { hw = 1.25f, z0 = rear, z1 = 1.25f, floor = 1.51f, area = 2.3f * (L - 0.2f) };
            b.col = new ColBox { cz = (2.75f + rear) / 2, hl = (4.45f - rear) / 2, hw = 1.25f };
            foreach (var z in axles) foreach (var x in new[] { -1.1f, 1.1f }) b.wheels.Add(U.Node("wheel", b.g, x, 0.62f, z));
            var model = Models.Instance(modelKey);
            if (model)
            {
                var body = U.Node("body", b.g);
                var report = Models.Attach(model, new Dictionary<string, Transform> { { "body", body } }, b.wheels);
                if (report.missing.Count != 0) Debug.LogWarning($"{modelKey} rig: missing {string.Join(", ", report.missing)}");
                Destroy(model.gameObject);
                // the cab's paint follows the customer's colour
                foreach (var r in b.g.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.materials) if (m.name.ToLower().Contains("cab") || m.name.ToLower().Contains("paint") || m.name.ToLower().Contains("red")) b.cabMats.Add(m);
            }
            else
            {
                var red = Mats.New(Hex(0xa9472f), 0.5f); b.cabMats.Add(red);
                Material bedM = Mats.Std(0x8f8b82, 0.6f, 0.35f), frame = Mats.Std(0x262523, 0.7f, 0.3f), glass = Mats.Std(0x1c2630, 0.1f, 0.2f, opacity: 0.7f), dark = Mats.Std(0x1a1a1a, 0.5f), tyre = Mats.Std(0x1d1d1f, 0.9f), rim = Mats.Std(0xc9ccd0, 0.4f, 0.6f);
                foreach (var x in new[] { -0.48f, 0.48f }) Kit.Box(0.2f, 0.3f, 3.95f - rear, frame, x, 0.92f, (2.45f + rear) / 2, b.g);
                Kit.Box(2.44f, 0.34f, 0.3f, frame, 0, 0.86f, 3.48f, b.g);
                Kit.Box(2.06f, 0.92f, 1.1f, red, 0, 1.5f, 2.95f, b.g);
                Kit.Box(1.3f, 0.62f, 0.02f, dark, 0, 1.45f, 3.51f, b.g);
                Kit.Box(2.32f, 1.5f, 1.55f, red, 0, 2.05f, 1.82f, b.g);
                Kit.Box(2.0f, 0.72f, 0.02f, glass, 0, 2.38f, 2.6f, b.g);
                foreach (var sx in new[] { -1.165f, 1.165f }) Kit.Box(0.02f, 0.62f, 1.0f, glass, sx, 2.36f, 1.92f, b.g);
                Kit.Box(2.5f, 0.14f, L + 0.05f, bedM, 0, 1.45f, bc, b.g);
                foreach (var x in new[] { -1.22f, 1.22f }) { Kit.Box(0.1f, 0.98f, L + 0.05f, bedM, x, 1.95f, bc, b.g); Kit.Box(0.16f, 0.1f, L + 0.1f, bedM, x, 2.46f, bc, b.g); }
                Kit.Box(2.5f, 1.3f, 0.12f, bedM, 0, 2.1f, 1.25f, b.g);
                Kit.Box(2.5f, 0.08f, 0.85f, bedM, 0, 2.78f, 1.62f, b.g);
                Kit.Box(2.5f, 0.9f, 0.12f, bedM, 0, 1.9f, rear - 0.01f, b.g);
                foreach (var sx in new[] { -0.9f, 0.9f }) Kit.Box(0.22f, 0.12f, 0.05f, Mats.Std(0x9c1c14, 0.3f, 0, emissive: new Color(0.6f, 0.05f, 0.03f)), sx, 1.25f, rear - 0.09f, b.g);
                foreach (var w in b.wheels) { var t = Kit.Cyl(0.62f, 0.46f, tyre, w, 'x', 20); var r = Kit.Cyl(0.36f, 0.48f, rim, w, 'x', 12); }
            }
            AddLoadMeshes(b, 2.3f, L - 0.2f, bc);
            return b;
        }

        Body buildCarTrailer()
        {
            var b = new Body(); b.g = U.Node("car+trailer", world);
            float z0 = -3.55f, z1 = -1.45f, bc = (z0 + z1) / 2, L = z1 - z0, W = 1.3f, fl = 0.6f;
            b.bed = new Bed { hw = W / 2, z0 = z0, z1 = z1, floor = fl + 0.03f, area = (W - 0.06f) * (L - 0.06f) };
            b.col = new ColBox { cz = (3.95f + z0) / 2, hl = (3.95f - z0) / 2, hw = 1.0f };
            var car = Models.Instance(rnd() < 0.5f ? "car_sedan" : "car_suv");
            if (car)
            {
                car.SetParent(b.g, false); car.localPosition = new Vector3(0, 0, 1.7f);
                foreach (var r in car.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.materials) { var n = m.name.ToLower(); if (n.Contains("body") || n.Contains("paint")) b.cabMats.Add(m); }
            }
            Material galv = Mats.Std(0xaab0b4, 0.45f, 0.6f), dark = Mats.Std(0x1d1e20, 0.7f);
            var trailer = Models.Instance("utility_trailer");
            if (!trailer) Kit.Box(W + 0.06f, 0.06f, L, galv, 0, fl, bc, b.g);
            if (!trailer) foreach (var sx in new[] { -1, 1 }) Kit.Box(0.04f, 0.42f, L, galv, sx * (W / 2 + 0.02f), fl + 0.21f, bc, b.g);
            if (!trailer) foreach (var z in new[] { z0, z1 }) Kit.Box(W + 0.08f, 0.42f, 0.04f, galv, 0, fl + 0.21f, z, b.g);
            if (!trailer) Kit.Box(0.09f, 0.08f, 1.0f, galv, 0, 0.5f, z1 + 0.42f, b.g);
            foreach (var sx in new[] { -1, 1 })
            {
                if (!trailer) Kit.Box(0.3f, 0.05f, 0.75f, dark, sx * 0.8f, 0.62f, bc, b.g);
                var w = U.Node("wheel", b.g, sx * 0.8f, 0.28f, bc); b.wheels.Add(w);
                if (!trailer) Kit.Cyl(0.28f, 0.18f, Mats.Std(0x1d1d1f, 0.9f), w, 'x', 16);
            }
            if (trailer)
            {
                var report = Models.Attach(trailer, new Dictionary<string, Transform> { { "trailer", b.g } }, b.wheels);
                if (report.missing.Count != 0) Debug.LogWarning($"utility trailer rig: missing {string.Join(", ", report.missing)}");
                Destroy(trailer.gameObject);
            }
            AddLoadMeshes(b, W - 0.06f, L - 0.06f, bc);
            return b;
        }
    }
}
