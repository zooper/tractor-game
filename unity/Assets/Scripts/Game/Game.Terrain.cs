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
        class Chunk
        {
            public int i0,j0,n,m,minX,maxX,minZ,maxZ;
            public Mesh mesh;
            public Vector3[] v,nr;
            public Color[] c;
            public bool dirty;
        }
        Chunk[] chunks; int chunksX;
        readonly List<Chunk> dirtyChunks=new();
        int lastTerrainChunks,lastTerrainVertices;
        Color[] tcol; Vector3[] tnrm; // per grid vertex, linear colour and normal
        Color32[] mapGround; // The same shade in display space, before terrain's linear conversion.
        public bool gradeView;
        Material terrainMat;

        static readonly float[] GRASS_A = { 0.78f, 0.62f, 0.35f }, GRASS_B = { 0.87f, 0.72f, 0.44f }, ROADC = { 0.61f, 0.55f, 0.45f };

        void BuildTerrain()
        {
            tcol = new Color[NV]; tnrm = new Vector3[NV];mapGround=new Color32[NV];
            terrainMat = Mats.New(Color.white, 0.92f, 0, vcol: true);
            if(VILLAGE)terrainMat.SetFloat("_IceTerrain",1);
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

        // Each chunk is uploaded at most once per frame. Adjacent meshes share their
        // edge vertices, so include both copies and the normal/occlusion apron.
        void MarkTerrainRect(int i0,int i1,int j0,int j1)
        {
            if(chunks==null)return; // BuildTerrain marks the entire mesh after initialization.
            i0=Mathf.Max(0,i0-2);i1=Mathf.Min(N,i1+2);
            j0=Mathf.Max(0,j0-2);j1=Mathf.Min(N,j1+2);
            int c0=Mathf.Max(0,(i0-1)/CH),c1=Mathf.Min(chunksX-1,i1/CH);
            int r0=Mathf.Max(0,(j0-1)/CH),r1=Mathf.Min(chunksX-1,j1/CH);
            for(int z=r0;z<=r1;z++)for(int x=c0;x<=c1;x++)
            {
                var c=chunks[z*chunksX+x];
                int loX=Mathf.Max(i0,c.i0),hiX=Mathf.Min(i1,c.i0+c.n);
                int loZ=Mathf.Max(j0,c.j0),hiZ=Mathf.Min(j1,c.j0+c.m);
                if(!c.dirty)
                {
                    c.dirty=true;dirtyChunks.Add(c);
                    c.minX=loX;c.maxX=hiX;c.minZ=loZ;c.maxZ=hiZ;
                }
                else
                {
                    c.minX=Mathf.Min(c.minX,loX);c.maxX=Mathf.Max(c.maxX,hiX);
                    c.minZ=Mathf.Min(c.minZ,loZ);c.maxZ=Mathf.Max(c.maxZ,hiZ);
                }
            }
        }
        void UpdateTerrain()
        {
            if(SNOW)RefreshSnowfallRows();
            lastTerrainChunks=dirtyChunks.Count;lastTerrainVertices=0;
            foreach(var c in dirtyChunks)
            {
                int vw=c.n+1;
                for(int j=c.minZ;j<=c.maxZ;j++)for(int i=c.minX;i<=c.maxX;i++)
                {
                    ShadeVertex(i,j);
                    int k=idx(i,j),q=(j-c.j0)*vw+i-c.i0;
                    c.v[q].y=h[k];c.nr[q]=tnrm[k];c.c[q]=tcol[k];
                }
                lastTerrainVertices+=(c.maxX-c.minX+1)*(c.maxZ-c.minZ+1);
                c.mesh.SetVertices(c.v);c.mesh.SetNormals(c.nr);c.mesh.SetColors(c.c);c.mesh.RecalculateBounds();
                c.dirty=false;
            }
            dirtyChunks.Clear();
        }

        internal bool CheckSparseTerrain()
        {
            const int edge=CH*2;
            int a=idx(edge,edge),b=idx(edge+CH*3+15,edge+CH*3+17);
            int oldChunks=0,newChunks=0,oldVertices=0,newVertices=0;
            var watch=new System.Diagnostics.Stopwatch();
            double oldMs=0,newMs=0;
            bool match=true;
            for(int pass=0;pass<13;pass++)
            {
                MarkTerrainRect(edge,edge+CH*3+15,edge,edge+CH*3+17);
                watch.Restart();UpdateTerrain();watch.Stop();
                oldChunks=lastTerrainChunks;oldVertices=lastTerrainVertices;
                if(pass>0)oldMs+=watch.Elapsed.TotalMilliseconds/12;
                h[a]+=.01f;h[b]+=.01f;
                dirtyCell(a);dirtyCell(b);
                watch.Restart();UpdateTerrain();watch.Stop();
                newChunks=lastTerrainChunks;newVertices=lastTerrainVertices;
                if(pass>0)newMs+=watch.Elapsed.TotalMilliseconds/12;
                for(int z=1;z<=2;z++)for(int x=1;x<=2;x++)
                {
                    var c=chunks[z*chunksX+x];
                    int p=(edge-c.j0)*(c.n+1)+edge-c.i0;
                    match &= Mathf.Abs(c.v[p].y-h[a])<.00001f;
                    match &= (c.nr[p]-tnrm[a]).sqrMagnitude<1e-10f;
                }
            }
            Debug.Log($"TEST terrain bursts: wide rectangle {oldChunks} chunks / {oldVertices} vertices / {oldMs:F2} ms; sparse {newChunks} chunks / {newVertices} vertices / {newMs:F2} ms; seams agree {match}");
            return match&&newChunks==5&&oldChunks>newChunks&&newVertices<oldVertices/100;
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
            float gloss=VILLAGE&&markS[k]==7&&kind[k]<7?RinkGloss(k):0;
            tcol[k] = new Color(lin(r), lin(g), lin(b), gloss);
            mapGround[k]=(Color32)new Color(r,g,b,1);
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
                float t = kd == 1 && rAcross != null && rAcross[k] != 127 ? Mathf.Abs(rAcross[k]) / 100f : -1;
                if (t >= 0)
                {
                    // a grusväg: two packed, paler wheel tracks, looser browner gravel at the edges and down the middle
                    float track = Mathf.Max(0, 1 - Mathf.Abs(t - 0.48f) / 0.17f), mid = Mathf.Max(0, 1 - t / 0.16f), edge = clamp((t - 0.78f) / 0.22f, 0, 1);
                    r = lerp(r, 0.66f * v, 0.6f * track); g = lerp(g, 0.6f * v, 0.6f * track); b = lerp(b, 0.5f * v, 0.6f * track);
                    float loose = Mathf.Max(edge, mid * 0.7f); r = lerp(r, 0.5f * v, loose); g = lerp(g, 0.42f * v, loose); b = lerp(b, 0.31f * v, loose);
                    if (rNarrow[k] != 0 && !Winter) { float gr = mid * (0.35f + 0.3f * n); r = lerp(r, S[0] * 0.85f, gr); g = lerp(g, S[1] * 0.85f, gr); b = lerp(b, S[2] * 0.85f, gr); }
                }
                else if (kd == 3) { r *= 0.96f; g *= 0.95f; b *= 0.94f; }
                if (stone > 0.86f) { float d = stone > 0.95f ? 1.18f : 0.78f; r *= d; g *= d; b *= d; }
                if (Winter) { r = lerp(r, 0.8f, 0.25f); g = lerp(g, 0.8f, 0.25f); b = lerp(b, 0.82f, 0.25f); } // frost on the gravel
            }
            else if (kd == 2 && Winter) { r = 0.88f + 0.04f * n; g = 0.9f + 0.04f * n; b = 0.94f + 0.03f * n; }
            else if (kd == 2) { r = lerp(0.3f, 0.42f, n) * (1 + 0.1f * sp); g = lerp(0.34f, 0.33f, n) * (1 + 0.1f * sp); b = lerp(0.18f, 0.22f, n); }
            else { float v = 0.86f + 0.24f * n + 0.06f * sp; r = S[0] * v; g = S[1] * v; b = S[2] * v; }
            int mm = mat[k]; float dep = h[k] - hMin[k];
            if (mm != 0 && dep > 0.004f) { var Mt = MATS[mm]; float gr = 1 + sp * Mt.grain * 2, t = clamp(dep / 0.05f, 0, 1); r = lerp(r, Mt.col[0] * gr, t); g = lerp(g, Mt.col[1] * gr, t); b = lerp(b, Mt.col[2] * gr, t); }
            float low = orig[k] - h[k];
            if ((kd == 1 || (FOREST && (kd == 2 || kd == 0))) && low > 0.03f)
            {
                float t = clamp((low - 0.03f) / 0.08f, 0, 1);
                r = lerp(r, 0.38f, 0.6f * t); g = lerp(g, 0.32f, 0.6f * t); b = lerp(b, 0.25f, 0.6f * t);
                if (RURAL && rur.wet > 0.3f && low > 0.06f && !Winter) { float w = clamp((rur.wet - 0.3f) * 2, 0, 1) * clamp((low - 0.06f) / 0.05f, 0, 1); r = lerp(r, 0.32f, w); g = lerp(g, 0.38f, w); b = lerp(b, 0.42f, w); }
            }
            // G: the jobs' high and low spots, red too low, blue too high, green right
            if (gradeView && jobMask != null && jobMask[k] != 0)
            {
                float d = h[k] - orig[k];
                if (d < -0.03f) { r = lerp(r, 0.9f, 0.55f); g = lerp(g, 0.25f, 0.55f); b = lerp(b, 0.2f, 0.55f); }
                else if (d > 0.05f) { r = lerp(r, 0.25f, 0.55f); g = lerp(g, 0.45f, 0.55f); b = lerp(b, 0.95f, 0.55f); }
                else { r = lerp(r, 0.4f, 0.45f); g = lerp(g, 0.8f, 0.45f); b = lerp(b, 0.35f, 0.45f); }
            }
        }
        public float[] SEASON_GRASS = { 0.42f, 0.58f, 0.25f };
        bool Winter => RURAL && seasonIx(rur.day) == 3;

        // the gravel pit's ground: packed yard gravel or the road, then whatever material lies on top
        void ShadeGround(int k, int i, int j, float n, Vector3 nrm, out float r, out float g, out float b)
        {
            if (RURAL || FOREST) { ShadeCountry(k, i, j, n, out r, out g, out b); return; }
            if (SNOW) { ShadeSnow(k, n, out r, out g, out b); return; }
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
