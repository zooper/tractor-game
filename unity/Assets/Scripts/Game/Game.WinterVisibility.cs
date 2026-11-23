using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        internal int SnowStakeCount { get; private set; }
        sealed class SnowStake
        {
            public Transform root,tip;
            public Vector2 lean,velocity;
            public float lastContact=-10;
        }
        readonly List<SnowStake> snowStakes=new();
        readonly List<SnowStake> swayingStakes=new();
        Mesh reflectorMesh;
        Material reflectorMaterial;
        readonly Matrix4x4[] reflectedStakes=new Matrix4x4[256];
        void DrawReflectors()
        {
            if(timeIdx==0 || !cam || !machineLights.TryGetValue(active,out var rig) || !rig.front.enabled || reflectorMesh==null || !SystemInfo.supportsInstancing) return;
            var eye=cam.transform.position; var source=rig.front.transform;
            int count=0; float edge=Mathf.Cos(rig.front.spotAngle*.43f*Mathf.Deg2Rad);
            foreach(var stake in snowStakes)
            {
                var point=stake.tip.TransformPoint(new Vector3(0,.47f,0));
                var beam=point-source.position; var viewer=point-eye; var distance=beam.magnitude;
                if(distance>rig.front.range || distance<.1f || Vector3.Dot(beam/distance,source.forward)<edge || Vector3.Dot(beam/distance,viewer.normalized)<.79f) continue;
                reflectedStakes[count++]=Matrix4x4.TRS(point,stake.tip.rotation,Vector3.one);
                if(count==reflectedStakes.Length) break;
            }
            if(count>0) Graphics.RenderMeshInstanced(new RenderParams(reflectorMaterial){shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off},reflectorMesh,0,reflectedStakes,count);
        }

        void BuildSnowStakes()
        {
            var shaftMat=Mats.Std(0xf56e1d,.78f);
            var bandMat=Mats.Std(0xf6f7eb,.65f);
            var lower=new MB().Cyl(.027f,.026f,.66f,6).Mesh("Snow stake lower");
            var upper=new MB().Cyl(.027f,.025f,.66f,6).Mesh("Snow stake upper");
            var band=new MB().Cyl(.029f,.029f,.135f,6).Mesh("Snow stake band");
            var placed = new HashSet<Vector2Int>();
            foreach (var road in sroads)
            {
                if (road.walk || road.off != 0 || road.w < 4) continue;
                float toNext = 5;
                for (int i=0; i+3<road.p.Length; i+=2)
                {
                    var a=new Vector2(road.p[i],road.p[i+1]);
                    var b=new Vector2(road.p[i+2],road.p[i+3]);
                    float length=Vector2.Distance(a,b);
                    if(length<.01f) continue;
                    var dir=(b-a)/length;
                    var across=new Vector2(-dir.y,dir.x);
                    for(; toNext<length; toNext+=13)
                        for(int side=-1; side<=1; side+=2)
                        {
                            var p=a+dir*toNext+across*(side*(road.w*.5f+.48f));
                            if(Mathf.Abs(p.x)>HALF-3 || Mathf.Abs(p.y)>HALF-3) continue;
                            int k=idx(Mathf.RoundToInt((p.x+HALF)/CS),Mathf.RoundToInt((p.y+HALF)/CS));
                            if(kind[k]==1 || kind[k]>=7 || markS[k]==2) continue;
                            var slot=new Vector2Int(Mathf.FloorToInt(p.x/2),Mathf.FloorToInt(p.y/2));
                            if(!placed.Add(slot)) continue;
                            float y=sampleAt(gnd,p.x,p.y);
                            var root=Node("Roadside snow stake",world,p.x,y,p.y);
                            var tip=Node("Flexible upper shaft",root,0,.64f,0);
                            Kit.Mesh(lower,shaftMat,root,0,.31f,0,false);
                            Kit.Mesh(upper,shaftMat,tip,0,.31f,0,false);
                            Kit.Mesh(band,bandMat,tip,0,.47f,0,false);
                            snowStakes.Add(new SnowStake{root=root,tip=tip});
                            SnowStakeCount++;
                        }
                    toNext-=length;
                }
            }
            reflectorMesh=new MB().Cyl(.029f,.029f,.135f,6).Mesh("Headlight stake reflectors");
            reflectorMaterial=new Material(Mats.Std(0xf6f7eb)); reflectorMaterial.SetColor("_Emission",new Color(1.2f,1.13f,.86f)); reflectorMaterial.enableInstancing=true;
        }

        void TouchSnowStakes(Vector3 a,Vector3 b,Vector3 direction,float speed,float dt)
        {
            var d=new Vector2(direction.x,direction.z);
            var edge=new Vector2(b.x-a.x,b.z-a.z);
            var forward=d.normalized*Mathf.Abs(speed)*dt;
            float lowX=Mathf.Min(a.x,b.x)-.15f-Mathf.Abs(forward.x), highX=Mathf.Max(a.x,b.x)+.15f+Mathf.Abs(forward.x);
            float lowZ=Mathf.Min(a.z,b.z)-.15f-Mathf.Abs(forward.y), highZ=Mathf.Max(a.z,b.z)+.15f+Mathf.Abs(forward.y);
            var start=new Vector2(a.x,a.z);
            foreach(var stake in snowStakes)
            {
                var p=stake.root.position;
                if(time-stake.lastContact<.38f || p.x<lowX || p.x>highX || p.z<lowZ || p.z>highZ)continue;
                var from=new Vector2(p.x,p.z)-start;
                float u=Vector2.Dot(from,edge)/Mathf.Max(edge.sqrMagnitude,.01f);
                if(u<-.025f || u>1.025f)continue;
                float height=Mathf.Lerp(a.y,b.y,u)-p.y;
                if(height>1.24f || height<-.35f)continue;
                var sep=from-edge*Mathf.Clamp01(u);
                if(sep.sqrMagnitude>Mathf.Pow(.12f+forward.magnitude,2))continue;
                if(stake.lean.sqrMagnitude+stake.velocity.sqrMagnitude==0) swayingStakes.Add(stake);
                stake.velocity+=d.normalized*Mathf.Clamp(.9f+Mathf.Abs(speed)*.24f,.9f,1.9f);
                stake.lastContact=time;
            }
        }
        void UpdateSnowStakes(float dt)
        {
            for(int i=swayingStakes.Count-1;i>=0;i--)
            {
                var s=swayingStakes[i];
                s.velocity+=(-36*s.lean-4.6f*s.velocity)*dt;
                s.lean+=s.velocity*dt;
                if(s.lean.sqrMagnitude+s.velocity.sqrMagnitude<.000014f)
                {s.lean=s.velocity=Vector2.zero;swayingStakes.RemoveAt(i);}
                var axis=new Vector3(s.lean.y,0,-s.lean.x);
                float angle=Mathf.Min(12,s.lean.magnitude*Mathf.Rad2Deg);
                s.root.rotation=angle>0?Quaternion.AngleAxis(angle*.45f,axis):Quaternion.identity;
                s.tip.localRotation=angle>0?Quaternion.AngleAxis(angle,axis):Quaternion.identity;
            }
        }

        internal bool CheckStakeContact(System.Action<string> capture)
        {
            var stake=snowStakes.Find(s=>s.root.position.x < -75 && Mathf.Abs(s.root.position.z)<12);
            if(stake==null) return false;
            var p=stake.root.position;
            active="loader";SetSnowTool("plow");ApplyTime(0);
            machineLights["loader"].work=false;machineLights["loader"].beacon=false;UpdateMachineLights();
            loader.x=p.x-7;loader.z=p.z+1.58f;
            loader.y=snowTyreSupport(loader.x,loader.z);
            loader.tF=loader.tR=loader.yaw=Mathf.PI/2;
            loader.v=loader.phi=loader.pitch=loader.rollF=loader.rollR=0;
            plowAng=0;loader.a=-.63f;PoseLoader();
            gearOf["loader"]=1;
            float bent=0, reverse=0;bool shot=false;
            for(int i=0;i<360;i++)
            {
                time+=.02f;
                var input=new Inp{fwd=i<220?1:0};
                updateLoader(input,.02f);plowWork(.02f,input);UpdateSnowStakes(.02f);
                bent=Mathf.Max(bent,stake.lean.x);
                if(bent>.02f) reverse=Mathf.Min(reverse,stake.lean.x);
                if(!shot && stake.lean.x>.065f)
                {
                    shot=true;
                    var eye=p+new Vector3(3,1.55f,3);
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(p+Vector3.up*.7f-eye));
                    capture?.Invoke("stake_bent_by_blade");
                }
            }
            float settled=Quaternion.Angle(stake.root.rotation,Quaternion.identity)+Quaternion.Angle(stake.tip.localRotation,Quaternion.identity);
            Debug.Log($"TEST stake: at {p}, loader x {loader.x:F2}, contact {stake.lastContact:F2}, positive {bent:F3} rad, rebound {reverse:F3} rad, final {settled:F3} deg");
            return stake.lastContact>0 && bent>.035f && reverse<-.008f && settled<.1f;
        }

        readonly List<(Renderer renderer,int slot,Color outside)> loaderGlass = new();
        readonly MaterialPropertyBlock glassProps = new();
        bool loaderGlassClear;
        void BindLoaderGlass()
        {
            foreach(var r in loader.g.GetComponentsInChildren<Renderer>(true))
            {
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)
                    if(mats[i] && mats[i].name.ToLowerInvariant().Contains("glass") && mats[i].HasProperty("_BaseColor"))
                        loaderGlass.Add((r,i,mats[i].GetColor("_BaseColor")));
            }
        }
        void UpdateLoaderGlass(bool clear)
        {
            if(clear==loaderGlassClear) return;
            loaderGlassClear=clear;
            foreach(var (r,slot,outside) in loaderGlass)
            {
                r.GetPropertyBlock(glassProps,slot);
                glassProps.SetColor("_BaseColor",clear?new Color(.63f,.75f,.82f,.042f):outside);
                r.SetPropertyBlock(glassProps,slot);
            }
        }
        internal bool LoaderCabGlassClear => loaderGlassClear && loaderGlass.Count>0;
    }
}
