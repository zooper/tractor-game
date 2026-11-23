using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        Transform storedStandard,storedWide;
        void BuildPlowStorage()
        {
            float x=VILLAGE?135:70,z=VILLAGE?153:136;
            void Park(string name,float at,float scale,out Transform blade)
            {
                var rack=Node(name,world,at,heightAt(at,z),z);
                var steel=Mats.Std(0x434b4f);
                foreach(float side in new[]{-.83f,.83f})
                    Kit.Box(.22f,.32f,1.22f,steel,side,.16f,.42f,rack,false);
                blade=Instantiate(loader.plow,rack,false);
                blade.localPosition=new Vector3(0,.69f,0);
                blade.localRotation=Quaternion.identity;
                blade.localScale=new Vector3(scale,1,1);
            }
            Park("Standard blade storage",x,1,out storedStandard);
            Park("Wide blade storage",x-5.4f,2.06f/1.72f,out storedWide);
        }
        void PosePlowSelection()
        {
            bool wide=loader.tool=="wide_plow";
            loader.plow.localScale=new Vector3(wide?2.06f/1.72f:1,1,1);
            if(storedStandard)storedStandard.gameObject.SetActive(loader.tool!="plow");
            if(storedWide)storedWide.gameObject.SetActive(!wide);
        }
        internal bool CheckWidePlow()
        {
            int row=clamp(Mathf.RoundToInt((139.25f+HALF)/CS),3,N-3);
            float lane=wz(row)+.22f;
            int Run(string tool)
            {
                for(int j=row-6;j<=row+6;j++)for(int i=0;i<=N;i++)if(wx(i)>85 && wx(i)<124 && kind[idx(i,j)]<7)
                {int k=idx(i,j); h[k]=gnd[k]+.25f;}
                active="loader";SetSnowTool(tool);loader.x=117;loader.z=lane;loader.y=supportAt(117,lane);loader.tF=loader.tR=loader.yaw=-Mathf.PI/2;
                loader.a=-.63f;loader.v=loader.pitch=loader.rollF=loader.rollR=loader.phi=0;plowAng=0;PoseLoader();
                for(int n=0;n<240;n++){var input=new Inp{fwd=1,down=1};updateLoader(input,.02f);plowWork(.02f,input);}
                int col=Mathf.RoundToInt((108+HALF)/CS),count=0;
                for(int j=row-5;j<=row+5;j++)if(h[idx(col,j)]-gnd[idx(col,j)]<.04f)count++;
                return count;
            }
            int standard=Run("plow");bool original=loader.plow.localScale==Vector3.one && storedWide.gameObject.activeSelf;
            int wide=Run("wide_plow");var state=MakeCore();
            bool storage=storedStandard.gameObject.activeSelf && !storedWide.gameObject.activeSelf && loader.plowCoupler.gameObject.activeSelf;
            loader.a=-.6f;loader.y=.22f;plowAng=0;
            bool wall=false,gate=true;
            for(float x=85.5f;x<87.2f;x+=.04f){wall|=WideBladeBlocked(x,84,Mathf.PI/2);gate &= !WideBladeBlocked(x,75.9f,Mathf.PI/2);}
            Debug.Log($"TEST wide blade: standard {standard} cells ({standard*CS:F2} m), wide {wide} ({wide*CS:F2} m), storage {storage}, wall {wall}, gate {gate}");
            return original && storage && wide>standard && standard>=4 && state.loaderSnowTool=="wide_plow" && wall && gate;
        }
        bool WideBladeBlocked(float x,float z,float yaw,bool includeBoards=true)
        {
            var l=loader;
            var frame=YXZ(-l.pitch,yaw,l.rollF);
            var hinge=new Vector3(x,l.y,z)+frame*(ARM_PIVOT+Rx(-l.a)*Vector3.forward*ARM_L);
            var rotation=frame*Ry(plowAng);
            var a=hinge+rotation*new Vector3(-2.06f,-.35f,PLOW_Z);
            var b=hinge+rotation*new Vector3(2.06f,-.35f,PLOW_Z);
            if(includeBoards&&NearLoaderBoard(x,z) && BoardVolumeHit(a,b))return true;
            for(int i=0;i<=6;i++)
            {
                var p=Vector3.Lerp(a,b,i/6f);
                if(obstacleHit(p.x,p.z,.19f,"loader",includeBoards))return true;
            }
            return false;
        }
    }
}
