using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        void RememberPlayerEdge()
        {
            var p=loader.plow;
            playerBlade.previousA=p.TransformPoint(new Vector3(-plowHW,-.35f,PLOW_Z));
            playerBlade.previousB=p.TransformPoint(new Vector3(plowHW,-.35f,PLOW_Z));
            playerBlade.hasEdge=true;
        }
        static bool BladeTriangle(Vector3 a,Vector3 b,Vector3 c,float x,float z,out float y,out float wb,out float wc)
        {
            float ux=b.x-a.x,uz=b.z-a.z,vx=c.x-a.x,vz=c.z-a.z,qx=x-a.x,qz=z-a.z;
            float d=ux*vz-uz*vx;
            y=wb=wc=0;
            if(Mathf.Abs(d)<1e-7f)return false;
            wb=(qx*vz-qz*vx)/d;wc=(ux*qz-uz*qx)/d;
            y=a.y+wb*(b.y-a.y)+wc*(c.y-a.y);
            return wb>=-1e-5f && wc>=-1e-5f && wb+wc<=1.00001f;
        }
        void SweepPlayerBlade(Loader l,BladeFlow flow,Vector3 a,Vector3 b,float dt,bool back)
        {
            var qa=flow.previousA;var qb=flow.previousB;
            bool tracked=flow.hasEdge;
            flow.previousA=a;flow.previousB=b;flow.hasEdge=true;
            if(!tracked || (l.v<=.05f && !back))return;
            var axis=new Vector3(Mathf.Sin(l.yaw),0,Mathf.Cos(l.yaw));
            var edge=b-a;edge.y=0;var lateral=edge.normalized;
            var movement=(a+b-qa-qb)*.5f;movement.y=0;
            // Compare the actual two blade ends along the current motion. The trailing
            // end is the outlet; centered blades and reverse dragging push locally.
            Vector3 advance=movement.sqrMagnitude>1e-7f?movement.normalized:axis;
            float lead=Vector3.Dot(edge,advance);
            var outlet=!back && Mathf.Abs(lead)>.25f ? lateral*(-Mathf.Sign(lead)):Vector3.zero;
            TouchSnowStakes(a,b,back?-axis:axis,l.v,dt);
            if(back || outlet==Vector3.zero)DropBladeSnow(l,flow);
            else RollPlowSnow(l,flow,a,b,outlet.x,outlet.z,axis.x,axis.z,movement.magnitude);
            int Cell(float v)=>clamp(Mathf.RoundToInt((v+HALF)/CS),3,N-3);
            int i0=Cell(Mathf.Min(Mathf.Min(a.x,b.x),Mathf.Min(qa.x,qb.x)))-1;
            int i1=Cell(Mathf.Max(Mathf.Max(a.x,b.x),Mathf.Max(qa.x,qb.x)))+1;
            int j0=Cell(Mathf.Min(Mathf.Min(a.z,b.z),Mathf.Min(qa.z,qb.z)))-1;
            int j1=Cell(Mathf.Max(Mathf.Max(a.z,b.z),Mathf.Max(qa.z,qb.z)))+1;
            float volume=0;
            for(int j=j0;j<=j1;j++)for(int i=i0;i<=i1;i++)
            {
                int k=idx(i,j);if(kind[k]>=7)continue;
                float x=wx(i),z=wz(j);
                bool first=BladeTriangle(qa,qb,b,x,z,out float y1,out float t1,out float u1);
                bool second=BladeTriangle(qa,b,a,x,z,out float y2,out float t2,out _);
                if(!first && !second)continue;
                bool near=first && (!second || y1<=y2);
                float edgeY=near?y1:y2,s=near?t1+u1:t2;
                if(CrossesRinkBoard(l.x,l.z,x,z))continue;
                float floor=Mathf.Max(hMin[k],edgeY-(flow.rest?.027f:0));
                float cut=h[k]-floor;if(cut<.0005f)continue;
                h[k]-=cut;disturb(k);cut*=A;volume+=cut;
                if(back)
                    DepositPlowSnow(x,z,x-axis.x*(1+CS),z-axis.z*(1+CS),cut);
                else if(outlet==Vector3.zero)
                    DepositPlowSnow(x,z,x+axis.x*1.25f+lateral.x*(s-.5f),z+axis.z*1.25f+lateral.z*(s-.5f),cut);
                else
                {
                    float q=Mathf.Clamp01(flow.direction>0?s:1-s)*(flow.snow.Length-1);
                    int n=Mathf.Min(flow.snow.Length-2,Mathf.FloorToInt(q));
                    flow.snow[n]+=cut*(1-(q-n));flow.snow[n+1]+=cut*(q-n);
                }
            }
            moved+=volume;Sfx.push+=volume;
            // Cut volume per metre measures engaged cross-section, not frame length.
            float load=volume/Mathf.Max(.03f,movement.magnitude);
            l.v*=Mathf.Exp(-dt*.46f*Mathf.Clamp(load,0,3.2f));
        }
    }
}
