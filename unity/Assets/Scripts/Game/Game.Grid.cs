using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // The heightfield: the ground as a grid of N x N cells (CS metres each) over a square of SIZE metres centred on
    // the origin. h is the surface, orig what it was at the start, hMin the floor that can't be dug (the packed yard),
    // mat which material lies on top, kind what the ground is (0 open, 1 road, ...), dist how disturbed it is
    // (grass grows on 0), nz a fixed noise for colour. Ported from index.html's heightfield section.
    public partial class Game
    {
        public int N, ROW, NV;
        public float SIZE, CS, A, HALF, TALUS;
        public float[] h, orig, hMin, dist, nz;
        public byte[] kind, mat;

        public int idx(int i, int j) => j * ROW + i;
        public float wx(int i) => -HALF + i * CS;
        public float wz(int j) => -HALF + j * CS;

        void AllocGrid(int n, float size, float talusK)
        {
            N = n; SIZE = size; CS = SIZE / N; A = CS * CS; HALF = SIZE / 2; NV = (N + 1) * (N + 1); ROW = N + 1;
            TALUS = talusK * CS;
            h = new float[NV]; orig = new float[NV]; hMin = new float[NV]; dist = new float[NV]; nz = new float[NV];
            kind = new byte[NV]; mat = new byte[NV];
        }

        public float heightAt(float x, float z)
        {
            float fx = (x + HALF) / CS, fz = (z + HALF) / CS;
            if (fx < 0 || fz < 0 || fx >= N || fz >= N) return 0;
            int i = (int)fx, j = (int)fz; float tx = fx - i, tz = fz - j; int k = j * ROW + i;
            float bow=BowDepth(x,z);
            return bow>0?TerrainMeshHeight(x,z)+bow:lerp(lerp(h[k], h[k + 1], tx), lerp(h[k + ROW], h[k + ROW + 1], tx), tz);
        }
        public float sampleAt(float[] arr, float x, float z)
        {
            float fx = clamp((x + HALF) / CS, 0, N - 0.001f), fz = clamp((z + HALF) / CS, 0, N - 0.001f);
            int i = (int)fx, j = (int)fz; float tx = fx - i, tz = fz - j; int k = j * ROW + i;
            return lerp(lerp(arr[k], arr[k + 1], tx), lerp(arr[k + ROW], arr[k + ROW + 1], tx), tz);
        }
        public float edgeY(float x, float z) => heightAt(clamp(x, -HALF + 0.01f, HALF - 0.01f), clamp(z, -HALF + 0.01f, HALF - 0.01f));

        public void dirtyCell(int k) { int j=k/ROW,i=k-j*ROW; MarkTerrainRect(i,i,j,j); }
        public void dirtyAll()=>MarkTerrainRect(0,N,0,N);

        // a cell was dug or filled: it shows as worked ground and the grass round it goes
        public void disturb(int k)
        {
            if(SNOW)ClampInactiveDryPack(k);
            dirtyCell(k);
            if (dist[k] >= 1) return;
            dist[k] = 1;
            int ci = k % ROW, cj = k / ROW;
            for (int dj = -3; dj <= 3; dj++) for (int di = -3; di <= 3; di++)
                {
                    int i = ci + di, j = cj + dj;
                    if (di * di + dj * dj <= 10 && i >= 0 && j >= 0 && i <= N && j <= N) tufts?.Hide(j * ROW + i);
                }
            foreach (var o in new[] { 1, -1, ROW, -ROW }) { int n = k + o; if (n >= 0 && n < NV && dist[n] < 0.5f) { dist[n] = 0.5f; tufts?.Hide(n); dirtyCell(n); } }
        }

        // material m (add metres of it) lands on cell c: it takes over a bare or thin cell, mixes into a thick one
        public const int MIXED = 7;
        public void mixInto(int c, float add, int m)
        {
            int cur = mat[c]; if (cur == m || m == 0) return;
            float depth = h[c] - hMin[c];
            if (depth < 0.02f || cur == 0) { mat[c] = (byte)m; return; }
            float f = add / (depth + add);
            if (f > 0.85f) mat[c] = (byte)m; else if (f > 0.04f) mat[c] = MIXED;
        }

        // Loose material slumps to its angle of repose: any step steeper than TALUS between neighbours flows down.
        public bool relaxOnce(bool markDisturb, int i0, int i1, int j0, int j1)
        {
            bool moved = false; const float fr = 0.25f;
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                {
                    int k = j * ROW + i;
                    if (SNOW && kind[k] >= 7) continue;
                    for (int s = 0; s < 2; s++)
                    {
                        int n = s == 1 ? k + ROW : k + 1;
                        if(SNOW&&DryActivePair(i,j,i+1-s,j+s))continue;
                        if (SNOW && (kind[n] >= 7 || (VILLAGE && CrossesRinkBoard(wx(i),wz(j),wx(i+(s==0?1:0)),wz(j+s))))) continue;
                        float d = h[k] - h[n], tal = TALUS;
                        // A fresh rotary cut leaves a shear face; it does not immediately slump back into the swath.
                        if (SNOW && FreshBlowerCut(d > 0 ? n : k)) tal = Mathf.Max(tal,1.9f);
                        if (d > tal)
                        {
                            float m = Mathf.Min((d - tal) * fr, h[k] - hMin[k] - (SNOW?dryPackedDepth(k):0));
                            if (m > 0) { mixInto(n, m, mat[k]); h[k] -= m; h[n] += m; if (m > 0.003f) { moved = true; if (markDisturb) { disturb(k); disturb(n); } } }
                        }
                        else if (-d > tal)
                        {
                            float m = Mathf.Min((-d - tal) * fr, h[n] - hMin[n] - (SNOW?dryPackedDepth(n):0));
                            if (m > 0) { mixInto(k, m, mat[n]); h[n] -= m; h[k] += m; if (m > 0.003f) { moved = true; if (markDisturb) { disturb(k); disturb(n); } } }
                        }
                    }
                }
            return moved;
        }
        public bool relaxAll(bool markDisturb) => relaxOnce(markDisturb, 2, N - 2, 2, N - 2);
        public (int, int, int, int) relaxBox(float x, float z, int r)
        {
            int ci = Mathf.RoundToInt((x + HALF) / CS), cj = Mathf.RoundToInt((z + HALF) / CS);
            return (clamp(ci - r, 2, N - 2), clamp(ci + r, 2, N - 2), clamp(cj - r, 2, N - 2), clamp(cj + r, 2, N - 2));
        }

        // vol cubic metres of material m land at (x, z), shared over the four cells round it
        public void depositAt(float x, float z, float vol, int m = -1)
        {
            float fx = clamp((x + HALF) / CS, 3, N - 4), fz = clamp((z + HALF) / CS, 3, N - 4);
            int i = (int)fx, j = (int)fz; float tx = fx - i, tz = fz - j; int k = j * ROW + i; float dh = vol / A;
            float w0 = (1 - tx) * (1 - tz), w1 = tx * (1 - tz), w2 = (1 - tx) * tz, w3 = tx * tz;
            if (SNOW)
            {
                if (kind[k] == 8 || kind[k + 1] == 8) { riverVol += vol; return; } // into the river
                // snow never lands inside a building: that share goes to the cells along the wall
                if (kind[k] == 7) w0 = 0; if (kind[k + 1] == 7) w1 = 0; if (kind[k + ROW] == 7) w2 = 0; if (kind[k + ROW + 1] == 7) w3 = 0;
                if(VILLAGE)
                {
                    if(CrossesRinkBoard(x,z,wx(i),wz(j))) w0=0;
                    if(CrossesRinkBoard(x,z,wx(i+1),wz(j))) w1=0;
                    if(CrossesRinkBoard(x,z,wx(i),wz(j+1))) w2=0;
                    if(CrossesRinkBoard(x,z,wx(i+1),wz(j+1))) w3=0;
                }
                float ws = w0 + w1 + w2 + w3; if (ws <= 0) return; w0 /= ws; w1 /= ws; w2 /= ws; w3 /= ws;
            }
            Add(k, dh * w0, m); Add(k + 1, dh * w1, m); Add(k + ROW, dh * w2, m); Add(k + ROW + 1, dh * w3, m);
        }
        void Add(int c, float add, int m) { if (add <= 0) return; if (m >= 0 && !SNOW) mixInto(c, add, m); h[c] += add; if (SNOW && h[c] > gnd[c] + 2) h[c] = gnd[c] + 2; disturb(c); }
        // pushing material from (sx, sz) toward (tx, tz); a target inside a building drops it where it was
        public void pushTo(float sx, float sz, float tx, float tz, float vol, int m)
        {
            if (SNOW && CrossesRinkBoard(sx, sz, tx, tz))
            {
                float lo=0, hi=1;
                for(int n=0;n<9;n++) { float t=(lo+hi)*.5f; if(CrossesRinkBoard(sx,sz,lerp(sx,tx,t),lerp(sz,tz,t))) hi=t; else lo=t; }
                float length=hypot(tx-sx,tz-sz);
                float tNear=Mathf.Max(0,lo-CS*.85f/Mathf.Max(.001f,length));
                float px=lerp(sx,tx,tNear), pz=lerp(sz,tz,tNear);
                DepositSnowWithCapacity(sx,sz,px,pz,vol);
                return;
            }
            if (SNOW) { int k = clamp(Mathf.RoundToInt((tz + HALF) / CS), 3, N - 3) * ROW + clamp(Mathf.RoundToInt((tx + HALF) / CS), 3, N - 3); if (kind[k] == 7) { depositAt(sx, sz, vol, m); return; } }
            depositAt(tx, tz, vol, m);
        }
        // Spill a concentrated pile into reachable neighbours before it hits the snow height cap.
        void DepositSnowWithCapacity(float sx,float sz,float px,float pz,float vol)
        {
                int ci=clamp(Mathf.RoundToInt((px+HALF)/CS),3,N-3), cj=clamp(Mathf.RoundToInt((pz+HALF)/CS),3,N-3);
                for(int ring=0;vol>1e-6f && ring<=N;ring++)
                    for(int j=Mathf.Max(3,cj-ring);j<=Mathf.Min(N-3,cj+ring) && vol>1e-6f;j++)
                        for(int i=Mathf.Max(3,ci-ring);i<=Mathf.Min(N-3,ci+ring) && vol>1e-6f;i++)
                        {
                            if(Mathf.Max(Mathf.Abs(i-ci),Mathf.Abs(j-cj))!=ring) continue;
                            int k=idx(i,j);
                            if(kind[k]>=7 || CrossesRinkBoard(sx,sz,wx(i),wz(j))) continue;
                            float put=Mathf.Min(vol,Mathf.Max(0,gnd[k]+2-h[k])*A);
                            if(put<=0) continue;
                            Add(k,put/A,-1); vol-=put;
                        }
        }
    }
}
