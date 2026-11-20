using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // The snow jobs: Paulus Hook (real streets of Jersey City, from OpenStreetMap) and Kvarnby (a made-up Swedish
    // village). Both share this: the ground laid out from the map's roads, sidewalks, yards, buildings and water,
    // snow on top of it (h = ground + snow), the loader's plow, snow falling through the shift, and the score:
    // how much of the streets is cleared. Data from StreamingAssets/data (exported from index.html).
    public partial class Game
    {
        public float[] gnd; public byte[] markS; public int[] roadCells; public float riverVol;
        Dictionary<string, object> snowMap; List<List<float[]>> waterNear;
        class SRoad { public float[] p; public float w, sw; public bool walk; public int off; }
        readonly List<SRoad> sroads = new List<SRoad>();

        void LoadSnowData()
        {
            var path = Path.Combine(Application.streamingAssetsPath, "data", VILLAGE ? "kvarnby.json" : "paulus_hook.json");
            var root = Json.O(Json.Parse(File.ReadAllText(path)));
            snowData = root;
            snowMap = Json.O(Json.Get(root, "map"));
            var water = Json.O(Json.Get(root, "water"));
            waterNear = new List<List<float[]>>();
            foreach (var pg in Json.A(Json.Get(water, "near"))) waterNear.Add(Json.A(pg).Select(Json.Floats).ToList());
            foreach (var ro in Json.A(Json.Get(snowMap, "roads")))
            {
                var r = Json.O(ro);
                sroads.Add(new SRoad { p = Json.Floats(Json.Get(r, "p")), w = Json.F(Json.Get(r, "w"), 9), sw = Json.F(Json.Get(r, "sw"), 3), walk = Json.Get(r, "walk") is bool b && b, off = Json.Get(r, "drive") is bool dv && dv ? 2 : Json.Get(r, "nocount") is bool nc && nc ? 1 : 0 });
            }
        }
        static bool inPolyXZ(float x, float z, float[] p)
        {
            bool c = false;
            for (int i = 0, j = p.Length - 2; i < p.Length; j = i, i += 2)
            { float xi = p[i], zi = p[i + 1], xj = p[j], zj = p[j + 1]; if ((zi > z) != (zj > z) && x < (xj - xi) * (z - zi) / (zj - zi) + xi) c = !c; }
            return c;
        }
        bool inWater(float x, float z) { foreach (var pg in waterNear) if (inPolyXZ(x, z, pg[0]) && !pg.Skip(1).Any(r => inPolyXZ(x, z, r))) return true; return false; }

        void genSnow()
        {
            gnd = new float[NV]; markS = new byte[NV]; var offRoad = new byte[NV];
            const float TILE = 8; int TN = Mathf.CeilToInt(SIZE / TILE) + 1; var tiles = new List<(SRoad r, int q)>[TN * TN];
            for (int t = 0; t < tiles.Length; t++) tiles[t] = new List<(SRoad, int)>();
            foreach (var r in sroads) for (int i = 0; i + 3 < r.p.Length; i += 2)
                {
                    float pad = r.w / 2 + 3.5f;
                    int a0 = clamp(Mathf.FloorToInt((Mathf.Min(r.p[i], r.p[i + 2]) - pad + HALF) / TILE), 0, TN - 1), a1 = clamp(Mathf.FloorToInt((Mathf.Max(r.p[i], r.p[i + 2]) + pad + HALF) / TILE), 0, TN - 1);
                    int b0 = clamp(Mathf.FloorToInt((Mathf.Min(r.p[i + 1], r.p[i + 3]) - pad + HALF) / TILE), 0, TN - 1), b1 = clamp(Mathf.FloorToInt((Mathf.Max(r.p[i + 1], r.p[i + 3]) + pad + HALF) / TILE), 0, TN - 1);
                    for (int b = b0; b <= b1; b++) for (int a = a0; a <= a1; a++) tiles[b * TN + a].Add((r, i));
                }
            for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++)
                {
                    int k = idx(i, j); float x = wx(i), z = wz(j);
                    if (inWater(x, z)) { kind[k] = 8; gnd[k] = -1.6f; continue; }
                    var list = tiles[clamp(Mathf.FloorToInt((z + HALF) / TILE), 0, TN - 1) * TN + clamp(Mathf.FloorToInt((x + HALF) / TILE), 0, TN - 1)];
                    float best = 1e9f; bool walk = false, verge = false; int off = 9;
                    foreach (var (r, q) in list)
                    {
                        float e = distSeg(x, z, r.p[q], r.p[q + 1], r.p[q + 2], r.p[q + 3]) - r.w / 2;
                        if (e < best) { best = e; walk = r.walk; }
                        if (e <= r.sw) verge = true;
                        if (!r.walk && e <= 0) off = Mathf.Min(off, r.off);
                    }
                    if (best <= 0 && !walk) { kind[k] = 1; gnd[k] = 0; if (off < 9) offRoad[k] = (byte)off; }
                    else if (verge) { kind[k] = 5; gnd[k] = 0.15f; }
                    else { kind[k] = 6; gnd[k] = 0.15f; }
                }
            foreach (var bo in Json.A(Json.Get(snowMap, "buildings")))
            {
                var b = Json.O(bo); var p = Json.Floats(Json.Get(b, "p")); bool depot = Json.S(Json.Get(b, "st")) == "depot";
                float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f; for (int q = 0; q < p.Length; q += 2) { x0 = Mathf.Min(x0, p[q]); x1 = Mathf.Max(x1, p[q]); z0 = Mathf.Min(z0, p[q + 1]); z1 = Mathf.Max(z1, p[q + 1]); }
                for (int j = Mathf.Max(0, Mathf.FloorToInt((z0 + HALF) / CS)); j <= Mathf.Min(N, Mathf.CeilToInt((z1 + HALF) / CS)); j++)
                    for (int i = Mathf.Max(0, Mathf.FloorToInt((x0 + HALF) / CS)); i <= Mathf.Min(N, Mathf.CeilToInt((x1 + HALF) / CS)); i++)
                        if (inPolyXZ(wx(i), wz(j), p)) { int k = idx(i, j); if (depot) { kind[k] = 1; gnd[k] = 0; markS[k] = 8; } else { kind[k] = 7; gnd[k] = 0.15f; } }
            }
            if (VILLAGE) VillageGround();
            MarkRailGround();
            var rc = new List<int>(); for (int k = 0; k < NV; k++) if (kind[k] == 1 && offRoad[k] == 0 && markS[k] != 8) rc.Add(k); roadCells = rc.ToArray();
            // snow: about 30 cm, drifted against the walls
            for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++)
                {
                    int k = idx(i, j); float x = wx(i), z = wz(j);
                    nz[k] = (Mathf.Sin(x * 1.7f + z * 0.9f) * 0.5f + Mathf.Sin(x * 0.4f - z * 1.3f) * 0.3f + rnd() * 0.4f + 0.4f) / 1.6f;
                    float snow = kind[k] == 8 || markS[k] >= 8 ? 0 : 0.3f + 0.05f * Mathf.Sin(x * 0.11f + 1) * Mathf.Cos(z * 0.13f) + 0.03f * rnd();
                    if (kind[k] != 7 && kind[k] != 8) { int near = 0; foreach (var o in new[] { 3, -3, 3 * ROW, -3 * ROW, 2, -2, 2 * ROW, -2 * ROW }) { int n = k + o; if (n >= 0 && n < NV && kind[n] == 7) near++; } snow += Mathf.Min(0.25f, near * 0.06f); }
                    if (markS[k] == 2) snow = Mathf.Min(snow, .12f);
                    h[k] = gnd[k] + snow;
                }
            System.Array.Copy(h, orig, NV); System.Array.Copy(gnd, hMin, NV); riverVol = 0;
        }

        // the snow job's colours: asphalt, sidewalks, winter lawns and the river, under snow that greys where worked
        void ShadeSnow(int k, float n, out float r, out float g, out float b)
        {
            int kd = kind[k]; float depth = h[k] - gnd[k];
            if (kd == 8) { r = 0.17f; g = 0.22f; b = 0.26f; }
            else if (kd == 1) { if (markS[k] == 8) { r = 0.40f + 0.035f * n; g = 0.41f + 0.035f * n; b = 0.42f + 0.035f * n; } else { r = 0.22f + 0.04f * n; g = 0.23f + 0.04f * n; b = 0.25f + 0.04f * n; } }
            else if (markS[k] == 7) { r = 0.68f; g = 0.80f; b = 0.88f; }
            else if (kd == 5) { r = 0.6f + 0.05f * n; g = 0.6f + 0.05f * n; b = 0.58f + 0.05f * n; }
            else { float v = 0.84f + 0.14f * n; r = 0.69f * v; g = 0.62f * v; b = 0.42f * v; }
            float cover = kd == 8 ? 0 : clamp(depth / 0.07f, 0, 1), worked = dist[k];
            float sr = lerp(0.95f, 0.83f, worked) - 0.03f * n, sg = lerp(0.97f, 0.85f, worked) - 0.03f * n, sb = lerp(1.0f, 0.9f, worked) - 0.02f * n;
            if (kd == 1) { sr *= .938f; sg *= .951f; sb *= .96f; } // packed-looking road surface reads under fresh snow
            r = lerp(r, sr, cover); g = lerp(g, sg, cover); b = lerp(b, sb, cover);
            if (depth > 0.01f && depth < 0.07f && kd == 1) { r *= 0.85f; g *= 0.86f; b *= 0.9f; } // slush film
            if (saltMap != null && saltMap[k] > 0.02f) { float sa = Mathf.Min(1, saltMap[k] * 2); if (depth < 0.07f && kd < 7) { r *= 1 - 0.28f * sa; g *= 1 - 0.25f * sa; b *= 1 - 0.18f * sa; } else { r = lerp(r, 0.74f, 0.4f * sa); g = lerp(g, 0.73f, 0.4f * sa); b = lerp(b, 0.72f, 0.4f * sa); } }
            if (gradeView && kd == 1) { if (depth > 0.06f) { r = lerp(r, 0.9f, 0.45f); g = lerp(g, 0.3f, 0.45f); b = lerp(b, 0.25f, 0.45f); } else { r = lerp(r, 0.35f, 0.45f); g = lerp(g, 0.75f, 0.45f); b = lerp(b, 0.35f, 0.45f); } }
        }

        // ---- the buildings, from their footprints: walls and a flat roof (a pitched one in the village) ----
        static readonly Dictionary<string, int> STYLE_COL = new Dictionary<string, int> { { "shop", 0xd9c9a8 }, { "yellow", 0xe0c068 }, { "white", 0xece8df }, { "ochre", 0xc9963f }, { "fire", 0xa9472f }, { "brick", 0x8e4a35 }, { "church", 0xf1eee6 }, { "tower", 0x9aa0a6 }, { "red", 0x8e2b22 }, { "depot", 0x6f767c }, { "grey", 0x8d9196 }, { "green", 0x56645c } };
        void buildCity()
        {
            var roofSnow = Mats.Std(0xf4f6f8, 0.8f);
            var walls = new Dictionary<int, MB>(); var roofs = new MB();
            void Extrude(float[] p, float y0, float y1, int col)
            {
                if (!walls.TryGetValue(col, out var mb)) walls[col] = mb = new MB();
                int n = p.Length / 2; float area = 0; for (int i = 0, j = n - 1; i < n; j = i++) area += p[2 * j] * p[2 * i + 1] - p[2 * i] * p[2 * j + 1];
                bool ccw = area > 0; // in x-z seen from above
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    Vector3 a = new Vector3(p[2 * j], y0, p[2 * j + 1]), b = new Vector3(p[2 * i], y0, p[2 * i + 1]); if (!ccw) { var t = a; a = b; b = t; }
                    var nrm = Vector3.Cross(Vector3.up, b - a).normalized;
                    mb.Quad(a, b, b + Vector3.up * (y1 - y0), a + Vector3.up * (y1 - y0), -nrm);
                }
                // the roof: ear-clipped footprint, with snow on it
                var idxs = Enumerable.Range(0, n).ToList(); if (!ccw) idxs.Reverse(); int baseV = roofs.V.Count;
                for (int q = 0; q < n; q++) { roofs.V.Add(new Vector3(p[2 * q], y1, p[2 * q + 1])); roofs.N.Add(Vector3.up); roofs.C.Add(Color.white); roofs.UV.Add(Vector2.zero); }
                int guard = 0;
                while (idxs.Count > 2 && guard++ < 1000)
                {
                    bool clipped = false;
                    for (int q = 0; q < idxs.Count; q++)
                    {
                        int ia = idxs[(q + idxs.Count - 1) % idxs.Count], ib = idxs[q], ic = idxs[(q + 1) % idxs.Count];
                        Vector2 A2 = new Vector2(p[2 * ia], p[2 * ia + 1]), B2 = new Vector2(p[2 * ib], p[2 * ib + 1]), C2 = new Vector2(p[2 * ic], p[2 * ic + 1]);
                        if ((B2.x - A2.x) * (C2.y - A2.y) - (B2.y - A2.y) * (C2.x - A2.x) <= 0) continue;
                        bool inside = false;
                        foreach (var o in idxs) { if (o == ia || o == ib || o == ic) continue; var P2 = new Vector2(p[2 * o], p[2 * o + 1]); if (InTri(P2, A2, B2, C2)) { inside = true; break; } }
                        if (inside) continue;
                        roofs.Tri(baseV + ia, baseV + ic, baseV + ib); idxs.RemoveAt(q); clipped = true; break;
                    }
                    if (!clipped) break;
                }
            }
            var town = Models.Instance(SnowTownModel);
            if (town) SetupTown(town);
            else foreach (var bo in Json.A(Json.Get(snowMap, "buildings")))
            {
                var b = Json.O(bo); var p = Json.Floats(Json.Get(b, "p")); string st = Json.S(Json.Get(b, "st")); float hgt = Json.F(Json.Get(b, "h"), 10);
                int col = st != null && STYLE_COL.TryGetValue(st, out var c) ? c : new[] { 0x8d8780, 0x9c958b, 0x7d7a76, 0xa39a8e, 0x6f6a66 }[Mathf.Abs((Json.S(Json.Get(b, "n")) ?? "").GetHashCode()) % 5];
                if (st == "depot") continue; // the depot's floor is a yard the machines drive in
                Extrude(p, 0.1f, hgt, col);
                AddBuildingBox(p);
            }
            if (!town) foreach (var po in Json.A(Json.Get(snowMap, "parts")) ?? new List<object>())
            {
                var b = Json.O(po); var p = Json.Floats(Json.Get(b, "p")); Extrude(p, Json.F(Json.Get(b, "b")), Json.F(Json.Get(b, "h"), 20), 0x7d848c);
            }
            foreach (var kv in walls) kv.Value.Obj(Mats.Std(kv.Key, 0.85f), world, "walls");
            if (!town) roofs.Obj(roofSnow, world, "roofs");
            // the river and the land beyond the mapped square
            var rv = new MB(); rv.Ground(1400, 1400); rv.Obj(Mats.Std(VILLAGE ? 0x4c5d66 : 0x5d6b76, VILLAGE ? 0.35f : 0.85f), world, "river").transform.position = new Vector3(0, -0.9f, 0);
            void Grid(float ext, float stp, float hole)
            {
                int n = Mathf.RoundToInt(2 * ext / stp); var mb = new MB();
                for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++) { float x = -ext + i * stp, z = -ext + j * stp; bool w = inWater(clamp(x, -HALF + 1, HALF - 1), clamp(z, -HALF + 1, HALF - 1)); mb.V.Add(new Vector3(x, w ? -1.2f : 0.42f, z)); mb.N.Add(Vector3.up); mb.UV.Add(Vector2.zero); mb.C.Add(Color.white); }
                for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { float x0 = -ext + i * stp, z0 = -ext + j * stp; if (x0 >= -hole - 1e-4f && x0 + stp <= hole + 1e-4f && z0 >= -hole - 1e-4f && z0 + stp <= hole + 1e-4f) continue; int a = j * (n + 1) + i; mb.Tri(a, a + n + 1, a + 1); mb.Tri(a + 1, a + n + 1, a + n + 2); }
                var m = mb.Mesh("snow land"); m.RecalculateNormals(); MB.Obj(m, Mats.Std(0xeef2f6, 0.9f), world, "land");
            }
            Grid(HALF + 60, 2, HALF);
            Grid(HALF + 240, 10, HALF + 60);
        }
        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y), d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y), d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0; return !(neg && pos);
        }
        readonly List<float[]> cityPolys = new List<float[]>();
        void AddBuildingBox(float[] p) => cityPolys.Add(p);
        bool cityHit(float px, float pz, float r)
        {
            if (TownObstacle(px, pz, r)) return true;
            int ci = clamp(Mathf.RoundToInt((px + HALF) / CS), 0, N), cj = clamp(Mathf.RoundToInt((pz + HALF) / CS), 0, N);
            int rr = Mathf.CeilToInt(r / CS);
            for (int dj = -rr; dj <= rr; dj += Mathf.Max(1, rr)) for (int di = -rr; di <= rr; di += Mathf.Max(1, rr)) { int i = clamp(ci + di, 0, N), j = clamp(cj + dj, 0, N); int k = idx(i, j); if (kind[k] == 7 || kind[k] == 8) return true; }
            return false;
        }

        // Solve movement and tool contact together; neither may jump across the intake at low frame rates.
        int SnowToolSteps(float speed,float dt) => Mathf.Max(1,Mathf.CeilToInt((Mathf.Abs(speed)+2)*dt/(CS*.26f)));

        // A rotary intake can only consume its discharge rate in steady state. Sample the whole mouth ahead of it.
        float SnowFeedSpeed(Vector3 mouth, Vector3 forward, Vector3 across, float width, float rate, float buffered, float capacity)
        {
            if (buffered > capacity*.84f) return 0; // finish the row before advancing the mouth
            float depth=0, front=CS*.35f;
            for (int i=0;i<5;i++)
            {
                var p=mouth+across*((i-2)*width*.20f)+forward*front;
                var ahead=p+forward*(CS*.65f);
                depth+=Mathf.Max(0,Mathf.Max(heightAt(p.x,p.z),heightAt(ahead.x,ahead.z))-p.y);
            }
            if (depth<.05f) return float.PositiveInfinity;
            return rate*.84f / (width * depth / 5);
        }

        float snowTyreSupport(float x, float z)
        {
            float ground = sampleAt(gnd, x, z);
            return ground + 0.15f * Mathf.Max(0, heightAt(x, z) - ground);
        }

        // ---- the plow on the loader ----
        public const float PLOW_Z = 0.95f; public float plowHW = 1.72f, plowAng = 0.3f; bool plowFloat, plowRest;
        void plowWork(float dt, Inp inp)
        {
            var L = loader; var P = L.plow;
            float edgeGap() { float u = -9; foreach (var lx in new[] { -plowHW, 0, plowHW }) { var w = P.TransformPoint(new Vector3(lx, -0.35f, PLOW_Z)); u = Mathf.Max(u, sampleAt(gnd, w.x, w.z) - w.y); } return u; }
            // float on the pavement like the bucket does
            if (inp.up > 0) plowFloat = false;
            float g0 = edgeGap(); if (g0 > -0.03f) plowFloat = true;
            for (int it = 0; g0 > 0.015f && it < 60 && L.a < 0.95f; it++) { L.a = Mathf.Min(0.95f, L.a + 0.01f); setArm(); g0 = edgeGap(); }
            if (plowFloat && inp.up == 0) for (int it = 0; g0 < -0.02f && it < 60 && L.a > -0.63f; it++) { L.a = Mathf.Max(-0.63f, L.a - 0.005f); setArm(); g0 = edgeGap(); }
            plowRest = edgeGap() > -0.03f;
            if (L.v <= 0.05f) { UpdateBladeSnowVisual(); return; }
            var e1 = P.TransformPoint(new Vector3(-plowHW, -0.35f, PLOW_Z)); var e2 = P.TransformPoint(new Vector3(plowHW, -0.35f, PLOW_Z));
            var pf = P.TransformDirection(Vector3.forward); pf.y = 0; pf.Normalize();
            float ux = e2.x - e1.x, uz = e2.z - e1.z, len = hypot(ux, uz), dx = ux / len, dz = uz / len, hx = Mathf.Sin(L.yaw), hz = Mathf.Cos(L.yaw);
            float lead = (e2.x - e1.x) * hx + (e2.z - e1.z) * hz;
            float sx = Mathf.Abs(lead) < 0.25f ? 0 : (lead > 0 ? -dx : dx), sz = Mathf.Abs(lead) < 0.25f ? 0 : (lead > 0 ? -dz : dz);
            float travel = Mathf.Abs(L.v) * dt, dFront = 0.6f + travel, pad = 1 + travel;
            int i0 = clamp(Mathf.FloorToInt((Mathf.Min(e1.x, e2.x) - pad + HALF) / CS), 3, N - 3), i1 = clamp(Mathf.CeilToInt((Mathf.Max(e1.x, e2.x) + pad + HALF) / CS), 3, N - 3);
            int j0 = clamp(Mathf.FloorToInt((Mathf.Min(e1.z, e2.z) - pad + HALF) / CS), 3, N - 3), j1 = clamp(Mathf.CeilToInt((Mathf.Max(e1.z, e2.z) + pad + HALF) / CS), 3, N - 3);
            RollPlowSnow(e1,e2,sx,sz,hx,hz,travel);
            float pushed = 0;
            int sw = i1 - i0 + 1; var snap = new float[sw * (j1 - j0 + 1)];
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) snap[(j - j0) * sw + i - i0] = h[j * ROW + i];
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                {
                    int k = j * ROW + i; if (kind[k] >= 7) continue;
                    float x = wx(i), z = wz(j), rx = x - e1.x, rz = z - e1.z, t = (rx * dx + rz * dz) / len, d = rx * pf.x + rz * pf.z;
                    if (t < 0 || t > 1 || d < -0.1f || d > dFront) continue;
                    float floor = plowRest ? hMin[k] : Mathf.Max(lerp(e1.y, e2.y, t), hMin[k]), ex = snap[(j - j0) * sw + i - i0] - floor;
                    if (ex <= 0.004f) continue;
                    float cut = ex;
                    if (CrossesRinkBoard(L.x, L.z, x, z)) continue;
                    h[k] -= cut; disturb(k); Sfx.push += cut * A;
                    if (sx == 0 && sz == 0) { float lat = (t - 0.5f) * 2, side = Mathf.Abs(lat) > 0.4f ? lat * 1.2f : 0; pushTo(x, z, x + dx * side + pf.x * 1.3f, z + dz * side + pf.z * 1.3f, cut * A, -1); }
                    else
                    {
                        // Start at the contact point. Each band moves toward the discharge end as the loader drives.
                        float along = lead > 0 ? t : 1-t;
                        bladeSnow[Mathf.Min(bladeSnow.Length-2, Mathf.FloorToInt(along*(bladeSnow.Length-1)))]+=cut*A;
                    }
                    pushed += cut * A;
                }
            UpdateBladeSnowVisual();
            moved += pushed;
            if (pushed > 0) L.v *= Mathf.Max(0.994f, 1 / (1 + pushed * 0.018f));
        }

        // Fractional advection of snow along the mouldboard. The last band is the outlet.
        readonly float[] bladeSnow = new float[10];
        int bladeDirection;
        Transform[] bladeSnowVisual;
        void UpdateBladeSnowVisual()
        {
            if (bladeSnowVisual == null)
            {
                var mesh = new MB().Sphere(1, 10, 6).Mesh("rolling snow");
                var mat = Mats.Std(0xe5eff9, .93f);
                bladeSnowVisual = new Transform[bladeSnow.Length];
                for (int i=0;i<bladeSnow.Length;i++)
                    bladeSnowVisual[i] = MB.Obj(mesh,mat,loader.plow,"snow against blade",false).transform;
            }
            for (int i=0;i<bladeSnow.Length;i++)
            {
                var tr = bladeSnowVisual[i];
                bool visible = bladeSnow[i] > .003f;
                if (tr.gameObject.activeSelf != visible) tr.gameObject.SetActive(visible);
                if (!visible) continue;
                float roll = Mathf.Min(.53f, Mathf.Sqrt(bladeSnow[i])*.52f);
                float x = Mathf.Lerp(-plowHW,plowHW,i/(float)(bladeSnow.Length-1))*bladeDirection;
                tr.localPosition = new Vector3(x,-.29f+roll*.45f,PLOW_Z+.08f+roll*.33f);
                tr.localScale = new Vector3(plowHW/(bladeSnow.Length-1)*1.07f,roll*.72f,roll);
            }
        }
        void RollPlowSnow(Vector3 a,Vector3 b,float sx,float sz,float hx,float hz,float travel)
        {
            if (sx == 0 && sz == 0) { DropBladeSnow(); return; }
            int direction = Vector3.Dot(b-a,new Vector3(sx,0,sz)) > 0 ? 1 : -1;
            if (bladeDirection != 0 && bladeDirection != direction) System.Array.Reverse(bladeSnow);
            bladeDirection = direction;
            float fraction = Mathf.Clamp01(travel*.9f*(bladeSnow.Length-1)/plowHW/2);
            float released = AdvanceBladeSnow(bladeSnow,fraction);
            if (released <= 0) return;
            var tip = direction > 0 ? b : a;
            float offset = CS*1.25f+.18f;
            DepositWindrow(tip.x,tip.z,tip.x+sx*offset,tip.z+sz*offset,hx,hz,0,1.35f,released);
        }
        static float AdvanceBladeSnow(float[] bands,float fraction)
        {
            float outlet = bands[bands.Length-1]*fraction;
            for (int i=bands.Length-1;i>0;i--) bands[i]+=(bands[i-1]-bands[i])*fraction;
            bands[0]*=1-fraction;
            return outlet;
        }
        void DropBladeSnow()
        {
            if (bladeDirection==0) return;
            for(int i=0;i<bladeSnow.Length;i++)
            {
                if(bladeSnow[i]<=0) continue;
                float lateral = Mathf.Lerp(-plowHW,plowHW,i/(float)(bladeSnow.Length-1))*bladeDirection;
                var p=loader.plow.TransformPoint(new Vector3(lateral,-.35f,PLOW_Z+.55f));
                depositAt(p.x,p.z,bladeSnow[i]); bladeSnow[i]=0;
            }
            bladeDirection=0;
        }
        void DepositWindrow(float x,float z,float bx,float bz,float hx,float hz,float offset,float length,float volume)
        {
            int n=0;
            for (int p=0;p<5;p++)
                if (WindrowTarget(x,z,bx-hx*(offset+length*p/4),bz-hz*(offset+length*p/4))) n++;
            if (n==0) { depositAt(x,z,volume); return; }
            for (int p=0;p<5;p++)
            {
                float d=offset+length*p/4, tx=bx-hx*d, tz=bz-hz*d;
                if (WindrowTarget(x,z,tx,tz)) depositAt(tx,tz,volume/n);
            }
        }
        internal bool TestWindrow()
        {
            const float x=115, z=139, vol=.38f;
            var (i0,i1,j0,j1)=relaxBox(x,z,8);
            void Reset()
            {
                for(int j=j0;j<=j1;j++) for(int i=i0;i<=i1;i++)
                { int k=idx(i,j); h[k]=gnd[k]; dirtyCell(k); }
            }
            (float peak,float volume) Measure()
            {
                float peak=0,sum=0;
                for(int j=j0;j<=j1;j++) for(int i=i0;i<=i1;i++)
                { int k=idx(i,j); float d=h[k]-gnd[k]; peak=Mathf.Max(peak,d); sum+=d*A; }
                return (peak,sum);
            }
            Reset();
            depositAt(x,z+1,vol);
            var point=Measure();
            Reset();
            DepositWindrow(x,z,x,z+1,1,0,0,2,vol);
            var apron=Measure();
            Debug.Log($"TEST windrow: peak {point.peak:F2} -> {apron.peak:F2} m, retained {apron.volume:F3} m3");
            var bands=new float[10]; bands[0]=vol;
            float early=AdvanceBladeSnow(bands,.35f), released=0;
            for(int i=0;i<60;i++) released+=AdvanceBladeSnow(bands,.35f);
            return early==0 && released>vol*.98f && apron.peak < point.peak*.75f && Mathf.Abs(apron.volume-vol)<.001f;
        }
        bool WindrowTarget(float x,float z,float tx,float tz)
        {
            int i=clamp(Mathf.RoundToInt((tx+HALF)/CS),3,N-3), j=clamp(Mathf.RoundToInt((tz+HALF)/CS),3,N-3);
            return kind[idx(i,j)]!=7 && !CrossesRinkBoard(x,z,tx,tz);
        }

        // ---- the shift: snow keeps falling; the streets cleared is the score ----
        public class ShiftState { public float clock = 4 * 60, earned, snowRate = 0.012f; public bool over, started; public int n = 1; }
        public ShiftState shift = new ShiftState();
        float clearedT, cleared;
        public float streetsCleared()
        {
            if (time - clearedT < 1 && clearedT > 0) return cleared;
            clearedT = time; int ok = 0; foreach (var k in roadCells) if (h[k] - gnd[k] < 0.06f) ok++;
            return cleared = roadCells.Length > 0 ? (float)ok / roadCells.Length : 0;
        }
        int snowRow, snowRefreshStart, snowRefreshCount;
        float snowRefreshAt;
        void RefreshSnowfallRows()
        {
            if (snowRefreshCount == 0 || time < snowRefreshAt) return;
            int last = snowRefreshStart + snowRefreshCount - 1;
            RefreshTerrain(0, N, snowRefreshStart, Mathf.Min(last, N));
            if (last > N) RefreshTerrain(0, N, 0, last - (N + 1));
            snowRefreshCount = 0;
            snowRefreshAt = time + .075f;
        }
        public void TestClearedReset() => clearedT = 0;
        public bool TestPlowRest() => plowRest;
        void updateShift(float dt)
        {
            if (!shift.started) { if (!Hud.I.HasPanel("day")) Hud.I.Panel("day", VILLAGE ? $"Kvarnby · pass {shift.n}" : $"Paulus Hook · pass {shift.n}", new[] { VILLAGE ? "Det har snöat i natt. Röj snön på byns gator innan folk ska till jobbet klockan sju." : "Snöstorm i Jersey City. Röj gatorna innan rusningen klockan sju." }, null, ("Börja passet", () => { shift.started = true; }, true)); return; }
            if (shift.over) return;
            shift.clock += dt * 0.5f;
            // the snow keeps coming: a sweep of rows tops the open ground up a little each frame
            float add = shift.snowRate * dt * 4;
            for (int r = 0; r < 4; r++)
            {
                snowRow = (snowRow + 1) % (N + 1); int j = snowRow;
                for (int i = 0; i <= N; i++) { int k = j * ROW + i; if (kind[k] >= 7 || markS[k] == 8 || markS[k] == 2) continue; h[k] += add * (0.8f + 0.4f * nz[k]); }
                // Do not merge a snowfall row on the other side of the map into the working blade's dirty box.
                if (snowRefreshCount == 0) snowRefreshStart = j;
                snowRefreshCount++;
            }
            if (shift.clock >= 7 * 60) endShift();
        }
        void endShift()
        {
            shift.over = true; float c = streetsCleared(), pay = Mathf.Round(c * c * (VILLAGE ? 9000 : 12000) / 50) * 50;
            Profile.AddMoney(pay); shift.earned += pay;
            Hud.I.Panel("summary", $"Passet slut · {(VILLAGE ? "Kvarnby" : "Paulus Hook")}", null, new[] { ("Plogade gator", $"{Mathf.RoundToInt(c * 100)} %"), ("Flyttad snö", $"{moved:0} m³"), ("Betalt", kr(pay)), ("Kontot", kr(Profile.Wallet)) },
                ("Nytt pass", () => { shift.n++; shift.clock = 4 * 60; shift.over = false; shift.started = false; }, true));
            Save.Write(this);
        }
    }
}
