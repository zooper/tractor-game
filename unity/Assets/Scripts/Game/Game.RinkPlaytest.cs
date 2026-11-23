using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        internal bool CheckRinkSlideAndGloss(System.Action<string> capture)
        {
            foreach(int k in rinkSamples){h[k]=gnd[k];dirtyCell(k);}
            active="loader";SetSnowTool("bucket");loader.a=.70f;loader.b=.30f;
            loader.x=86.2f;loader.z=79.5f;loader.y=snowTyreSupport(loader.x,loader.z);
            loader.phi=loader.v=loader.pitch=loader.rollF=loader.rollR=0;
            loader.tF=loader.tR=loader.yaw=.59f;PoseLoader();
            for(int i=0;i<145;i++)updateLoader(new Inp{fwd=1},.02f);
            float along=loader.z-79.5f,contact=loader.x;
            bool solid=LoaderRinkBodyOverlap(loader.x,loader.z,loader.tF,loader.tR)<.003f&&contact<89;
            for(int i=0;i<75;i++)updateLoader(new Inp{back=1},.02f);
            bool escaped=contact-loader.x>.70f;
            walking=false;resurfacing=true;resurfacerSpeed=0;iceWater=false;
            RinkResurfacer.SetPositionAndRotation(new Vector3(75,.24f,76),Quaternion.identity);
            for(int i=0;i<50;i++)TickRinkService(new Inp{fwd=1},.02f);
            UpdateTerrain();float off=0;
            foreach(int k in rinkSamples)off=Mathf.Max(off,tcol[k].a);
            iceWater=true;
            for(int i=0;i<130;i++)TickRinkService(new Inp{fwd=1},.02f);
            UpdateTerrain();int polished=0;
            foreach(int k in rinkSamples)if(tcol[k].a>.9f)polished++;
            var point=new Vector3(75,heightAt(75,79),79);
            if(capture!=null)
            {
                ApplyTime(0);
                var eye=new Vector3(69,2.1f,74);
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(point-eye));
                capture("rink_fresh_gloss");
            }
            Debug.Log($"TEST rink slide and gloss: along {along:F2} m, contact x {contact:F2}, reverse {contact-loader.x:F2} m, sealed {solid}, dry gloss {off:F2}, polished vertices {polished}");
            return along>3.0f&&solid&&escaped&&off<.01f&&polished>=12&&terrainMat.GetFloat("_IceTerrain")>.5f;
        }

        internal bool CheckRinkPlaytest()
        {
            void LoaderAt(float x,float z,float yaw)
            {
                loader.x=x;loader.z=z;loader.y=snowTyreSupport(x,z);
                loader.v=loader.phi=loader.pitch=loader.rollF=loader.rollR=0;
                loader.tF=loader.tR=loader.yaw=yaw;PoseLoader();
            }
            float Loose(bool outer)
            {
                float sum=0;
                for(int i=0;i<=N;i++) if(outer?wx(i)>91 && wx(i)<110:wx(i)>81 && wx(i)<90)
                    for(int j=0;j<=N;j++) if(wz(j)>72 && wz(j)<83) sum+=(h[idx(i,j)]-gnd[idx(i,j)])*A;
                return sum;
            }
            active="loader";SetSnowTool("bucket");loader.a=.62f;loader.b=.30f;
            LoaderAt(84,84,Mathf.PI/2);
            for(int i=0;i<200;i++) updateLoader(new Inp{fwd=1},.02f);
            float stoppedInside=loader.x;
            LoaderAt(96,84,-Mathf.PI/2);
            for(int i=0;i<200;i++) updateLoader(new Inp{fwd=1},.02f);
            float stoppedOutside=loader.x;
            LoaderAt(86,75.9f,Mathf.PI/2);loader.load=1.2f;
            float inside0=Loose(false), outside0=Loose(true);
            for(int i=0;i<210;i++){var inp=new Inp{fwd=1};updateLoader(inp,.02f);bucketWork(.02f,false,false,inp);}
            float exit=loader.x, retained=loader.load, insideDelta=Loose(false)-inside0;
            loader.v=0;
            for(int i=0;i<170;i++){
                var inp=new Inp{dump=1}; updateLoader(inp,.02f);bucketWork(.02f,true,false,inp);UpdateClumps(.02f);
            }
            float outsideDelta=Loose(true)-outside0;
            bool load=exit>94 && Mathf.Abs(retained-1.2f)<.02f && Mathf.Abs(insideDelta)<.04f && loader.load<.01f && outsideDelta>1.13f;
            bool board=stoppedInside>87.65f && stoppedInside<87.81f && stoppedOutside>92.19f && stoppedOutside<92.35f;
            Debug.Log($"TEST rink loader: walls {stoppedInside:F2}/{stoppedOutside:F2}, gate exit x={exit:F2}, kept {retained:F2}, deposits inside {insideDelta:F3}, outside {outsideDelta:F3}");
            LoaderAt(99,75.5f,-Mathf.PI/2); RinkEnterExit();
            pedestrian=new Vector3(97,heightAt(97,75),75);walkYaw=0;
            TickRinkService(new Inp{left=1},.2f);bool walkLeft=walkYaw>.4f;
            TickRinkService(new Inp{right=1},.4f);bool walkRight=walkYaw<-.4f;
            float phase=stride, peak=0;
            for(int i=0;i<12;i++){TickRinkService(new Inp{fwd=1},.02f);peak=Mathf.Max(peak,Quaternion.Angle(walkLeg[0].localRotation,Quaternion.identity));}
            bool steps=stride>phase && peak>10;
            for(int i=0;i<12;i++) TickRinkService(default,.02f);
            steps &= Quaternion.Angle(walkLeg[0].localRotation,Quaternion.identity)<.01f;
            bool WalkTo(float x,float z,float radius)
            {
                for(int i=0;i<750;i++)
                {
                    var delta=new Vector2(x-pedestrian.x,z-pedestrian.z);
                    if(delta.magnitude<radius)return true;
                    float turn=Mathf.DeltaAngle(walkYaw*Mathf.Rad2Deg,Mathf.Atan2(delta.x,delta.y)*Mathf.Rad2Deg);
                    TickRinkService(new Inp{fwd=Mathf.Abs(turn)<22?1:0,left=Mathf.Clamp01(turn/18),right=Mathf.Clamp01(-turn/18)},.02f);
                }
                return false;
            }
            bool throughGate=WalkTo(92,75.9f,.25f) && WalkTo(88,75.9f,.25f);
            var eastGoal=goals[1].position;
            bool pushedEast=WalkTo(eastGoal.x,78.5f,.22f) && WalkTo(eastGoal.x,80.35f,.22f) && goals[1].position.z>eastGoal.z+.35f;
            var westGoal=goals[0].position;
            bool pushedWest=WalkTo(85,77.4f,.25f) && WalkTo(westGoal.x,77.4f,.25f) && WalkTo(westGoal.x,80.35f,.22f) && goals[0].position.z>westGoal.z+.35f;
            bool exitedOnFoot=WalkTo(72,75.9f,.25f) && WalkTo(93,75.9f,.26f);
            Debug.Log($"TEST rink goals: gate {throughGate}, east {pushedEast}, west {pushedWest}, exited {exitedOnFoot}");
            bool walkedToShed=WalkTo(102,77.6f,.27f) && WalkTo(102,79.12f,.18f);
            RinkEnterExit();bool boarded=resurfacing;
            if(!boarded)return false;
            var R=RinkResurfacer;
            foreach(var k in rinkSamples) h[k]=gnd[k];
            // Drive continuously from the parked pose; these are waypoints, not teleports.
            bool Reach(float x,float z,float radius,int frames=750,bool reverse=false)
            {
                for(int i=0;i<frames;i++)
                {
                    var delta=new Vector3(x-R.position.x,0,z-R.position.z);
                    if(delta.magnitude<radius) return true;
                    float steer=Vector3.SignedAngle(R.forward,reverse?-delta:delta,Vector3.up)/26*(reverse?-1:1);
                    float pedal=Mathf.Abs(steer)>1.2f?.57f:1;
                    var input=new Inp{fwd=reverse?0:pedal,back=reverse?pedal:0,left=Mathf.Clamp01(steer),right=Mathf.Clamp01(-steer)};
                    TickRinkService(input,.02f);
                }
                return false;
            }
            bool shed=Reach(102,70.5f,.45f);
            // Both axes are measured from the real machine while running, away from the shed.
            var q=R.rotation;
            for(int i=0;i<12;i++) TickRinkService(new Inp{fwd=.6f,left=1},.02f);
            float l=Vector3.SignedAngle(q*Vector3.forward,R.forward,Vector3.up);
            q=R.rotation;
            for(int i=0;i<12;i++) TickRinkService(new Inp{fwd=.6f,right=1},.02f);
            float r=Vector3.SignedAngle(q*Vector3.forward,R.forward,Vector3.up);
            bool approach=Reach(98,75.9f,.6f);
            bool lined=Reach(93.7f,75.9f,.5f);
            bool gate=Reach(87,75.9f,.6f);
            bool untreated=System.Array.TrueForAll(ice,v=>v<.99f);
            UpdateIce(1);
            bool skatersClear=!skaters[0].gameObject.activeSelf;
            ToggleIceWater();bool pass=Reach(71,75.9f,.6f);
            int fresh=System.Array.FindAll(ice,v=>v>.99f).Length;
            Debug.Log($"TEST rink service: walk left/right {walkLeft}/{walkRight}, gait {steps}; steer {l:F1}/{r:F1}; shed {shed}, approach {approach}, lined {lined}, gate {gate}, pass {pass}, position {R.position}, untreated {untreated}, resurfaced {fresh} cells");
            ToggleIceWater();
            bool backGate=Reach(95,75.9f,.55f,1100,true);
            bool apron=Reach(100.04f,75.9f,.045f,650,true);
            // Reverse a quarter circle before lining up with the north-facing doorway.
            for(int i=0;i<175 && Vector3.Dot(R.forward,Vector3.back)<.99995f;i++) TickRinkService(new Inp{back=1,left=1},.02f);
            Debug.Log($"TEST rink reverse alignment: {R.position}, yaw {R.eulerAngles.y:F2}");
            bool returned=Reach(102,81.32f,.60f,750,true);
            for(int i=0;i<45;i++)TickRinkService(default,.02f);
            RinkEnterExit();
            bool walkedHome=walking && WalkTo(102,80.35f,.38f) && WalkTo(102,77.5f,.25f) && WalkTo(99.4f,76.5f,.45f);
            RinkEnterExit();bool tractor=!RinkService;
            UpdateIce(1);
            bool skatersReturn=skaters[0].gameObject.activeSelf;
            Debug.Log($"TEST rink return: gate {backGate}, apron {apron}, parked {returned}, position {R.position}, walked to shed {walkedToShed}, boarded {boarded}, walked back {walkedHome}, tractor {tractor}");
            return throughGate && pushedEast && pushedWest && exitedOnFoot && skatersClear && skatersReturn && walkedToShed && boarded && walkedHome && tractor && board && load && walkLeft && walkRight && steps && l>3 && r< -3 && shed && approach && lined && gate && pass && untreated && fresh>=10 && backGate && apron && returned;
        }
    }
}
