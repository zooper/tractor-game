using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // The crawler excavator: tracks, a house that swings, boom, stick and a digging bucket. Ported from
    // buildExcavator / updateExcavator / excDig. The model (excavator.glb) is made in its parked pose (boom raised,
    // stick and bucket tucked), so the joints are set to that pose while it is attached.
    public partial class Game
    {
        public class Exc
        {
            public Transform g, house, boomG, stickG, bucketG, fill, dome; public List<Transform> sprockets = new List<Transform>(); public List<int> sides = new List<int>();
            public Transform cabInterior;
            public float x, z, y, yaw, pitch, roll, v, w, sw, bA = 0.55f, sR = 1.7f, bR = 1.4f, load, spinL, spinR, lastPen; public float? lastMinY;
            public float[] mix = new float[MATS.Length]; public Material fillMat; public Vector3 prevTeeth;
            public Vector3[] spots = new Vector3[2];
        }
        public Exc exc;
        public const float EXC_CAP = 0.9f, BOOM_L = 3.4f, STICK_L = 2.0f;
        static readonly Vector2[] BK_POLY = { new Vector2(0, -0.05f), new Vector2(0.2f, 0.45f), new Vector2(0.65f, 0.62f), new Vector2(1.05f, 0.35f), new Vector2(1.25f, -0.05f) };
        public static readonly Vector3 EXC_HOME = new Vector3(-32, -40, Mathf.PI); // x, z, yaw
        static bool inPoly(float px, float py, Vector2[] poly)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++) { var a = poly[i]; var b = poly[j]; if ((a.y > py) != (b.y > py) && px < (b.x - a.x) * (py - a.y) / (b.y - a.y) + a.x) c = !c; }
            return c;
        }

        void BuildExcavator(float x0, float z0, float yaw0)
        {
            var E = exc = new Exc();
            E.g = U.Node("excavator", world);
            E.house = U.Node("house", E.g, 0, 0.95f, 0);
            E.boomG = U.Node("boom", E.house, -0.25f, 1.15f, 0.85f);
            E.stickG = U.Node("stick", E.boomG, 0, 0, BOOM_L);
            E.bucketG = U.Node("bucket", E.stickG, 0, 0, STICK_L);
            foreach (var sx in new[] { -1.1f, 1.1f }) foreach (var sz in new[] { -1.5f, 1.5f }) { E.sprockets.Add(U.Node("sprocket", E.g, sx, 0.42f, sz)); E.sides.Add((int)Mathf.Sign(sx)); }
            // the modelling pose
            E.boomG.localRotation = U.Rx(-0.55f); E.stickG.localRotation = U.Rx(1.7f); E.bucketG.localRotation = U.Rx(1.4f);
            var model = Models.Instance("excavator");
            if (model)
            {
                var rep = Models.Attach(model, new Dictionary<string, Transform> { { "undercarriage", E.g }, { "house", E.house }, { "boom", E.boomG }, { "stick", E.stickG }, { "bucket", E.bucketG } }, E.sprockets, "sprocket");
                E.cabInterior = FindDeep(E.house, "cab_interior");
                Debug.Log($"excavator.glb: {rep.found.Count} parts; missing {string.Join(", ", rep.missing)}; {string.Join("; ", rep.warn)}");
                Destroy(model.gameObject);
            }
            E.fillMat = Mats.New(new Color(0.6f, 0.5f, 0.4f), 0.95f);
            var fb = new MB(); fb.Sphere(1, 14, 9); E.fill = Kit.Mesh(fb.Mesh("excfill"), E.fillMat, E.bucketG, 0, 0.26f, 0.6f);
            var db = new MB(); db.At(Vector3.zero, U.Rx(PI)).Sphere(1, 14, 7, 0, PI / 2); E.dome = Kit.Mesh(db.Mesh("excdome"), E.fillMat, E.bucketG, 0, -0.04f, 0.62f);
            E.x = x0; E.z = z0; E.yaw = yaw0; E.y = heightAt(x0, z0);
            setExcPose();
            E.prevTeeth = E.bucketG.TransformPoint(new Vector3(0, -0.05f, 1.25f));
        }
        Vector2[] excPts(float x, float z, float yaw) { float s = Mathf.Sin(yaw), c = Mathf.Cos(yaw); return new[] { new Vector2(x, z), new Vector2(x + s * 1.3f, z + c * 1.3f), new Vector2(x - s * 1.3f, z - c * 1.3f) }; }
        float[] excCorners(float x, float z, float yaw)
        {
            float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw); var o = new float[4]; int q = 0;
            foreach (var (lx, lz) in new[] { (-1.1f, 1.4f), (1.1f, 1.4f), (-1.1f, -1.4f), (1.1f, -1.4f) }) o[q++] = heightAt(x + c * lx + s * lz, z - s * lx + c * lz);
            return o;
        }
        float updateExcavator(Inp inp, float dt, bool act)
        {
            var E = exc;
            float thr = act ? inp.fwd - inp.back : 0, turn = act ? inp.left - inp.right : 0, eTop = gearTop("exc");
            if (thr != 0) E.v = capSpeed(E.v + thr * 2.5f * dt, -Mathf.Min(1.6f, eTop), eTop, dt); else E.v *= Mathf.Max(0, 1 - dt * 6);
            if (Mathf.Abs(E.v) < 0.02f && thr == 0) E.v = 0;
            E.w = turn * 0.55f;
            if (E.v != 0 || E.w != 0)
            {
                float ny = E.yaw + E.w * dt, nx = E.x + Mathf.Sin(ny) * E.v * dt, nz = E.z + Mathf.Cos(ny) * E.v * dt;
                var hc0 = excCorners(nx, nz, ny); float climb = (hc0[0] + hc0[1] - hc0[2] - hc0[3]) / 2;
                bool steep = (E.v > 0 && climb > 2.8f * 0.75f) || (E.v < 0 && -climb > 2.8f * 0.75f);
                bool hitAt(float x, float z, float y) { foreach (var p in excPts(x, z, y)) if (obstacleHit(p.x, p.y, 1.6f * jamR("exc"), "exc")) return true; return false; }
                bool hitE = hitAt(nx, nz, ny) && !hitAt(E.x, E.z, E.yaw); if (act) jamTick("exc", hitE, true, dt);
                if (steep || hitE) { if (E.v != 0) Sfx.Thump(0.05f); E.v = 0; E.w = 0; }
                else { E.spinL += (E.v - E.w * 1.1f) * dt / 0.42f; E.spinR += (E.v + E.w * 1.1f) * dt / 0.42f; E.x = nx; E.z = nz; E.yaw = ny; }
            }
            var hc = excCorners(E.x, E.z, E.yaw); float k = Mathf.Min(1, dt * 8);
            E.y = lerp(E.y, (hc[0] + hc[1] + hc[2] + hc[3]) / 4, k);
            E.pitch = lerp(E.pitch, Mathf.Atan2((hc[0] + hc[1]) / 2 - (hc[2] + hc[3]) / 2, 2.8f), k);
            E.roll = lerp(E.roll, Mathf.Atan2((hc[1] + hc[3]) / 2 - (hc[0] + hc[2]) / 2, 2.2f), k);
            if (act)
            {
                E.sw += (inp.swingL - inp.swingR) * 0.6f * dt;
                E.bA = clamp(E.bA + (inp.up - inp.down) * 0.45f * dt, -0.6f, 1.1f);
                E.sR = clamp(E.sR + (inp.stickIn - inp.stickOut) * 0.6f * dt, 0.35f, 2.7f);
                E.bR = clamp(E.bR + (inp.curl - inp.dump) * 1.0f * dt, -0.5f, 2.4f);
            }
            setExcPose();
            float c = Mathf.Cos(E.yaw), s = Mathf.Sin(E.yaw);
            E.spots = new[] { new Vector3(E.x - c * 1.1f, E.z + s * 1.1f, E.yaw), new Vector3(E.x + c * 1.1f, E.z - s * 1.1f, E.yaw) };
            return Mathf.Max(Mathf.Abs(thr), Mathf.Abs(turn));
        }
        void setExcPose()
        {
            var E = exc;
            E.g.SetPositionAndRotation(new Vector3(E.x, E.y, E.z), U.YXZ(-E.pitch, E.yaw, E.roll));
            E.house.localRotation = U.Ry(E.sw); E.boomG.localRotation = U.Rx(-E.bA); E.stickG.localRotation = U.Rx(E.sR); E.bucketG.localRotation = U.Rx(E.bR);
            for (int i = 0; i < E.sprockets.Count; i++) E.sprockets[i].localRotation = U.Rx(E.sides[i] > 0 ? E.spinL : E.spinR);
            float f = E.load / EXC_CAP, fi = Mathf.Min(1, f * 1.6f), fo = clamp((f - 0.55f) / 0.45f, 0, 1);
            if (f > 0.01f) E.fillMat.SetColor("_BaseColor", mixColor(E.mix));
            E.fill.gameObject.SetActive(f > 0.01f); E.fill.localScale = new Vector3(0.44f, 0.06f + 0.26f * fi, 0.15f + 0.38f * fi);
            E.dome.gameObject.SetActive(fo > 0.02f); E.dome.localScale = new Vector3(0.44f, 0.28f * fo, 0.52f);
        }

        // Now and then the face gives up a boulder too big for the bucket: it rolls out in front of the excavator
        float faceDug, faceNext; bool boulderTold;
        void faceBoulders()
        {
            if (!PIT) return;
            if(faceNext==0) faceNext=4+rnd()*5;
            if(faceDug<faceNext) return;
            faceDug = 0; faceNext = 4 + rnd() * 6;
            float a = exc.yaw + exc.sw, d = 4.2f, x = exc.x + Mathf.Sin(a) * d, z = exc.z + Mathf.Cos(a) * d;
            if (itemHit(x, z, 1.2f) || Mathf.Abs(x) > HALF - 4 || Mathf.Abs(z) > HALF - 4) return;
            addBoulder(x, z, 0.5f + rnd() * 0.45f);
            pit.dayStats.boulders++;
            if (!boulderTold) { boulderTold = true; Toast("Ett stenblock ur brytväggen. Gaffla över det till stenupplaget och sälj det", 3.6f); } else Toast("Ett stenblock till", 1.2f);
        }

        // The digging bucket fills when the mouth leads through the dirt (curling, pulling the stick in);
        // teeth-first plunges only take a first bite. Dirt it can't take is shoved aside.
        float lastFullToast = -9;
        bool excDig(float dt, bool hydMoved, float dCurl, float dStick)
        {
            var E = exc; var B = E.bucketG;
            Vector3 m = B.TransformDirection(Vector3.down), f = B.TransformDirection(Vector3.forward), tt = B.TransformPoint(new Vector3(0, -0.05f, 1.25f));
            var vv = (tt - E.prevTeeth) / dt; E.prevTeeth = tt;
            var inv = B.worldToLocalMatrix;
            float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f, minY = 1e9f;
            foreach (var p in BK_POLY) foreach (var px in new[] { -0.5f, 0.5f }) { var w = B.TransformPoint(new Vector3(px, p.y, p.x)); x0 = Mathf.Min(x0, w.x); x1 = Mathf.Max(x1, w.x); z0 = Mathf.Min(z0, w.z); z1 = Mathf.Max(z1, w.z); minY = Mathf.Min(minY, w.y); }
            bool sinking = minY < (E.lastMinY ?? minY) - 0.002f;
            if (sinking)
            {
                float below = 0;
                foreach (var p in BK_POLY) foreach (var px in new[] { -0.5f, 0.5f }) { var w = B.TransformPoint(new Vector3(px, p.y, p.x)); below = Mathf.Max(below, sampleAt(hMin, w.x, w.z) - w.y); }
                if (below > 0.04f) return true;
            }
            float mouthAlong = Vector3.Dot(vv, m), toothAlong = Vector3.Dot(vv, f);
            int i0 = clamp(Mathf.FloorToInt((x0 + HALF) / CS), 3, N - 3), i1 = clamp(Mathf.CeilToInt((x1 + HALF) / CS), 3, N - 3), j0 = clamp(Mathf.FloorToInt((z0 + HALF) / CS), 3, N - 3), j1 = clamp(Mathf.CeilToInt((z1 + HALF) / CS), 3, N - 3);
            var cl = new List<(int k, float x, float z, float amt)>(); float pen = 0;
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                {
                    int k = j * ROW + i; float x = wx(i), z = wz(j), top = h[k];
                    if (top < minY) continue;
                    int inside = 0;
                    for (float y = top - 0.04f; y > Mathf.Max(minY - 0.05f, hMin[k]); y -= 0.08f) { var l = inv.MultiplyPoint3x4(new Vector3(x, y, z)); if (Mathf.Abs(l.x) < 0.5f && inPoly(l.z, l.y, BK_POLY)) inside++; }
                    if (inside > 0) { float amt = Mathf.Min(inside * 0.08f, h[k] - hMin[k]); cl.Add((k, x, z, amt)); pen = Mathf.Max(pen, amt); }
                }
            bool dumping = m.y < -0.55f && pen < 0.05f;
            bool cutting = !dumping && E.load < EXC_CAP && (((dCurl > 0 || dStick > 0) && mouthAlong > 0.05f) || (toothAlong > 0.15f && E.load < EXC_CAP * 0.3f));
            if (!cutting && hydMoved && dCurl <= 0 && sinking && pen > 0.12f && Mathf.Abs(E.v) < 0.2f)
            {
                if (E.load >= EXC_CAP * 0.99f && time - lastFullToast > 5) { lastFullToast = time; Toast("Skopan är full"); }
                return true;
            }
            E.lastMinY = minY;
            float dx = vv.x, dz = vv.z;
            if (hypot(dx, dz) < 0.05f) { dx = -m.x; dz = -m.z; }
            if (hypot(dx, dz) < 0.05f) { dx = Mathf.Sin(E.yaw + E.sw); dz = Mathf.Cos(E.yaw + E.sw); }
            float dl = hypot(dx, dz); dx /= dl; dz /= dl;
            bool moving = hydMoved || Mathf.Abs(E.v) > 0.05f || E.w != 0;
            float pushed = 0;
            foreach (var (k, x, z, amt0) in cl)
            {
                float amt = amt0;
                if (cutting && E.load < EXC_CAP)
                {
                    float take = Mathf.Min(amt, (EXC_CAP - E.load) / A);
                    h[k] -= take; E.load += take * A; E.mix[mat[k]] += take * A; Sfx.scoop += take * A; amt -= take; disturb(k);
                    if (PIT && mat[k] == 6 && orig[k] - hMin[k] > 0.8f) faceDug += take * A; // digging into the pit face itself
                }
                if (amt > 0.01f && moving) { h[k] -= amt; disturb(k); depositAt(x + dx * 0.95f, z + dz * 0.95f, amt * A, mat[k]); pushed += amt * A; }
            }
            Sfx.push += pushed;
            if (dumping && E.load > 0)
            {
                float vol = Mathf.Min(E.load, clamp((-m.y - 0.55f) / 0.4f, 0.2f, 1) * 1.6f * dt); var pk = drawMix(E.mix, E.load, vol);
                E.load -= vol;
                int n = Mathf.Max(1, Mathf.RoundToInt(vol / 0.004f));
                for (int q = 0; q < n && parts.Count < MAXP; q++)
                {
                    var w = B.TransformPoint(new Vector3((rnd() - 0.5f) * 0.85f, -0.12f, 0.15f + rnd() * 0.95f));
                    parts.Add(new Clump { p = w, v = new Vector3(vv.x * 0.5f + (rnd() - 0.5f) * 0.4f, Mathf.Min(vv.y, 0) * 0.5f, vv.z * 0.5f + (rnd() - 0.5f) * 0.4f), vol = vol / n, r = rnd() * 6, m = pk() });
                }
            }
            return false;
        }
    }
}
