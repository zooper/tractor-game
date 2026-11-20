using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using static Backlot.U;

namespace Backlot
{
    // Skogsskiftet: a 400 m forest with a forest road down to a landing (avlägg). Cutting areas (trakter) are posted
    // on the map; the harvester (skördare) fells and bucks their trees into sawlogs and pulpwood, sorted into piles;
    // the forwarder (skotare) carries them to the landing. Trees come from a seeded layout, so a save only says which
    // are felled. Ported from index.html's forest sections.
    public partial class Game
    {
        static readonly Vector2[] FROAD = { new Vector2(40, 214), new Vector2(34, 170), new Vector2(22, 130), new Vector2(26, 96), new Vector2(10, 50), new Vector2(-14, 0), new Vector2(-20, -60), new Vector2(-6, -110) };
        struct Seg { public float x0, z0, x1, z1, hw; }
        static Seg[] FSEGS;
        public static readonly Rect LANDING = new Rect(30, 104, 32, 26); // x0, z0, w, d
        static readonly Vector3 TURN = new Vector3(-6, -110, 9);
        public class FPile { public float x, z, yaw; public int kind, n; }
        public FPile[] FPILES;
        static readonly float[] LOG_PRICE = { 480, 260 }; static readonly string[] LOG_NAME = { "timmer", "massaved" };
        static float fGround(float x, float z) => 2.8f * Mathf.Sin(x * 0.016f + 0.4f) * Mathf.Cos(z * 0.013f - 0.2f) + 1.3f * Mathf.Sin((x + z) * 0.031f + 1.1f) + 0.6f * Mathf.Sin(z * 0.06f - x * 0.02f);
        static float mire(float x, float z) => 0.5f + 0.3f * Mathf.Sin(x * 0.037f + 2.1f) * Mathf.Cos(z * 0.029f + 0.7f) + 0.2f * Mathf.Sin(x * 0.09f - z * 0.07f);
        static float LANDING_Y => fGround(LANDING.center.x, LANDING.center.y);

        // the forest floor: the road raised with ditches, the landing levelled, mires a little lower
        static float forestSurface(float x, float z, out int rk)
        {
            if (FSEGS == null) { FSEGS = new Seg[FROAD.Length - 1]; for (int q = 0; q + 1 < FROAD.Length; q++) FSEGS[q] = new Seg { x0 = FROAD[q].x, z0 = FROAD[q].y, x1 = FROAD[q + 1].x, z1 = FROAD[q + 1].y, hw = 2.4f }; }
            float g = fGround(x, z);
            float lx = Mathf.Max(LANDING.xMin - x, Mathf.Max(x - LANDING.xMax, 0)), lz = Mathf.Max(LANDING.yMin - z, Mathf.Max(z - LANDING.yMax, 0)), ld = hypot(lx, lz);
            if (ld < 12) g = lerp(LANDING_Y, g, sstep(ld / 12));
            float best = 1e9f, dd = 0, bhw = 1;
            foreach (var s in FSEGS) { float d = distSeg(x, z, s.x0, s.z0, s.x1, s.z1); if (d - s.hw < best) { best = d - s.hw; dd = d; bhw = s.hw; } }
            float td = hypot(x - TURN.x, z - TURN.y) - TURN.z; if (td < best) { best = td; dd = 0; bhw = TURN.z; }
            if (ld == 0) { rk = 3; return g + 0.08f; }
            if (best <= 0) { rk = 1; return g + 0.12f + 0.04f * (1 - Mathf.Min(1, (dd / bhw) * (dd / bhw))); }
            float bump = 0.05f * Mathf.Sin(x * 1.3f + z * 0.7f) * Mathf.Sin(z * 1.1f - x * 0.4f) + 0.03f * Mathf.Sin(x * 3.1f - z * 2.3f), y;
            if (best < 0.5f) y = g + 0.12f - best * 0.16f;
            else if (best < 2.4f) y = g + 0.04f - 0.35f * Mathf.Sin(PI * (best - 0.5f) / 1.9f);
            else y = lerp(g + 0.04f, g + bump, clamp((best - 2.4f) / 1.6f, 0, 1));
            float wet = mire(x, z);
            rk = best > 3 && wet > 0.78f ? 0 : best > 3 ? 2 : 0;
            if (rk == 0 && wet > 0.78f) y -= 0.25f * sstep((wet - 0.78f) / 0.12f);
            return y;
        }
        void genForest()
        {
            for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++)
                {
                    int k = idx(i, j); float x = wx(i), z = wz(j), y = forestSurface(x, z, out int rk);
                    h[k] = hMin[k] = y; kind[k] = (byte)rk;
                    nz[k] = (Mathf.Sin(x * 3.1f + z * 1.7f) * 0.5f + Mathf.Sin(x * 0.9f - z * 2.3f) * 0.3f + rnd() * 0.4f + 0.4f) / 1.6f;
                }
            System.Array.Copy(h, orig, NV);
        }

