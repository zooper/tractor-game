using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // Granbacka's lorry: a tipper you load with the loader, with a spreader behind (B) that lays gravel back up to the
    // road's built surface plus the chosen layer (J / L), so ruts and potholes fill as it drives. I / K tip the body.
    // Ported from buildLorry / updateLorry / lorryCatch.
    public partial class Game
    {
        public class Lorry
        {
            public Transform g, bed, gate, roller, fill; public List<Transform> frontPiv = new List<Transform>(), frontW = new List<Transform>(), rear = new List<Transform>();
            public float x = 34, z = -36, y, yaw = PI / 2, pitch, roll, v, steer, spin, tip, layer = 0.03f, load; public bool spread, emptyTold;
            public float[] mix = new float[MATS.Length]; public Material fillMat, lampMat;
        }
        public Lorry lorry;
        const float LORRY_CAP = 8, LORRY_W = 2.4f;
        static readonly Vector3 LBED_HINGE = new Vector3(0, 1.45f, -3.75f); const float LBED_LEN = 4.7f, LBED_HW = 1.15f, LBED_FLOOR = 0.14f;

        void BuildLorry()
        {
            var Lo = lorry = new Lorry(); Lo.g = U.Node("lorry", world);
            var model = Models.Instance("lorry");
            Material cabM = Mats.Std(0x2f5b8f, 0.45f), frame = Mats.Std(0x262523, 0.7f, 0.3f), bedM = Mats.Std(0x8f8b82, 0.6f, 0.35f), glass = Mats.Std(0x1c2630, 0.1f, 0.2f, opacity: 0.6f), tyre = Mats.Std(0x1d1d1f, 0.9f), rim = Mats.Std(0xc9ccd0, 0.4f, 0.6f);
            if (!model)
            {
                foreach (var x in new[] { -0.48f, 0.48f }) Kit.Box(0.2f, 0.3f, 7.4f, frame, x, 0.9f, -0.5f, Lo.g);
                Kit.Box(2.4f, 1.8f, 1.9f, cabM, 0, 2.0f, 2.45f, Lo.g); Kit.Box(2.1f, 0.8f, 0.03f, glass, 0, 2.45f, 3.41f, Lo.g);
                foreach (var sx in new[] { -1.21f, 1.21f }) Kit.Box(0.03f, 0.7f, 1.2f, glass, sx, 2.4f, 2.5f, Lo.g);
                Kit.Box(2.44f, 0.34f, 0.3f, frame, 0, 0.86f, 3.5f, Lo.g);
            }
            Lo.bed = U.Node("bed", Lo.g, LBED_HINGE.x, LBED_HINGE.y, LBED_HINGE.z);
            if (!model)
            {
                Kit.Box(2.4f, 0.12f, LBED_LEN, bedM, 0, LBED_FLOOR - 0.06f, LBED_LEN / 2, Lo.bed);
                foreach (var sx in new[] { -1.2f, 1.2f }) Kit.Box(0.1f, 0.9f, LBED_LEN, bedM, sx, LBED_FLOOR + 0.45f, LBED_LEN / 2, Lo.bed);
                Kit.Box(2.4f, 1.2f, 0.1f, bedM, 0, LBED_FLOOR + 0.6f, LBED_LEN, Lo.bed);
            }
            Lo.gate = U.Node("gate", Lo.bed, 0, LBED_FLOOR + 0.9f, 0); if (!model) Kit.Box(2.4f, 0.9f, 0.08f, bedM, 0, -0.45f, 0, Lo.gate);
            Lo.fillMat = Mats.New(new Color(0.6f, 0.55f, 0.47f), 0.95f);
            var fb = new MB(); fb.At(0, 0.5f, 0).Box(2.2f, 1, LBED_LEN - 0.3f); Lo.fill = Kit.Mesh(fb.Mesh("lorryload"), Lo.fillMat, Lo.bed, 0, LBED_FLOOR, LBED_LEN / 2); Lo.fill.gameObject.SetActive(false);
            // the spreader behind: a hopper and a roller, with a lamp showing its state
            if (!model) Kit.Box(2.6f, 0.5f, 0.6f, frame, 0, 0.95f, -4.1f, Lo.g);
            Lo.roller = U.Node("roller", Lo.g, 0, 0.75f, -4.1f); if (!model) Kit.Cyl(0.15f, 2.4f, Mats.Std(0x3a3d40, 0.6f, 0.4f), Lo.roller, 'x', 12);
            var status=CabHardware("spreader_status",Lo.g);
            status.localPosition=new Vector3(1.2f,1.3f,-4.1f);
            foreach(var renderer in status.GetComponentsInChildren<MeshRenderer>())
                foreach(var mat in renderer.materials) if(mat.name.StartsWith("spreader_lens")) Lo.lampMat=mat;
            foreach (var x in new[] { -1.1f, 1.1f })
            {
                var p = U.Node("steer", Lo.g, x, 0.55f, 2.4f); Lo.frontPiv.Add(p); var w = U.Node("wheel", p); Lo.frontW.Add(w); if (!model) { Kit.Cyl(0.55f, 0.42f, tyre, w, 'x', 18); Kit.Cyl(0.32f, 0.44f, rim, w, 'x', 12); }
                foreach (var z in new[] { -1.6f, -2.9f }) { var r = U.Node("wheel", Lo.g, x, 0.55f, z); Lo.rear.Add(r); if (!model) { Kit.Cyl(0.55f, 0.42f, tyre, r, 'x', 18); Kit.Cyl(0.32f, 0.44f, rim, r, 'x', 12); } }
            }
            if (model)
            {
                var wheels = new List<Transform>(Lo.frontW); wheels.AddRange(Lo.rear);
                var report = Models.Attach(model, new Dictionary<string, Transform> {
                    { "body", Lo.g }, { "bed", Lo.bed }, { "gate", Lo.gate }, { "roller", Lo.roller }
                }, wheels);
                Debug.Log($"lorry.glb: {report.found.Count} parts; missing {string.Join(", ", report.missing)}");
                Destroy(model.gameObject);
            }
            Lo.y = heightAt(Lo.x, Lo.z);
        }
        Vector2[] lorryPts(float x, float z, float yaw) { float s = Mathf.Sin(yaw), c = Mathf.Cos(yaw); return new[] { new Vector2(x + s * 3.3f, z + c * 3.3f), new Vector2(x, z), new Vector2(x - s * 3.0f, z - c * 3.0f) }; }
        Vector2 lorryLocal(float x, float z) { var Lo = lorry; float dx = x - Lo.x, dz = z - Lo.z, c = Mathf.Cos(Lo.yaw), s = Mathf.Sin(Lo.yaw); return new Vector2(dx * c - dz * s, dx * s + dz * c); }
        float lorryFill() => lorry.load / LORRY_CAP;

        float updateLorry(Inp inp, float dt, bool act)
        {
            var Lo = lorry; if (Lo == null) return 0;
            float thr = act ? inp.fwd - inp.back : 0, heavy = lorryFill();
            if (thr != 0) Lo.v += thr * (Lo.v * thr >= 0 ? 2.8f - heavy : 7.5f) * dt; else Lo.v *= Mathf.Max(0, 1 - dt * 1.4f);
            Lo.v = capSpeed(Lo.v, -3, gearTop("lorry") * (1 - 0.2f * heavy), dt);
            if (Mathf.Abs(Lo.v) < 0.03f && thr == 0) Lo.v = 0;
            Lo.steer += ((act ? inp.left - inp.right : 0) * 0.55f - Lo.steer) * Mathf.Min(1, dt * 3);
            if (Lo.v != 0)
            {
                float ny = Lo.yaw + Lo.v * Mathf.Tan(Lo.steer) / 5.0f * dt, nx = Lo.x + Mathf.Sin(ny) * Lo.v * dt, nz = Lo.z + Mathf.Cos(ny) * Lo.v * dt;
                bool hitAt(float x, float z, float y) { foreach (var p in lorryPts(x, z, y)) if (obstacleHit(p.x, p.y, 1.25f * jamR("lorry"), "lorry")) return true; return false; }
                bool hit = hitAt(nx, nz, ny) && !hitAt(Lo.x, Lo.z, Lo.yaw); if (act) jamTick("lorry", hit, thr != 0, dt);
                if (hit) { Sfx.Thump(0.08f); Lo.v *= -0.2f; } else { Lo.x = nx; Lo.z = nz; Lo.yaw = ny; Lo.spin += Lo.v * dt / 0.55f; }
            }
            float c = Mathf.Cos(Lo.yaw), s = Mathf.Sin(Lo.yaw); var hc = new float[4]; int q0 = 0;
            foreach (var (lx, lz) in new[] { (-1.1f, 3.6f), (1.1f, 3.6f), (-1.1f, -2.1f), (1.1f, -2.1f) }) hc[q0++] = heightAt(Lo.x + c * lx + s * lz, Lo.z - s * lx + c * lz);
            float k = Mathf.Min(1, dt * 8);
            Lo.y = lerp(Lo.y, (hc[0] + hc[1] + hc[2] + hc[3]) / 4, k); Lo.pitch = lerp(Lo.pitch, Mathf.Atan2((hc[0] + hc[1]) / 2 - (hc[2] + hc[3]) / 2, 5.7f), k); Lo.roll = lerp(Lo.roll, Mathf.Atan2((hc[1] + hc[3]) / 2 - (hc[0] + hc[2]) / 2, 2.2f), k);
            if (act) { Lo.tip = clamp(Lo.tip + (inp.up - inp.down) * 0.32f * dt, 0, 0.9f); Lo.layer = clamp(Lo.layer + (inp.dump - inp.curl) * 0.04f * dt, 0, 0.1f); }
            bool feeding = Lo.spread && Lo.load > 0.01f && Lo.v > 0.4f;
            float shown = Mathf.Max(Lo.tip, feeding ? 0.22f : 0);
            bodyA = lerp(bodyA, shown, Mathf.Min(1, dt * 4)); Lo.bed.localRotation = U.Rx(-bodyA);
            gateA = lerp(gateA, clamp((bodyA - 0.12f) * 3, 0, 1.25f) + (feeding ? 0.25f : 0), Mathf.Min(1, dt * 5)); Lo.gate.localRotation = U.Rx(gateA);
            if (Lo.load > 0 && bodyA > 0.25f && !feeding)
            {
                float vol = Mathf.Min(Lo.load, clamp((bodyA - 0.25f) / 0.45f, 0.05f, 1) * 2.2f * dt); var pk = drawMix(Lo.mix, Lo.load, vol);
                Lo.load -= vol; int n = Mathf.Max(1, Mathf.RoundToInt(vol / 0.004f));
                for (int q = 0; q < n && parts.Count < MAXP; q++)
                {
                    var w = Lo.bed.TransformPoint(new Vector3((rnd() - 0.5f) * 2.1f, LBED_FLOOR + 0.25f, -0.15f - rnd() * 0.3f));
                    parts.Add(new Clump { p = w, v = new Vector3(-s * (0.6f + rnd() * 0.8f) + s * Lo.v, -0.3f, -c * (0.6f + rnd() * 0.8f) + c * Lo.v), vol = vol / n, r = rnd() * 6, m = pk() });
                }
            }
            if (feeding)
            {
                // the strike-off edge rides the chosen height above the road as built: the dips fill first
                float budget = Mathf.Min(Lo.load, Lo.v * LORRY_W * 0.15f * dt), used = 0; int m0 = mainMat(Lo.mix); if (m0 == 0) m0 = GRAVEL;
                float step = CS * 0.7f; int n = Mathf.Max(2, Mathf.RoundToInt(LORRY_W / step));
                foreach (var back in new[] { 4.3f, 4.3f + step }) for (int q = 0; q < n && budget > 1e-5f; q++)
                    {
                        float lx = -LORRY_W / 2 + LORRY_W * (q + 0.5f) / n, px = Lo.x - s * back + c * lx, pz = Lo.z - c * back - s * lx;
                        int i = Mathf.RoundToInt((px + HALF) / CS), j = Mathf.RoundToInt((pz + HALF) / CS); if (i < 3 || j < 3 || i > N - 3 || j > N - 3) continue;
                        int kk = j * ROW + i; float need = orig[kk] + Lo.layer - h[kk];
                        if (need < 0.003f) continue;
                        float add = Mathf.Min(need, budget / A); mixInto(kk, add, m0); h[kk] += add; disturb(kk); budget -= add * A; used += add * A;
                    }
                if (used > 0) { drawMix(Lo.mix, Lo.load, used); Lo.load = Mathf.Max(0, Lo.load - used); }
                Lo.roller.localRotation *= U.Rx(14 * dt);
            }
            if (Lo.spread && Lo.load <= 0.01f && !Lo.emptyTold) { Lo.emptyTold = true; Toast("Flaket är tomt", 1.6f); }
            if (Lo.load > 0.01f) Lo.emptyTold = false;
            Lo.lampMat.SetColor("_Emission", (!Lo.spread ? Color.black : feeding ? Hex(0x5bd16c) : Hex(0xffb347)) * 2);
            Lo.g.SetPositionAndRotation(new Vector3(Lo.x, Lo.y, Lo.z), U.YXZ(-Lo.pitch, Lo.yaw, Lo.roll));
            for (int i = 0; i < Lo.frontPiv.Count; i++) { Lo.frontPiv[i].localRotation = U.Ry(Lo.steer); Lo.frontW[i].localRotation = U.Rx(Lo.spin); }
            foreach (var w in Lo.rear) w.localRotation = U.Rx(Lo.spin);
            Lo.fill.gameObject.SetActive(Lo.load > 0.02f);
            if (Lo.load > 0.02f) { float f = lorryFill(); Lo.fill.localScale = new Vector3(1, 0.05f + f * 0.9f, 1); Lo.fillMat.SetColor("_BaseColor", mixColor(Lo.mix)); }
            return Mathf.Abs(thr);
        }
        float bodyA, gateA;
        int mainMat(float[] mix) { int b = 0; for (int i = 1; i < mix.Length; i++) if (mix[i] > (b == 0 ? 0 : mix[b])) b = i; return b; }
        // a falling clump that lands in the body while it is down is loaded
        bool lorryCatch(Clump P)
        {
            var Lo = lorry; if (Lo == null || Lo.tip > 0.08f || bodyA > 0.08f) return false;
            var l = lorryLocal(P.p.x, P.p.z); float z0 = LBED_HINGE.z, z1 = z0 + LBED_LEN;
            if (Mathf.Abs(l.x) > LBED_HW + 0.1f || l.y < z0 || l.y > z1) return false;
            float top = Lo.y + LBED_HINGE.y + LBED_FLOOR + lorryFill() * 0.9f;
            if (P.p.y > top + 0.05f || P.p.y < top - 0.6f || Lo.load >= LORRY_CAP) return false;
            Lo.load += P.vol; Lo.mix[P.m] += P.vol; moved += P.vol; Sfx.truck += P.vol;
            return true;
        }
    }
}
