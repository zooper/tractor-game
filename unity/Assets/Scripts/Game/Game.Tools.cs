using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // Tools on the loader's quick coupler (the bucket, a big light-material bucket, pallet forks), set down and
    // picked up at the rack with B; and the loose items the forks carry: boulders and big bags.
    public partial class Game
    {
        public class Item { public string kind, state = "ground"; public Transform t; public float x, z, r, half, w; public bool @base; }
        public readonly List<Item> pitItems = new List<Item>();
        Mesh boulderMesh;

        public Item addBoulder(float x, float z, float sc)
        {
            if (!boulderMesh)
            {
                var mb = new MB(); mb.Sphere(1, 8, 5);
                for (int v = 0; v < mb.V.Count; v++) { float f = 0.82f + 0.3f * Mathf.Abs(Mathf.Sin(v * 7.13f)); var p = mb.V[v]; mb.V[v] = new Vector3(p.x * f, p.y * f * 0.8f, p.z * f); }
                boulderMesh = mb.Mesh("boulder"); boulderMesh.RecalculateNormals();
            }
            var t = Kit.Mesh(boulderMesh, Mats.Std(rnd() < 0.5f ? 0x8d8b85 : 0x6f6c66, 0.9f), world);
            t.localScale = new Vector3(sc * (0.9f + rnd() * 0.3f), sc, sc * (0.9f + rnd() * 0.3f)); t.localRotation = U.Yaw(rnd() * 6.3f);
            float half = sc * 0.78f; t.position = new Vector3(x, heightAt(x, z) + half * 0.85f, z);
            var it = new Item { kind = "boulder", t = t, x = x, z = z, r = sc * 0.95f, half = half, w = Mathf.Round(3.4f * sc * sc * sc * 10) / 10 };
            pitItems.Add(it); return it;
        }
        public Item addBag(float x, float z)
        {
            var g = U.Node("bag", world, x, heightAt(x, z), z); g.rotation = U.Yaw((rnd() - 0.5f) * 0.3f);
            Material white = Mats.Std(0xeeece6, 0.95f), strap = Mats.Std(0x2f5a8a, 0.8f), sand = Mats.Std(0xd2b07a, 1);
            Kit.Box(1.0f, 0.92f, 1.0f, white, 0, 0.46f, 0, g); Kit.Box(0.96f, 0.08f, 0.96f, sand, 0, 0.93f, 0, g);
            foreach (var (sx, sz) in new[] { (-0.42f, -0.42f), (0.42f, -0.42f), (-0.42f, 0.42f), (0.42f, 0.42f) }) { var l = Kit.Box(0.06f, 0.32f, 0.06f, strap, sx, 1.05f, sz, g); l.localRotation = U.Rz(sx * 0.4f); }
            Kit.Box(0.5f, 0.3f, 0.02f, Mats.Std(0xd9a520), 0, 0.55f, 0.51f, g);
            var it = new Item { kind = "bag", t = g, x = x, z = z, r = 0.75f, half = 0.48f, @base = true, w = 1.6f };
            pitItems.Add(it); return it;
        }
        bool itemHit(float px, float pz, float r) { foreach (var i in pitItems) if (i.state == "ground" && (i.x - px) * (i.x - px) + (i.z - pz) * (i.z - pz) < (i.r + r) * (i.r + r)) return true; return false; }

        // ---- tools ----
        public class Tool { public Transform g, fill; public Material fillMat; public float cap; public string name, tool; public Vector3? parked; }
        public ref Dictionary<string,Tool> tools=>ref loader.rig.tools;
        public ref string toolKey=>ref loader.rig.toolKey;
        public ref Item held=>ref loader.rig.held;
        const float LIFT_MAX = 4.6f;

        void SetupPitTools(float rackOffset=0)
        {
            var L = loader;
            tools = new Dictionary<string, Tool>();
            tools["bucket"] = new Tool { g = L.bucket, fill = L.fill, fillMat = L.fillMat, cap = BUCKET_CAP, name = "Skopa", tool = "bucket" };
            // the big bucket: a copy of the bucket, larger, with its own load
            var big = Instantiate(L.bucket.gameObject, world).transform; big.name = "big bucket"; big.localScale = new Vector3(1.22f, 1.12f, 1.28f);
            if(L.volvoLegacyLinkage!=null||L.falken!=null)
            {
                foreach(string n in new[]{"approved_gp_form","approved_gp_mount"})
                    if(big.Find(n) is Transform approved&&approved)Destroy(approved.gameObject);
                var legacy=big.Find("legacy_volvo_bucket");if(legacy)legacy.gameObject.SetActive(true);
                if(L.falken!=null)
                {
                    var spare=FindDeep(L.arm,"legacy_volvo_bucket");
                    if(spare){var copy=Instantiate(spare.gameObject,big);copy.SetActive(true);}
                }
            }
            var bf = big.Find("load"); var bm = Mats.New(new Color(0.6f, 0.5f, 0.4f), 0.95f); bf.GetComponent<MeshRenderer>().sharedMaterial = bm; bf.gameObject.SetActive(false);
            tools["big"] = new Tool { g = big, fill = bf, fillMat = bm, cap = 2.8f, name = "Lättmaterialskopa", tool = "bucket" };
            tools["forks"] = new Tool { g = BuildForks(), cap = 0.001f, name = "Pallgafflar", tool = "forks" };
            tools["none"] = new Tool { g = BuildCoupler(), cap = 0.001f, name = "Inget redskap", tool = "none" };
            foreach (var k in new[] { "forks", "none" }) { var d = U.Node("load", tools[k].g); tools[k].fill = d; tools[k].fillMat = bm; d.gameObject.SetActive(false); }
            tools["none"].g.gameObject.SetActive(false);
            parkTool("big", RACK.x - 4, RACK.y + 1+rackOffset, PI); parkTool("forks", RACK.x + 4, RACK.y + 1+rackOffset, PI); // coupler side toward the yard
        }
        Transform BuildForks()
        {
            var g = U.Node("forks", world); Material st = Mats.Std(0x2b2d30, 0.5f, 0.5f), yel = Mats.Std(0xd8b55c, 0.45f);
            Kit.Box(2.1f, 0.12f, 0.14f, yel, 0, 0.42f, 0.12f, g); Kit.Box(2.1f, 0.12f, 0.14f, yel, 0, -0.32f, 0.12f, g);
            foreach (var sx in new[] { -0.95f, 0.95f }) Kit.Box(0.12f, 0.86f, 0.14f, yel, sx, 0.05f, 0.12f, g);
            Kit.Box(0.5f, 0.7f, 0.1f, st, 0, 0.05f, 0.02f, g);
            foreach (var sx in new[] { -0.5f, 0.5f }) { Kit.Box(0.13f, 0.95f, 0.09f, st, sx, 0, 0.24f, g); Kit.Box(0.13f, 0.08f, 1.35f, st, sx, -0.42f, 0.9f, g); }
            return g;
        }
        Transform BuildCoupler() { var g = U.Node("coupler", world); Kit.Box(0.6f, 0.7f, 0.12f, Mats.Std(0x2b2d30, 0.5f, 0.5f), 0, 0.05f, 0.05f, g); return g; }

        // set a tool down level on the ground where it is, its coupler side toward where the loader was
        void parkTool(string key, float x, float z, float yaw)
        {
            var g = tools[key].g; g.SetParent(world, false);
            g.position = new Vector3(x, 0, z); g.rotation = U.Yaw(yaw);
            var rs = g.GetComponentsInChildren<Renderer>(); float minY = 0;
            if (rs.Length > 0) { var bb = rs[0].bounds; foreach (var r in rs) if (r.gameObject.activeInHierarchy) bb.Encapsulate(r.bounds); minY = bb.min.y; }
            g.position = new Vector3(x, heightAt(x, z) - minY + 0.02f, z);
            tools[key].parked = new Vector3(x, z, yaw);
        }
        void couple(string key)
        {
            var L = loader; var Tl = tools[key];
            if (tools[toolKey].g.parent == L.arm && tools[toolKey].parked == null && toolKey != key) { tools[toolKey].g.SetParent(world, true); tools[toolKey].g.gameObject.SetActive(toolKey != "none"); }
            Tl.g.gameObject.SetActive(true);
            Tl.g.SetParent(L.arm, false); Tl.g.localPosition = new Vector3(0, 0, ARM_L); Tl.g.localRotation = Quaternion.identity; Tl.parked = null;
            L.bucket = Tl.g; L.fill = Tl.fill; L.fillMat = Tl.fillMat; L.cap = Tl.cap; L.tool = Tl.tool; toolKey = key;
            setArm(); L.prevEdge = L.bucket.TransformPoint(new Vector3(0, -0.57f, 1.2f));
        }
        void toolAction()
        {
            var L = loader;
            if (toolKey != "none")
            {
                if (L.load > 0.05f || held != null) { Toast("Töm redskapet innan du kopplar loss det", 1.8f); return; }
                if (L.a > 0.25f) { Toast("Sänk armen för att ställa ner redskapet", 1.6f); return; }
                string key = toolKey; var p = tools[key].g.position;
                couple("none");
                parkTool(key, p.x, p.z, L.tF);
                Toast($"{tools[key].name} nedställd", 1.6f);
                return;
            }
            var cp = L.arm.TransformPoint(new Vector3(0, 0, ARM_L));
            string best = null; float bd = 1e9f;
            foreach (var k in new[] { "bucket", "big", "forks" }) { var P = tools[k].parked; if (P == null) continue; float d = hypot(P.Value.x - cp.x, P.Value.y - cp.z); if (d < bd) { bd = d; best = k; } }
            if (best == null) return;
            if (bd > 1.6f) { Toast($"Kör fram fästet till ett redskap: {tools[best].name.ToLower()} står {bd:0} m bort", 2); return; }
            float dy = wrap(L.tF - tools[best].parked.Value.z);
            if (Mathf.Abs(dy) > 0.45f) { Toast("Ställ lastaren rakt bakom redskapet", 1.6f); return; }
            couple(best); Toast($"{tools[best].name} på", 1.4f);
        }
        // past about 2.5 t the boom rises more slowly and the loader drives more slowly
        float loaderTonnes() => tonnesOf(loader.mix) + (held != null ? held.w : 0);
        float heavyOf() => clamp((loaderTonnes() - 2.5f) / (LIFT_MAX + 2 - 2.5f), 0, 1);
        float liftFactor() => 1 - 0.75f * heavyOf();
        float driveFactor() => 1 - 0.5f * heavyOf();

        // pallet forks: slide under a boulder or bag and lift to pick it up; lower it onto a truck bed or the ground
        static readonly Vector3[] FORK_TIPS = { new Vector3(-0.5f, -0.46f, 0.25f), new Vector3(0.5f, -0.46f, 0.25f), new Vector3(-0.5f, -0.46f, 1.55f), new Vector3(0.5f, -0.46f, 1.55f) };
        void forkWork(float dt, float prevA)
        {
            var L = loader; var g = L.bucket;
            float under() { float u = 0; foreach (var p in FORK_TIPS) { var w = g.TransformPoint(p); u = Mathf.Max(u, sampleAt(hMin, w.x, w.z) - w.y); } return u; }
            for (int it = 0; under() > 0.02f && it < 60 && L.a < 0.95f; it++) { L.a = Mathf.Min(0.95f, L.a + 0.01f); setArm(); }
            var fp = g.TransformPoint(new Vector3(0, -0.38f, 0.9f));
            if (held != null)
            {
                var it = held; float bottom = fp.y;
                if (L.a < prevA - 1e-5f)
                {
                    Veh host = null; float support = heightAt(fp.x, fp.z);
                    foreach (var V in fleet) if (V.state == "parked") { var l = vLocal(V, fp.x, fp.z); var bd = V.body.bed; if (Mathf.Abs(l.x) < bd.hw + 0.3f && l.y > bd.z0 - 0.3f && l.y < bd.z1 + 0.3f) { host = V; support = bd.floor + V.items.Count * 0.15f; } }
                    if (bottom <= support + 0.06f)
                    {
                        if (host != null)
                        {
                            it.t.SetParent(host.body.g, true); it.state = "loaded"; host.items.Add(it); host.lastHit = time;
                            var O = host.order;
                            if (O.item == null || O.item != it.kind) Toast($"{O.cust} har inte beställt {(it.kind == "bag" ? "någon storsäck" : "något stenblock")}", 2.4f);
                        }
                        else { it.t.SetParent(world, true); it.state = "ground"; it.x = fp.x; it.z = fp.z; var p = it.t.position; p.y = support + (it.@base ? 0 : it.half * 0.85f); it.t.position = p; }
                        held = null; Sfx.Thump(0.1f);
                    }
                }
                return;
            }
            if (L.a > prevA + 1e-5f)
            {
                Item best = null; float bd = 1e9f;
                foreach (var it in pitItems)
                {
                    if (it.state != "ground") continue;
                    float d = hypot(it.x - fp.x, it.z - fp.z), b0 = it.t.position.y - (it.@base ? 0 : it.half);
                    if (d < it.r + 0.35f && fp.y < b0 + it.half * 0.9f && d < bd) { bd = d; best = it; }
                }
                if (best != null) { best.t.SetParent(g, true); best.state = "held"; held = best; Sfx.Thump(0.08f); }
            }
        }
    }
}
