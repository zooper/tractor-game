using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Backlot.U;

namespace Backlot
{
    // The terrain drawn from the heightfield: chunks of 64 x 64 cells, each its own mesh (so they are culled
    // and only the ones that changed are sent again). Colours are worked out per vertex like terrainRows() in
    // index.html: the ground, then the material on top, speckled by its grain, with a cheap occlusion in dips.
    public partial class Game
    {
        const int CH = 64;
        class Chunk { public int i0, j0, n, m; public Mesh mesh; public Vector3[] v, nr; public Color[] c; public bool dirty; }
        Chunk[] chunks; int chunksX;
        Color[] tcol; Vector3[] tnrm; // per grid vertex, linear colour and normal
        public bool gradeView;
        Material terrainMat;

        static readonly float[] GRASS_A = { 0.78f, 0.62f, 0.35f }, GRASS_B = { 0.87f, 0.72f, 0.44f }, ROADC = { 0.61f, 0.55f, 0.45f };

        void BuildTerrain()
        {
            tcol = new Color[NV]; tnrm = new Vector3[NV];
            terrainMat = Mats.New(Color.white, 0.92f, 0, vcol: true);
            var root = U.Node("Terrain", world);
            chunksX = (N + CH - 1) / CH;
            chunks = new Chunk[chunksX * chunksX];
            for (int cj = 0; cj < chunksX; cj++) for (int ci = 0; ci < chunksX; ci++)
                {
                    var C = new Chunk { i0 = ci * CH, j0 = cj * CH };
                    C.n = Mathf.Min(CH, N - C.i0); C.m = Mathf.Min(CH, N - C.j0);
                    int vw = C.n + 1, vh = C.m + 1;
                    C.v = new Vector3[vw * vh]; C.nr = new Vector3[vw * vh]; C.c = new Color[vw * vh];
                    var tri = new int[C.n * C.m * 6]; int q = 0;
                    for (int j = 0; j < C.m; j++) for (int i = 0; i < C.n; i++)
                        {
                            int a = j * vw + i, b = a + 1, c = a + vw, d = c + 1;
                            // three.js's order (a, c, b), (b, c, d): counter-clockwise seen from above in the game's coordinates
                            tri[q++] = a; tri[q++] = c; tri[q++] = b; tri[q++] = b; tri[q++] = c; tri[q++] = d;
                        }
                    for (int j = 0; j < vh; j++) for (int i = 0; i < vw; i++) C.v[j * vw + i] = new Vector3(wx(C.i0 + i), 0, wz(C.j0 + j));
                    C.mesh = new Mesh { name = "terrain" }; C.mesh.MarkDynamic();
                    C.mesh.SetVertices(C.v); C.mesh.SetTriangles(tri, 0);
                    var go = MB.Obj(C.mesh, terrainMat, root, $"chunk{ci}_{cj}", shadows: true);
                    go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
                    chunks[cj * chunksX + ci] = C;
                }
            dirtyAll(); UpdateTerrain();
        }

        // recompute the changed cells (plus a margin for the normals and the occlusion) and refresh their chunks
        void UpdateTerrain()
        {
            if (di1 < di0 || dj1 < dj0) return;
            int i0 = Mathf.Max(0, di0 - 2), i1 = Mathf.Min(N, di1 + 2), j0 = Mathf.Max(0, dj0 - 2), j1 = Mathf.Min(N, dj1 + 2);
            di0 = dj0 = int.MaxValue; di1 = dj1 = -1;
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) ShadeVertex(i, j);
            int c0 = Mathf.Max(0, (i0 - 1) / CH), c1 = Mathf.Min(chunksX - 1, i1 / CH), r0 = Mathf.Max(0, (j0 - 1) / CH), r1 = Mathf.Min(chunksX - 1, j1 / CH);
            for (int cj = r0; cj <= r1; cj++) for (int ci = c0; ci <= c1; ci++)
                {
                    var C = chunks[cj * chunksX + ci]; int vw = C.n + 1;
                    for (int j = 0; j <= C.m; j++) for (int i = 0; i <= C.n; i++)
                        {
                            int k = idx(C.i0 + i, C.j0 + j), q = j * vw + i;
                            C.v[q].y = h[k]; C.nr[q] = tnrm[k]; C.c[q] = tcol[k];
                        }
                    C.mesh.SetVertices(C.v); C.mesh.SetNormals(C.nr); C.mesh.SetColors(C.c); C.mesh.RecalculateBounds();
                }
        }

        void ShadeVertex(int i, int j)
        {
            int k = j * ROW + i;
            float hl = h[i > 0 ? k - 1 : k], hr = h[i < N ? k + 1 : k], hu = h[j > 0 ? k - ROW : k], hd = h[j < N ? k + ROW : k];
            var nrm = new Vector3(hl - hr, 2 * CS, hu - hd).normalized;
            tnrm[k] = nrm;
            float n = nz[k], r, g, b;
            ShadeGround(k, i, j, n, nrm, out r, out g, out b);
            // cheap ambient occlusion: darken vertices that sit below their surroundings, so pits read as holes
            if (i > 1 && j > 1 && i < N - 1 && j < N - 1)
            {
                float avg = (h[k - 2] + h[k + 2] + h[k - 2 * ROW] + h[k + 2 * ROW] + hl + hr + hu + hd) / 8;
                float ao = clamp(1 - (avg - h[k]) * 2.4f, 0.45f, 1);
                r *= ao; g *= ao; b *= ao;
            }
            tcol[k] = new Color(lin(r), lin(g), lin(b), 1);
        }