        // ---- the trees: laid out the same way every time (seeded) ----
        public class Trees { public int n; public float[] x, z, d, hgt; public byte[] sp, alive, mark; public int[] tile, inst; }
        public Trees ft = new Trees();
        Dictionary<int, List<int>> ftGrid; const int FTG = 5;
        static int ftKey(float x, float z) => Mathf.FloorToInt((x + 400) / FTG) * 1000 + Mathf.FloorToInt((z + 400) / FTG);
        class Lcg { long s; public Lcg(long seed) { s = seed; } public float Next() { s = s * 16807 % 2147483647; return (float)(s / 2147483647.0); } }
        void layoutForest()
        {
            var r = new Lcg(90127); var X = new List<float>(); var Z = new List<float>(); var D = new List<float>(); var H = new List<float>(); var S = new List<byte>();
            const float step = 4.2f;
            for (float x = -HALF + 2; x < HALF - 2; x += step) for (float z = -HALF + 2; z < HALF - 2; z += step)
                {
                    float px = x + (r.Next() - 0.5f) * step * 0.85f, pz = z + (r.Next() - 0.5f) * step * 0.85f, r0 = r.Next(), r1 = r.Next(), r2 = r.Next();
                    forestSurface(px, pz, out int rk);
                    if (rk != 2 || r0 < 0.12f) continue;
                    float age = 0.55f + 0.45f * Mathf.Sin(px * 0.021f + 1.7f) * Mathf.Cos(pz * 0.018f - 0.5f);
                    float hgt = 9 + age * 17 + r1 * 4, d = 0.14f + age * 0.3f + r2 * 0.08f;
                    bool dry = fGround(px, pz) > 1.2f;
                    byte sp = (byte)(r2 < 0.09f ? 2 : (dry ? r1 < 0.6f : r1 < 0.2f) ? 1 : 0);
                    X.Add(px); Z.Add(pz); D.Add(d); H.Add(hgt); S.Add(sp);
                }
            ft.n = X.Count; ft.x = X.ToArray(); ft.z = Z.ToArray(); ft.d = D.ToArray(); ft.hgt = H.ToArray(); ft.sp = S.ToArray();
            ft.alive = Enumerable.Repeat((byte)1, ft.n).ToArray(); ft.mark = new byte[ft.n]; ft.inst = new int[ft.n]; ft.tile = new int[ft.n];
            ftGrid = new Dictionary<int, List<int>>();
            for (int i = 0; i < ft.n; i++) { int k = ftKey(ft.x[i], ft.z[i]); if (!ftGrid.TryGetValue(k, out var L)) ftGrid[k] = L = new List<int>(); L.Add(i); }
        }
        void treesNear(float x, float z, float r, System.Action<int> fn)
        {
            int g0 = Mathf.FloorToInt((x - r + 400) / FTG), g1 = Mathf.FloorToInt((x + r + 400) / FTG), h0 = Mathf.FloorToInt((z - r + 400) / FTG), h1 = Mathf.FloorToInt((z + r + 400) / FTG);
            for (int a = g0; a <= g1; a++) for (int b = h0; b <= h1; b++) if (ftGrid.TryGetValue(a * 1000 + b, out var L)) foreach (var i in L) if (ft.alive[i] != 0) fn(i);
        }
        bool forestHit(float px, float pz, float r)
        {
            bool hit = false;
            treesNear(px, pz, r + 0.4f, i => { if (!hit && (ft.x[i] - px) * (ft.x[i] - px) + (ft.z[i] - pz) * (ft.z[i] - pz) < (ft.d[i] / 2 + 0.08f + r) * (ft.d[i] / 2 + 0.08f + r)) hit = true; });
            return hit;
        }

