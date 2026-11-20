using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // What stands in the gravel pit (buildPit, buildPitExtras): a sign at each pile, the weighbridge and its display,
    // the office, the plants with their conveyors, the pond, boulders, big bags, birches. And the plants at work.
    public partial class Game
    {
        public class Plant { public string id, name; public float x, z, rate, load, cap = 7; public Dictionary<int, float> @out; public int paint; public float[] mix = new float[MATS.Length]; public bool told; public List<Transform> wheels = new List<Transform>(); public Hop hop; public Transform fill; public Material fillMat; public List<Head> heads = new List<Head>(); }
        public struct Hop { public float x, z, top, bottom, half; }
        public struct Head { public float x, y, z, dx, dz; public int m; }
        public Plant[] PLANTS;
        public static readonly Vector2 RACK = new Vector2(10, -36), PIT_GATE = new Vector2(40, 52);
        static readonly Dictionary<string, string> PLANT_TOLD = new Dictionary<string, string> {
            { "crusher", "Krossen går: bärlager från östra bandet, makadam 8–16 från västra" }, { "screen", "Sorteringsverket går: sand åt söder, stenmjöl åt norr, makadam 16–32 åt öster" } };

        // the weighbridge display: the vehicle on the scale, or the gate's name
        RenderTexture scaleRT; string scaleKey = "";

        void BuildPitFixtures()
        {
            PLANTS = new[] {
                new Plant { id = "crusher", name = "Krossen", x = 8, z = 50, @out = new Dictionary<int, float> { { 3, 0.55f }, { 4, 0.45f } }, paint = 0xd9a520, rate = 0.32f },
                new Plant { id = "screen", name = "Sorteringsverket", x = -51, z = 8, @out = new Dictionary<int, float> { { 1, 0.4f }, { 2, 0.25f }, { 5, 0.35f } }, paint = 0x3f7a4a, rate = 0.3f },
            };
            Material steel = Mats.Std(0x3b3f43, 0.5f, 0.5f), wood = Mats.Std(0x6b5a45), conc = Mats.Std(0x9a968d, 0.9f);
            // a sign beside each stockpile: product and price per tonne
            foreach (var p in PIT_PILES)
            {
                string name = p.item ? "Stenblock · Storsäck" : MATS[p.m].n, price = p.item ? "450–520 kr/st" : $"{MATS[p.m].price} kr/t";
                float dx = p.sx - p.x, dz = p.sz - p.z, dl = hypot(dx, dz), qx = -dz / dl, qz = dx / dl;
                float sx = p.x + dx / dl * 6 + qx * 8, sz = p.z + dz / dl * 6 + qz * 8;
                var g = U.Node("sign", world); g.position = new Vector3(sx, heightAt(sx, sz), sz); g.rotation = U.Yaw(Mathf.Atan2(p.sx - sx, p.sz - sz));
                foreach (var ox in new[] { -1.1f, 1.1f }) Kit.Box(0.12f, 3.2f, 0.12f, wood, ox, 1.6f, 0, g);
                var tex = TextTex.Sign(new[] { new TextTex.Line(name, p.item ? 70 : 88, 0.36f), new TextTex.Line(price, 64, 0.74f) }, 2.8f, 1.3f);
                Kit.Board(2.8f, 1.3f, 0.08f, wood, tex, 0, 2.6f, 0.08f, g);
                var stripe = p.item ? Mats.Std(0x8d8b85) : Mats.New(MAT_COL[p.m].gamma, 0.8f);
                Kit.Box(2.8f, 0.12f, 0.1f, stripe, 0, 1.86f, 0.08f, g);
                float yw = g.eulerAngles.y * Mathf.Deg2Rad;
                foreach (var ox in new[] { -1.1f, 1.1f }) pitPosts.Add(new Post { x = sx + Mathf.Cos(yw) * ox, z = sz - Mathf.Sin(yw) * ox, r = 0.15f });
            }
            // the weighbridge: a steel deck in the road with yellow kerbs, and its display on the yard side
            var P = PIT_GATE; float gy = 0.16f;
            Kit.Box(3.4f, 0.1f, 10.5f, steel, P.x, gy, P.y, world);
            foreach (var sx in new[] { -1.75f, 1.75f }) Kit.Box(0.12f, 0.16f, 10.5f, Mats.Std(0xe2b21c, 0.6f), P.x + sx, gy + 0.03f, P.y, world);
            {
                var g = U.Node("scale display", world, P.x - 4.6f, gy, P.y - 6);
                Kit.Box(0.18f, 3.0f, 0.18f, steel, 0, 1.5f, -0.1f, g);
                scaleRT = TextTex.Draw(null, 512, 224, new TextTex.Line[0], Hex(0x121314), Hex(0x3a3d40), true, 6);
                var b = Kit.Box(2.6f, 1.14f, 0.18f, steel, 0, 3.3f, 0, g);
                var face = new MB(); face.Plane(2.6f, 1.14f);
                var fm = Mats.Std(0xffffff, 0.6f, 0, tex: scaleRT, emissive: new Color(0.35f, 0.35f, 0.35f));
                fm.SetTexture("_BaseMap", scaleRT); Kit.Mesh(face.Mesh("scaleface"), fm, b, 0, 0, 0.093f, false);
                g.rotation = U.Yaw(Mathf.Atan2(-PIT_GATE.x + PIT_HUB.x, -PIT_GATE.y + PIT_HUB.y) + PI);
                pitPosts.Add(new Post { x = P.x - 4.6f, z = P.y - 6, r = 0.3f });
                scaleKey = ""; drawScale(true);
            }
            // site office and scale house south of the road
            {
                float ox = P.x + 8.5f, oz = P.y + 2; var g = U.Node("office", world, ox, gy, oz); g.rotation = U.Yaw(PI / 2);
                Material red = Mats.Std(0x8e2b22, 0.8f), white = Mats.Std(0xece8df), glassM = Mats.Std(0x23303a, 0.1f, 0.3f);
                Kit.Box(7, 2.7f, 2.6f, red, 0, 1.35f, 0, g); Kit.Box(7.2f, 0.16f, 2.9f, Mats.Std(0x2c2e30), 0, 2.78f, 0, g);
                foreach (var w0 in new[] { -2.2f, 0, 2.2f }) { Kit.Box(1.3f, 1.0f, 0.05f, glassM, w0, 1.6f, -1.31f, g); Kit.Box(1.42f, 0.08f, 0.08f, white, w0, 1.06f, -1.33f, g); Kit.Box(1.42f, 0.08f, 0.08f, white, w0, 2.14f, -1.33f, g); }
                Kit.Box(0.95f, 2.05f, 0.05f, Mats.Std(0x5b3a2a), 3.0f, 1.03f, -1.31f, g);
                var tex = TextTex.Sign(new[] { new TextTex.Line("BJÖRKÅSENS GRUS", 92, 0.38f), new TextTex.Line("VÅG · KONTOR", 58, 0.76f) }, 4.2f, 0.9f, 0xffffff, 0x8e2b22);
                var sgn = new MB(); sgn.Plane(4.2f, 0.9f); var st = Kit.Mesh(sgn.Mesh("officesign"), Mats.Std(0xffffff, 0.7f, 0, tex: tex), g, -0.4f, 2.42f, -1.34f); st.localRotation = U.Yaw(PI);
                pitBoxes.Add(new BoxO { x = ox, z = oz, yaw = PI / 2, hw = 3.6f, hl = 1.4f });
            }
            // concrete blocks either side of the gate
            foreach (var sx in new[] { -1, 1 }) for (int k = 0; k < 4; k++) { float bx = P.x + sx * 4.2f, bz = P.y + 9 + k * 1.7f; Kit.Box(0.8f, 0.8f, 1.6f, conc, bx, gy + 0.4f, bz, world); pitBoxes.Add(new BoxO { x = bx, z = bz, hw = 0.4f, hl = 0.8f }); }
            BuildPlants(steel);
            // the tool rack: a concrete pad with painted bays and a sign
            {
                var pad = Kit.Box(14, 0.08f, 6, conc, RACK.x, heightAt(RACK.x, RACK.y) + 0.04f, RACK.y + 1, world); Kit.Shadows(pad, false);
                foreach (var bx in new[] { -6f, -2f, 2f, 6f }) Kit.Box(0.12f, 0.1f, 5.2f, Mats.Std(0xe2b21c), RACK.x + bx, heightAt(RACK.x, RACK.y) + 0.09f, RACK.y + 1, world);
                float sx = RACK.x, sz = RACK.y - 3.2f; var sg = U.Node("rack sign", world, sx, heightAt(sx, sz), sz);
                foreach (var ox in new[] { -1.1f, 1.1f }) Kit.Box(0.12f, 2.6f, 0.12f, wood, ox, 1.3f, 0, sg);
                var tex = TextTex.Sign(new[] { new TextTex.Line("REDSKAP", 80, 0.38f), new TextTex.Line("B: koppla loss · ställ dig rakt · B: koppla på", 40, 0.76f) }, 2.8f, 1.1f, 0x2c2e30, 0xf2c21a);
                Kit.Board(2.8f, 1.1f, 0.08f, wood, tex, 0, 2.2f, 0, sg);
                foreach (var ox in new[] { -1.1f, 1.1f }) pitPosts.Add(new Post { x = sx + ox, z = sz, r = 0.15f });
            }
            // boulders in the stone yard, a row of big bags beside them
            { var Y = yardPile(); for (int k = 0; k < 7; k++) addBoulder(Y.x - 3 + (k % 4) * 2.4f + rnd() * 0.4f, Y.z - 3 + (k / 4) * 2.6f, 0.55f + rnd() * 0.4f);
              for (int k = 0; k < 6; k++) addBag(Y.x - 3.5f + (k % 3) * 1.5f, Y.z + 3.2f + (k / 3) * 1.5f); }
            BuildPitExtras(steel, conc);
        }

        void BuildPlants(Material steel)
        {
            Material belt = Mats.Std(0x1c1c1c, 0.8f);
            foreach (var pl in PLANTS)
            {
                Material yel = Mats.Std(pl.paint, 0.5f), yelD = Mats.New(Hex(pl.paint) * 0.75f, 0.55f);
                float X = pl.x, Z = pl.z, y0 = heightAt(X, Z); var g = U.Node(pl.name, world, X, y0, Z);
                foreach (var (lx, lz) in new[] { (-1.4f, -4.4f), (1.4f, -4.4f), (-1.4f, -2.2f), (1.4f, -2.2f) }) { Kit.Box(0.25f, 1.6f, 0.25f, steel, lx, 0.8f, lz, g); pitPosts.Add(new Post { x = X + lx, z = Z + lz, r = 0.25f }); }
                var hb = new MB(); hb.At(Vector3.zero, U.Yaw(PI / 4)).Cyl(2.4f, 1.1f, 1.8f, 4, true);
                Kit.Mesh(hb.Mesh("hopper"), Mats.Std(pl.paint, 0.5f, 0, twoSided: true), g, 0, 2.3f, -3.3f);
                pl.fillMat = Mats.New(new Color(0.6f, 0.5f, 0.4f), 0.95f);
                var fb = new MB(); fb.At(Vector3.zero, U.Yaw(PI / 4)).Cyl(1.6f, 1.0f, 1, 4); // resized as the hopper fills
                pl.fill = Kit.Mesh(fb.Mesh("hopperfill"), pl.fillMat, g, 0, 1.42f, -3.3f); pl.fill.gameObject.SetActive(false);
                pl.hop = new Hop { x = X, z = Z - 3.3f, top = y0 + 3.2f, bottom = y0 + 1.4f, half = 1.6f };
                Kit.Box(3.2f, 2.4f, 3.0f, yel, 0, 1.7f, 0, g); Kit.Box(3.4f, 0.4f, 3.2f, yelD, 0, 3.05f, 0, g);
                foreach (var sx in new[] { -1, 1 }) { var fw = U.Node("flywheel", g, sx * 1.75f, 2.0f, 0.4f); Kit.Cyl(1.0f, 0.25f, Mats.Std(0x3b3f43, 0.5f, 0.5f), fw, 'x', 8); pl.wheels.Add(fw); }
                var scr = Kit.Box(2.6f, 0.5f, 4.2f, yel, 0, 2.2f, 3.6f, g); scr.localRotation = U.Rx(-0.25f);
                foreach (var (lx, lz) in new[] { (-1.1f, 2.2f), (1.1f, 2.2f), (-1.1f, 5.2f), (1.1f, 5.2f) }) Kit.Box(0.2f, 1.6f, 0.2f, steel, lx, 0.8f, lz, g);
                Kit.Box(2.2f, 0.2f, 2.2f, belt, 0, 0.35f, 0, g);
                pitBoxes.Add(new BoxO { x = X, z = Z + 1.6f, hw = 2.2f, hl = 4.2f });
                // conveyors out to the piles: a belt on a lattice boom, with an A-frame leg near the head
                foreach (var p in PIT_PILES.Where(q => q.plant == pl.id))
                {
                    float sx = X + Mathf.Sign(p.x - X) * 1.6f, sz = Z + 2, ex = p.x, ez = p.z, len = hypot(ex - sx, ez - sz), hy = 5.0f;
                    var c = U.Node("conveyor", world, sx, y0 + 0.8f, sz); float cy = Mathf.Atan2(ex - sx, ez - sz); c.rotation = U.Yaw(cy);
                    float pitch = Mathf.Atan2(hy - 0.8f, len), bl = hypot(len, hy - 0.8f);
                    var boom = U.Node("boom", c); boom.localRotation = U.Rx(-pitch);
                    Kit.Box(0.9f, 0.12f, bl, belt, 0, 0.25f, bl / 2, boom); foreach (var ox in new[] { -0.5f, 0.5f }) Kit.Box(0.08f, 0.3f, bl, steel, ox, 0.1f, bl / 2, boom);
                    for (float q = 0; q < bl; q += 1.4f) Kit.Box(1.0f, 0.06f, 0.06f, steel, 0, -0.05f, q, boom);
                    float lz0 = len * 0.72f, ly = (hy - 0.8f) * 0.72f;
                    foreach (var ox in new[] { -0.7f, 0.7f }) { var leg = Kit.Box(0.14f, ly + 0.8f, 0.14f, steel, ox, (ly + 0.8f) / 2 - 0.8f, lz0, c); leg.localRotation = U.Rz(-ox * 0.12f); }
                    pitPosts.Add(new Post { x = sx + Mathf.Sin(cy) * lz0, z = sz + Mathf.Cos(cy) * lz0, r = 1.0f });
                    var hp = boom.TransformPoint(new Vector3(0, 0.3f, bl));
                    pl.heads.Add(new Head { x = hp.x, y = hp.y, z = hp.z, m = p.m, dx = Mathf.Sin(cy), dz = Mathf.Cos(cy) });
                }
            }
        }

        void BuildPitExtras(Material steel, Material conc)
        {
            // the rain pond in the south-west corner, with reeds round it
            var w = new MB(); w.At(Vector3.zero, null, new Vector3(POND.rx * 0.95f, 1, POND.rz * 0.95f)).Cyl(1, 1, 0.01f, 40);
            Kit.Mesh(w.Mesh("pond"), Mats.Std(0x4f6670, 0.08f, 0.2f), world, POND.x, POND.level, POND.z, false);
            var reeds = new MB(); reeds.Tint(Color.white);
            for (int r = 0; r < 140; r++)
            {
                float a = rnd() * 6.28f, d = 0.82f + rnd() * 0.25f, x = POND.x + Mathf.Cos(a) * POND.rx * d, z = POND.z + Mathf.Sin(a) * POND.rz * d, s = 0.7f + rnd() * 0.6f;
                reeds.At(new Vector3(x, heightAt(x, z) - 0.05f + 0.65f * s, z), U.XYZ((rnd() - 0.5f) * 0.3f, rnd() * 6, (rnd() - 0.5f) * 0.3f), Vector3.one * s).Cone(0.05f, 1.3f, 4);
            }
            reeds.Obj(Mats.Std(0x6d7a3a, 0.9f), world, "reeds");
            // container store and the diesel tank by the office; the pit's name at the gate
            {
                float ox = PIT_GATE.x + 12, oz = PIT_GATE.y - 8; var cont = Mats.Std(0x2f5a3e, 0.7f, 0.2f);
                Kit.Box(2.45f, 2.6f, 6.1f, cont, ox, heightAt(ox, oz) + 1.3f, oz, world);
                for (float q = -2.8f; q <= 2.8f; q += 0.35f) Kit.Box(2.52f, 2.5f, 0.05f, cont, ox, heightAt(ox, oz) + 1.3f, oz + q, world);
                pitBoxes.Add(new BoxO { x = ox, z = oz, hw = 1.25f, hl = 3.1f });
                float tx = PIT_GATE.x + 12, tz = PIT_GATE.y - 1; var tank = Kit.Cyl(0.9f, 3.2f, Mats.Std(0xc9b23a, 0.5f, 0.3f), world, 'x', 20); tank.position = new Vector3(tx, heightAt(tx, tz) + 1.4f, tz);
                foreach (var sx in new[] { -1.1f, 1.1f }) Kit.Box(0.25f, 1.0f, 1.4f, steel, tx + sx, heightAt(tx, tz) + 0.5f, tz, world);
                pitPosts.Add(new Post { x = tx, z = tz, r = 1.8f });
                float gx = PIT_GATE.x + 5.5f, gz = HALF - 4; var sg = U.Node("gate sign", world, gx, heightAt(gx, gz), gz); sg.rotation = U.Yaw(PI);
                foreach (var sx in new[] { -1.6f, 1.6f }) Kit.Box(0.14f, 3.0f, 0.14f, Mats.Std(0x6b5a45), sx, 1.5f, 0, sg);
                var tex = TextTex.Sign(new[] { new TextTex.Line("BJÖRKÅSENS GRUSTAG", 72, 0.36f), new TextTex.Line("Sand · Makadam · Bärlager · Stenmjöl", 40, 0.74f) }, 3.6f, 1.2f, 0x2f5a3e, 0xf3efe4);
                Kit.Board(3.6f, 1.2f, 0.08f, steel, tex, 0, 2.5f, 0, sg);
                pitPosts.Add(new Post { x = gx - 1.6f, z = gz, r = 0.2f }); pitPosts.Add(new Post { x = gx + 1.6f, z = gz, r = 0.2f });
            }
            // boulders picked out of the gravel, birches and scrub at the edges of the floor
            var roads = pitRoads();
            bool clearOf(float x, float z, float rr) => roads.All(sg => distSeg(x, z, sg.x, sg.y, sg.z, sg.w) > rr + 4)
                && PIT_PILES.All(p => hypot(x - p.x, z - p.z) > 10 && hypot(x - p.sx, z - p.sz) > 8) && hypot(x - RACK.x, z - RACK.y) > 10
                && PLANTS.All(pl => hypot(x - pl.x, z - pl.z) > 9) && hypot((x - POND.x) / POND.rx, (z - POND.z) / POND.rz) > 1.25f && hypot(x + 8, z - 28) > 6 && hypot(x - EXC_HOME.x, z - EXC_HOME.z) > 6;
            int placed = 0;
            for (int t = 0; t < 400 && placed < 30; t++)
            {
                bool edge = rnd() < 0.6f; float x = edge ? -60 + rnd() * 120 : -58 + rnd() * 116;
                float z = edge ? bankEdge(x) + 2 + rnd() * 5 : -40 + rnd() * 98, sc = 0.45f + rnd() * (rnd() < 0.8f ? 0.6f : 1.0f);
                if (Mathf.Abs(x) > HALF - 3 || z > HALF - 3 || !clearOf(x, z, sc) || itemHit(x, z, sc + 1)) continue;
                addBoulder(x, z, sc); placed++;
            }
            var trunks = new MB(); var crowns = new MB(); int nt = 0;
            for (int t = 0; t < 600 && nt < 60; t++)
            {
                float r = rnd(), x = -HALF + 2 + rnd() * (SIZE - 4), z = r < 0.5f ? HALF - 1 - rnd() * 7 : -HALF - 2 - rnd() * 30;
                if (r < 0.5f && Mathf.Abs(x - PIT_GATE.x) < 9) continue;
                if (z > -HALF && !clearOf(x, z, 1.2f)) continue;
                float s0 = 0.7f + rnd() * 0.6f; var rot = U.Yaw(rnd() * 6.3f); var sc = new Vector3(s0, s0 * (0.9f + rnd() * 0.3f), s0); var at = new Vector3(x, edgeY(x, z) - 0.05f, z);
                trunks.M = Matrix4x4.TRS(at, rot, sc) * Matrix4x4.Translate(new Vector3(0, 2.1f, 0)); trunks.Cyl(0.07f, 0.11f, 4.2f, 6);
                crowns.Tint(Color.HSVToRGB(0.22f + rnd() * 0.05f, 0.45f, 0.4f + rnd() * 0.1f).linear);
                crowns.M = Matrix4x4.TRS(at, rot, sc) * Matrix4x4.TRS(new Vector3(0, 4.6f, 0), Quaternion.identity, new Vector3(1, 1.5f, 1)); crowns.Sphere(1.3f, 7, 4);
                if (Mathf.Abs(x) < HALF && Mathf.Abs(z) < HALF) pitPosts.Add(new Post { x = x, z = z, r = 0.25f });
                nt++;
            }
            trunks.Obj(Mats.Std(0xe9e6df, 0.8f), world, "birch trunks");
            crowns.Obj(Mats.Std(0xffffff, 0.9f, 0, vcol: true), world, "birch crowns");
        }

        void drawScale(bool force = false)
        {
            if (!scaleRT) return;
            var V = fleet.FirstOrDefault(W => hypot(W.x - PIT_GATE.x, W.z - PIT_GATE.y) < 6);
            float Wt = V != null ? vTonnes(V) + V.items.Sum(i => i.w) : 0;
            string key = V != null ? $"{Wt:0.0}|{V.order.cust}" : "off";
            if (!force && key == scaleKey) return;
            scaleKey = key;
            TextTex.Draw(scaleRT, 512, 224, new[] {
                new TextTex.Line($"{Wt,4:0.0} t", 118, 0.41f, Hud.Bold, Hex(V != null ? 0xff3b2a : 0x5a2a22)),
                new TextTex.Line(V != null ? $"{V.order.cust.ToUpper()} · {orderShort(V.order).ToUpper()}" : "BJÖRKÅSENS VÅG", 34, 0.8f, Hud.Semi, Hex(0xffb347)) },
                Hex(0x121314), Hex(0x3a3d40), true, 6);
        }

        // ---- the plants: naturgrus (or anything) in a feed hopper comes out split between the plant's products ----
        bool crusherCatch(Clump P)
        {
            if (PLANTS == null) return false;
            foreach (var pl in PLANTS)
            {
                var H = pl.hop;
                if (Mathf.Abs(P.p.x - H.x) > H.half || Mathf.Abs(P.p.z - H.z) > H.half || P.p.y > H.top + 0.3f) continue;
                float surf = H.bottom + 0.1f + pl.load / pl.cap * (H.top - H.bottom - 0.3f);
                if (P.p.y > surf) continue;
                if (pl.load < pl.cap)
                {
                    pl.load += P.vol; pl.mix[P.m] += P.vol;
                    if (!pl.told) { pl.told = true; Toast(PLANT_TOLD[pl.id], 4.2f); }
                }
                else depositAt(H.x + (rnd() - 0.5f) * 4, H.z - H.half - 0.8f, P.vol, P.m);
                return true;
            }
            return false;
        }
        void updatePlants(float dt)
        {
            foreach (var pl in PLANTS)
            {
                bool run = pl.load > 0.001f;
                foreach (var w in pl.wheels) w.localRotation *= U.Rx((run ? 7 : 0) * dt);
                pl.fill.gameObject.SetActive(run);
                if (run)
                {
                    float f = clamp(pl.load / pl.cap, 0, 1), H = 1.72f * Mathf.Max(f, 0.04f);
                    pl.fill.localScale = new Vector3(lerp(0.7f, 1.4f, f), H, lerp(0.7f, 1.4f, f)); pl.fill.localPosition = new Vector3(0, 1.42f + H / 2, -3.3f);
                    pl.fillMat.SetColor("_BaseColor", mixColor(pl.mix));
                }
                if (!run) continue;
                float rate = Mathf.Min(pl.load, pl.rate * dt);
                drawMix(pl.mix, pl.load, rate); pl.load -= rate;
                pit.dayStats.made += rate;
                foreach (var hd in pl.heads)
                {
                    float v = rate * (pl.@out.TryGetValue(hd.m, out var o) ? o : 0); int n = Mathf.Max(1, Mathf.RoundToInt(v / 0.005f));
                    for (int q = 0; q < n && parts.Count < MAXP; q++) parts.Add(new Clump { p = new Vector3(hd.x + (rnd() - 0.5f) * 0.4f, hd.y, hd.z + (rnd() - 0.5f) * 0.4f), v = new Vector3(hd.dx * 1.2f + (rnd() - 0.5f) * 0.4f, 0, hd.dz * 1.2f + (rnd() - 0.5f) * 0.4f), vol = v / n, r = rnd() * 6, m = hd.m });
                    var (a0, a1, b0, b1) = relaxBox(hd.x, hd.z, 36); relaxOnce(true, a0, a1, b0, b1);
                }
            }
        }
    }
}
