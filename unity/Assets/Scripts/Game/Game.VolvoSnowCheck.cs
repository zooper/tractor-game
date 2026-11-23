using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        internal bool CheckVolvoSnow(System.Action<string> capture,bool baseline)
        {
            if(!VILLAGE||!HasVolvoLoader)return false;
            active="loader";SetSnowTool("bucket");ApplyTime(0);
            machineLights[active].work=false;machineLights[active].beacon=false;UpdateMachineLights();
            var l=loader;
            const float sx=117, sz=131;
            float startVolume=0;bool good=true;
            bool halfCap=Boot.Flag("-half-cap");
            double Field(){double v=0;for(int j=0;j<=N;j++)if(Mathf.Abs(wz(j)-sz)<13)for(int i=0;i<=N;i++)if(Mathf.Abs(wx(i)-sx)<23){int k=idx(i,j);v+=(h[k]-gnd[k])*A;}return v+bowVolume;}
            void Prepare(bool scoop)
            {
                bowVolume=0;if(bowObject)bowObject.gameObject.SetActive(false);
                parts.Clear();l.rig.salt=0;
                for(int j=0;j<=N;j++)if(Mathf.Abs(wz(j)-sz)<13)for(int i=0;i<=N;i++)if(Mathf.Abs(wx(i)-sx)<23)
                {
                    int k=idx(i,j);float z=wz(j)-sz,x=wx(i)-sx;
                    kind[k]=1;markS[k]=0;hMin[k]=gnd[k]=0;
                    h[k]=Mathf.Abs(z)<(scoop?1.05f:1.68f)&&x<(scoop?-4.7f:-4.7f)&&x>(scoop?-6.05f:-16)?(scoop?(halfCap?.56f:.28f):.53f):0;dirtyCell(k);
                }
                l.x=sx;l.z=sz;l.y=l.v=l.pitch=l.rollF=l.rollR=l.phi=l.vy=0;
                l.tF=l.tR=l.yaw=-Mathf.PI/2;l.a=-.22f;l.b=0;l.load=scoop?0:l.cap;
                l.volvoSnow.overflow=l.volvoSnow.sent=l.volvoSnow.landed=0;
                l.volvoSnow.releaseMoment=l.volvoSnow.landedMoment=Vector3.zero;
                l.volvoSnow.coverage.Clear();l.volvoSnow.tracked=false;l.bucketFloat=false;PoseLoader();l.prevEdge=l.bucket.TransformPoint(new Vector3(0,-.57f,1.2f));
                startVolume=(float)Field()+l.load;
            }
            float Flight(){float v=0;foreach(var p in parts)if(p.loaderOwner==l)v+=p.vol;return v;}
            void Frame(string name,int n)
            {
                if(capture==null||n%8!=0)return;
                UpdateTerrain();RenderBucketBow();RefreshVolvoSnowFill();
                var lip=VolvoLip(l,0);
                var eye=new Vector3(lip.x-.32f,Mathf.Max(.76f,lip.y+.60f),sz+1.64f);
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(new Vector3(lip.x-.05f,Mathf.Max(.26f,lip.y),sz)-eye));
                DrawClumps(0);capture($"{name}_{n/8:D04}");
                if(name=="push"&&n is 320 or 480 or 600 or 760)
                {
                    var probe=VolvoLip(l,0);
                    float gap=2;
                    for(int i=0;i<40;i++)if(heightAt(probe.x-i*.05f,probe.z)-probe.y>.14f){gap=i*.05f;break;}
                    Debug.Log($"TEST lip frame {n/8:D04}: gap {gap:F3} m, physical subcell depth {BowDepth(probe.x-gap,probe.z):F3} m, wedge volume {bowVolume:F5} m3");
                    eye=new Vector3(lip.x-.48f,Mathf.Max(4.35f,lip.y+3.95f),sz+1.15f);
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(new Vector3(lip.x-.22f,lip.y+.18f,sz)-eye));
                    capture($"lip_oblique_{n/8:D04}");
                }
            }
            void Step(float advance,float a,float b,Inp input)
            {
                if(UsesVolvoSnowBucket(l))RememberVolvoBucket(l);
                l.x-=advance;l.v=advance/.02f;l.b=b;l.a=a;PoseLoader();
                bucketWork(.02f,true,input.curl>0,input);UpdateClumps(.02f,false);
                if(baseline)UpdateLegacySnowFillForCheck(l);else RefreshVolvoSnowFill();
            }
            Prepare(false);double maxError=0;float high=0,gap=0;int samples=0;float[] stopped=null;
            for(int n=0;n<1024;n++)
            {
                float advance=n<800?.0125f:n<880?0:-.0125f;
                Step(advance,-.465f,0,new Inp{fwd=advance>0?1:0,back=advance<0?1:0});
                if(n%40==0)maxError=System.Math.Max(maxError,System.Math.Abs(Field()+l.load+Flight()-startVolume));
                if(n>=240&&n<790&&n%20==0)
                {
                    var lip=VolvoLip(l,0);
                    float distance=2;
                    for(int i=0;i<40;i++)if(heightAt(lip.x-i*.05f,lip.z)-lip.y>.14f){distance=i*.05f;break;}
                    gap+=distance;high=Mathf.Max(high,heightAt(lip.x-.16f,lip.z)-lip.y);samples++;
                }
                if(n==799){stopped=(float[])h.Clone();Debug.Log($"TEST Volvo snow stop field {Field():F4} m3; carried {l.load:F4}");}
                Frame("push",n);
            }
            double afterPush=Field();Debug.Log($"TEST Volvo snow push: 10.00 m, mean lip gap {gap/samples:F3} m, peak lip-adjacent depth {high:F3} m, terrain after retreat {afterPush:F4}, max ledger error {maxError:F5} m3");
            bool unchanged=true;for(int i=0;i<NV;i++)if(stopped[i]!=h[i]){unchanged=false;break;}
            float overflow=VolvoSnowSpillForCheck;
            Debug.Log($"TEST Volvo snow retreat: field unchanged {unchanged}; excess routed ahead or sideways {overflow:F4} m3; capacity {l.load:F3}/{l.cap:F3}");
            good &= maxError<.015&&gap/samples<.13&&unchanged&&overflow>.5f&&l.load<=l.cap+.001f;
            Prepare(true);float scooped=0,heldAfterPause=0,spilled=0;double perFrame=0;
            for(int n=0;n<416;n++)
            {
                float a=n<140?-.465f:n<225?Mathf.Lerp(-.465f,.28f,(n-140)/85f):.28f;
                float b=n<140?0:n<225?Mathf.Lerp(0,.72f,(n-140)/85f):n<278?.72f:Mathf.Lerp(.72f,-1f,(n-278)/75f);
                Step(n<140?.014f:0,a,b,new Inp{fwd=n<140?1:0,up=n>=140&&n<225?1:0,curl=n>=140&&n<225?1:0,dump=n>=278&&n<355?1:0});
                if(n==139)scooped=l.load;
                if(n==277)heldAfterPause=l.load;
                spilled=Mathf.Max(spilled,VolvoSnowSpillForCheck);
                if(n%35==0)perFrame=System.Math.Max(perFrame,System.Math.Abs(Field()+Flight()+l.load-startVolume));
                Frame("scoop",n);
            }
            for(int n=0;n<180;n++)Step(0,.28f,-1,default);
            var final=Field();var state=l.volvoSnow;
            Vector3 release=state.releaseMoment/Mathf.Max(.001f,state.sent),landing=state.landedMoment/Mathf.Max(.001f,state.landed);
            float drift=Vector2.Distance(new Vector2(release.x,release.z),new Vector2(landing.x,landing.z));
            Debug.Log($"TEST Volvo snow scoop: initial {startVolume:F4}, scoop {scooped:F4}, pause {heldAfterPause:F4}, terrain not scooped {startVolume-heldAfterPause:F4}, excess diverted {spilled:F4}, released {state.sent:F4}, landed {state.landed:F4}, final terrain {final:F4}, carried {l.load:F4}, airborne {Flight():F4}, gravity horizontal drift {drift:F4} m, peak ledger error {perFrame:F5} m3");
            return baseline||good&&(!halfCap||Mathf.Abs(heldAfterPause/l.cap-.5f)<.08f)&&scooped>.25f&&scooped<l.cap-.05f&&heldAfterPause>=scooped-.035f&&l.load<.01f&&Flight()<.01f&&System.Math.Abs(final-startVolume)<.02&&perFrame<.02&&Mathf.Abs(state.landed-heldAfterPause)<.015f&&drift<.01f;
        }
        void UpdateLegacySnowFillForCheck(Loader l)
        {
            float f=l.load/l.cap;l.fill.gameObject.SetActive(f>.01f);
            l.fillMat.SetColor("_BaseColor",SnowLoadColor);l.fill.localScale=new Vector3(1.2f,.35f+.55f*f,.5f+.2f*f);l.fill.localPosition=new Vector3(0,-.6f+.25f*f,.6f);
        }
    }
}
