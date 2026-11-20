using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // Granbacka: gravel roads for the municipality. Each morning jobs are posted: potholes to fill and ruts to level.
    // Close the stretch off with cones at both ends, do the work with the road gravel (vägrus) from the heap, take the
    // cones back, get paid. The roads are hard (orig is the built surface, hMin never lies above it), so a pothole is a
    // dip in hMin and only loose gravel moves. The day ends parked in the machine hall; seasons of five days.
    public partial class Game
    {
        public const int GRAVEL = 8;
        class RRoad { public string n; public float w; public Vector2[] p; public bool yard; }
        static RRoad Rd(string n, float w, bool yard, params float[] xz) { var p = new Vector2[xz.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new Vector2(xz[2 * i], xz[2 * i + 1]); return new RRoad { n = n, w = w, p = p, yard = yard }; }
        static readonly RRoad[] RROADS = {
            Rd("Granbackavägen", 5.6f, false, -330, 48, -250, 42, -210, 40, -160, 30, -110, 36, -55, 32, -20, 22, 12, 14, 44, 12, 78, 22, 104, 14, 150, 2, 210, -6, 240, -12, 330, -22),
            Rd("Skogsvägen", 4.6f, false, -20, 22, -24, -12, -12, -48, -20, -82, -38, -110, -46, -150, -40, -210, -54, -262, -50, -330),
            Rd("Myrvägen", 4.6f, false, 78, 22, 86, 52, 80, 84, 92, 112, 96, 150, 88, 210, 84, 262, 80, 330),
            Rd("Östbyvägen", 4.4f, false, 240, -12, 236, -60, 250, -110, 242, -168),
            Rd("Grustagsvägen", 5.0f, false, -250, 42, -246, 0, -238, -36),
            Rd("Sörbyvägen", 4.4f, false, -160, 30, -176, 90, -168, 150, -170, 214),
            Rd("Kärrvägen", 4.4f, false, 88, 210, 30, 222, -40, 214, -110, 230, -170, 214),
            Rd("Gårdsvägen", 4.2f, false, -55, 32, -62, 62, -82, 84, -98, 92),
            Rd("Ängsvägen", 4.4f, false, 92, 112, 60, 128, 20, 140, -30, 136, -70, 118, -82, 84),
            Rd("Tjärnvägen", 4.0f, false, -20, -82, 10, -95, 45, -100, 72, -118),
            Rd("Västra vägen", 4.2f, false, -160, 30, -150, -10, -156, -50, -140, -84),
            Rd("Sågverksvägen", 4.4f, false, 150, 2, 140, -40, 150, -92, 162, -150, 152, -208),
            Rd("Maskinhallen", 6, true, 44, 12, 46, -12),
        };
        class RSeg { public RRoad R; public float x0, z0, x1, z1, hw; }
        static List<RSeg> RSEGS; static Dictionary<int, List<RSeg>> rTiles; const int RT = 20; static readonly int RTN = Mathf.CeilToInt(700f / RT);
        static int rTileOf(float x, float z) => Mathf.FloorToInt((x + 350) / RT) * RTN + Mathf.FloorToInt((z + 350) / RT);
        static void InitRoads()
        {
            if (RSEGS != null) return;
            RSEGS = new List<RSeg>(); rTiles = new Dictionary<int, List<RSeg>>();
            foreach (var R in RROADS) for (int q = 0; q + 1 < R.p.Length; q++) RSEGS.Add(new RSeg { R = R, x0 = R.p[q].x, z0 = R.p[q].y, x1 = R.p[q + 1].x, z1 = R.p[q + 1].y, hw = R.w / 2 });
            foreach (var sg in RSEGS)
            {
                float reach = sg.hw + 6, x0 = Mathf.Min(sg.x0, sg.x1) - reach, x1 = Mathf.Max(sg.x0, sg.x1) + reach, z0 = Mathf.Min(sg.z0, sg.z1) - reach, z1 = Mathf.Max(sg.z0, sg.z1) + reach;
                for (int tx = Mathf.FloorToInt((x0 + 350) / RT); tx <= Mathf.FloorToInt((x1 + 350) / RT); tx++) for (int tz = Mathf.FloorToInt((z0 + 350) / RT); tz <= Mathf.FloorToInt((z1 + 350) / RT); tz++)
                    { int key = tx * RTN + tz; if (!rTiles.TryGetValue(key, out var L)) rTiles[key] = L = new List<RSeg>(); L.Add(sg); }
            }
        }
        static readonly List<RSeg> NO_SEGS = new List<RSeg>();
        static List<RSeg> segsNear(float x, float z) => rTiles.TryGetValue(rTileOf(x, z), out var L) ? L : NO_SEGS;
        public static readonly Rect YARD = Rect.MinMaxRect(30, -42, 62, -12), PIT2 = Rect.MinMaxRect(-262, -72, -224, -36);
        public static readonly Vector4 HALL = new Vector4(50, -31, 9, 13); // x, z, w, d
        static readonly Vector4 HEAP = new Vector4(36, -21, 2.3f, 2.6f), HEAP2 = new Vector4(-246, -56, 2.8f, 3.4f); // x, z, h, s
        class RHouse { public float x, z, yaw, w, d, h; public int col; public bool chim, barn; }
        static RHouse Hs(float x, float z, float yaw, float w, float d, float h, int col, bool chim = false, bool barn = false) => new RHouse { x = x, z = z, yaw = yaw, w = w, d = d, h = h, col = col, chim = chim, barn = barn };
        static readonly RHouse[] RHOUSES = {
            Hs(-62, 2, 0.1f, 10, 7, 3.4f, 0x8e2b22, true), Hs(-106, 78, 0.45f, 11, 7.5f, 3.6f, 0xd9b45a, true), Hs(-98, 114, -0.2f, 17, 10, 4.4f, 0x7c2a20, false, true), Hs(104, 40, -0.15f, 9.5f, 7, 3.3f, 0x8e2b22, true),
            Hs(106, 78, 1.45f, 7, 5.5f, 2.8f, 0x8e2b22), Hs(-2, -22, 0.05f, 8, 6, 3, 0xe8e4da, true), Hs(-122, -96, 0.3f, 10.5f, 7.5f, 3.5f, 0x8e2b22, true), Hs(-158, -106, -0.1f, 16, 9.5f, 4.2f, 0x7c2a20, false, true),
            Hs(168, -108, 0.2f, 14, 8, 4, 0x6b4a33, false, true), Hs(82, -100, -0.6f, 7, 5.5f, 2.8f, 0x8e2b22, true), Hs(20, 158, 0, 9, 7, 3.2f, 0xe8e4da, true), Hs(-32, 154, 0.05f, 10, 7, 3.3f, 0x8e2b22, true),
            Hs(172, 24, -0.1f, 8.5f, 7, 3.2f, 0xd9b45a, true), Hs(222, -176, 0.25f, 10, 7, 3.4f, 0x8e2b22, true), Hs(262, -160, -0.35f, 9, 7, 3.3f, 0xe8e4da, true), Hs(258, -192, 0.1f, 8.5f, 6.5f, 3.1f, 0xd9b45a, true),
            Hs(226, -206, -0.1f, 16, 9.5f, 4.2f, 0x7c2a20, false, true), Hs(-198, 118, 1.4f, 10.5f, 7.5f, 3.5f, 0x8e2b22, true), Hs(-204, 152, 1.5f, 15, 9, 4.2f, 0x7c2a20, false, true), Hs(30, 240, 0.1f, 9, 7, 3.2f, 0x8e2b22, true),
            Hs(-60, 236, -0.05f, 9.5f, 7, 3.3f, 0xd9b45a, true), Hs(-120, 252, 0.2f, 8, 6, 3, 0xe8e4da, true), Hs(-222, -52, 0.1f, 7, 5, 3, 0x56645c),
        };
        static readonly Vector3 LAKE = new Vector3(104, -134, 24);
        static float lakeR(float a) => LAKE.z * (1 + 0.12f * Mathf.Sin(3 * a + 0.7f) + 0.07f * Mathf.Sin(5 * a + 2));
        static float lakeDist(float x, float z) => hypot(x - LAKE.x, z - LAKE.y) - lakeR(Mathf.Atan2(z - LAKE.y, x - LAKE.x));
        static float rGround(float x, float z) => 1.4f * Mathf.Sin(x * 0.019f + 0.6f) * Mathf.Cos(z * 0.015f - 0.3f) + 0.8f * Mathf.Sin((x - z) * 0.027f + 2.1f) + 0.45f * Mathf.Sin(z * 0.052f + x * 0.011f + 1.2f);
        static float YARD_Y => rGround(YARD.center.x, YARD.center.y);
        static float PIT2_Y => rGround(PIT2.center.x, PIT2.center.y);
        static float lakeY = float.NaN;
        static float LAKE_Y { get { if (float.IsNaN(lakeY)) { float m = 1e9f; for (float a = 0; a < 6.28f; a += 0.1f) { float r = lakeR(a) + 10; m = Mathf.Min(m, rGround(LAKE.x + Mathf.Cos(a) * r, LAKE.y + Mathf.Sin(a) * r)); } lakeY = m - 0.35f; } return lakeY; } }
        float woods(float x, float z)
        {
            float n = 0.55f * Mathf.Sin(x * 0.043f + 1.3f) * Mathf.Cos(z * 0.047f - 0.4f) + 0.3f * Mathf.Sin(x * 0.11f - z * 0.08f + 0.5f);
            float north = clamp((-z - 30) / 25, 0, 1), edge = clamp((Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) - (HALF - 32)) / 18, 0, 1);
            float w = Mathf.Max(north, edge) + n * 0.45f - 0.3f;
            if (x > -50 && x < 75 && z > 42 && z < 128) w -= 0.9f;
            if (hypot(x + 92, z - 94) < 36 || hypot(x + 140, z + 98) < 34) w -= 1;
            if (hypot(x - 152, z + 108) < 30) w -= 1;
            if (x > PIT2.xMin - 14 && x < PIT2.xMax + 14 && z > PIT2.yMin - 14 && z < PIT2.yMax + 14) w -= 1.2f;
            if (hypot(x - 242, z + 182) < 40) w -= 1;
            if (x > -165 && x < 85 && z > 150 && z < 212) w -= 0.9f;
            if (lakeDist(x, z) < 7) w -= 1;
            if (x > YARD.xMin - 16 && x < YARD.xMax + 16 && z > YARD.yMin - 16 && z < YARD.yMax + 16) w -= 1.2f;
            foreach (var H in RHOUSES) if (hypot(x - H.x, z - H.z) < 16 + H.w / 2) w -= 1;
            return w;
        }
        // the built surface at (x, z) and its kind: 0 grass, 1 road, 2 forest floor, 3 the yard, 4 the lake bed
        float ruralSurface(float x, float z, out int rk)
        {
            float g = rGround(x, z), ld = lakeDist(x, z);
            if (ld < 12) { if (ld < 0) { rk = 4; return LAKE_Y - 0.25f - Mathf.Min(1.8f, -ld * 0.2f); } g = lerp(LAKE_Y + 0.2f, g, sstep(ld / 12)); }
            float yd = hypot(Mathf.Max(YARD.xMin - x, Mathf.Max(x - YARD.xMax, 0)), Mathf.Max(YARD.yMin - z, Mathf.Max(z - YARD.yMax, 0)));
            if (yd < 14) g = lerp(YARD_Y, g, sstep(yd / 14));
            float pd = hypot(Mathf.Max(PIT2.xMin - x, Mathf.Max(x - PIT2.xMax, 0)), Mathf.Max(PIT2.yMin - z, Mathf.Max(z - PIT2.yMax, 0)));
            if (pd < 14) g = lerp(PIT2_Y, g, sstep(pd / 14));
            float best = 1e9f, dd = 0; RSeg bs = null;
            foreach (var s in segsNear(x, z)) { float d = distSeg(x, z, s.x0, s.z0, s.x1, s.z1); if (d - s.hw < best) { best = d - s.hw; dd = d; bs = s; } }
            if (yd == 0 || pd == 0) { rk = 3; return g + 0.08f; }
            if (bs == null) { rk = woods(x, z) > 0 ? 2 : 0; return g + 0.035f * Mathf.Sin(x * 1.3f + z * 0.7f) * Mathf.Sin(z * 1.1f - x * 0.4f); }
            if (best <= 0) { rk = bs.R.yard ? 3 : 1; return g + 0.14f + (bs.R.yard ? 0 : 0.05f * (1 - (dd / bs.hw) * (dd / bs.hw))) + 0.008f * Mathf.Sin(x * 2.7f + z * 1.9f) * Mathf.Sin(z * 3.1f - x * 1.3f); }
            float bump = 0.035f * Mathf.Sin(x * 1.3f + z * 0.7f) * Mathf.Sin(z * 1.1f - x * 0.4f), y;
            if (best < 0.6f) y = g + 0.14f - best * 0.15f;
            else if (best < 2.8f && !bs.R.yard) y = g + 0.05f - 0.4f * Mathf.Sin(PI * (best - 0.6f) / 2.2f);
            else y = lerp(g + 0.05f, g + bump, clamp((best - (bs.R.yard ? 0.6f : 2.8f)) / 1.6f, 0, 1));
            rk = best > 3.2f && woods(x, z) > 0 ? 2 : 0;
            return y;
        }
        void genRural()
        {
            InitRoads();
            for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++)
                {
                    int k = idx(i, j); float x = wx(i), z = wz(j), y = ruralSurface(x, z, out int rk);
                    h[k] = hMin[k] = y; kind[k] = (byte)rk;
                    nz[k] = (Mathf.Sin(x * 3.1f + z * 1.7f) * 0.5f + Mathf.Sin(x * 0.9f - z * 2.3f) * 0.3f + rnd() * 0.4f + 0.4f) / 1.6f;
                }
            System.Array.Copy(h, orig, NV);
            computeRoadAcross(); fillHeap();
        }
        public sbyte[] rAcross; public byte[] rNarrow;
        void computeRoadAcross()
        {
            rAcross = Enumerable.Repeat((sbyte)127, NV).ToArray(); rNarrow = new byte[NV];
            for (int k = 0; k < NV; k++)
            {
                if (kind[k] != 1) continue;
                float x = wx(k % ROW), z = wz(k / ROW), best = 1e9f; RSeg sg = null;
                foreach (var g in segsNear(x, z)) { if (g.R.yard) continue; float d = distSeg(x, z, g.x0, g.z0, g.x1, g.z1) - g.hw; if (d < best) { best = d; sg = g; } }
                if (sg == null) continue;
                float ux = sg.x1 - sg.x0, uz = sg.z1 - sg.z0, l = hypot(ux, uz); if (l == 0) l = 1; float side = ((x - sg.x0) * -uz + (z - sg.z0) * ux) / l;
                rAcross[k] = (sbyte)clamp(Mathf.RoundToInt(side / sg.hw * 100), -100, 100); rNarrow[k] = (byte)(sg.R.w < 5 ? 1 : 0);
            }
        }
        void fillHeap() { fillOneHeap(HEAP); fillOneHeap(HEAP2); }
        void fillOneHeap(Vector4 H)
        {
            float R = H.w * 3.2f;
            for (int j = Mathf.FloorToInt((H.y - R + HALF) / CS); j <= Mathf.CeilToInt((H.y + R + HALF) / CS); j++)
                for (int i = Mathf.FloorToInt((H.x - R + HALF) / CS); i <= Mathf.CeilToInt((H.x + R + HALF) / CS); i++)
                {
                    int k = idx(i, j); float a = H.z * Mathf.Exp(-((wx(i) - H.x) * (wx(i) - H.x) + (wz(j) - H.y) * (wz(j) - H.y)) / (2 * H.w * H.w));
                    if (a < 0.03f || h[k] >= hMin[k] + a) continue;
                    h[k] = hMin[k] + a; mat[k] = GRAVEL; disturb(k);
                }
        }

        // ---- seasons, days and the day's weather ----
        class SeasonDef { public string n, note; public int j0, j1; public float ruts, deep; public (string, int)[] wx; public float[] grass, tuft; public int leaf; }
        static readonly SeasonDef[] SEASONS = {
            new SeasonDef { n = "Vår", j0 = 3, j1 = 5, ruts = 0.65f, deep = 1.15f, wx = new[] { ("clear", 3), ("cloudy", 3), ("drizzle", 2), ("rain", 2) }, grass = new[] { 0.5f, 0.64f, 0.3f }, tuft = new[] { 0.55f, 1.0f, 0.42f }, leaf = 0x9fcf6a, note = "Tjällossning: tjälen går ur marken och vägarna blir mjuka. Räkna med hjulspår." },
            new SeasonDef { n = "Sommar", j0 = 1, j1 = 3, ruts = 0.2f, deep = 0.9f, wx = new[] { ("clear", 6), ("cloudy", 3), ("rain", 1) }, grass = new[] { 0.42f, 0.58f, 0.25f }, tuft = new[] { 0.5f, 0.88f, 0.38f }, leaf = 0x5f9a3e, note = "Sommar: torra vägar och ett och annat potthål." },
            new SeasonDef { n = "Höst", j0 = 3, j1 = 5, ruts = 0.35f, deep = 1.1f, wx = new[] { ("clear", 2), ("cloudy", 2), ("overcast", 2), ("drizzle", 2), ("rain", 3) }, grass = new[] { 0.6f, 0.57f, 0.32f }, tuft = new[] { 0.95f, 0.85f, 0.55f }, leaf = 0xd99a2b, note = "Höstregn: vattnet blir stående i svackorna och spolar ur potthålen." },
            new SeasonDef { n = "Vinter", j0 = 0, j1 = 2, ruts = 0, deep = 0.8f, wx = new[] { ("clear", 3), ("overcast", 3), ("snow", 4) }, grass = new[] { 0.9f, 0.92f, 0.95f }, tuft = new[] { 1f, 1, 1 }, leaf = 0x8a7f78, note = "Vinter: vägarna är bottenfrusna. Ett potthål då och då, och inget alls de dagar det snöar." },
        };
        static readonly Dictionary<string, string> WXN = new Dictionary<string, string> { { "clear", "Sol" }, { "cloudy", "Molnigt" }, { "overcast", "Mulet" }, { "drizzle", "Duggregn" }, { "rain", "Regn" }, { "snow", "Snöbyar" } };
        const int SEASON_DAYS = 5, MAX_JOBS = 10;
        public class Job
        {
            public int id, holes, day; public string kind, road, state = "open"; public float len, x, z, ux, uz, hw, openWork, d0, prog, pay;
            public bool[] conesOut = new bool[2]; public int[] cells; public Transform[] rings = new Transform[2], coneG = new Transform[2];
        }
        [System.Serializable] public class JobSave { public int id, holes, day; public string kind, road, state; public float len, x, z, ux, uz, hw, openWork, d0, prog, pay; public bool c0, c1; }
        public class RurState { public int day = 1, nextId = 1, doneAll, seasonSeen = -1, todayDone; public float earned, todayEarned, parkT, jobT; public List<Job> jobs = new List<Job>(); public List<int> posted = new List<int>(); public bool choose = true, leftHall, promptOff; public string wx = "cloudy"; public float wet; }
        public RurState rur = new RurState();
        int seasonIx(int d) => FOREST ? 1 : ((d - 1) / SEASON_DAYS) % 4;
        SeasonDef season() => SEASONS[seasonIx(rur.day)];
        int dayInSeason() => (rur.day - 1) % SEASON_DAYS + 1;
        string pickW((string, int)[] list) { float t = list.Sum(a => a.Item2) * rnd(); foreach (var (v, w) in list) if ((t -= w) <= 0) return v; return list[0].Item1; }
        void setDayWeather(string k) { rur.wx = k; int S = seasonIx(rur.day); rur.wet = k == "rain" ? 0.85f : k == "drizzle" ? 0.55f : k == "snow" ? 0.2f : S == 2 ? 0.3f : S == 0 ? 0.25f : 0.05f; }

        // ---- jobs ----
        static Vector2 jobFrame(Job J, float x, float z) { float dx = x - J.x, dz = z - J.z; return new Vector2(dx * J.ux + dz * J.uz, -dx * J.uz + dz * J.ux); }
        static Vector2 coneSpot(Job J, int c) { float s = c == 0 ? -1 : 1, a = s * (J.len / 2 + 3.5f); return new Vector2(J.x + J.ux * a, J.z + J.uz * a); }
        static string jobName(Job J) => J.kind == "ruts" ? $"Hjulspår · {J.road}" : $"Potthål · {J.road}";
        void jobBox(Job J, float R, System.Action<int, float, float> fn)
        {
            int i0 = clamp(Mathf.FloorToInt((J.x - R + HALF) / CS), 2, N - 2), i1 = clamp(Mathf.CeilToInt((J.x + R + HALF) / CS), 2, N - 2), j0 = clamp(Mathf.FloorToInt((J.z - R + HALF) / CS), 2, N - 2), j1 = clamp(Mathf.CeilToInt((J.z + R + HALF) / CS), 2, N - 2);
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { var f = jobFrame(J, wx(i), wz(j)); fn(j * ROW + i, f.x, f.y); }
        }
        int[] jobCells(Job J) { var o = new List<int>(); jobBox(J, J.len / 2 + 5, (k, al, ac) => { if (Mathf.Abs(al) <= J.len / 2 + 2 && Mathf.Abs(ac) <= J.hw + 0.3f && kind[k] == 1) o.Add(k); }); return o.ToArray(); }
        float defect(Job J) { float v = 0; foreach (var k in J.cells) { float d = orig[k] - h[k]; v += d > 0.03f ? d - 0.03f : d < -0.05f ? -d - 0.05f : 0; } return v * A; }
        public byte[] jobMask;
        void rebuildJobMask() { if (jobMask == null) jobMask = new byte[NV]; System.Array.Clear(jobMask, 0, NV); foreach (var J in rur.jobs) foreach (var k in J.cells) jobMask[k] = 1; }
        Job pickStretch(float len)
        {
            var segs = RSEGS.Where(s => !s.R.yard && hypot(s.x1 - s.x0, s.z1 - s.z0) > len + 12).ToList(); float tot = segs.Sum(s => hypot(s.x1 - s.x0, s.z1 - s.z0));
            for (int t = 0; t < 120; t++)
            {
                float r = rnd() * tot; var S = segs[0]; foreach (var s in segs) if ((r -= hypot(s.x1 - s.x0, s.z1 - s.z0)) <= 0) { S = s; break; }
                float l = hypot(S.x1 - S.x0, S.z1 - S.z0), ux = (S.x1 - S.x0) / l, uz = (S.z1 - S.z0) / l, a = len / 2 + 6 + rnd() * (l - len - 12), x = S.x0 + ux * a, z = S.z0 + uz * a, reach = len / 2 + 6;
                if (Mathf.Abs(x) + Mathf.Abs(ux) * reach > HALF - 8 || Mathf.Abs(z) + Mathf.Abs(uz) * reach > HALF - 8) continue;
                if (rur.jobs.Any(o => hypot(o.x - x, o.z - z) < o.len / 2 + reach + 14)) continue;
                bool ok = true;
                for (float q = -reach; q <= reach && ok; q += 2) foreach (var g in RSEGS) if (g.R != S.R && distSeg(x + ux * q, z + uz * q, g.x0, g.z0, g.x1, g.z1) < g.hw + 7) { ok = false; break; }
                if (ok) return new Job { road = S.R.n, x = x, z = z, ux = ux, uz = uz, hw = S.hw };
            }
            return null;
        }
        void sinkCell(int k, float y) { if (y < hMin[k]) hMin[k] = y; if (y < h[k]) h[k] = y; if (h[k] - hMin[k] < 0.004f) mat[k] = 0; dirtyCell(k); }
        void makeHoles(Job J, float deep)
        {
            int n = 2 + (int)(rnd() * 4); J.holes = n;
            for (int q = 0; q < n; q++)
            {
                float al = (rnd() - 0.5f) * (J.len - 2), ac = (rnd() - 0.5f) * 2 * (J.hw - 0.9f), r = 0.55f + rnd() * 0.6f, dep = (0.1f + rnd() * 0.12f) * deep;
                float cx = J.x + J.ux * al - J.uz * ac, cz = J.z + J.uz * al + J.ux * ac;
                for (int j = Mathf.FloorToInt((cz - r + HALF) / CS); j <= Mathf.CeilToInt((cz + r + HALF) / CS); j++) for (int i = Mathf.FloorToInt((cx - r + HALF) / CS); i <= Mathf.CeilToInt((cx + r + HALF) / CS); i++)
                    {
                        int k = idx(i, j); if (kind[k] != 1) continue;
                        float t = hypot(wx(i) - cx, wz(j) - cz) / r; if (t >= 1) continue;
                        float p = t < 0.55f ? 1 : 1 - sstep((t - 0.55f) / 0.45f);
                        sinkCell(k, orig[k] - dep * p * (0.85f + 0.15f * nz[k]));
                    }
            }
        }
        void makeRuts(Job J, float deep)
        {
            jobBox(J, J.len / 2 + 3, (k, al, ac) =>
            {
                if (Mathf.Abs(al) > J.len / 2 + 1 || Mathf.Abs(ac) > J.hw || kind[k] != 1) return;
                float taper = sstep((J.len / 2 + 1 - Mathf.Abs(al)) / 3), dep = (0.06f + 0.05f * (0.5f + 0.5f * Mathf.Sin(al * 0.7f + J.id))) * taper * deep, g = 0, ridge = 0;
                foreach (var o in new[] { -0.85f, 0.85f }) { float t = Mathf.Abs(ac - o) / 0.3f; if (t < 1) g = Mathf.Max(g, 1 - t * t); }
                foreach (var (o, w) in new[] { (0f, 0.42f), (-1.5f, 0.32f), (1.5f, 0.32f) }) { float t = Mathf.Abs(ac - o) / w; if (t < 1) ridge = Mathf.Max(ridge, 1 - t * t); }
                if (g > 0) sinkCell(k, orig[k] - dep * g);
                else if (ridge > 0) { float y = orig[k] + dep * 0.45f * ridge; if (y > h[k]) { h[k] = y; mat[k] = GRAVEL; dirtyCell(k); } }
            });
        }
        Job postJob(string kind0, float deep)
        {
            float len = kind0 == "ruts" ? 14 + Mathf.Round(rnd() * 8) : 8 + Mathf.Round(rnd() * 6);
            var P = pickStretch(len);
            if (P == null) { len = Mathf.Round(len * 0.7f); P = pickStretch(len); }
            if (P == null) return null;
            var J = P; J.id = rur.nextId++; J.kind = kind0; J.len = len; J.day = rur.day;
            J.cells = jobCells(J);
            if (kind0 == "ruts") makeRuts(J, deep); else makeHoles(J, deep);
            J.d0 = Mathf.Max(0.05f, defect(J));
            J.pay = kind0 == "ruts" ? Mathf.Round((1200 + 45 * len) / 50) * 50 : 900 + 300 * J.holes;
            rur.jobs.Add(J); jobVisuals(J); rebuildJobMask();
            return J;
        }
        void rurNewDay()
        {
            var S = season(); setDayWeather(pickW(S.wx));
            bool wet = rur.wx == "rain" || rur.wx == "drizzle";
            int n = rur.wx == "snow" ? 0 : S.j0 + (int)(rnd() * (S.j1 - S.j0 + 1)) + (wet ? 1 : 0);
            n = Mathf.Min(n, MAX_JOBS - rur.jobs.Count);
            rur.todayDone = 0; rur.todayEarned = 0; rur.posted.Clear();
            for (int q = 0; q < n; q++) { var J = postJob(rnd() < S.ruts * (wet ? 0.8f : 1) ? "ruts" : "holes", S.deep * (rur.wx == "rain" ? 1.3f : 1)); if (J != null) rur.posted.Add(J.id); }
            fillHeap();
            rur.choose = true; rur.leftHall = false; rur.promptOff = false; rur.parkT = 0;
            applySeason();
        }
        void completeJob(Job J)
        {
            bool docked = J.openWork > 0.3f; float pay = docked ? Mathf.Round(J.pay * 0.7f / 10) * 10 : J.pay;
            Profile.AddMoney(pay); rur.earned += pay; rur.doneAll++; rur.todayDone++; rur.todayEarned += pay;
            removeJobVisuals(J); rur.jobs.Remove(J); rebuildJobMask(); dirtyAll();
            Toast($"{jobName(J)} klart · +{kr(pay)}{(docked ? ". 30% avdrag: vägen var öppen medan du jobbade" : "")}", docked ? 5 : 3.6f);
        }
        void updateJobs(float dt)
        {
            rur.jobT -= dt; if (rur.jobT > 0) return; rur.jobT = 0.4f;
            foreach (var J in rur.jobs.ToArray())
            {
                float p = clamp(1 - defect(J) / J.d0, 0, 1); bool closed = J.conesOut.All(c => c);
                if (p > J.prog + 0.002f && !closed) J.openWork += p - J.prog;
                J.prog = p;
                if (J.state == "open" && p >= 0.9f)
                {
                    J.state = "finished";
                    if (J.conesOut.Any(c => c)) Toast($"{jobName(J)} är jämnt. Ta in konerna för att bli klar", 3.8f); else completeJob(J);
                }
                else if (J.state == "finished" && p < 0.85f) { J.state = "open"; Toast($"{jobName(J)} är inte jämnt längre", 2.2f); }
            }
        }
        void coneAction()
        {
            var L = loader; float px = L.x + Mathf.Sin(L.tF) * 2, pz = L.z + Mathf.Cos(L.tF) * 2;
            Job bj = null; int bc = -1; float bd = 7;
            foreach (var J in rur.jobs) for (int c = 0; c < 2; c++) { var s = coneSpot(J, c); float d = hypot(s.x - px, s.y - pz); if (d < bd) { bd = d; bj = J; bc = c; } }
            if (bj == null) { Toast("Koner ställs ut vid ett jobb: kör fram till en av dess orange ringar", 2.2f); return; }
            if (!bj.conesOut[bc])
            {
                if (bj.state == "finished") { Toast("Det här är klart: ta in de andra konerna", 2); return; }
                bj.conesOut[bc] = true; placeCones(bj, bc); Sfx.Thump(0.06f);
                Toast(bj.conesOut.All(c => c) ? $"{bj.road} är avspärrad. Sätt igång" : "Konerna står ute. Nu andra änden", 2.2f);
            }
            else
            {
                if (bj.state != "finished") { Toast("Låt konerna stå kvar tills jobbet är klart", 1.8f); return; }
                bj.conesOut[bc] = false; removeCones(bj, bc); Sfx.Thump(0.05f);
                if (bj.conesOut.Any(c => c)) Toast("En uppsättning koner kvar att ta in", 1.8f); else completeJob(bj);
            }
        }
        bool inHall() => Mathf.Abs(loader.x - HALL.x) < HALL.z / 2 - 0.8f && loader.z > HALL.y - HALL.w / 2 && loader.z < HALL.y + HALL.w / 2 - 2.6f;
        Transform hallRoof;
        void updateRural(float dt)
        {
            if (hallRoof) hallRoof.gameObject.SetActive(!(camMode == "chase" && Mathf.Abs(loader.x - HALL.x) < HALL.z / 2 + 1 && Mathf.Abs(loader.z - HALL.y) < HALL.w / 2 + 0.5f));
            if (rur.choose) { if (!Hud.I.HasPanel("day")) showRurMorning(); return; }
            updateJobs(dt);
            bool inside = inHall();
            if (!inside) { rur.leftHall = true; rur.promptOff = false; }
            rur.parkT = inside && active == "loader" && Mathf.Abs(loader.v) < 0.1f ? rur.parkT + dt : 0;
            if (rur.parkT > 1.5f && rur.leftHall && !rur.promptOff && !Hud.I.HasPanel("day")) showRurEvening();
        }
        void showRurMorning()
        {
            var S = season(); var fresh = rur.jobs.Where(J => rur.posted.Contains(J.id)).ToList(); int old = rur.jobs.Count - fresh.Count;
            bool newSeason = rur.seasonSeen != rur.day - dayInSeason();
            var lines = new List<string>(); if (newSeason) lines.Add(S.note);
            lines.Add(fresh.Count > 0 ? "Nytt från kommunen:" : rur.wx == "snow" ? "Snö i dag: inga nya jobb." : rur.jobs.Count >= MAX_JOBS ? "Inga nya jobb förrän några av de öppna är klara." : "Inga nya jobb i dag.");
            var rows = fresh.Select(J => (jobName(J), kr(J.pay))).ToList(); if (old > 0) rows.Add(("Öppna sedan tidigare", old.ToString())); rows.Add(("Kontot", kr(Profile.Wallet)));
            Hud.I.Panel("day", $"Dag {rur.day} · {S.n} {dayInSeason()}/{SEASON_DAYS} · {WXN[rur.wx]}", lines.ToArray(), rows,
                ("Börja dagen", () => { rur.choose = false; rur.seasonSeen = rur.day - dayInSeason(); Toast(rur.jobs.Count > 0 ? $"{rur.jobs.Count} jobb på kartan" : "En lugn dag", 2); }, true));
        }
        void showRurEvening()
        {
            rur.promptOff = true;
            Hud.I.Panel("day", $"Avsluta dag {rur.day}?", null, new[] { ("Klara jobb i dag", rur.todayDone.ToString()), ("Intjänat i dag", kr(rur.todayEarned)), ("Jobb kvar", rur.jobs.Count.ToString()), ("Kontot", kr(Profile.Wallet)) },
                ("Avsluta dagen", () => { rur.day++; rurNewDay(); Save.Write(this); }, true), ("Jobba vidare", () => { }, false));
        }
        int rurSeasonApplied = -1; Material rurLeafMat, rurSkirtMat, lakeMat;
        void applySeason()
        {
            var S = season(); int si = seasonIx(rur.day); if (si == rurSeasonApplied) return;
            rurSeasonApplied = si; SEASON_GRASS = S.grass; dirtyAll();
            tufts?.SetTint(new Color(S.tuft[0], S.tuft[1], S.tuft[2]), si != 3);
            if (rurLeafMat) rurLeafMat.SetColor("_BaseColor", Hex(S.leaf).linear);
            if (rurSkirtMat) rurSkirtMat.SetColor("_BaseColor", new Color(S.grass[0], S.grass[1], S.grass[2]).linear);
            if (lakeMat) { lakeMat.SetColor("_BaseColor", Hex(si == 3 ? 0xdce6ec : 0x3e5664).linear); lakeMat.SetFloat("_Roughness", si == 3 ? 0.55f : 0.12f); }
        }

        // ---- how the jobs look: an orange ring where each set of cones goes, the cones and a roadworks sign ----
        Mesh ringMeshJ, coneMesh, bandMesh, baseMesh, postMesh, signMesh; Material ringMatJ, coneO, coneW, coneB, steelM, signM;
        void ConeKit()
        {
            if (coneMesh) return;
            var r = new MB(); int seg = 40; for (int s = 0; s < seg; s++) { float a0 = 2 * PI * s / seg, a1 = 2 * PI * (s + 1) / seg; var p = new[] { new Vector3(Mathf.Sin(a0) * 1.5f, 0, Mathf.Cos(a0) * 1.5f), new Vector3(Mathf.Sin(a0) * 1.95f, 0, Mathf.Cos(a0) * 1.95f), new Vector3(Mathf.Sin(a1) * 1.95f, 0, Mathf.Cos(a1) * 1.95f), new Vector3(Mathf.Sin(a1) * 1.5f, 0, Mathf.Cos(a1) * 1.5f) }; r.Quad(p[0], p[1], p[2], p[3], Vector3.up); }
            ringMeshJ = r.Mesh("jobring"); ringMatJ = Mats.Unlit(Hex(0xff7a1a).linear, opacity: 0.75f, twoSided: true);
            coneMesh = new MB().At(0, 0.4f, 0).Cone(0.19f, 0.72f, 14).Mesh("cone"); bandMesh = new MB().At(0, 0.42f, 0).Cyl(0.115f, 0.14f, 0.12f, 14).Mesh("band"); baseMesh = new MB().At(0, 0.025f, 0).Box(0.42f, 0.05f, 0.42f).Mesh("conebase");
            postMesh = new MB().At(0, 0.75f, 0).Cyl(0.035f, 0.035f, 1.5f, 8).Mesh("post"); signMesh = new MB().Plane(0.95f, 0.95f).Mesh("roadworks");
            coneO = Mats.Std(0xf2581c, 0.5f); coneW = Mats.Std(0xf4f4f0, 0.4f); coneB = Mats.Std(0x1b1b1b, 0.8f); steelM = Mats.Std(0x8c9196, 0.4f, 0.6f);
            // the roadworks sign (A20): a red-bordered yellow triangle
            var tex = TextTex.Sign(new[] { new TextTex.Line("▲", 10, 0.5f) }, 1, 1, 0xf6c81a, 0xd42a1e, true);
            signM = Mats.Std(0xffffff, 0.6f, 0, twoSided: true, tex: tex);
        }
        void jobVisuals(Job J)
        {
            ConeKit();
            for (int c = 0; c < 2; c++) { var s = coneSpot(J, c); J.rings[c] = Kit.Mesh(ringMeshJ, ringMatJ, world, s.x, heightAt(s.x, s.y) + 0.06f, s.y, false); }
        }
        void placeCones(Job J, int c)
        {
            ConeKit(); var g = U.Node("cones", world); var s = coneSpot(J, c);
            foreach (var ac in new[] { -1.3f, 0, 1.3f }) { float px = s.x - J.uz * ac, pz = s.y + J.ux * ac, y = heightAt(px, pz); Kit.Mesh(coneMesh, coneO, g, px, y, pz); Kit.Mesh(bandMesh, coneW, g, px, y, pz); Kit.Mesh(baseMesh, coneB, g, px, y, pz); }
            float side = J.hw + 0.9f, sgn = c == 0 ? -1 : 1, sx = s.x - J.uz * side * sgn, sz = s.y + J.ux * side * sgn, sy = heightAt(sx, sz);
            Kit.Mesh(postMesh, steelM, g, sx, sy, sz); var sg = Kit.Mesh(signMesh, signM, g, sx, sy + 1.25f, sz); sg.rotation = U.Yaw(Mathf.Atan2(J.ux * sgn, J.uz * sgn));
            J.coneG[c] = g; if (J.rings[c]) J.rings[c].gameObject.SetActive(false);
        }
        void removeCones(Job J, int c) { if (J.coneG[c]) { Destroy(J.coneG[c].gameObject); J.coneG[c] = null; } if (J.rings[c]) J.rings[c].gameObject.SetActive(true); }
        void removeJobVisuals(Job J) { for (int c = 0; c < 2; c++) { if (J.coneG[c]) Destroy(J.coneG[c].gameObject); if (J.rings[c]) Destroy(J.rings[c].gameObject); } }
        Job nearestJob() { Job b = null; float bd = 1e9f; foreach (var J in rur.jobs) { float d = hypot(J.x - loader.x, J.z - loader.z); if (d < bd) { bd = d; b = J; } } return b; }
        static string jobNext(Job J) => J.state == "finished" ? "ta in konerna" : !J.conesOut.All(c => c) ? "koner" : "pågår";

        // ---- the countryside: the machine hall, farms, forest, the tjärn ----
        readonly List<BoxO> rurBoxes = new List<BoxO>(); readonly Dictionary<int, List<Post>> rTreeGrid = new Dictionary<int, List<Post>>(); const int RTG = 6;
        void rAddPost(float x, float z, float r) { int key = Mathf.FloorToInt(x / RTG) * 1000 + Mathf.FloorToInt(z / RTG); if (!rTreeGrid.TryGetValue(key, out var L)) rTreeGrid[key] = L = new List<Post>(); L.Add(new Post { x = x, z = z, r = r }); }
        bool ruralHit(float px, float pz, float r)
        {
            int gx = Mathf.FloorToInt(px / RTG), gz = Mathf.FloorToInt(pz / RTG);
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (rTreeGrid.TryGetValue((gx + a) * 1000 + gz + b, out var L)) foreach (var p in L) if ((p.x - px) * (p.x - px) + (p.z - pz) * (p.z - pz) < (p.r + r) * (p.r + r)) return true;
            foreach (var o in rurBoxes) if (boxHit(o, px, pz, r)) return true;
            return lakeDist(px, pz) < -0.8f;
        }
        int kindAtXZ(float x, float z) => kind[idx(clamp(Mathf.RoundToInt((x + HALF) / CS), 0, N), clamp(Mathf.RoundToInt((z + HALF) / CS), 0, N))];
        void Sign(float x, float z, float yaw, TextTex.Line[] lines, float w, float hh, int bg, int ink)
        {
            var wood = Mats.Std(0x6b5a45); var s = U.Node("sign", world, x, heightAt(x, z), z); s.rotation = U.Yaw(yaw);
            foreach (var ox in new[] { -w / 2 + 0.15f, w / 2 - 0.15f }) { Kit.Box(0.12f, hh + 1.6f, 0.12f, wood, ox, (hh + 1.6f) / 2, 0, s); rAddPost(x + Mathf.Cos(yaw) * ox, z - Mathf.Sin(yaw) * ox, 0.15f); }
            Kit.Board(w, hh, 0.08f, wood, TextTex.Sign(lines, w, hh, bg, ink), 0, 1.6f + hh / 2 - 0.1f, 0.06f, s);
        }
        void buildHall()
        {
            float y0 = YARD_Y + 0.08f, wallH = 5.2f, door = 6.2f, W = HALL.z, D = HALL.w;
            var g = U.Node("machine hall", world, HALL.x, y0, HALL.y); hallRoof = U.Node("roof", g);
            Material wall = Mats.Std(0x56645c, 0.55f, 0.35f), trim = Mats.Std(0xe9e6dc, 0.6f), roofM = Mats.Std(0x2e3133, 0.5f, 0.4f);
            Kit.Box(W, wallH, 0.2f, wall, 0, wallH / 2, -D / 2, g);
            foreach (var sx in new[] { -1, 1 }) Kit.Box(0.2f, wallH, D, wall, sx * W / 2, wallH / 2, 0, g);
            float stub = (W - door) / 2;
            foreach (var sx in new[] { -1, 1 }) Kit.Box(stub, wallH, 0.2f, wall, sx * (door / 2 + stub / 2), wallH / 2, D / 2, g);
            Kit.Box(door, wallH - 4.6f, 0.2f, wall, 0, 4.6f + (wallH - 4.6f) / 2, D / 2, g);
            Kit.Box(door + 0.3f, 0.18f, 0.28f, trim, 0, 4.6f, D / 2 + 0.02f, g);
            foreach (var sx in new[] { -1, 1 }) Kit.Box(0.18f, 4.6f, 0.28f, trim, sx * (door / 2 + 0.06f), 2.3f, D / 2 + 0.02f, g);
            float pitch = 0.2f, half = W / 2 + 0.4f, slope = half / Mathf.Cos(pitch);
            foreach (var sx in new[] { -1, 1 }) { var r = Kit.Box(slope, 0.14f, D + 0.8f, roofM, sx * half / 2, wallH + Mathf.Tan(pitch) * half / 2, 0, hallRoof); r.localRotation = U.Rz(-sx * pitch); }
            foreach (var sz in new[] { -1, 1 }) { var t = new MB(); float rise = Mathf.Tan(pitch) * W / 2; t.V.AddRange(new[] { new Vector3(-W / 2, 0, 0), new Vector3(W / 2, 0, 0), new Vector3(0, rise, 0) }); t.N.AddRange(new[] { Vector3.forward, Vector3.forward, Vector3.forward }); t.C.AddRange(new[] { Color.white, Color.white, Color.white }); t.UV.AddRange(new[] { Vector2.zero, Vector2.zero, Vector2.zero }); t.Tri(0, 1, 2); Kit.Mesh(t.Mesh("gable"), Mats.Std(0x56645c, 0.55f, 0.35f, twoSided: true), hallRoof, 0, wallH, sz * D / 2); }
            var slab = new MB(); slab.Ground(W - 0.3f, D - 0.3f); Kit.Mesh(slab.Mesh("slab"), Mats.Std(0x9d9a92, 0.9f), g, 0, 0.03f, 0, false);
            var tex = TextTex.Sign(new[] { new TextTex.Line("MASKINHALL", 96, 0.4f), new TextTex.Line("Granbacka vägförening", 46, 0.78f) }, 4.2f, 0.9f, 0xf3efe4, 0x2f4a3a);
            var sp = new MB(); sp.Plane(4.2f, 0.9f); Kit.Mesh(sp.Mesh("hallsign"), Mats.Std(0xffffff, 0.7f, 0, tex: tex), g, 0, 4.95f, D / 2 + 0.12f);
            rurBoxes.Add(new BoxO { x = HALL.x, z = HALL.y - D / 2, hw = W / 2, hl = 0.15f });
            foreach (var sx in new[] { -1, 1 }) { rurBoxes.Add(new BoxO { x = HALL.x + sx * W / 2, z = HALL.y, hw = 0.15f, hl = D / 2 }); rurBoxes.Add(new BoxO { x = HALL.x + sx * (door / 2 + stub / 2), z = HALL.y + D / 2, hw = stub / 2, hl = 0.15f }); }
            Sign(HEAP.x + 4.5f, HEAP.y + 4.5f, PI * 0.15f, new[] { new TextTex.Line("VÄGRUS 0–16", 84, 0.4f), new TextTex.Line("till potthål och hjulspår", 44, 0.76f) }, 2.6f, 1.1f, 0xf3efe4, 0x22303a);
            Sign(52, 4.5f, 0, new[] { new TextTex.Line("GRANBACKA VÄGFÖRENING", 58, 0.38f), new TextTex.Line("Maskinhall", 50, 0.74f) }, 3.4f, 1.1f, 0x2f4a3a, 0xf3efe4);
            Sign(HEAP2.x + 6.5f, HEAP2.y + 7, PI * 0.1f, new[] { new TextTex.Line("GRUSTÄKTEN", 84, 0.4f), new TextTex.Line("Vägrus 0–16 · fritt för vägföreningen", 40, 0.76f) }, 3.0f, 1.1f, 0xf3efe4, 0x22303a);
        }
        void buildFarmhouse(RHouse H)
        {
            float c = Mathf.Cos(H.yaw), s = Mathf.Sin(H.yaw), y0 = 1e9f;
            foreach (var (a, b) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1), (0, 0) }) { float lx = a * H.w / 2, lz = b * H.d / 2; y0 = Mathf.Min(y0, rGround(H.x + lx * c + lz * s, H.z - lx * s + lz * c)); }
            var g = U.Node("house", world, H.x, y0, H.z); g.rotation = U.Yaw(H.yaw);
            Material wallM = Mats.Std(H.col, 0.85f), white = Mats.Std(0xf1eee6, 0.6f), roofM = Mats.Std(H.barn ? 0x3a3c3e : 0x2b2b2d, 0.7f), glass = Mats.Std(0x1f2a33, 0.1f, 0.3f), stone = Mats.Std(0x8e8b84, 0.95f);
            float W = H.w, D = H.d, Hh = H.h, pitch = H.barn ? 0.62f : 0.68f, rise = Mathf.Tan(pitch) * D / 2;
            Kit.Box(W + 0.3f, 1.2f, D + 0.3f, stone, 0, 0.2f, 0, g); Kit.Box(W, Hh, D, wallM, 0, 0.8f + Hh / 2, 0, g);
            foreach (var (a, b) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) Kit.Box(0.16f, Hh, 0.16f, white, a * W / 2, 0.8f + Hh / 2, b * D / 2, g);
            foreach (var sx in new[] { -1, 1 }) { var t = new MB(); t.V.AddRange(new[] { new Vector3(0, 0, -D / 2), new Vector3(0, 0, D / 2), new Vector3(0, rise, 0) }); for (int q = 0; q < 3; q++) { t.N.Add(Vector3.right); t.C.Add(Color.white); t.UV.Add(Vector2.zero); } t.Tri(0, 1, 2); Kit.Mesh(t.Mesh("gable"), Mats.Std(H.col, 0.85f, 0, twoSided: true), g, sx * W / 2, 0.8f + Hh, 0); }
            float slope = (D / 2 + 0.5f) / Mathf.Cos(pitch);
            foreach (var sz in new[] { -1, 1 }) { var r = Kit.Box(W + 0.7f, 0.12f, slope, roofM, 0, 0.8f + Hh + rise / 2 + 0.04f, sz * (D / 4 + 0.12f), g); r.localRotation = U.Rx(sz * pitch); }
            if (H.chim) Kit.Box(0.55f, 1.4f, 0.55f, Mats.Std(0x8a3d2c, 0.9f), W * 0.22f, 0.8f + Hh + rise * 0.7f, -D * 0.1f, g);
            if (!H.barn) foreach (var sz in new[] { -1, 1 }) for (int q = -1; q <= 1; q++)
                    {
                        if (sz > 0 && q == 0) { Kit.Box(1.0f, 2.0f, 0.06f, Mats.Std(0x5b3a2a), 0, 1.8f, D / 2 + 0.03f, g); continue; }
                        float w0 = q * W * 0.3f; Kit.Box(1.0f, 1.1f, 0.04f, glass, w0, 0.8f + Hh * 0.55f, sz * (D / 2 + 0.02f), g);
                        Kit.Box(1.16f, 0.1f, 0.07f, white, w0, 0.8f + Hh * 0.55f + 0.6f, sz * (D / 2 + 0.03f), g); Kit.Box(1.16f, 0.1f, 0.07f, white, w0, 0.8f + Hh * 0.55f - 0.6f, sz * (D / 2 + 0.03f), g);
                    }
            else foreach (var sz in new[] { -1, 1 }) { Kit.Box(4.2f, 3.2f, 0.06f, wallM, 0, 2.4f, sz * (D / 2 + 0.05f), g); Kit.Box(4.4f, 0.16f, 0.08f, white, 0, 4.0f, sz * (D / 2 + 0.07f), g); }
            rurBoxes.Add(new BoxO { x = H.x, z = H.z, yaw = H.yaw, hw = W / 2 + 0.15f, hl = D / 2 + 0.15f });
        }
        void buildRuralTrees()
        {
            var sp = new List<Vector4>(); var bi = new List<Vector4>(); const float step = 4.2f;
            for (float x = -HALF + 2; x < HALF - 2; x += step) for (float z = -HALF + 2; z < HALF - 2; z += step)
                {
                    float px = x + (rnd() - 0.5f) * step * 0.8f, pz = z + (rnd() - 0.5f) * step * 0.8f;
                    if (kindAtXZ(px, pz) != 2 || rnd() < 0.15f) continue;
                    float w = woods(px, pz), sc = 0.85f + rnd() * 0.75f + Mathf.Min(0.5f, w * 0.4f);
                    (w < 0.25f && rnd() < 0.45f ? bi : sp).Add(new Vector4(px, pz, sc, 1));
                }
            for (int t = 0; t < 900 && bi.Count < 220; t++)
            {
                float x = (rnd() - 0.5f) * (SIZE - 8), z = (rnd() - 0.5f) * (SIZE - 8);
                if (kindAtXZ(x, z) != 0 || woods(x, z) < -0.45f) continue;
                float near = 1e9f; foreach (var s in segsNear(x, z)) near = Mathf.Min(near, distSeg(x, z, s.x0, s.z0, s.x1, s.z1) - s.hw);
                if (near < 4.5f || (x > YARD.xMin - 6 && x < YARD.xMax + 6 && z > YARD.yMin - 6 && z < YARD.yMax + 6) || RHOUSES.Any(H => hypot(x - H.x, z - H.z) < H.w / 2 + 6)) continue;
                bi.Add(new Vector4(x, z, 0.8f + rnd() * 0.5f, 1));
            }
            for (int t = 0; t < 1100; t++)
            {
                float a = rnd() * PI * 2, r = HALF + 4 + rnd() * 90, x = Mathf.Cos(a) * r * 1.15f, z = Mathf.Sin(a) * r * 1.15f;
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < HALF + 3) continue;
                if (RSEGS.Any(s => !s.R.yard && distSeg(x, z, s.x0, s.z0, s.x1, s.z1) < s.hw + 5)) continue;
                sp.Add(new Vector4(x, z, 0.9f + rnd() * 0.9f, 0));
            }
            Mesh Make(System.Action<MB> f) { var mb = new MB(); f(mb); mb.Flat(); return mb.Mesh("rtree"); }
            var trunk = Make(b => b.At(0, 0.8f, 0).Cyl(0.14f, 0.22f, 1.6f, 6));
            var cones = new[] { (1.7f, 2.8f, 2.2f), (1.3f, 2.5f, 3.6f), (0.9f, 2.2f, 4.9f), (0.5f, 1.6f, 6.0f) }.Select(q => Make(b => b.At(0, q.Item3, 0).Cyl(0, q.Item1, q.Item2, 7))).ToArray();
            var M = new List<Matrix4x4>(); var Cl = new List<Color>(); var W = new List<Color>();
            foreach (var t in sp) { M.Add(Matrix4x4.TRS(new Vector3(t.x, edgeY(t.x, t.y) - 0.1f, t.y), U.Yaw(rnd() * 6.28f), new Vector3(t.z, t.z * (0.95f + rnd() * 0.35f), t.z))); Cl.Add(Color.HSVToRGB(0.36f + rnd() * 0.05f, 0.55f, 0.28f + rnd() * 0.1f)); W.Add(Color.white); if (t.w > 0) rAddPost(t.x, t.y, 0.3f * t.z + 0.15f); }
            AddInstanced(trunk, InstMat(0x5b3f28, 0.9f), M, W); var leafM = InstMat(0xffffff, 0.9f); foreach (var cm in cones) AddInstanced(cm, leafM, M, Cl);
            var bt = Make(b => b.At(0, 2.5f, 0).Cyl(0.08f, 0.13f, 5, 6)); var bc = Make(b => b.At(new Vector3(0, 5.4f, 0), null, new Vector3(1, 1.6f, 1)).Sphere(1.5f, 6, 4));
            var BM = new List<Matrix4x4>(); var BC = new List<Color>(); var BW = new List<Color>();
            foreach (var t in bi) { BM.Add(Matrix4x4.TRS(new Vector3(t.x, edgeY(t.x, t.y) - 0.05f, t.y), U.Yaw(rnd() * 6.3f), new Vector3(t.z, t.z * (0.9f + rnd() * 0.3f), t.z))); float v = 0.8f + rnd() * 0.25f; BC.Add(new Color(v, v, v)); BW.Add(Color.white); if (t.w > 0) rAddPost(t.x, t.y, 0.2f * t.z + 0.1f); }
            AddInstanced(bt, InstMat(0xe9e6df, 0.8f), BM, BW); rurLeafMat = InstMat(0x5f9a3e, 0.9f); AddInstanced(bc, rurLeafMat, BM, BC);
        }
        void buildRural()
        {
            buildHall(); foreach (var H in RHOUSES) buildFarmhouse(H); buildRuralTrees();
            // the tjärn
            var lw = new MB(); int seg = 48; var center = new Vector3(0, 0, 0);
            for (int q = 0; q < seg; q++) { float a0 = 2 * PI * q / seg, a1 = 2 * PI * (q + 1) / seg; var p0 = new Vector3(Mathf.Cos(a0) * lakeR(a0), 0, Mathf.Sin(a0) * lakeR(a0)); var p1 = new Vector3(Mathf.Cos(a1) * lakeR(a1), 0, Mathf.Sin(a1) * lakeR(a1)); int b = lw.V.Count; lw.V.AddRange(new[] { center, p1, p0 }); for (int k = 0; k < 3; k++) { lw.N.Add(Vector3.up); lw.C.Add(Color.white); lw.UV.Add(Vector2.zero); } lw.Tri(b, b + 1, b + 2); }
            lakeMat = Mats.New(Hex(0x3e5664), 0.12f, 0.2f); Kit.Mesh(lw.Mesh("tjärn"), lakeMat, world, LAKE.x, LAKE_Y, LAKE.y, false);
            // the land round the map
            void Grid(float ext, float stp, float hole)
            {
                int n = Mathf.RoundToInt(2 * ext / stp); var mb = new MB();
                for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++) { float x = -ext + i * stp, z = -ext + j * stp; mb.V.Add(new Vector3(x, edgeY(x, z) - 0.05f - Mathf.Max(0, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) - HALF) * 0.004f, z)); mb.N.Add(Vector3.up); mb.UV.Add(Vector2.zero); mb.C.Add(Color.white); }
                for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { float x0 = -ext + i * stp, z0 = -ext + j * stp; if (x0 >= -hole - 1e-4f && x0 + stp <= hole + 1e-4f && z0 >= -hole - 1e-4f && z0 + stp <= hole + 1e-4f) continue; int a = j * (n + 1) + i; mb.Tri(a, a + n + 1, a + 1); mb.Tri(a + 1, a + n + 1, a + n + 2); }
                var m = mb.Mesh("rural skirt"); m.RecalculateNormals(); MB.Obj(m, rurSkirtMat, world, "skirt");
            }
            rurSkirtMat = Mats.New(new Color(0.42f, 0.58f, 0.25f), 0.95f); Grid(HALF + 35, 2, HALF); Grid(500, 12, HALF + 35);
        }
        public static Vector2 TestConeSpot(Job J, int c) => coneSpot(J, c);
        public void TestCone() => coneAction();
    }
}
