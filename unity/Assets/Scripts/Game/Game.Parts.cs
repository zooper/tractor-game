using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Backlot.U;

namespace Backlot
{
    // Clumps of material in the air: poured from a bucket, they fall, and where they land they become ground
    // again (or a truck's load, or a plant's feed). Drawn as instanced little rocks in each one's material colour.
    public partial class Game
    {
        public class Clump { public Vector3 p, v; public float vol, r; public int m; }
        public readonly List<Clump> parts = new List<Clump>();
        public const int MAXP = 2400;
        Mesh clumpMesh; Material clumpMat;
        readonly Matrix4x4[] clumpM = new Matrix4x4[1023];
        readonly Vector4[] clumpC = new Vector4[1023];
        MaterialPropertyBlock clumpMpb;
        public float moved; // cubic metres moved this session (for the stats)

        void BuildClumps()
        {
            var mb = new MB(); mb.Sphere(0.11f, 6, 4); // three.js used a dodecahedron of 0.11 m; a low-poly ball reads the same
            clumpMesh = mb.Mesh("clump");
            clumpMat = Mats.New(Color.white, 0.95f); clumpMat.EnableKeyword("_INSTCOLOR"); clumpMat.enableInstancing = true;
            clumpMpb = new MaterialPropertyBlock();
        }

        void UpdateClumps(float dt)
        {
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var P = parts[i];
                P.v.y -= 9.8f * dt; P.p += P.v * dt; P.r += dt * 5;
                if (CatchClump(P)) { parts.RemoveAt(i); continue; }
                float gy = heightAt(P.p.x, P.p.z);
                if (P.p.y <= gy)
                {
                    if (P.vol > 0) depositAt(P.p.x, P.p.z, P.vol, P.m);
                    moved += P.vol; Sfx.ground += P.vol;
                    parts.RemoveAt(i);
                }
            }
            // draw, in batches of up to 1023
            var rp = new RenderParams(clumpMat) { shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, matProps = clumpMpb };
            for (int s = 0; s < parts.Count; s += 1023)
            {
                int n = Mathf.Min(1023, parts.Count - s);
                for (int q = 0; q < n; q++)
                {
                    var P = parts[s + q];
                    clumpM[q] = Matrix4x4.TRS(P.p, U.XYZ(P.r, P.r * 0.7f, 0), Vector3.one);
                    clumpC[q] = MAT_COL[P.m < MAT_COL.Length ? P.m : MIXED];
                }
                clumpMpb.SetVectorArray("_InstColor", clumpC);
                Graphics.RenderMeshInstanced(rp, clumpMesh, 0, clumpM, n);
            }
        }
    }
}
