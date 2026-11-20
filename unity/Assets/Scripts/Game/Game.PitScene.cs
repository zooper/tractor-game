using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // The gravel pit's surroundings and fixtures (buildPit, buildPitExtras, buildPitSkirt): the land round the pit,
    // the weighbridge, office, plants with conveyors, signs, the pond, boulders and birches. Obstacles are posts
    // (round) and boxes (turned rectangles), as in pitHit.
    public partial class Game
    {
        public struct Post { public float x, z, r; }
        public struct BoxO { public float x, z, yaw, hw, hl; }
        public readonly List<Post> pitPosts = new List<Post>();
        public readonly List<BoxO> pitBoxes = new List<BoxO>();
        public static bool boxHit(BoxO o, float px, float pz, float r)
        {
            float dx = px - o.x, dz = pz - o.z, c = Mathf.Cos(o.yaw), s = Mathf.Sin(o.yaw), lx = dx * c - dz * s, lz = dx * s + dz * c;
            return Mathf.Abs(lx) < o.hw + r && Mathf.Abs(lz) < o.hl + r;
        }
        bool pitHit(float px, float pz, float r)
        {
            foreach (var p in pitPosts) if ((p.x - px) * (p.x - px) + (p.z - pz) * (p.z - pz) < (p.r + r) * (p.r + r)) return true;
            foreach (var o in pitBoxes) if (boxHit(o, px, pz, r)) return true;
            return false;
        }
        // a clump caught by something before it lands (a truck bed, a plant's hopper)
        bool CatchClump(Clump P) => false;

        void BuildPitScene()
        {
            BuildPitSkirt();
        }

        // the land round the pit: the terrain carried on outward at the height of its edge, grass on top of the faces
        void BuildPitSkirt()
        {
            void Grid(float ext, float stp, float hole)
            {
                int n = Mathf.RoundToInt(2 * ext / stp);
                var mb = new MB();
                for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++)
                    {
                        float x = -ext + i * stp, z = -ext + j * stp, y = edgeY(x, z) - 0.03f, @out = Mathf.Max(Mathf.Abs(x) - HALF, Mathf.Max(Mathf.Abs(z) - HALF, 0));
                        float g = clamp(@out / 6, 0, 1) * (y > 4 ? 1 : clamp(@out / 25, 0, 1)), v = 0.9f + 0.1f * Mathf.Sin(x * 0.37f) * Mathf.Cos(z * 0.29f);
                        mb.V.Add(new Vector3(x, y, z)); mb.N.Add(Vector3.up); mb.UV.Add(Vector2.zero);
                        mb.C.Add(new Color(lin(lerp(0.6f, 0.55f * v, g)), lin(lerp(0.55f, 0.6f * v, g)), lin(lerp(0.47f, 0.33f * v, g)), 1));
                    }
                for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                    {
                        float x0 = -ext + i * stp, z0 = -ext + j * stp;
                        if (x0 >= -hole - 1e-4f && x0 + stp <= hole + 1e-4f && z0 >= -hole - 1e-4f && z0 + stp <= hole + 1e-4f) continue;
                        int a = j * (n + 1) + i; mb.Tri(a, a + n + 1, a + 1); mb.Tri(a + 1, a + n + 1, a + n + 2);
                    }
                var m = mb.Mesh("skirt"); m.RecalculateNormals();
                var go = MB.Obj(m, Mats.Std(0xffffff, 0.95f, 0, vcol: true), world, "skirt");
            }
            Grid(HALF + 35, 1, HALF); Grid(400, 10, HALF + 35);
            // the entry road carries on south out of the pit
            var r = new MB(); r.Ground(7, 200);
            r.Obj(Mats.Std(0x9c8c74, 0.95f), world, "entry road").transform.position = new Vector3(PIT_ENTRY[0].x, edgeY(40, HALF) + 0.01f, HALF + 100);
        }
    }
}
