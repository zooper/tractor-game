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
        SnowDischarge loaderSnowDischarge;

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

            float beforeIntake = loaderBlowerBuffer;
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
                    if (Mathf.Abs(p.x)>1.45f+CS*.12f || p.z<1.04f || p.z>2.08f || CrossesRinkBoard(L.x,L.z,x,z)) continue;
                    float floor=loaderBlowerFloat && inp.up==0
                        ? hMin[k]+.008f
                        : Mathf.Max(hMin[k],mouth.y-.02f+forward.y*(p.z-1.54f));
                    float vol=Mathf.Max(0,h[k]-floor)*A;
                    if (vol<=0) continue;
                    h[k]-=vol/A; loaderBlowerBuffer+=vol; disturb(k); MarkBlowerCut(k); Sfx.push+=vol;
                }
            float put = Mathf.Min(loaderBlowerBuffer, 16f * dt);
            loaderBlowerBuffer -= EmitSnow(loaderChute, new Vector3(0,1.51f,.63f), L.x,L.z,L.tF,L.v,loaderChuteAngle,put,loaderBlowerBuffer,loaderBlowerBuffer>beforeIntake,dt,10,4,4.8f,3,ref loaderSnowDischarge);
        }

        internal (int count,float emitted) TestSnowDischarge(float rate, int hz)
        {
            int start=parts.Count;
            var state=new SnowDischarge();
            float remaining=0, emitted=0, dt=1f/hz;
            for(int i=0;i<hz*2;i++)
            {
                bool taking=i<hz;
                if(taking) remaining+=rate*dt;
                float vol=EmitSnow(loaderChute,Vector3.zero,0,0,0,0,0,Mathf.Min(remaining,3.2f*dt),
                    remaining,taking,dt,10,4,4.8f,3,ref state);
                remaining-=vol; emitted+=vol;
            }
            int count=parts.Count-start;
            parts.RemoveRange(start,count);
            return (count,emitted);
        }

        struct SnowDischarge { public float credit, quiet; }
        // Snow particles retain their source for board collision and save bookkeeping.
        float EmitSnow(Transform chute, Vector3 exit, float x, float z, float yaw, float v, float angle,
            float flow, float available, bool taking, float dt, float minSpeed, float spread, float lift, int source, ref SnowDischarge state)
        {
            // Accumulate discharge across frames. Each visible clump represents about the same snow volume,
            // so a thin scrape throws fewer clumps rather than the same full stream of weightless particles.
            const float packet = .012f;
            state.quiet = taking ? 0 : state.quiet + dt;
            state.credit = Mathf.Min(available, state.credit + flow);
            int room = MAXP - parts.Count;
            int n = Mathf.Min(8, Mathf.Min(room, Mathf.FloorToInt(state.credit / packet)));
            if (n == 0 && state.quiet > .18f && state.credit > 0 && room > 0) n = 1; // discharge the tail
            if (n <= 0) return 0;
            // Combine excess volume into the visible packets during heavy flow rather than capping throughput.
            float volume = n == 8 ? state.credit : Mathf.Min(state.credit, n * packet);
            state.credit -= volume;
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
