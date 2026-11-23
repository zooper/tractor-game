using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        internal bool CheckRinkBlowerOverboard()
        {
            bool ok=true;
            foreach(int source in new[]{1,3})
            {
                System.Array.Copy(gnd,h,NV);parts.Clear();
                const float x=85,z=83;
                const float angle=Mathf.PI*.5f;
                Transform chute;Vector3 exit;
                if(source==3)
                {
                    active="loader";SetSnowTool("blower");loader.x=x;loader.z=z;loader.y=0;
                    loader.tF=loader.tR=loader.yaw=loader.pitch=loader.rollF=loader.rollR=0;
                    loader.a=-.55f;loaderChuteAngle=angle;PoseLoader();
                    chute=loaderChute;exit=new Vector3(0,1.51f,.63f);
                }
                else
                {
                    blower.g.SetPositionAndRotation(new Vector3(x,0,z),Quaternion.identity);
                    chute=blower.chute;chute.localRotation=Quaternion.Euler(0,90,0);
                    exit=new Vector3(0,.79f,.37f);
                }
                (float total,float outside) Snow()
                {
                    float total=0,outside=0;
                    for(int j=0;j<=N;j++)for(int i=0;i<=N;i++)
                    {
                        int k=idx(i,j);float v=(h[k]-gnd[k])*A;
                        total+=v;if(wx(i)>90)outside+=v;
                    }
                    return (total,outside);
                }
                var discharge=new SnowDischarge();float emitted=0;
                for(int i=0;i<20;i++)
                {
                    emitted+=EmitSnow(chute,exit,x,z,0,0,angle,.06f,.06f,true,.02f,
                        source==3?10:6.5f,source==3?4:2.3f,source==3?4.8f:3.4f,source,ref discharge);
                    UpdateClumps(.02f,false);
                }
                for(int i=0;i<160;i++)UpdateClumps(.02f,false);
                var high=Snow();
                parts.Add(new Clump{p=new Vector3(89.72f,RinkBoardTop-.17f,84),v=new Vector3(5,0,0),
                    m=-1,vol=.25f,snowMachine=source,snowSource=new Vector2(89.72f,84)});
                for(int i=0;i<70;i++)UpdateClumps(.02f,false);
                var low=Snow();
                Debug.Log($"TEST rink blower {source}: emitted {emitted:F3} m3, outside {high.outside:F3}, below-cap outside gain {low.outside-high.outside:F3}, mass {low.total:F3}");
                ok &= emitted>1 && high.outside>emitted*.85f && Mathf.Abs(high.total-emitted)<.01f &&
                    Mathf.Abs(low.outside-high.outside)<.005f && Mathf.Abs(low.total-emitted-.25f)<.01f && parts.Count==0;
            }
            return ok;
        }

        internal bool CheckRinkOverboard(System.Action<string> capture)
        {
            active="loader";SetSnowTool("bucket");ApplyTime(0);
            machineLights["loader"].work=false;machineLights["loader"].beacon=false;UpdateMachineLights();
            loader.x=81;loader.z=84;loader.y=snowTyreSupport(loader.x,loader.z);
            loader.tF=loader.tR=loader.yaw=Mathf.PI/2;
            loader.v=loader.phi=loader.pitch=loader.rollF=loader.rollR=loader.load=0;
            loader.a=-.65f;loader.b=0;PoseLoader();
            for(int j=0;j<=N;j++) for(int i=0;i<=N;i++)
            {
                float x=wx(i),z=wz(j);
                if(x>=85 && x<89 && Mathf.Abs(z-84)<1.4f && kind[idx(i,j)]<7) {int k=idx(i,j);h[k]=gnd[k]+.62f;dirtyCell(k);}
            }
            float Outside()
            {
                float sum=0;
                for(int j=0;j<=N;j++) for(int i=0;i<=N;i++) if(wx(i)>90 && wx(i)<98 && wz(j)>80 && wz(j)<88)
                {int k=idx(i,j);sum+=(h[k]-gnd[k])*A;}
                return sum;
            }
            void Step(Inp input,int frames)
            {
                for(int i=0;i<frames;i++)
                {
                    float a=loader.a,b=loader.b;
                    updateLoader(input,.02f);bucketWork(.02f,a!=loader.a || b!=loader.b,b<loader.b,input);UpdateClumps(.02f,false);
                }
            }
            float outside=Outside();
            Step(new Inp{fwd=1},185);
            float lowStop=loader.x, scooped=loader.load, pushed=Outside()-outside;
            loader.v=0;
            Step(new Inp{back=1},32);Step(default,20);
            for(int i=0;i<160 && loader.a<.47f;i++) Step(new Inp{up=1,curl=.1f},1);
            Step(new Inp{fwd=1},185);
            float wallX=loader.x;
            loader.v=0;
            void Frame(string label)
            {
                if(capture==null)return;
                UpdateTerrain();
                var pos=new Vector3(94,3.1f,89.6f);
                cam.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(new Vector3(88.9f,.98f,84)-pos));
                DrawClumps(0);
                capture(label);
            }
            Frame("01_approach");
            // Tip by input, then hold the bucket at its working angle while it drains.
            float releasedAbove=0, drift=0;
            bool gp=UsesVolvoSnowBucket(loader);
            if(gp)loader.volvoSnow.aboveRink=0;
            // The progressive GP outlet may take longer than the legacy dump to drain.
            for(int i=0;i<(gp?280:220);i++)
            {
                float before=loader.load;
                Step(new Inp{dump=loader.b>-.48f?1:0},1);
                var lip=loader.bucket.TransformPoint(new Vector3(0,-.55f,1.26f));
                // The approved GP now releases outside the real cutting edge; count its actual births.
                if(gp)releasedAbove=loader.volvoSnow.aboveRink;
                else if(lip.y>RinkBoardTop && lip.x>90+RinkBoardHalfDepth) releasedAbove+=before-loader.load;
                foreach(var p in parts) if(p.snowMachine==2) drift=Mathf.Max(drift,new Vector2(p.v.x,p.v.z).magnitude);
                if(i==35) Frame("02_gravity_dump");
            }
            var actualLip=loader.bucket.TransformPoint(new Vector3(0,-.55f,1.26f));
            float gap=90-RinkBoardHalfDepth-(wallX+2.11f);
            Debug.Log($"TEST rink clearance: low stop {lowStop:F3}, raised stop {wallX:F3}, front gap {gap:F3}, lip {actualLip}, a {loader.a:F2}, b {loader.b:F2}, horizontal launch {drift:F3} m/s");
            Step(default,150);
            float landed=Outside()-outside;
            var (a0,a1,b0,b1)=relaxBox(90,84,14);
            for(int i=0;i<32;i++)relaxOnce(true,a0,a1,b0,b1);
            float settled=Outside()-outside;
            Frame("03_settled_outside");
            Debug.Log($"TEST raised rink dump: loader x={wallX:F2} → {loader.x:F2}, scooped {scooped:F3} m3, low push outside {pushed:F3}, released above cap {releasedAbove:F3}, load remaining {loader.load:F3}, landed outside {landed:F3}, settled {settled:F3}");
            // Also shoot a known sub-cap clump on a collision course, without involving a push.
            parts.Add(new Clump {p=new Vector3(89.72f,RinkBoardTop-.17f,84),v=new Vector3(5,0,0),
                m=-1,vol=.25f,snowMachine=2,snowSource=new Vector2(89.72f,84)});
            for(int i=0;i<60;i++) UpdateClumps(.02f);
            float lowLeak=Outside()-outside-settled;
            Debug.Log($"TEST below-cap airborne snow: outside gain {lowLeak:F3} m3, clumps remaining {parts.Count}");
            return Mathf.Abs(lowLeak)<.01f && parts.Count==0 && gap>=-.015f && gap<.10f && lowStop<wallX-.35f && drift<.001f && Mathf.Abs(loader.x-wallX)<.05f && scooped>.65f && Mathf.Abs(pushed)<.01f && releasedAbove>scooped-.04f && loader.load<.02f && landed>scooped-.04f && Mathf.Abs(settled-landed)<.03f;
        }
    }
}
