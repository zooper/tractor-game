using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // Björkåsens grustag (Grustaget): six stockpiles round the pit floor, each with a loading spot beside it, the pit
    // face (naturgrus) on the north, west and east, two plants, a rain pond, haul roads in from the gate. Every cell
    // remembers which material is on top of it (mat); a pile dumped onto another material turns the contact mixed.
    public partial class Game
    {
        public class MatDef { public string n, shortName; public float rho, price, grain; public float[] col; }
        public static readonly MatDef[] MATS = {
            null, // 0: the packed yard floor, never sold
            new MatDef { n = "Sand 0–8", shortName = "Sand", rho = 1.6f, price = 140, grain = 0.04f, col = new[] { 0.83f, 0.69f, 0.45f } },
            new MatDef { n = "Stenmjöl 0–4", shortName = "Stenmjöl", rho = 1.7f, price = 165, grain = 0.05f, col = new[] { 0.7f, 0.69f, 0.66f } },
            new MatDef { n = "Bärlager 0–32", shortName = "Bärlager", rho = 1.9f, price = 150, grain = 0.1f, col = new[] { 0.55f, 0.52f, 0.48f } },
            new MatDef { n = "Makadam 8–16", shortName = "Makadam 8–16", rho = 1.5f, price = 245, grain = 0.16f, col = new[] { 0.47f, 0.5f, 0.54f } },
            new MatDef { n = "Makadam 16–32", shortName = "Makadam 16–32", rho = 1.5f, price = 230, grain = 0.2f, col = new[] { 0.36f, 0.37f, 0.4f } },
            new MatDef { n = "Naturgrus 0–16", shortName = "Naturgrus", rho = 1.75f, price = 110, grain = 0.08f, col = new[] { 0.72f, 0.56f, 0.37f } },
            new MatDef { n = "Blandat", shortName = "Blandat", rho = 1.7f, price = 0, grain = 0.14f, col = new[] { 0.5f, 0.42f, 0.34f } },
            new MatDef { n = "Vägrus 0–16", shortName = "Vägrus", rho = 1.8f, price = 0, grain = 0.1f, col = new[] { 0.6f, 0.55f, 0.47f } },
        };
        public static float rhoOf(int m) => MATS[m] != null ? MATS[m].rho : 1.7f;
        public Color[] MAT_COL;

        public class Pile { public int m; public bool item; public float x, z, sx, sz, hd, yaw, ux, uz, h = 3.8f, s = 3.4f; public string where, plant; }
        public static Pile[] PIT_PILES;
        public static readonly Vector2 PIT_HUB = new Vector2(2, 14);
        public static readonly Vector2[] PIT_ENTRY = { new Vector2(40, 175), new Vector2(40, 52), new Vector2(40, 40) };
        public struct Pond { public float x, z, rx, rz, level; }
        public static readonly Pond POND = new Pond { x = -46, z = 52, rx = 9, rz = 6, level = -0.12f };

        static void InitPitData()
        {
            PIT_PILES = new[] {
                new Pile { m = 1, x = -42, z = 25, sx = -29, sz = 25, hd = 0, where = "vid sorteringsverket, södra bandet", plant = "screen", h = 2.2f, s = 2.4f },
                new Pile { m = 2, x = -40, z = -10, sx = -27, sz = -10, hd = 0, where = "vid sorteringsverket, norra bandet", plant = "screen", h = 2.2f, s = 2.4f },
                new Pile { m = 3, x = 23, z = 52, sx = 23, sz = 39, hd = -90, where = "vid krossen, östra bandet", plant = "crusher", h = 2.2f, s = 2.4f },
                new Pile { m = 4, x = -7, z = 50, sx = -7, sz = 38, hd = 90, where = "vid krossen, västra bandet", plant = "crusher", h = 2.2f, s = 2.4f },
                new Pile { m = 5, x = -35, z = 8, sx = -22, sz = 8, hd = 0, where = "vid sorteringsverket, östra bandet", plant = "screen", h = 2.2f, s = 2.4f },
                new Pile { m = 6, x = -22, z = -42, sx = -14, sz = -30, hd = -90, where = "vid brytväggen" },
                new Pile { item = true, x = 40, z = -22, sx = 26, sz = -12, hd = 180, where = "i nordost" },
            };
            foreach (var p in PIT_PILES) { float a = p.hd * Mathf.Deg2Rad; p.yaw = a; p.ux = Mathf.Sin(a); p.uz = Mathf.Cos(a); }
        }

        static float wob(float v, float s) => 2.5f * Mathf.Sin(v * 0.13f + s) + 1.2f * Mathf.Sin(v * 0.37f + 1 + s);
        static float bankEdge(float x) => -50 + wob(x, 0); // toe of the north pit face

        // the worn haul roads: in from the gate to the hub, and a spoke from the hub to each loading spot
        public static List<Vector4> pitRoads()
        {
            var segs = new List<Vector4>();
            var r = new List<Vector2>(PIT_ENTRY) { PIT_HUB };
            for (int q = 0; q + 1 < r.Count; q++) segs.Add(new Vector4(r[q].x, r[q].y, r[q + 1].x, r[q + 1].y));
            foreach (var p in PIT_PILES) segs.Add(new Vector4(PIT_HUB.x, PIT_HUB.y, p.sx, p.sz));
            return segs;
        }
        // routes in and out for a pile: in over the weighbridge to the hub, round to the loading spot; out past it and back
        public static List<Vector2> pitRoute(Pile p, bool @out)
        {
            var A = new Vector2(p.sx - p.ux * 9, p.sz - p.uz * 9); var B = new Vector2(p.sx + p.ux * 9, p.sz + p.uz * 9);
            var r = new List<Vector2>();
            if (@out) { r.Add(new Vector2(p.sx, p.sz)); r.Add(B); r.Add(PIT_HUB); for (int q = PIT_ENTRY.Length - 1; q >= 0; q--) r.Add(PIT_ENTRY[q]); }
            else { r.AddRange(PIT_ENTRY); r.Add(PIT_HUB); r.Add(A); r.Add(new Vector2(p.sx, p.sz)); }
            return r;
        }

        void genPit()
        {
            var roads = pitRoads();
            for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++)
                {
                    int k = idx(i, j); float x = wx(i), z = wz(j);
                    // pit faces on three sides; the west and east ones peter out toward the open south end
                    float fade = sstep((48 - z) / 18);
                    float bank = 6.2f * Mathf.Max(sstep((bankEdge(x) - z) / 8), Mathf.Max(sstep((-57 + wob(z, 2) - x) / 8) * fade, sstep((x - 57 - wob(z, 4)) / 8) * fade));
                    float floor = 0.14f + 0.06f * Mathf.Sin(x * 0.31f + 1.3f) * Mathf.Cos(z * 0.27f) + 0.04f * Mathf.Sin(x * 0.11f + z * 0.17f + 2);
                    float rd = 1e9f; foreach (var sg in roads) rd = Mathf.Min(rd, distSeg(x, z, sg.x, sg.y, sg.z, sg.w));
                    if (rd < 3.5f && bank < 0.05f) { kind[k] = 1; floor = lerp(0.14f, floor, clamp((rd - 2.6f) / 0.9f, 0, 1)); }
                    float y = floor + bank, best = 0; int m = bank > 0.05f ? 6 : 0;
                    float pd = Mathf.Pow((x - POND.x) / POND.rx, 2) + Mathf.Pow((z - POND.z) / POND.rz, 2);
                    if (pd < 1.4f) { float dip = 0.75f * (1 - clamp((pd - 0.55f) / 0.85f, 0, 1)); floor -= dip; y -= dip; }
                    foreach (var p in PIT_PILES)
                    {
                        if (p.item) continue;
                        float a = p.h * Mathf.Exp(-((x - p.x) * (x - p.x) + (z - p.z) * (z - p.z)) / (2 * p.s * p.s));
                        if (a > 0.03f) { y += a; if (a > best) { best = a; m = p.m; } }
                    }
                    h[k] = y; hMin[k] = floor; mat[k] = (byte)m;
                    dist[k] = bank > 5.6f ? 0 : 1; // grass survives on the untouched ground above the pit face
                    nz[k] = (Mathf.Sin(x * 3.1f + z * 1.7f) * 0.5f + Mathf.Sin(x * 0.9f - z * 2.3f) * 0.3f + rnd() * 0.4f + 0.4f) / 1.6f;
                }
            for (int it = 0; it < 260; it++) relaxAll(false);
            System.Array.Copy(h, orig, NV);
        }
    }
}
