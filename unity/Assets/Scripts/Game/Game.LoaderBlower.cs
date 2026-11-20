using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        const float LoaderBlowerCapacity = 2.4f;
        Transform loaderBlower, loaderAuger, loaderChute;
        float loaderChuteAngle = -1.4f, loaderBlowerBuffer;
        bool loaderBlowerFloat;

        void BuildLoaderBlower()
        {
            loaderBlower = Node("loader snow blower", loader.arm, 0, 0, ARM_L);
            loaderAuger = Node("auger", loaderBlower, 0, .02f, 1.05f);
            loaderChute = Node("chute", loaderBlower, 0, .47f, .32f);
            var model = Models.Instance("loader_blower");
            if (model)
            {
                // Attach in the rig's origin pose so all three imported pivots keep their offsets.
                var pivot = loaderBlower.parent;
                loaderBlower.SetParent(null, false); loaderBlower.localPosition = Vector3.zero;
                var rig = Models.Attach(model, new Dictionary<string, Transform> {
                    { "housing", loaderBlower }, { "auger", loaderAuger }, { "chute", loaderChute }
                }, null);
                Destroy(model.gameObject);
                loaderBlower.SetParent(pivot, false); loaderBlower.localPosition = new Vector3(0, 0, ARM_L);
                Debug.Log($"loader_blower.glb: {rig.found.Count} parts; missing {string.Join(", ", rig.missing)}");
            }
            loaderBlower.gameObject.SetActive(false);
        }

        static readonly Vector3[] BlowerSkids = {
            new Vector3(-1.45f,-.60f,.60f), new Vector3(1.45f,-.60f,.60f),
            new Vector3(-1.45f,-.60f,1.50f), new Vector3(1.45f,-.60f,1.50f), new Vector3(0,-.60f,1.50f)
        };

        void LoaderBlowerWork(float dt, Inp inp)
        {
            var L = loader;
            float Gap()
            {
                float gap = float.NegativeInfinity;
                foreach (var skid in BlowerSkids)
                {
                    var p = loaderBlower.TransformPoint(skid);
                    gap = Mathf.Max(gap, sampleAt(gnd, p.x, p.z) - p.y);
                }
                return gap;
            }
            floatOnGround(Gap, -.63f, inp, ref loaderBlowerFloat);
            if (!shift.started || shift.over) return;
            loaderAuger.localRotation *= Rx(14 * dt);

            Vector3 mouth = loaderBlower.TransformPoint(new Vector3(0, -.56f, 1.54f));
            var inverse = loaderBlower.worldToLocalMatrix;
            var forward = loaderBlower.forward;
            int ci = Mathf.RoundToInt((mouth.x + HALF) / CS), cj = Mathf.RoundToInt((mouth.z + HALF) / CS);
            int radius = Mathf.CeilToInt(2.2f / CS);
            for (int j = Mathf.Max(2, cj-radius); j <= Mathf.Min(N-2, cj+radius); j++)
                for (int i = Mathf.Max(2, ci-radius); i <= Mathf.Min(N-2, ci+radius); i++)
                {
                    int k = idx(i,j);
                    if (kind[k] >= 7 || markS[k] == 8) continue;
                    float x=wx(i), z=wz(j);
                    var p=inverse.MultiplyPoint3x4(new Vector3(x,mouth.y,z));
                    if (Mathf.Abs(p.x)>1.45f || p.z<1.23f || p.z>1.92f || CrossesRinkBoard(L.x,L.z,x,z)) continue;
                    float floor=Mathf.Max(hMin[k],mouth.y-.02f+forward.y*(p.z-1.54f));
                    float vol=Mathf.Min(LoaderBlowerCapacity-loaderBlowerBuffer, Mathf.Clamp(h[k]-floor,0,1.15f)*A);
                    if (vol<=0) continue;
                    h[k]-=vol/A; loaderBlowerBuffer+=vol; disturb(k); Sfx.push+=vol;
                }
            float put = Mathf.Min(loaderBlowerBuffer, 3.2f * dt);
            loaderBlowerBuffer -= EmitSnow(loaderChute, new Vector3(0,1.51f,.63f), L.x,L.z,L.tF,L.v,loaderChuteAngle,put,10,4,4.8f,3);
        }

        // Snow particles retain their source for board collision and save bookkeeping.
        float EmitSnow(Transform chute, Vector3 exit, float x, float z, float yaw, float v, float angle,
            float volume, float minSpeed, float spread, float lift, int source)
        {
            int n = Mathf.Min(3, MAXP - parts.Count);
            if (volume <= 0 || n <= 0) return 0;
            for (int i=0; i<n; i++)
            {
                float dir=yaw+angle+(rnd()-.5f)*.27f, speed=minSpeed+rnd()*spread;
                var mouth=chute.TransformPoint(exit+Vector3.right*((rnd()-.5f)*.14f));
                parts.Add(new Clump { p=mouth, v=new Vector3(Mathf.Sin(dir)*speed+Mathf.Sin(yaw)*v,lift+rnd()*1.25f,Mathf.Cos(dir)*speed+Mathf.Cos(yaw)*v),
                    vol=volume/n, m=-1, r=rnd()*6, snowSource=new Vector2(x,z), snowMachine=source });
            }
            return volume;
        }
    }
}