        // Granbacka's and Skogsskiftet's ground in the season's colours: gravel roads with paler wheel tracks and
        // stones, grass, forest floor, mires; loose gravel on top; dips below the built surface dark and muddy
        void ShadeCountry(int k, int i, int j, float n, out float r, out float g, out float b)
        {
            int kd = kind[k]; float sp = hash(k, 12.9898f, 43758.5453f) - 0.5f; var S = SEASON_GRASS;
            if (kd == 4) { r = 0.3f + 0.04f * n; g = 0.3f + 0.03f * n; b = 0.24f; }
            else if (kd == 1 || kd == 3)
            {
                float stone = hash(k, 91.7f, 23421.631f), v = 1 + 0.1f * sp + 0.05f * (n - 0.5f);
                r = 0.6f * v; g = 0.53f * v; b = 0.42f * v;
                if (kd == 3) { r *= 0.96f; g *= 0.95f; b *= 0.94f; }
                if (stone > 0.86f) { float d = stone > 0.95f ? 1.18f : 0.78f; r *= d; g *= d; b *= d; }
            }
            else if (kd == 2) { r = lerp(0.3f, 0.42f, n) * (1 + 0.1f * sp); g = lerp(0.34f, 0.33f, n) * (1 + 0.1f * sp); b = lerp(0.18f, 0.22f, n); }
            else { float v = 0.86f + 0.24f * n + 0.06f * sp; r = S[0] * v; g = S[1] * v; b = S[2] * v; }
            int mm = mat[k]; float dep = h[k] - hMin[k];
            if (mm != 0 && dep > 0.004f) { var Mt = MATS[mm]; float gr = 1 + sp * Mt.grain * 2, t = clamp(dep / 0.05f, 0, 1); r = lerp(r, Mt.col[0] * gr, t); g = lerp(g, Mt.col[1] * gr, t); b = lerp(b, Mt.col[2] * gr, t); }
            float low = orig[k] - h[k];
            if ((kd == 1 || (FOREST && (kd == 2 || kd == 0))) && low > 0.03f)
            {
                float t = clamp((low - 0.03f) / 0.08f, 0, 1);
                r = lerp(r, 0.38f, 0.6f * t); g = lerp(g, 0.32f, 0.6f * t); b = lerp(b, 0.25f, 0.6f * t);
            }
        }
        public float[] SEASON_GRASS = { 0.42f, 0.58f, 0.25f };

        // the gravel pit's ground: packed yard gravel or the road, then whatever material lies on top
        void ShadeGround(int k, int i, int j, float n, Vector3 nrm, out float r, out float g, out float b)
        {
            if (RURAL || FOREST) { ShadeCountry(k, i, j, n, out r, out g, out b); return; }
            if (kind[k] == 1) { r = ROADC[0]; g = ROADC[1]; b = ROADC[2]; }
            else
            {
                float fn = 0.5f + 0.5f * Mathf.Sin(i * CS * 0.21f + Mathf.Sin(j * CS * 0.17f) * 2) * Mathf.Cos(j * CS * 0.19f), gs = hash(k, 78.233f, 43758.5453f) - 0.5f;
                r = 0.59f + 0.05f * fn + 0.035f * gs; g = 0.545f + 0.045f * fn + 0.032f * gs; b = 0.465f + 0.035f * fn + 0.028f * gs;
            }
            int mm = mat[k]; float dep = h[k] - hMin[k];
            if (mm != 0 && dep > 0.004f)
            {
                var Mt = MATS[mm]; float sp = hash(k, 12.9898f, 43758.5453f), gr = 1 + (sp - 0.5f) * Mt.grain * 2;
                bool grass = mm == 6 && dist[k] < 0.5f;
                float c0 = Mt.col[0], c1 = Mt.col[1], c2 = Mt.col[2];
                if (grass) { c0 = lerp(GRASS_A[0], GRASS_B[0], n) * 0.75f; c1 = lerp(GRASS_A[1], GRASS_B[1], n) * 0.82f; c2 = lerp(GRASS_A[2], GRASS_B[2], n) * 0.6f; }
                else if (mm == 6)
                { // layered sand and gravel in the pit faces
                    float band = Mathf.Sin(h[k] * 3.1f + Mathf.Sin(i * CS * 0.13f) * 0.9f + Mathf.Sin(j * CS * 0.11f) * 0.6f);
                    if (band > 0.6f) { c0 = 0.62f; c1 = 0.49f; c2 = 0.34f; }
                    else if (band < -0.7f) { c0 = 0.82f; c1 = 0.71f; c2 = 0.52f; }
                    else if (band > -0.08f && band < 0.06f) { c0 = 0.47f; c1 = 0.4f; c2 = 0.33f; }
                }
                float t = clamp(dep / 0.06f, 0, 1), v = (grass ? 1 : gr) * lerp(1, 0.82f, clamp((1 - nrm.y) * 3, 0, 1)); // steep faces darker
                r = lerp(r, c0 * v, t); g = lerp(g, c1 * v, t); b = lerp(b, c2 * v, t);
                if (gradeView && dep > 0.02f && focusOrderMat > 0)
                {
                    if (mm == focusOrderMat) { r = lerp(r, 0.45f, 0.55f); g = lerp(g, 0.85f, 0.55f); b = lerp(b, 0.35f, 0.55f); }
                    else if (mm == MIXED) { r = lerp(r, 0.9f, 0.55f); g = lerp(g, 0.25f, 0.55f); b = lerp(b, 0.2f, 0.55f); }
                }
            }
        }
        int focusOrderMat = 0;
    }
}