        // instanced per 100 m tile, species and part (trunk, crown cones); per-instance colours for the crowns
        class TreeBatch { public Mesh mesh; public Material mat; public Matrix4x4[] M; public Vector4[] C; public int n; public Bounds box; public MaterialPropertyBlock[] mpb; public bool dirty = true; }
        readonly List<TreeBatch> treeBatches = new List<TreeBatch>();
        Dictionary<int, TreeBatch[]> tileParts;
        Mesh[][] FT_GEO; Material[][] FT_MAT;
        Mesh[] TreeParts(int sp)
        {
            Mesh Make(System.Action<MB> f) { var mb = new MB(); f(mb); mb.Flat(); return mb.Mesh("tree"); }
            if (sp == 0) return new[] { Make(b => b.At(0, 3, 0).Cyl(0.12f, 0.2f, 6, 6)), Make(b => b.At(0, 7.5f, 0).Cyl(0, 2.6f, 7.5f, 7)), Make(b => b.At(0, 12.2f, 0).Cyl(0, 1.9f, 6.5f, 7)), Make(b => b.At(0, 16.5f, 0).Cyl(0, 1.1f, 5.5f, 7)) };
            if (sp == 1) return new[] { Make(b => b.At(0, 8.5f, 0).Cyl(0.1f, 0.19f, 17, 6)), Make(b => b.At(new Vector3(0, 17.5f, 0), null, new Vector3(1.2f, 0.75f, 1.2f)).Sphere(2.4f, 6, 4)) };
            return new[] { Make(b => b.At(0, 6.5f, 0).Cyl(0.08f, 0.15f, 13, 6)), Make(b => b.At(new Vector3(0, 14, 0), null, new Vector3(1, 1.6f, 1)).Sphere(2.6f, 6, 4)) };
        }
        Matrix4x4 treeMatrix(int i)
        {
            float s = ft.hgt[i] / 20, th = ft.d[i] / 0.3f;
            return Matrix4x4.TRS(new Vector3(ft.x[i], edgeY(ft.x[i], ft.z[i]) - 0.1f, ft.z[i]), U.Yaw((i * 2.399f) % 6.283f), new Vector3(s * Mathf.Max(0.7f, th), s, s * Mathf.Max(0.7f, th)));
        }
        Color crownColor(int i) => ft.sp[i] == 0 ? Color.HSVToRGB(0.36f + ((i * 0.618f) % 1) * 0.05f, 0.55f, 0.28f + ((i * 0.37f) % 1) * 0.1f) : ft.sp[i] == 1 ? Color.HSVToRGB(0.3f, 0.5f, 0.33f + ((i * 0.37f) % 1) * 0.07f) : Color.HSVToRGB(0.24f, 0.5f, 0.62f + ((i * 0.37f) % 1) * 0.1f);
        void buildForestTrees()
        {
            FT_GEO = new[] { TreeParts(0), TreeParts(1), TreeParts(2) };
            Material inst(int hex, float rough) { var m = Mats.New(Hex(hex), rough); m.EnableKeyword("_INSTCOLOR"); m.enableInstancing = true; return m; }
            FT_MAT = new[] { new[] { inst(0x5b3f28, 0.9f), inst(0xffffff, 0.9f), inst(0xffffff, 0.9f), inst(0xffffff, 0.9f) }, new[] { inst(0x9a5a34, 0.9f), inst(0xffffff, 0.9f) }, new[] { inst(0xe9e6df, 0.8f), inst(0xffffff, 0.9f) } };
            const float TS = 100; int TN = Mathf.CeilToInt(SIZE / TS);
            var counts = new Dictionary<int, int>();
            for (int i = 0; i < ft.n; i++)
            {
                int t = clamp(Mathf.FloorToInt((ft.x[i] + HALF) / TS), 0, TN - 1) * TN + clamp(Mathf.FloorToInt((ft.z[i] + HALF) / TS), 0, TN - 1), key = t * 3 + ft.sp[i];
                ft.tile[i] = key; counts.TryGetValue(key, out int n); ft.inst[i] = n; counts[key] = n + 1;
            }
            tileParts = new Dictionary<int, TreeBatch[]>();
            foreach (var kv in counts)
            {
                int sp = kv.Key % 3; var parts0 = new TreeBatch[FT_GEO[sp].Length];
                for (int pi = 0; pi < parts0.Length; pi++) { var b = new TreeBatch { mesh = FT_GEO[sp][pi], mat = FT_MAT[sp][pi], M = new Matrix4x4[kv.Value], C = new Vector4[kv.Value], n = kv.Value }; parts0[pi] = b; treeBatches.Add(b); }
                tileParts[kv.Key] = parts0;
            }
            for (int i = 0; i < ft.n; i++) SetTree(i);
            foreach (var b in treeBatches) { var bb = new Bounds((Vector3)b.M[0].GetColumn(3), Vector3.one); foreach (var m in b.M) bb.Encapsulate((Vector3)m.GetColumn(3)); bb.Expand(new Vector3(8, 50, 8)); b.box = bb; }
            stumpMesh = new MB().Cyl(1, 1, 1, 8).Mesh("stump"); stumpMat = Mats.Std(0xd8c08a, 0.9f); stumpMat.enableInstancing = true;
            ringMat = Mats.Std(0xff6a1a, 0.6f, 0, twoSided: true); ringMat.enableInstancing = true; ringMesh = new MB().Cyl(1, 1, 0.16f, 10, true).Mesh("ring");
            // more forest beyond the edge of the map, just for looks
            var r = new Lcg(551); var outer = new List<Matrix4x4>();
            for (int t = 0; t < 1400; t++) { float a = r.Next() * 6.283f, rr = HALF + 4 + r.Next() * 110, x = Mathf.Cos(a) * rr * 1.2f, z = Mathf.Sin(a) * rr * 1.2f; float s = 0.7f + r.Next() * 0.5f; if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < HALF + 3) continue; if (distSeg(x, z, 40, 214, 44, 400) < 6) continue; outer.Add(Matrix4x4.TRS(new Vector3(x, edgeY(x, z) - 0.1f, z), U.Yaw(t), Vector3.one * s)); }
            for (int pi = 0; pi < FT_GEO[0].Length; pi++)
                for (int s0 = 0; s0 < outer.Count; s0 += 1023)
                {
                    int n = Mathf.Min(1023, outer.Count - s0); var b = new TreeBatch { mesh = FT_GEO[0][pi], mat = FT_MAT[0][pi], M = outer.GetRange(s0, n).ToArray(), C = Enumerable.Repeat((Vector4)Color.HSVToRGB(0.36f, 0.5f, 0.3f).linear, n).ToArray(), n = n };
                    if (pi == 0) b.C = Enumerable.Repeat((Vector4)Color.white, n).ToArray();
                    var bb = new Bounds((Vector3)b.M[0].GetColumn(3), Vector3.one); foreach (var m in b.M) bb.Encapsulate((Vector3)m.GetColumn(3)); bb.Expand(new Vector3(8, 50, 8)); b.box = bb; treeBatches.Add(b);
                }
        }
        // instanced things that never move (Granbacka's trees), in batches of 1023 with a colour each
        void AddInstanced(Mesh mesh, Material mat, List<Matrix4x4> M, List<Color> C)
        {
            for (int s0 = 0; s0 < M.Count; s0 += 1023)
            {
                int n = Mathf.Min(1023, M.Count - s0); var b = new TreeBatch { mesh = mesh, mat = mat, M = M.GetRange(s0, n).ToArray(), C = C.GetRange(s0, n).Select(c => (Vector4)c.linear).ToArray(), n = n };
                var bb = new Bounds((Vector3)b.M[0].GetColumn(3), Vector3.one); foreach (var m in b.M) bb.Encapsulate((Vector3)m.GetColumn(3)); bb.Expand(new Vector3(8, 20, 8)); b.box = bb; treeBatches.Add(b);
            }
        }
        Material InstMat(int hex, float rough) { var m = Mats.New(Hex(hex), rough); m.EnableKeyword("_INSTCOLOR"); m.enableInstancing = true; return m; }
        void SetTree(int i)
        {
            var P = tileParts[ft.tile[i]];
            var m4 = ft.alive[i] != 0 ? treeMatrix(i) : Matrix4x4.TRS(new Vector3(ft.x[i], edgeY(ft.x[i], ft.z[i]), ft.z[i]), Quaternion.identity, Vector3.one * 1e-4f);
            for (int pi = 0; pi < P.Length; pi++) { P[pi].M[ft.inst[i]] = m4; P[pi].C[ft.inst[i]] = pi == 0 ? (Vector4)Color.white : (Vector4)crownColor(i).linear; P[pi].dirty = true; }
        }
        Mesh stumpMesh, ringMesh; Material stumpMat, ringMat;
        readonly List<Matrix4x4> stumps = new List<Matrix4x4>(), rings = new List<Matrix4x4>();
        float trunkR(int i) => new[] { 0.19f, 0.18f, 0.14f }[ft.sp[i]] * (ft.hgt[i] / 20) * Mathf.Max(0.7f, ft.d[i] / 0.3f);
        void addStump(int i) { float r = trunkR(i) + 0.02f; stumps.Add(Matrix4x4.TRS(new Vector3(ft.x[i], edgeY(ft.x[i], ft.z[i]) + 0.12f, ft.z[i]), Quaternion.identity, new Vector3(r, 0.3f, r))); }
        void refreshRings()
        {
            rings.Clear();
            for (int i = 0; i < ft.n; i++) if (ft.alive[i] != 0 && ft.mark[i] != 0 && fst.trakts.Any(Tk => Tk.id == ft.mark[i] && Tk.type == "gallring"))
                { float r = trunkR(i) * 0.93f + 0.025f; rings.Add(Matrix4x4.TRS(new Vector3(ft.x[i], edgeY(ft.x[i], ft.z[i]) + 1.3f, ft.z[i]), Quaternion.identity, new Vector3(r, 1, r))); }
        }
        readonly MaterialPropertyBlock treeMpb = new MaterialPropertyBlock();
        readonly Matrix4x4[] batchM = new Matrix4x4[1023];
        void DrawForest()
        {
            foreach (var b in treeBatches)
            {
                int chunks = (b.n + 1022) / 1023;
                if (b.mpb == null) { b.mpb = new MaterialPropertyBlock[chunks]; for (int c = 0; c < chunks; c++) b.mpb[c] = new MaterialPropertyBlock(); }
                if (b.dirty) { b.dirty = false; for (int c = 0; c < chunks; c++) { int n0 = Mathf.Min(1023, b.n - c * 1023); var cs = new Vector4[n0]; System.Array.Copy(b.C, c * 1023, cs, 0, n0); b.mpb[c].SetVectorArray("_InstColor", cs); } }
                for (int c = 0; c < chunks; c++)
                {
                    int s = c * 1023, n = Mathf.Min(1023, b.n - s);
                    Graphics.RenderMeshInstanced(new RenderParams(b.mat) { worldBounds = b.box, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, matProps = b.mpb[c] }, b.mesh, 0, b.M, n, s);
                }
            }
            if (!FOREST) return;
            DrawList(stumpMesh, stumpMat, stumps, false); DrawList(ringMesh, ringMat, rings, false);
            DrawLogs();
        }
        void DrawList(Mesh mesh, Material mat, List<Matrix4x4> list, bool shadows)
        {
            for (int s = 0; s < list.Count; s += 1023) { int n = Mathf.Min(1023, list.Count - s); list.CopyTo(s, batchM, 0, n); Graphics.RenderMeshInstanced(new RenderParams(mat) { shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true }, mesh, 0, batchM, n); }
        }

        // ---- logs: on the ground, in a grip, on the bunk, or stacked at the landing ----
        public class Log { public int i, kind, trakt, state; public float x, z, y, yaw, len, dia; public float? ax, az, pyaw; public Matrix4x4 m; }
        public readonly List<Log> FLOGS = new List<Log>(); const int FLOG_MAX = 6000;
        Mesh logMesh; Material logMat;
        void buildLogMesh()
        {
            var mb = new MB(); mb.At(Vector3.zero, U.Rx(PI / 2)).Cyl(0.5f, 0.5f, 1, 9);
            for (int v = 0; v < mb.V.Count; v++) { var p = mb.V[v]; bool end = Mathf.Abs(p.z) > 0.49f && hypot(p.x, p.y) < 0.49f; mb.C[v] = end ? Lin(0.86f, 0.74f, 0.52f) : Lin(0.42f, 0.33f, 0.25f); }
            logMesh = mb.Mesh("log"); logMat = Mats.New(Color.white, 0.9f, 0, vcol: true); logMat.enableInstancing = true;
        }
        public static float logVol(Log L) => PI / 4 * L.dia * L.dia * L.len;
        void placeGroundLog(Log L) => L.m = Matrix4x4.TRS(new Vector3(L.x, heightAt(L.x, L.z) + L.dia / 2 + L.y, L.z), U.Yaw(L.yaw), new Vector3(L.dia, L.dia, L.len));
        Log newLog(float x, float z, float yaw, float len, float dia, int kind0, int trakt)
        {
            if (FLOGS.Count >= FLOG_MAX) return null;
            var L = new Log { i = FLOGS.Count, x = x, z = z, yaw = yaw, len = len, dia = dia, kind = kind0, trakt = trakt };
            FLOGS.Add(L); placeGroundLog(L); return L;
        }
        readonly List<Matrix4x4> logList = new List<Matrix4x4>();
        void DrawLogs() { logList.Clear(); foreach (var L in FLOGS) logList.Add(L.m); DrawList(logMesh, logMat, logList, true); }
        public struct LogSpec { public float len, dia; public int kind; }
        List<LogSpec> stemLogs(int i)
        {
            float H0 = ft.hgt[i], d0 = ft.d[i]; float dAt(float x) => d0 * Mathf.Pow(Mathf.Max(0, 1 - x / H0), 0.85f);
            var o = new List<LogSpec>(); float x0 = 0.4f;
            while (x0 < H0 - 2)
            {
                bool timber = dAt(x0 + 4.9f) >= 0.15f && x0 + 4.9f < H0; float len = timber ? 4.9f : 3.0f;
                if (dAt(x0 + len) < 0.06f || x0 + len > H0) break;
                o.Add(new LogSpec { len = len, dia = dAt(x0 + len / 2), kind = timber ? 0 : 1 }); x0 += len;
            }
            return o;
        }
        // a log laid on a pile of its own kind: five across, then layer on layer, all one way
        Log placeInPile(float sx, float sz, float yaw, LogSpec spec, int trakt)
        {
            var pile = FLOGS.Where(L => L.state == 0 && L.kind == spec.kind && hypot((L.ax ?? L.x) - sx, (L.az ?? L.z) - sz) < 2.5f).ToList();
            var first = pile.FirstOrDefault(); float ax = first != null ? (first.ax ?? first.x) : sx, az = first != null ? (first.az ?? first.z) : sz, yw = first != null ? (first.pyaw ?? first.yaw) : yaw;
            int n = pile.Count, row = n % 5, layer = n / 5; float off = new[] { 0, 1, -1, 2, -2 }[row] * 0.36f + (layer % 2 == 1 ? 0.18f : 0);
            var L = newLog(ax + Mathf.Cos(yw) * off, az - Mathf.Sin(yw) * off, yw, spec.len, spec.dia, spec.kind, trakt); if (L == null) return null;
            L.y = layer * 0.3f; L.ax = ax; L.az = az; L.pyaw = yw; placeGroundLog(L);
            return L;
        }

        // ---- cutting areas (trakter) ----
        [System.Serializable] public class Trakt { public int id, total, left; public string type, name; public float x, z, w, d, yaw, inWood; }
        public class ForestState { public List<Trakt> trakts = new List<Trakt>(); public int nextId = 1, felled; public float earned; public float[] delivered = new float[2]; public bool toldOutside; public float checkT; }
        public ForestState fst = new ForestState();
        static readonly string[] TRAKT_NAMES = { "Myrbacken", "Granåsen", "Tallmon", "Björkkärret", "Stenbacken", "Mossängen", "Kullen", "Rävberget", "Lillskogen", "Hultet" };
        static bool inTrakt(Trakt Tk, float x, float z) { float dx = x - Tk.x, dz = z - Tk.z, c = Mathf.Cos(Tk.yaw), s = Mathf.Sin(Tk.yaw), a = dx * c - dz * s, b = dx * s + dz * c; return Mathf.Abs(a) <= Tk.w / 2 && Mathf.Abs(b) <= Tk.d / 2; }
        Trakt traktOf(float x, float z) => fst.trakts.FirstOrDefault(Tk => inTrakt(Tk, x, z));
        static string traktName(Trakt Tk) => $"{(Tk.type == "gallring" ? "Gallring" : "Slutavverkning")} · {Tk.name}";
        Trakt postTrakt(string type)
        {
            var r = new Lcg((fst.nextId * 7919 + 13) % 2147483647);
            for (int t = 0; t < 200; t++)
            {
                float w = type == "gallring" ? 70 : 50, d = type == "gallring" ? 44 : 36, x = (r.Next() - 0.5f) * (2 * HALF - 70), z = (r.Next() - 0.5f) * (2 * HALF - 70);
                float near = 1e9f; foreach (var s in FSEGS) near = Mathf.Min(near, distSeg(x, z, s.x0, s.z0, s.x1, s.z1));
                if (near < d / 2 + 8 || near > 70) continue;
                if (x > LANDING.xMin - 40 && x < LANDING.xMax + 40 && z > LANDING.yMin - 40 && z < LANDING.yMax + 40) continue;
                if (fst.trakts.Any(o => hypot(o.x - x, o.z - z) < (o.w + w) / 2 + 10)) continue;
                var Tk = new Trakt { id = fst.nextId, type = type, x = x, z = z, w = w, d = d, yaw = r.Next() * PI, name = TRAKT_NAMES[(fst.nextId - 1) % TRAKT_NAMES.Length] };
                int n = 0;
                for (int i = 0; i < ft.n; i++) if (ft.alive[i] != 0 && ft.mark[i] == 0 && inTrakt(Tk, ft.x[i], ft.z[i]) && ft.d[i] >= 0.12f && (type == "slutavverkning" || (uint)(i * 2654435761u) % 100 < 34)) { ft.mark[i] = (byte)Tk.id; n++; }
                if (n < 12) { for (int i = 0; i < ft.n; i++) if (ft.mark[i] == Tk.id) ft.mark[i] = 0; continue; }
                Tk.total = n; fst.nextId++; fst.trakts.Add(Tk);
                return Tk;
            }
            fst.nextId++; return null;
        }
        int traktLeft(Trakt Tk) { int n = 0; for (int i = 0; i < ft.n; i++) if (ft.alive[i] != 0 && ft.mark[i] == Tk.id) n++; return n; }
        void updateTrakts(float dt)
        {
            fst.checkT -= dt; if (fst.checkT > 0) return; fst.checkT = 1;
            foreach (var Tk in fst.trakts.ToArray())
            {
                Tk.left = traktLeft(Tk); Tk.inWood = FLOGS.Where(L => L.trakt == Tk.id && L.state != 3).Sum(logVol);
                if (Tk.left == 0 && Tk.inWood < 0.01f)
                {
                    float bonus = Tk.type == "gallring" ? 1500 : 2500;
                    Profile.AddMoney(bonus); fst.earned += bonus;
                    Toast($"{traktName(Tk)} klar · +{kr(bonus)} i slutbonus", 4.2f);
                    fst.trakts.Remove(Tk);
                    var nt = postTrakt(rnd() < 0.5f ? "gallring" : "slutavverkning"); refreshRings();
                    if (nt != null) Toast($"Ny trakt på kartan: {traktName(nt)}", 3.2f);
                }
            }
        }
    }
}
