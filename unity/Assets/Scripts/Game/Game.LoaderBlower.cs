using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        const float LoaderBlowerCapacity = 2.4f;
        ref Transform loaderBlower=>ref loader.rig.blower;
        ref Transform loaderAuger=>ref loader.rig.auger;
        ref Transform loaderChute=>ref loader.rig.chute;
        internal Transform LoaderChute => loaderChute;
        internal float LoaderChuteAngle => loaderChuteAngle;
        ref float loaderChuteAngle=>ref loader.rig.chuteAngle;
        ref float loaderBlowerBuffer=>ref loader.rig.blowerBuffer;
        ref bool loaderBlowerFloat=>ref loader.rig.blowerFloat;
        ref SnowDischarge loaderSnowDischarge=>ref loader.rig.discharge;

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
            var forward=loaderBlower.forward;
            var travelAxis=new Vector2(forward.x,forward.z).normalized;
            var lateral=new Vector2(travelAxis.y,-travelAxis.x);
            float sweep=Mathf.Max(0,L.v)*dt;
            bool skidsDown=loaderBlowerFloat && inp.up==0;
            int ci = Mathf.RoundToInt((mouth.x + HALF) / CS), cj = Mathf.RoundToInt((mouth.z + HALF) / CS);
            int radius = Mathf.CeilToInt(2.2f / CS);
            for (int j = Mathf.Max(2, cj-radius); j <= Mathf.Min(N-2, cj+radius); j++)
                for (int i = Mathf.Max(2, ci-radius); i <= Mathf.Min(N-2, ci+radius); i++)
                {
                    int k = idx(i,j);
                    if (kind[k] >= 7 || markS[k] == 8) continue;
                    float x=wx(i), z=wz(j);
                    var relative=new Vector2(x-mouth.x,z-mouth.z);
                    float along=Vector2.Dot(relative,travelAxis);
                    if(Mathf.Abs(Vector2.Dot(relative,lateral))>1.49f+CS*.25f ||
                        along<-.49f-sweep || along>.52f || CrossesRinkBoard(L.x,L.z,x,z)) continue;
                    // With skids on the base, remove the entire column, not just the exposed top.
                    float floor=skidsDown?hMin[k]+.008f:Mathf.Max(hMin[k],mouth.y-.02f+forward.y*along);
                    float vol=Mathf.Max(0,h[k]-floor)*A;
                    if (vol<=0) continue;
                    h[k]-=vol/A; loaderBlowerBuffer+=vol; disturb(k); MarkBlowerCut(k); Sfx.push+=vol;
                }
            float put = Mathf.Min(loaderBlowerBuffer, 16f * dt);
            loaderBlowerBuffer -= EmitSnow(loaderChute, new Vector3(0,1.51f,.63f), L.x,L.z,L.tF,L.v,loaderChuteAngle,put,loaderBlowerBuffer,loaderBlowerBuffer>beforeIntake,dt,10,4,4.8f,3,ref loaderSnowDischarge);
        }

        void DepositMountedBlowerSnow(Clump packet)
        {
            var from=packet.snowSource;
            var target=new Vector2(packet.p.x,packet.p.z);
            var ray=target-from;
            int count=Mathf.Max(1,Mathf.CeilToInt(ray.magnitude/(CS*.45f)));
            for(int n=count;n>=0;n--)
            {
                var p=from+ray*(n/(float)count);
                if(CrossesRinkBoard(from.x,from.y,p.x,p.y))continue;
                int i=clamp(Mathf.RoundToInt((p.x+HALF)/CS),3,N-3),j=clamp(Mathf.RoundToInt((p.y+HALF)/CS),3,N-3);
                int cell=kind[idx(i,j)];
                if(cell==8){riverVol+=packet.vol;return;}
                if(cell>=7)continue;
                DepositPlowSnow(from.x,from.y,p.x,p.y,packet.vol);
                return;
            }
            // If the entire projected segment lies over blocked cells, use the nearest legal
            // footprint to the impact, not the loader's former position.
            DepositSnowWithCapacity(from.x,from.y,target.x,target.y,packet.vol);
        }

        internal bool CheckDeepMountedBlower(int gear=2)
        {
            const float start=117, end=96, lane=139.25f;
            active="loader";SetSnowTool("blower");gearOf[active]=gear;
            float speedLimit=Mathf.Min(gearTop(active),2.25f),peakSpeed=0;
            loader.x=start;loader.z=lane;loader.y=loader.v=loader.pitch=loader.rollF=loader.rollR=loader.phi=0;
            loader.tF=loader.tR=loader.yaw=-Mathf.PI/2;loader.a=-.63f;
            loaderChuteAngle=-Mathf.PI/2;PoseLoader();
            // Flat reference apron and a solid receiving bank on the chute side.
            for(int j=0;j<=N;j++)for(int i=0;i<=N;i++)
            {
                float x=wx(i),z=wz(j);if(x<76||x>145||Mathf.Abs(z-lane)>28)continue;
                int k=idx(i,j); hMin[k]=gnd[k]=0;
                kind[k]=(byte)(z<lane-8&&z>lane-22?7:0);markS[k]=0;
                h[k]=x>95&&x<112&&Mathf.Abs(z-lane)<1.52f?1.8f:0;dirtyCell(k);
            }
            float max=0,cleanVolume=0,deposit=0,rear=0;int count=0;
            float airborne=0;bool mouth=true;
            for(int n=0;n<800&&loader.x>end;n++)
            {
                var input=new Inp{fwd=1,down=1};updateLoader(input,.02f);LoaderBlowerWork(.02f,input);
                peakSpeed=Mathf.Max(peakSpeed,loader.v);
                foreach(var p in parts)if(p.snowMachine==3&&p.r<7)
                {
                    airborne=Mathf.Max(airborne,p.vol);
                    if(p.p.y>loaderChute.position.y+1 && p.v.y>4.9f)mouth&=p.v.z<0;
                }
                UpdateClumps(.02f,false);
            }
            loader.v=0;
            for(int n=0;n<260;n++){LoaderBlowerWork(.02f,default);UpdateClumps(.02f,false);}
            for(int j=0;j<=N;j++)for(int i=0;i<=N;i++)
            {
                float x=wx(i),z=wz(j);if(x<76||x>145||Mathf.Abs(z-lane)>28)continue;
                float d=h[idx(i,j)]-gnd[idx(i,j)];
                if(x>95&&x<112&&Mathf.Abs(z-lane)<1.52f)
                {cleanVolume+=(1.8f-d)*A;max=Mathf.Max(max,d);count++;}
                else if(z<lane-2)deposit+=d*A;
                else rear+=d*A;
            }
            Debug.Log($"TEST mounted rotary: {count} swath cells, residual max {max:F3} m, cleared {cleanVolume:F3} m3, side pile {deposit:F3}, rear/other {rear:F3}, buffer {loaderBlowerBuffer:F3}, x {loader.x:F2}, chute direction {mouth}");
            Debug.Log($"TEST mounted blower gear {gear}: peak {peakSpeed:F3} m/s, limit {speedLimit:F3} m/s");
            return peakSpeed<=speedLimit+.001f&&peakSpeed>=speedLimit-.10f&&loader.x<=end+.05f&&count>20&&max<.055f&&cleanVolume>60&&Mathf.Abs(cleanVolume-deposit)<.07f&&rear<.03f&&loaderBlowerBuffer<.001f&&airborne>0&&mouth;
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

        internal struct SnowDischarge { public float credit, quiet; }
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
                float spreadAngle=(rnd()-.5f)*.27f, dir=yaw+angle+spreadAngle, speed=minSpeed+rnd()*spread;
                var mouth=chute.TransformPoint(exit+Vector3.right*((rnd()-.5f)*.14f));
                var velocity=new Vector3(Mathf.Sin(dir)*speed,lift+rnd()*1.25f,Mathf.Cos(dir)*speed);
                if(source==3)
                {
                    // The mounted spout pitches with its housing; originate and aim in the
                    // same authored space so rotation cannot decouple the plume from the nozzle.
                    velocity=chute.TransformDirection(new Vector3(Mathf.Sin(spreadAngle)*speed,velocity.y,Mathf.Cos(spreadAngle)*speed));
                }
                velocity+=new Vector3(Mathf.Sin(yaw)*v,0,Mathf.Cos(yaw)*v);
                var clump=new Clump { p=mouth, v=velocity,
                    vol=volume/n, m=-1, r=rnd()*6, snowSource=source==3?new Vector2(mouth.x,mouth.z):new Vector2(x,z), snowMachine=source,loaderOwner=source==3?loader:null };
                parts.Add(clump);
                AddSnowPlume(clump);
            }
            return volume;
        }
    }
}
