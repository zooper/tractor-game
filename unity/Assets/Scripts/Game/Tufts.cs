using UnityEngine;
using UnityEngine.Rendering;
using static Backlot.U;

namespace Backlot
{
    // Grass tufts on the untouched ground (dist 0): drawn instanced, and each cell keeps a list of the tufts on it,
    // so digging or driving there flattens them (Hide). Ported from buildTufts / hideTufts.
    public class Tufts
    {
        readonly Mesh mesh; readonly Material mat; readonly Matrix4x4[] M; readonly Vector4[] C;
        readonly int[] head, next; readonly int count;
        readonly Matrix4x4[] batch = new Matrix4x4[1023]; readonly Vector4[] batchC = new Vector4[1023];
        readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        readonly Bounds[] boxes; int[] order;

        public static Mesh Geometry(int blades, float hgt)
        {
            var mb = new MB();
            Color b0 = new Color(lin(0.55f), lin(0.42f), lin(0.2f)), t0 = new Color(lin(0.96f), lin(0.84f), lin(0.55f));
            for (int b = 0; b < blades; b++)
            {
                float a = (float)b / blades * Mathf.PI * 2 + rnd() * 0.6f, lean = 0.12f + rnd() * 0.18f, hh = hgt * (0.65f + rnd() * 0.5f), w = 0.05f;
                float cx = Mathf.Cos(a) * 0.05f, cz = Mathf.Sin(a) * 0.05f, px = Mathf.Cos(a + Mathf.PI / 2) * w, pz = Mathf.Sin(a + Mathf.PI / 2) * w;
                var p0 = new Vector3(cx - px, 0, cz - pz); var p1 = new Vector3(cx + px, 0, cz + pz); var tip = new Vector3(cx + Mathf.Cos(a) * lean, hh, cz + Mathf.Sin(a) * lean);
                int i = mb.V.Count;
                var n = Vector3.Cross(p1 - p0, tip - p0).normalized;
                mb.V.Add(p0); mb.V.Add(p1); mb.V.Add(tip); mb.N.Add(Vector3.up); mb.N.Add(Vector3.up); mb.N.Add(Vector3.up);
                mb.C.Add(b0); mb.C.Add(b0); mb.C.Add(t0); mb.UV.Add(Vector2.zero); mb.UV.Add(Vector2.right); mb.UV.Add(Vector2.up);
                mb.Tri(i, i + 1, i + 2);
            }
            return mb.Mesh("tuft");
        }

        public Tufts(Game G, int want, Color tint)
        {
            mesh = Geometry(7, 0.55f);
            mat = Mats.New(tint, 0.9f, 0, vcol: true, twoSided: true); mat.EnableKeyword("_INSTCOLOR"); mat.enableInstancing = true;
            M = new Matrix4x4[want]; C = new Vector4[want]; head = new int[G.NV]; next = new int[want];
            for (int i = 0; i < head.Length; i++) head[i] = -1;
            int n = 0;
            for (int t = 0; t < want * 3 && n < want; t++)
            {
                float x = (rnd() - 0.5f) * (G.SIZE - 1), z = (rnd() - 0.5f) * (G.SIZE - 1);
                int i = Mathf.RoundToInt((x + G.HALF) / G.CS), j = Mathf.RoundToInt((z + G.HALF) / G.CS), k = G.idx(i, j);
                if (G.dist[k] > 0.05f || G.kind[k] != 0) continue;
                if (rnd() > 0.35f + 0.65f * G.nz[k]) continue;
                float sc = 0.7f + rnd() * 0.8f;
                M[n] = Matrix4x4.TRS(new Vector3(x, G.heightAt(x, z) - 0.02f, z), U.Yaw(rnd() * 6.28f), new Vector3(sc, sc * (0.8f + rnd() * 0.5f), sc));
                float v = 0.85f + rnd() * 0.25f; C[n] = new Color(lin(v), lin(v * 0.97f), lin(v * 0.9f), 1);
                next[n] = head[k]; head[k] = n; n++;
            }
            count = n;
            // sort into tiles of 1023 by position so each batch is compact (and culled as one box)
            order = new int[count]; for (int q = 0; q < count; q++) order[q] = q;
            System.Array.Sort(order, (a, b) => { var pa = M[a].GetColumn(3); var pb = M[b].GetColumn(3); int ta = (int)((pa.x + G.HALF) / 16) * 64 + (int)((pa.z + G.HALF) / 16), tb = (int)((pb.x + G.HALF) / 16) * 64 + (int)((pb.z + G.HALF) / 16); return ta.CompareTo(tb); });
            boxes = new Bounds[(count + 1022) / 1023];
            for (int s = 0; s < boxes.Length; s++)
            {
                var bb = new Bounds(M[order[s * 1023]].GetColumn(3), Vector3.one);
                for (int q = s * 1023; q < Mathf.Min(count, s * 1023 + 1023); q++) bb.Encapsulate((Vector3)M[order[q]].GetColumn(3));
                bb.Expand(1.5f); boxes[s] = bb;
            }
        }

        bool shown = true;
        public void SetTint(Color c, bool visible) { mat.SetColor("_BaseColor", c.linear); shown = visible; }
        public void Hide(int k)
        {
            if (k < 0 || k >= head.Length) return;
            for (int t = head[k]; t != -1; t = next[t]) M[t] = Matrix4x4.zero;
            head[k] = -1;
        }
        public void Flush()
        {
            if (!shown) return;
            for (int s = 0; s < boxes.Length; s++)
            {
                int n = Mathf.Min(1023, count - s * 1023);
                for (int q = 0; q < n; q++) { int t = order[s * 1023 + q]; batch[q] = M[t]; batchC[q] = C[t]; }
                mpb.SetVectorArray("_InstColor", batchC);
                var rp = new RenderParams(mat) { worldBounds = boxes[s], shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, matProps = mpb };
                Graphics.RenderMeshInstanced(rp, mesh, 0, batch, n);
            }
        }
    }

    public partial class Game
    {
        public Tufts tufts;
        void BuildTufts() { tufts = new Tufts(this, FOREST ? 14000 : RURAL ? 45000 : 9000, FOREST || RURAL ? new Color(0.5f, 0.88f, 0.38f) : new Color(0.62f, 0.62f, 0.62f)); }
    }
}
