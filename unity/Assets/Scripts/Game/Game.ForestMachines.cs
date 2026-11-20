using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // The forestry machines: the eight-wheeled harvester and the forwarder, both bending in the middle, each with a
    // crane (pillar, boom, telescopic stick) solved for where its head should be. B starts the assisted work: the
    // harvester reaches for the nearest tree, fells it, feeds it through and sorts the logs onto piles; the forwarder
    // grips the logs nearest its crane and lays them on its bunk, and at the landing puts them on the right pile.
    public partial class Game
    {
        public class Crane
        {
            public Transform col, boom, stick, tele, tip; public Ram ram;
            public float L1, L2, by, bz, bx, slew, reach = 4, hy = 0.5f, tSlew, tReach = 4, tHy = 0.5f, gYaw, tilt, tTilt; public float? tGYaw; public Vector3 teleK;
        }
        // a hydraulic ram between two points: a barrel and a rod
        public class Ram
        {
            Transform g, barrel, rod; float bl;
            public Ram(Material barrelMat, Material rodMat, float rB, float rR, float barrelLen, Transform parent)
            {
                bl = barrelLen; g = U.Node("ram", parent);
                barrel = U.Node("barrel", g); Kit.Cyl(rB, 1, barrelMat, barrel, 'y', 12).localPosition = new Vector3(0, 0.5f, 0);
                rod = U.Node("rod", g); Kit.Cyl(rR, 1, rodMat, rod, 'y', 10).localPosition = new Vector3(0, -0.5f, 0);
            }
            public void Set(Vector3 a, Vector3 b)
            {
                var d = b - a; float len = d.magnitude; if (len < 1e-4f) return;
                g.SetPositionAndRotation(a, Quaternion.FromToRotation(Vector3.up, d / len));
                barrel.localScale = new Vector3(1, Mathf.Min(bl, len), 1); rod.localPosition = new Vector3(0, len, 0); rod.localScale = new Vector3(1, Mathf.Max(0.05f, len - bl * 0.9f), 1);
            }
        }
        class FMD { public (float z, bool rear)[] wheels; public float wx, wr, ww, joint, L1, L2; public float[] cab, eye, crane, len, bunk; public Vector3 tele; public int paint, crane0; }
        static readonly Dictionary<string, FMD> FMDEF = new Dictionary<string, FMD> {
            { "harv", new FMD { wheels = new[] { (2.95f, false), (1.4f, false), (-2.2f, true), (-3.75f, true) }, wx = 1.2f, wr = 0.74f, ww = 0.6f, joint = -0.45f, cab = new[] { 0, 0.95f, 1.7f, 0.0f, 1.95f, 3.65f }, eye = new[] { 0.05f, 2.85f, 0.8f },
                crane = new[] { 0, 1.9f, 2.75f }, L1 = 4.6f, L2 = 6.4f, tele = new Vector3(2.2f, 0.95f, 0), len = new[] { 4.0f, 4.7f }, paint = 0x3b7a2a, crane0 = 0x2b2d30 } },
            { "fwd", new FMD { wheels = new[] { (3.2f, false), (1.9f, false), (-2.5f, true), (-3.8f, true) }, wx = 1.25f, wr = 0.7f, ww = 0.62f, joint = -0.35f, cab = new[] { 0, 0.95f, 2.45f, 0.85f, 1.7f, 3.25f }, eye = new[] { 0.05f, 2.55f, 1.75f },
                crane = new[] { 0, 2.45f, 0.25f }, L1 = 4.9f, L2 = 4.6f, tele = new Vector3(1.8f, 1, 2.45f), bunk = new[] { 0, 1.5f, -3.1f }, len = new[] { 4.6f, 5.4f }, paint = 0x3b7a2a, crane0 = 0x2b2d30 } },
        };
        static readonly Dictionary<string, float> HANG = new Dictionary<string, float> { { "harv", 2.15f }, { "fwd", 1.45f } };

        public class FTask { public string phase; public int tree; public float t, yaw, feed, gx, gz; public List<LogSpec> logs; public int k; public Vector2[] spots; public Transform fall, stem; public Vector3 axis; public List<Log> bundle, held; public FPile pile; }
        public class FM
        {
            public string kind; public Transform g, rear, bunk, cabInterior; public List<Transform> wheels = new List<Transform>(); public Crane crane;
            public float x, z, y, yaw, pitch, roll, v, phi, steer, spin; public float[] eye, len; public FTask task; public List<Log> load = new List<Log>();
            public Vector3[] spots = new Vector3[2]; public List<Vector2> pack; public int packN = -1; public Log pack0;
        }
        public FM harv, fwd;
        FM FMc => active == "harv" ? harv : active == "fwd" ? fwd : null;

        Crane makeCrane(Transform parent, float bx, float by, float bz, Material paint0, float L1, float L2)
        {
            var C = new Crane { L1 = L1, L2 = L2, by = by + 0.95f, bz = bz, bx = bx };
            C.col = U.Node("crane_column", parent, bx, by, bz); Kit.Box(0.5f, 0.9f, 0.5f, paint0, 0, 0.45f, 0, C.col);
            C.boom = U.Node("crane_boom", C.col, 0, 0.95f, 0); Kit.Box(0.32f, 0.38f, L1, paint0, 0, 0, L1 / 2, C.boom);
            C.stick = U.Node("crane_stick", C.boom, 0, 0, L1); Kit.Box(0.26f, 0.3f, L2 * 0.62f, paint0, 0, 0, L2 * 0.31f, C.stick);
            C.tele = U.Node("crane_tele", C.stick); Kit.Box(0.2f, 0.24f, L2 * 0.45f, paint0, 0, 0, L2 * 0.775f, C.tele);
            C.tip = U.Node("tip", C.tele, 0, 0, L2);
            C.ram = new Ram(Mats.Std(0x2b2d30, 0.5f, 0.4f), Mats.Std(0xdadcdf, 0.15f, 1), 0.08f, 0.05f, 1.6f, world);
            return C;
        }
        // close in, the telescope pulls in so the boom stays low instead of standing on end
        void poseCrane(Crane C)
        {
            float r = clamp(C.reach, 2.2f, C.L1 + C.L2 - 0.4f), dy = C.hy, d = clamp(hypot(r, dy), 1.5f, C.L1 + C.L2 - 0.2f);
            float L2 = clamp(d * C.teleK.y - C.teleK.z, C.L2 - C.teleK.x, C.L2);
            float a = Mathf.Atan2(dy, r), b = Mathf.Acos(clamp((C.L1 * C.L1 + d * d - L2 * L2) / (2 * C.L1 * d), -1, 1));
            float a1 = a + b, inner = Mathf.Acos(clamp((C.L1 * C.L1 + L2 * L2 - d * d) / (2 * C.L1 * L2), -1, 1));
            C.col.localRotation = U.Ry(C.slew); C.boom.localRotation = U.Rx(-a1); C.stick.localRotation = U.Rx(PI - inner);
            C.tele.localPosition = new Vector3(0, 0, L2 - C.L2);
        }
        void aimCrane(FM Mc, Crane C, float wx0, float wy0, float wz0)
        {
            float dx = wx0 - Mc.x, dz = wz0 - Mc.z, c = Mathf.Cos(Mc.yaw), s = Mathf.Sin(Mc.yaw), lx = dx * c - dz * s - C.bx, lz = dx * s + dz * c - C.bz;
            C.tSlew = Mathf.Atan2(lx, lz); C.tReach = hypot(lx, lz); C.tHy = wy0 - (Mc.y + C.by);
        }
        bool stepCrane(Crane C, float dt, float rate = 1)
        {
            float ds = wrap(C.tSlew - C.slew);
            C.slew += clamp(ds, -1.6f * rate * dt, 1.6f * rate * dt); C.reach += clamp(C.tReach - C.reach, -5 * rate * dt, 5 * rate * dt); C.hy += clamp(C.tHy - C.hy, -4 * rate * dt, 4 * rate * dt);
            float gT = C.tGYaw ?? C.slew, dg = wrap(gT - C.gYaw);
            C.gYaw += clamp(dg, -2.2f * rate * dt, 2.2f * rate * dt); C.tilt += clamp(C.tTilt - C.tilt, -2 * rate * dt, 2 * rate * dt);
            poseCrane(C);
            return Mathf.Abs(ds) < 0.03f && Mathf.Abs(C.tReach - C.reach) < 0.08f && Mathf.Abs(C.tHy - C.hy) < 0.08f && Mathf.Abs(dg) < 0.06f && Mathf.Abs(C.tTilt - C.tilt) < 0.05f;
        }
        static float logYawNear(float yaw, float cur) { float d = wrap(yaw - cur); if (d > PI / 2) d -= PI; if (d < -PI / 2) d += PI; return cur + d; }
        // the head or grapple hangs plumb from the stick's tip on its rotator, turned to gYaw and tipped by tilt
        void hangTip(FM Mc) { var C = Mc.crane; C.tip.rotation = U.YXZ(C.tilt, Mc.yaw + C.gYaw, 0); }

        FM buildForestMachine(string k)
        {
            var D0 = FMDEF[k]; var M = new FM { kind = k, eye = D0.eye, len = D0.len };
            M.g = U.Node(k, world); M.rear = U.Node("frame_rear", M.g, 0, 0, D0.joint);
            foreach (var (z, onRear) in D0.wheels) foreach (var x in new[] { -D0.wx, D0.wx }) M.wheels.Add(U.Node("wheel", onRear ? M.rear : M.g, x, D0.wr, onRear ? z - D0.joint : z));
            var craneM = Mats.Std(D0.crane0, 0.6f);
            M.crane = makeCrane(M.g, D0.crane[0], D0.crane[1], D0.crane[2], craneM, D0.L1, D0.L2); M.crane.teleK = D0.tele;
            if (k == "fwd") M.bunk = U.Node("bunk", M.rear, D0.bunk[0], D0.bunk[1], D0.bunk[2] - D0.joint);
            var model = Models.Instance(k == "harv" ? "harvester" : "forwarder");
            if (model)
            {
                // the code-built crane boxes go: the model brings its own
                foreach (var t in new[] { M.crane.col, M.crane.boom, M.crane.stick, M.crane.tele }) foreach (Transform c in t) if (c.GetComponent<MeshRenderer>()) c.gameObject.SetActive(false);
                var parts = new Dictionary<string, Transform> { { "frame_front", M.g }, { "frame_rear", M.rear }, { "crane_column", M.crane.col }, { "crane_boom", M.crane.boom }, { "crane_stick", M.crane.stick }, { "crane_tele", M.crane.tele }, { k == "harv" ? "head" : "grapple", M.crane.tip } };
                var rep = Models.Attach(model, parts, M.wheels);
                M.cabInterior = FindDeep(M.g, "cab_interior");
                Debug.Log($"{k} model: {rep.found.Count} parts; missing {string.Join(", ", rep.missing)}; {string.Join("; ", rep.warn)}");
                Destroy(model.gameObject);
            }
            return M;
        }

        // ---- driving: centre-articulated like the wheel loader ----
        (float j, float fB, float Lf, float Lr) fmGeo(string key)
        {
            var D0 = FMDEF[key]; var fr = D0.wheels.Where(w => !w.rear).Select(w => w.z).ToArray(); var rr = D0.wheels.Where(w => w.rear).Select(w => w.z).ToArray();
            float fB = fr.Average(), rB = rr.Average(); return (D0.joint, fB, fB - D0.joint, D0.joint - rB);
        }
        Vector2 fmWorld(FM Mc, float lx, float lz, bool onRear) => fmWorld(Mc, lx, lz, onRear, Mc.x, Mc.z, Mc.yaw, Mc.phi);
        Vector2 fmWorld(FM Mc, float lx, float lz, bool onRear, float x, float z, float tF, float phi)
        {
            float j = FMDEF[Mc.kind].joint;
            if (!onRear) { float c = Mathf.Cos(tF), s = Mathf.Sin(tF); return new Vector2(x + c * lx + s * lz, z - s * lx + c * lz); }
            float tR = tF - phi, cr = Mathf.Cos(tR), sr = Mathf.Sin(tR), jx = x + Mathf.Sin(tF) * j, jz = z + Mathf.Cos(tF) * j, rz = lz - j;
            return new Vector2(jx + cr * lx + sr * rz, jz - sr * lx + cr * rz);
        }
        Vector2[] fmPts(FM Mc, float x, float z, float tF, float phi)
        {
            float f = Mc.len[0], r = Mc.len[1];
            return new[] { fmWorld(Mc, 0, f, false, x, z, tF, phi), fmWorld(Mc, 0, f * 0.4f, false, x, z, tF, phi), fmWorld(Mc, 0, -r * 0.45f, true, x, z, tF, phi), fmWorld(Mc, 0, -r, true, x, z, tF, phi) };
        }
        float driveForest(FM Mc, Inp inp, float dt, bool act)
        {
            string key = Mc.kind; float thr = act ? inp.fwd - inp.back : 0; bool busy = Mc.task != null; var G0 = fmGeo(key);
            if (thr != 0 && !busy) Mc.v += thr * (Mc.v * thr >= 0 ? 1.6f : 5) * dt; else Mc.v *= Mathf.Max(0, 1 - dt * (busy ? 6 : 2));
            Mc.v = capSpeed(Mc.v, -2.5f, gearTop(key), dt);
            if (Mathf.Abs(Mc.v) < 0.03f && thr == 0) Mc.v = 0;
            float phiT = act && !busy ? (inp.left - inp.right) * 0.7f : Mc.phi;
            float phi = clamp(Mc.phi + clamp((phiT - Mc.phi) * 3, -0.6f, 0.6f) * dt, -0.7f, 0.7f);
            if (Mc.v != 0 || phi != Mc.phi)
            {
                float tF = Mc.yaw + (Mc.v * dt * Mathf.Sin(phi) + G0.Lr * (phi - Mc.phi)) / (G0.Lf * Mathf.Cos(phi) + G0.Lr);
                float fax = Mc.x + Mathf.Sin(Mc.yaw) * G0.fB + Mathf.Sin(tF) * Mc.v * dt, faz = Mc.z + Mathf.Cos(Mc.yaw) * G0.fB + Mathf.Cos(tF) * Mc.v * dt;
                float nx = fax - Mathf.Sin(tF) * G0.fB, nz = faz - Mathf.Cos(tF) * G0.fB;
                bool hitAt(float x, float z, float y, float p) { foreach (var q in fmPts(Mc, x, z, y, p)) if (obstacleHit(q.x, q.y, 1.25f * jamR(key), key)) return true; return false; }
                var pf = fmWorld(Mc, 0, G0.fB, false, nx, nz, tF, phi); var pr = fmWorld(Mc, 0, G0.j - G0.Lr, true, nx, nz, tF, phi);
                float climb = (heightAt(pf.x, pf.y) - heightAt(pr.x, pr.y)) / (G0.Lf + G0.Lr);
                bool steep = (Mc.v > 0 && climb > 0.6f) || (Mc.v < 0 && -climb > 0.6f);
                bool hit = steep || (hitAt(nx, nz, tF, phi) && !hitAt(Mc.x, Mc.z, Mc.yaw, Mc.phi)); if (act) jamTick(key, hit, thr != 0 || inp.left != 0 || inp.right != 0, dt);
                if (hit) { if (Mc.v != 0) Sfx.Thump(0.08f); Mc.v *= -0.2f; }
                else { Mc.x = nx; Mc.z = nz; Mc.yaw = tF; Mc.phi = phi; Mc.spin += Mc.v * dt / 0.7f; }
            }
            Mc.steer = Mc.phi;
            var D0 = FMDEF[key]; float ax = D0.wx;
            float sp(float lz, bool onRear) { var a = fmWorld(Mc, -ax, lz, onRear); var b = fmWorld(Mc, ax, lz, onRear); return heightAt(a.x, a.y) + heightAt(b.x, b.y); }
            float hF = sp(G0.fB, false) / 2, hR = sp(G0.j - G0.Lr, true) / 2;
            var wl = fmWorld(Mc, ax, G0.fB, false); var wr = fmWorld(Mc, -ax, G0.fB, false);
            float fl = heightAt(wl.x, wl.y), frr = heightAt(wr.x, wr.y), k = Mathf.Min(1, dt * 8), ty = hR + (hF - hR) * (G0.Lr - G0.j) / (G0.Lf + G0.Lr);
            Mc.y = lerp(Mc.y, ty, k); Mc.pitch = lerp(Mc.pitch, Mathf.Atan2(hF - hR, G0.Lf + G0.Lr), k); Mc.roll = lerp(Mc.roll, Mathf.Atan2(fl - frr, 2 * ax), k);
            Mc.g.SetPositionAndRotation(new Vector3(Mc.x, Mc.y, Mc.z), U.YXZ(-Mc.pitch, Mc.yaw, Mc.roll));
            foreach (var w in Mc.wheels) w.localRotation = U.Rx(Mc.spin);
            Mc.rear.localRotation = U.Ry(-Mc.phi);
            float rz = D0.wheels[D0.wheels.Length - 1].z, tR = Mc.yaw - Mc.phi;
            var s0 = fmWorld(Mc, ax, rz, true); var s1 = fmWorld(Mc, -ax, rz, true);
            Mc.spots = new[] { new Vector3(s0.x, s0.y, tR), new Vector3(s1.x, s1.y, tR) };
            // ruts: the wheels press into the soft forest floor and the mires (not the road or the landing)
            if (Mathf.Abs(Mc.v) > 0.2f)
            {
                float load = Mc.load.Sum(logVol), inc = (0.0025f + load * 0.0004f) * Mathf.Abs(Mc.v) * dt * 8;
                foreach (var (wz, onRear) in D0.wheels) foreach (var lx in new[] { -ax, ax })
                    {
                        var p = fmWorld(Mc, lx, wz, onRear); int ci = Mathf.RoundToInt((p.x + HALF) / CS), cj = Mathf.RoundToInt((p.y + HALF) / CS);
                        if (ci < 2 || cj < 2 || ci > N - 2 || cj > N - 2) continue;
                        foreach (var (o, f) in new[] { (0, 1f), (1, 0.6f), (-1, 0.6f), (ROW, 0.6f), (-ROW, 0.6f) })
                        {
                            int kk = cj * ROW + ci + o; if (kind[kk] != 2 && kind[kk] != 0) continue;
                            float cap = kind[kk] == 0 ? 0.4f : 0.28f, y = Mathf.Max(orig[kk] - cap, Mathf.Min(h[kk], orig[kk] - Mathf.Min(cap, (orig[kk] - h[kk]) + inc * f)));
                            if (y < h[kk]) { h[kk] = y; if (y < hMin[kk]) hMin[kk] = y; dist[kk] = 1; dirtyCell(kk); }
                        }
                    }
            }
            return Mathf.Abs(thr);
        }

        // ---- the harvester ----
        Vector2 craneBase(FM Mc) { var C = Mc.crane; float s = Mathf.Sin(Mc.yaw), c = Mathf.Cos(Mc.yaw); return new Vector2(Mc.x + s * C.bz + c * C.bx, Mc.z + c * C.bz - s * C.bx); }
        void harvAction()
        {
            var Mc = harv; if (Mc.task != null) return;
            var C = Mc.crane; var b0 = craneBase(Mc);
            int best = -1; float bs = 1e9f;
            treesNear(b0.x, b0.y, C.L1 + C.L2, i =>
            {
                float dx = ft.x[i] - b0.x, dz = ft.z[i] - b0.y, r = hypot(dx, dz); if (r < 2.4f || r > C.L1 + C.L2 - 0.6f) return;
                float ang = Mathf.Abs(wrap(Mathf.Atan2(dx, dz) - Mc.yaw)); if (ang > 1.9f) return;
                bool marked = fst.trakts.Any(o => o.id == ft.mark[i]); float score = r + ang * 2 - (marked ? 6 : 0);
                if (score < bs) { bs = score; best = i; }
            });
            if (best < 0) { Toast("Inget träd inom kranens räckvidd", 1.6f); return; }
            var Tk = traktOf(ft.x[best], ft.z[best]);
            if (Tk != null && Tk.type == "gallring" && ft.mark[best] != Tk.id) Toast("Omärkt träd i gallringen: bara om det är för stickvägen", 2.6f);
            else if (Tk == null && !fst.toldOutside) { fst.toldOutside = true; Toast("Utanför traktgränsen: stockarna betalas inte", 2.8f); }
            float tx = ft.x[best], tz = ft.z[best], r0 = hypot(tx - b0.x, tz - b0.y);
            aimCrane(Mc, C, tx - (tx - b0.x) / r0 * 0.45f, edgeY(tx, tz) + 0.25f + HANG["harv"], tz - (tz - b0.y) / r0 * 0.45f);
            C.tGYaw = null; C.tTilt = 0;
            Mc.task = new FTask { phase = "reach", tree = best };
        }
        void harvRest(Crane C) { C.tSlew = 0; C.tReach = 6.2f; C.tHy = -0.3f; C.tGYaw = null; C.tTilt = 0; }
        void updateHarvTask(float dt)
        {
            var Mc = harv; var T0 = Mc.task; var C = Mc.crane;
            if (T0 == null) { stepCrane(C, dt, 0.6f); return; }
            T0.t += dt;
            if (T0.phase == "reach") { if (stepCrane(C, dt, 1.4f) || T0.t > 2.5f) { T0.phase = "fell"; T0.t = 0; startFall(T0); Sfx.Clang(0.4f); C.tTilt = PI / 2; } }
            else if (T0.phase == "fell")
            {
                stepCrane(C, dt, 1.2f);
                float f = Mathf.Min(1, T0.t / 1.4f), e = f * f; T0.fall.localRotation = Quaternion.AngleAxis(e * 90 * 0.97f, T0.axis);
                if (f >= 1) { Destroy(T0.fall.gameObject); Sfx.Thump(0.14f); startProcess(Mc, T0); }
            }
            else if (T0.phase == "process")
            {
                var spec = T0.logs[T0.k]; var sp = T0.spots[spec.kind]; bool done = stepCrane(C, dt, 1.3f);
                T0.feed = Mathf.Min(1, T0.feed + dt / 0.5f);
                drawStem(Mc, T0);
                if ((done && T0.feed >= 1) || T0.t > 2.4f)
                {
                    int i = T0.tree; var Tk = fst.trakts.FirstOrDefault(o => o.id == ft.mark[i]) ?? traktOf(ft.x[i], ft.z[i]);
                    placeInPile(sp.x, sp.y, Mc.yaw, spec, Tk != null ? Tk.id : 0); Sfx.Clang(0.12f);
                    T0.k++; T0.t = 0; T0.feed = 0;
                    if (T0.k < T0.logs.Count) aimSpot(Mc, T0);
                    else
                    {
                        Destroy(T0.stem.gameObject);
                        int t = T0.logs.Count(L => L.kind == 0), m = T0.logs.Count - t; float v = T0.logs.Sum(L => PI / 4 * L.dia * L.dia * L.len);
                        fst.felled++;
                        Toast($"{(t > 0 ? $"{t} timmer" : "")}{(t > 0 && m > 0 ? " · " : "")}{(m > 0 ? $"{m} massaved" : "")} · {v:0.00} m³", 1.6f);
                        Mc.task = null; harvRest(C);
                    }
                }
            }
        }
        // the head lies down with the stem along the machine and swings it to the side the tree stood on: sawlogs
        // beside the cab, pulpwood further back, both by the strip road for the forwarder
        void startProcess(FM Mc, FTask T0)
        {
            var C = Mc.crane; float s = Mathf.Sin(Mc.yaw), c = Mathf.Cos(Mc.yaw), px = Mc.x + s * C.bz, pz = Mc.z + c * C.bz;
            float lat = (ft.x[T0.tree] - Mc.x) * c - (ft.z[T0.tree] - Mc.z) * s; int side = lat > 1 ? 1 : -1; const float o = 5.2f;
            Vector2 spot(float along) => new Vector2(px + c * side * o + s * along, pz - s * side * o + c * along);
            T0.spots = new[] { spot(0.5f), spot(-5.0f) };
            T0.logs = stemLogs(T0.tree); T0.k = 0; T0.t = 0; T0.feed = 0; T0.phase = "process";
            if (T0.logs.Count == 0) { Mc.task = null; harvRest(C); fst.felled++; return; }
            T0.stem = Kit.Mesh(StemMesh(), logMat, world); C.tTilt = PI / 2; C.tGYaw = 0;
            aimSpot(Mc, T0);
        }
        void aimSpot(FM Mc, FTask T0) { var sp = T0.spots[T0.logs[T0.k].kind]; aimCrane(Mc, Mc.crane, sp.x, heightAt(sp.x, sp.y) + 1.7f, sp.y); }
        Mesh stemMesh; Mesh StemMesh() { if (!stemMesh) { var mb = new MB(); mb.At(new Vector3(0, 0, 0.5f), U.Rx(PI / 2)).Cyl(0.5f, 0.5f, 1, 10); for (int v = 0; v < mb.C.Count; v++) mb.C[v] = Lin(0.42f, 0.33f, 0.25f); stemMesh = mb.Mesh("stem"); } return stemMesh; }
        void drawStem(FM Mc, FTask T0)
        {
            var C = Mc.crane; var tip = C.tip.position; var rest = T0.logs.Skip(T0.k).ToList(); float len = rest.Sum(L => L.len), dia = rest[0].dia;
            float yaw = Mc.yaw + C.gYaw, fx = Mathf.Sin(yaw), fz = Mathf.Cos(yaw), back = 1.9f + T0.feed * rest[0].len;
            T0.stem.SetPositionAndRotation(new Vector3(tip.x - fx * back, tip.y - 0.15f * Mathf.Min(1, C.tilt / (PI / 2)), tip.z - fz * back), U.Yaw(yaw));
            T0.stem.localScale = new Vector3(dia, dia, len);
        }
        void startFall(FTask T0)
        {
            int i = T0.tree, sp = ft.sp[i];
            var pivot = U.Node("falling tree", world); var m0 = treeMatrix(i); pivot.position = m0.GetColumn(3);
            var g = U.Node("tree", pivot); g.localScale = m0.lossyScale; g.localRotation = Quaternion.identity;
            for (int pi = 0; pi < FT_GEO[sp].Length; pi++) Kit.Mesh(FT_GEO[sp][pi], pi == 0 ? Mats.Std(new[] { 0x5b3f28, 0x9a5a34, 0xe9e6df }[sp], 0.9f) : Mats.New(crownColor(i), 0.9f), g);
            float yaw = Mathf.Atan2(ft.x[i] - harv.x, ft.z[i] - harv.z); T0.yaw = yaw;
            T0.axis = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)); T0.fall = pivot;
            ft.alive[i] = 0; SetTree(i); addStump(i); refreshRings();
        }

        // ---- the forwarder ----
        const float BUNK_W = 2.3f, BUNK_H = 1.95f;
        static (List<Vector2> pos, float top) bunkPack(IList<float> dias)
        {
            var pos = new List<Vector2>(); float x = 0, y = 0, rowH = 0;
            foreach (var d in dias) { if (x + d > BUNK_W) { y += rowH * 0.9f; x = 0; rowH = 0; } pos.Add(new Vector2(x + d / 2 - BUNK_W / 2, y + d / 2)); x += d; rowH = Mathf.Max(rowH, d); }
            return (pos, y + rowH);
        }
        bool bunkFits(IEnumerable<float> dias) => bunkPack(dias.ToList()).top <= BUNK_H;
        float bunkFill() => Mathf.Min(1, bunkPack(fwd.load.Select(L => L.dia).ToList()).top / BUNK_H);
        float fwdLoadVol() => fwd.load.Sum(logVol);
        bool atLanding(FM Mc) => Mc.x > LANDING.xMin - 6 && Mc.x < LANDING.xMax + 6 && Mc.z > LANDING.yMin - 6 && Mc.z < LANDING.yMax + 6;
        Vector3 bunkAim(FM Mc, float up) => Mc.bunk.TransformPoint(new Vector3(0, up, 0));
        void fwdAction()
        {
            var Mc = fwd; if (Mc.task != null) return;
            var C = Mc.crane; var b0 = craneBase(Mc); float reach = C.L1 + C.L2;
            Log best = null; float bd = 1e9f;
            foreach (var L in FLOGS) if (L.state == 0) { float d = hypot(L.x - b0.x, L.z - b0.y); if (d > 2.2f && d < reach - 0.5f && d < bd) { bd = d; best = L; } }
            bool full = !bunkFits(Mc.load.Select(L => L.dia).Append(0.2f));
            if (Mc.load.Count > 0 && atLanding(Mc))
            {
                var kinds = Mc.load.Select(L => L.kind).Distinct().OrderBy(kk => hypot(FPILES[kk].x - b0.x, FPILES[kk].z - b0.y)).ToList();
                int k0 = kinds[0]; var P = FPILES[k0]; float dp = hypot(P.x - b0.x, P.z - b0.y);
                if (full || best == null || dp < bd)
                {
                    if (dp > reach - 0.3f) { Toast($"Kör närmare {(k0 == 1 ? "massavedshögen" : "timmerhögen")} på avlägget", 2); return; }
                    var bundle = Mc.load.Where(L => L.kind == k0).Reverse().Take(8).ToList();
                    fwdOverLoad(Mc, 1.2f); C.tGYaw = logYawNear(-Mc.phi, C.gYaw);
                    Mc.task = new FTask { phase = "toBunk", bundle = bundle, pile = P };
                    return;
                }
            }
            if (full) { Toast("Lasset är fullt: kör till avlägget", 2); return; }
            if (best == null) { Toast(Mc.load.Count > 0 ? "Inga fler stockar inom räckvidd: kör fram till nästa" : "Inga stockar inom räckvidd: kör fram till ett hygge med stockar", 2); return; }
            float vol = 0; var bnd = new List<Log>();
            foreach (var L in FLOGS.Where(L => L.state == 0 && hypot(L.x - best.x, L.z - best.z) < 2.2f).OrderBy(L => L.kind == best.kind ? 0 : 1).ThenByDescending(L => L.y))
            {
                if (bnd.Count >= 8 || (bnd.Count > 0 && vol + logVol(L) > 1.6f) || !bunkFits(Mc.load.Concat(bnd).Append(L).Select(q => q.dia))) break;
                bnd.Add(L); vol += logVol(L);
            }
            if (bnd.Count == 0) { Toast("Lasset är fullt: kör till avlägget", 2); return; }
            float gx = bnd.Average(L => L.x), gz = bnd.Average(L => L.z);
            aimCrane(Mc, C, gx, heightAt(gx, gz) + HANG["fwd"] + 1.6f, gz); C.tGYaw = logYawNear(best.yaw - Mc.yaw, C.gYaw);
            Mc.task = new FTask { phase = "reach", bundle = bnd, gx = gx, gz = gz };
        }
        Matrix4x4 bunkMatrix(FM Mc, int n, Log L)
        {
            if (Mc.pack == null || Mc.packN != Mc.load.Count || Mc.pack0 != (Mc.load.Count > 0 ? Mc.load[0] : null)) { Mc.pack = bunkPack(Mc.load.Select(q => q.dia).ToList()).pos; Mc.packN = Mc.load.Count; Mc.pack0 = Mc.load.Count > 0 ? Mc.load[0] : null; }
            var p = Mc.pack[n]; var w = Mc.bunk.TransformPoint(new Vector3(p.x, 0.15f + p.y, 0));
            return Matrix4x4.TRS(w, Mc.bunk.rotation, new Vector3(L.dia, L.dia, L.len));
        }
        Matrix4x4 pileMatrix(FPile P, int n, Log L)
        {
            const int per = 14; int row = n % per, layer = n / per; float c = Mathf.Cos(P.yaw), s = Mathf.Sin(P.yaw), off = (row - per / 2f + 0.5f) * 0.4f;
            return Matrix4x4.TRS(new Vector3(P.x + c * off, heightAt(P.x, P.z) + 0.2f + layer * 0.36f + L.dia / 2, P.z - s * off), U.Yaw(P.yaw), new Vector3(L.dia, L.dia, L.len));
        }
        void fwdOverLoad(FM Mc, float up) { float top = Mc.load.Count > 0 ? bunkPack(Mc.load.Select(L => L.dia).ToList()).top : 0; var p = bunkAim(Mc, 0.15f + top + HANG["fwd"] + up); aimCrane(Mc, Mc.crane, p.x, p.y, p.z); }
        void fwdRest(FM Mc) { fwdOverLoad(Mc, 0.25f); Mc.crane.tGYaw = null; }
        float pileTop(FPile P) => heightAt(P.x, P.z) + 0.2f + Mathf.Ceil(P.n / 14f) * 0.36f;
        void drawFwdLogs(FM Mc)
        {
            var T0 = Mc.task; var C = Mc.crane;
            for (int n = 0; n < Mc.load.Count; n++) Mc.load[n].m = bunkMatrix(Mc, n, Mc.load[n]);
            if (T0 != null && T0.held != null)
            {
                var tp = C.tip.position; float yaw = Mc.yaw + C.gYaw, cx = Mathf.Cos(yaw), sx = Mathf.Sin(yaw);
                for (int n = 0; n < T0.held.Count; n++) { var L = T0.held[n]; float off = (n % 4 - 1.5f) * 0.24f, up = (n / 4) * 0.26f; L.m = Matrix4x4.TRS(new Vector3(tp.x + cx * off, tp.y - HANG["fwd"] + 0.25f + up, tp.z - sx * off), U.Yaw(yaw), new Vector3(L.dia, L.dia, L.len)); }
            }
        }
        void updateFwdTask(float dt)
        {
            var Mc = fwd; var T0 = Mc.task; var C = Mc.crane;
            if (T0 == null) { stepCrane(C, dt, 0.6f); return; }
            T0.t += dt;
            bool go(float rate, float tmax) => stepCrane(C, dt, rate) || T0.t > tmax;
            switch (T0.phase)
            {
                case "reach": if (go(1.4f, 4)) { T0.phase = "down"; T0.t = 0; aimCrane(Mc, C, T0.gx, heightAt(T0.gx, T0.gz) + HANG["fwd"] - 0.05f, T0.gz); } break;
                case "down": if (go(1.2f, 2)) { T0.held = T0.bundle; foreach (var L in T0.held) L.state = 1; Sfx.Thump(0.08f); T0.phase = "up"; T0.t = 0; aimCrane(Mc, C, T0.gx, heightAt(T0.gx, T0.gz) + HANG["fwd"] + 2.4f, T0.gz); } break;
                case "up": if (go(1.4f, 1.5f)) { T0.phase = "over"; T0.t = 0; fwdOverLoad(Mc, 1.4f); C.tGYaw = logYawNear(-Mc.phi, C.gYaw); } break;
                case "over": if (go(1.3f, 4)) { T0.phase = "lay"; T0.t = 0; fwdOverLoad(Mc, 0.15f); } break;
                case "lay": if (go(1.2f, 1.5f)) { foreach (var L in T0.held) { L.state = 2; Mc.load.Add(L); } T0.held = null; Sfx.Thump(0.1f); Mc.task = null; fwdRest(Mc); } break;
                case "toBunk": if (go(1.4f, 4)) { T0.phase = "grab"; T0.t = 0; fwdOverLoad(Mc, 0); } break;
                case "grab":
                    if (go(1.2f, 1.5f))
                    {
                        T0.held = T0.bundle; foreach (var L in T0.held) { Mc.load.Remove(L); L.state = 1; } Sfx.Thump(0.08f);
                        T0.phase = "toPile"; T0.t = 0; aimCrane(Mc, C, T0.pile.x, pileTop(T0.pile) + HANG["fwd"] + 1.2f, T0.pile.z); C.tGYaw = logYawNear(T0.pile.yaw - Mc.yaw, C.gYaw);
                    }
                    break;
                case "toPile": if (go(1.3f, 4)) { T0.phase = "drop"; T0.t = 0; aimCrane(Mc, C, T0.pile.x, pileTop(T0.pile) + HANG["fwd"] + 0.1f, T0.pile.z); } break;
                case "drop":
                    if (go(1.2f, 1.5f))
                    {
                        float pay = 0, vol = 0;
                        foreach (var L in T0.held) { L.state = 3; L.m = pileMatrix(T0.pile, T0.pile.n++, L); vol += logVol(L); fst.delivered[L.kind] += logVol(L); if (L.trakt != 0) pay += logVol(L) * LOG_PRICE[L.kind]; }
                        pay = Mathf.Round(pay / 10) * 10; if (pay > 0) { Profile.AddMoney(pay); fst.earned += pay; }
                        Sfx.Thump(0.12f);
                        Toast($"{vol:0.00} m³ {LOG_NAME[T0.pile.kind]} på avlägget{(pay > 0 ? $" · +{kr(pay)}" : " · utanför trakt, ingen betalning")}", 2.2f);
                        T0.held = null; Mc.task = null; fwdRest(Mc);
                    }
                    break;
            }
        }
        // both machines each frame; the one you drive gets the input, and its crane can be worked by hand
        float updateForestMachine(FM Mc, Inp inp, float dt, bool act)
        {
            float thr = driveForest(Mc, inp, dt, act); var C = Mc.crane;
            if (act && Mc.task == null)
            {
                C.tSlew += (inp.curl - inp.dump + inp.swingL - inp.swingR) * 1.0f * dt;
                C.tHy = clamp(C.tHy + (inp.up - inp.down) * 2.2f * dt, HANG[Mc.kind] - C.by - 0.3f, C.L1 + C.L2 - 3);
                C.tReach = clamp(C.tReach + (inp.stickOut - inp.stickIn) * 3 * dt, 2.2f, C.L1 + C.L2 - 0.4f);
            }
            if (Mc.kind == "harv") updateHarvTask(dt); else updateFwdTask(dt);
            hangTip(Mc);
            C.ram.Set(C.col.TransformPoint(new Vector3(0, 0.25f, 0.3f)), C.boom.TransformPoint(new Vector3(0, -0.28f, 1.6f)));
            if (Mc.kind == "fwd") drawFwdLogs(Mc);
            return thr;
        }

        // ---- the landing and the land round the forest ----
        void buildLanding()
        {
            var wood = Mats.Std(0x6b5a45);
            var s0 = U.Node("landing sign", world, LANDING.xMin - 2, heightAt(LANDING.xMin - 2, 102), 102); s0.rotation = U.Yaw(-PI / 2);
            foreach (var ox in new[] { -1.3f, 1.3f }) Kit.Box(0.12f, 2.8f, 0.12f, wood, ox, 1.4f, 0, s0);
            var tex = TextTex.Sign(new[] { new TextTex.Line("AVLÄGG", 90, 0.38f), new TextTex.Line("Timmer · Massaved", 46, 0.76f) }, 3.0f, 1.1f, 0x2f4a3a, 0xf3efe4);
            Kit.Board(3.0f, 1.1f, 0.08f, wood, tex, 0, 2.3f, 0.06f, s0);
            foreach (var P in FPILES) { var g0 = Kit.Box(6, 0.16f, 5.6f, wood, P.x, heightAt(P.x, P.z) + 0.08f, P.z, world); foreach (var sx in new[] { -2.4f, 2.4f }) Kit.Box(0.24f, 0.24f, 5.6f, wood, P.x + sx, heightAt(P.x, P.z) + 0.2f, P.z, world); }
        }
        void buildForestSkirt()
        {
            void Grid(float ext, float stp, float hole)
            {
                int n = Mathf.RoundToInt(2 * ext / stp); var mb = new MB();
                for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++)
                    {
                        float x = -ext + i * stp, z = -ext + j * stp; float y = edgeY(x, z) - 0.03f - Mathf.Max(0, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) - HALF) * 0.004f;
                        float v = lin(0.32f + 0.05f * Mathf.Sin(x * 0.37f) * Mathf.Cos(z * 0.29f));
                        mb.V.Add(new Vector3(x, y, z)); mb.N.Add(Vector3.up); mb.UV.Add(Vector2.zero); mb.C.Add(new Color(v, v * 1.12f, v * 0.7f, 1));
                    }
                for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                    {
                        float x0 = -ext + i * stp, z0 = -ext + j * stp;
                        if (x0 >= -hole - 1e-4f && x0 + stp <= hole + 1e-4f && z0 >= -hole - 1e-4f && z0 + stp <= hole + 1e-4f) continue;
                        int a = j * (n + 1) + i; mb.Tri(a, a + n + 1, a + 1); mb.Tri(a + 1, a + n + 1, a + n + 2);
                    }
                var m = mb.Mesh("forest skirt"); m.RecalculateNormals(); MB.Obj(m, Mats.Std(0xffffff, 0.95f, 0, vcol: true), world, "skirt");
            }
            Grid(HALF + 35, 1, HALF); Grid(400, 10, HALF + 35);
            var r = new MB(); r.Ground(800, 7); r.Obj(Mats.Std(0x3a3c3e, 0.9f), world, "public road").transform.position = new Vector3(0, edgeY(40, HALF) + 0.06f, HALF + 26);
            var f = new MB(); f.Ground(5, 30); f.Obj(Mats.Std(0x9a8a72, 0.95f), world, "feeder road").transform.position = new Vector3(41, edgeY(40, HALF) + 0.05f, HALF + 12);
        }
        static readonly Dictionary<string, Vector3> FHOME = new Dictionary<string, Vector3> { { "harv", new Vector3(52, 117, -PI / 2) }, { "fwd", new Vector3(40, 112, PI) } };
        void buildForest()
        {
            FPILES = new[] { new FPile { x = 46, z = 109, yaw = PI / 2, kind = 0 }, new FPile { x = 46, z = 124, yaw = PI / 2, kind = 1 } };
            buildLogMesh(); buildForestTrees(); buildLanding(); buildForestSkirt();
            harv = buildForestMachine("harv"); fwd = buildForestMachine("fwd");
            foreach (var (Mc, k) in new[] { (harv, "harv"), (fwd, "fwd") }) { var H = FHOME[k]; Mc.x = H.x; Mc.z = H.y; Mc.yaw = H.z; Mc.y = heightAt(Mc.x, Mc.z); poseCrane(Mc.crane); }
            harvRest(harv.crane); harv.crane.slew = 0; harv.crane.reach = 6.2f; harv.crane.hy = -0.3f;
            var fc = fwd.crane; fc.slew = fc.tSlew = PI; fc.reach = fc.tReach = 3.35f; fc.hy = fc.tHy = -0.3f; fc.gYaw = PI;
            poseCrane(harv.crane); poseCrane(fwd.crane);
            if (fst.trakts.Count == 0) { postTrakt("gallring"); postTrakt("slutavverkning"); }
            refreshRings();
        }
        void updateForest(float dt) { updateTrakts(dt); }
        public void TestPress(string m) { if (m == "harv") harvAction(); else fwdAction(); }
    }
}
