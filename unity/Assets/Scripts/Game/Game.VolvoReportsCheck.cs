using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        internal bool CheckVolvoVertical(System.Action<string> capture,bool baseline)
        {
            if(!VILLAGE||!HasVolvoLoader)return false;
            active="loader";SetSnowTool("bucket");ApplyTime(0);
            var l=loader;const float sx=117,sz=131;
            var contact=l.volvoSnow.contact;
            if(contact==null&&!baseline)return false;
            bool ok=true;
            var original=new float[NV];
            double Mass()
            {
                double volume=l.load;
                for(int j=0;j<=N;j++)for(int i=0;i<=N;i++)if(Mathf.Abs(wx(i)-sx)<10&&Mathf.Abs(wz(j)-sz)<9)
                    volume+=(h[idx(i,j)]-gnd[idx(i,j)])*A;
                return volume;
            }
            (float source,float current) Probe()
            {
                var pose=l.bucket.localToWorldMatrix;
                float source=-10,current=-10;
                for(int i=-4;i<=4;i++)for(int j=0;j<6;j++)
                {
                    var p=pose.MultiplyPoint3x4(new Vector3(i*.225f,-.527f,.39f+j*.155f));
                    float floor=contact?.SurfaceAt(pose,p.x,p.z)??p.y;
                    if(float.IsPositiveInfinity(floor))continue;
                    source=Mathf.Max(source,sampleAt(original,p.x,p.z)-floor);
                    current=Mathf.Max(current,heightAt(p.x,p.z)-floor);
                }
                return (source,current);
            }
            void Frame(string name)
            {
                UpdateTerrain();RefreshVolvoSnowFill();
                var p=l.bucket.TransformPoint(new Vector3(0,-.527f,.67f));
                var eye=new Vector3(p.x-1.85f,1.65f,sz+3.15f);
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(new Vector3(p.x,.34f,sz)-eye));capture(name);
            }
            foreach(bool up in new[]{false,true})
            {
                string label=up?"up":"down";
                for(int j=0;j<=N;j++)for(int i=0;i<=N;i++)if(Mathf.Abs(wx(i)-sx)<10&&Mathf.Abs(wz(j)-sz)<9)
                {
                    int k=idx(i,j);kind[k]=1;markS[k]=0;gnd[k]=hMin[k]=0;
                    float x=wx(i)-sx,z=wz(j)-sz;
                    original[k]=h[k]=x<-3.1f&&x>-5.7f&&Mathf.Abs(z)<1.26f?.49f:0;dirtyCell(k);
                }
                l.x=sx;l.z=sz;l.y=l.v=l.pitch=l.rollF=l.rollR=l.phi=l.vy=l.load=l.b=0;l.rig.salt=0;
                l.tF=l.tR=l.yaw=-Mathf.PI/2;l.a=up?-.460f:-.17f;l.bucketFloat=false;PoseLoader();
                double start=Mass(),error=0;float peak=-10,peakContact=0;
                Frame(label+"_initial");
                for(int n=1;n<=50;n++)
                {
                    RememberVolvoBucket(l);
                    l.a=Mathf.Lerp(up?-.460f:-.17f,up?-.17f:-.460f,n/50f);PoseLoader();
                    bucketWork(.02f,true,false,new Inp{up=up?1:0,down=up?0:1});
                    var probe=Probe();peakContact=Mathf.Max(peakContact,probe.source);peak=Mathf.Max(peak,probe.current);
                    error=System.Math.Max(error,System.Math.Abs(Mass()-start));
                    if(n==1||n%5==0)Frame($"{label}_{n:D2}");
                }
                double moved=0;for(int j=0;j<=N;j++)for(int i=0;i<=N;i++)if(Mathf.Abs(wx(i)-sx)<10&&Mathf.Abs(wz(j)-sz)<9)
                {int k=idx(i,j);moved+=Mathf.Max(0,h[k]-original[k])*A;}
                Debug.Log($"TEST Volvo parked {label}: speed {l.v:F2}, undeformed field overlap {peakContact:F3} m, residual shell overlap {peak:F3} m, displaced {moved:F5} m3, load {l.load:F5} m3, total {Mass():F5}/{start:F5} m3, peak error {error:F6} m3");
                ok &= peakContact>.02f&&peak<.003f&&moved>.1&&l.load<.0001f&&error<.002f&&l.v==0;
            }
            return baseline||ok;
        }

        internal bool CheckVolvoBeacon(System.Action<string> capture,bool baseline)
        {
            if(!VILLAGE||!HasVolvoLoader)return false;
            active="loader";ApplyTime(2);
            var l=loader; var r=machineLights[active];
            var mount=FindDeep(l.g,"mount_beacon_Amber marker");
            var lens=mount?mount.GetComponent<MeshRenderer>():null;
            if(!lens)return false;
            runningEngines.Add("loader");
            r.work=true;r.beacon=true;
            bool ok=true;float worst=0,least=float.MaxValue,most=0;
            var front=r.front.transform.localPosition;var rear=r.rear.transform.localPosition;var reverse=r.reverse.transform.localPosition;
            bool other=parkedLoader!=null&&machineLights[ParkedLoaderKey].ramp.Count>0;
            foreach(float articulation in new[]{0f,.62f,-.62f})
            {
                l.tF=l.yaw=articulation*.52f;l.tR=l.tF-articulation;l.phi=articulation;PoseLoader();
                var centre=lens.bounds.center;
                var eye=centre+l.g.TransformDirection(new Vector3(2.2f,.32f,-2.25f));
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(centre-new Vector3(0,.13f,0)-eye));
                float turn=0;Vector3 previous=Vector3.zero;
                for(int i=0;i<=72;i++)
                {
                    time=(i/72f)*Mathf.PI*2/8.4f;UpdateMachineLights();
                    worst=Mathf.Max(worst,Vector3.Distance(r.sweep.transform.position,centre));
                    lens.GetPropertyBlock(lightProps,0);float e=lightProps.GetColor("_Emission").maxColorComponent;
                    least=Mathf.Min(least,e);most=Mathf.Max(most,e);
                    var direction=r.rotor.forward;if(i>0)turn+=Vector3.Angle(previous,direction);previous=direction;
                    ok &= r.front.enabled&&r.rear.enabled&&!r.reverse.enabled&&r.sweep.enabled;
                    if(i%18==0)capture($"beacon_{articulation:+0.00;-0.00;0}_{i:D2}");
                }
                Debug.Log($"TEST Volvo beacon articulation {articulation:F2}: full sweep {turn:F2} degrees");ok &= Mathf.Abs(turn-360)<.2f;
            }
            r.beacon=false;l.v=-.5f;UpdateMachineLights();lens.GetPropertyBlock(lightProps,0);
            bool off=!r.sweep.enabled&&lightProps.GetColor("_Emission").maxColorComponent<.001f;
            capture("beacon_off");
            other &= r.front.enabled&&r.rear.enabled&&r.reverse.enabled&&front==r.front.transform.localPosition&&rear==r.rear.transform.localPosition&&reverse==r.reverse.transform.localPosition;
            Debug.Log($"TEST Volvo beacon: lens slots {r.ramp.Count}, max origin offset {worst:F5} m, emission {least:F3} to {most:F3}, switched off {off}, other lights {other}, preset {TIMES[timeIdx].name}");
            return baseline||ok&&worst<.003f&&least>.05f&&most>least+.25f&&off&&other;
        }
    }
}
