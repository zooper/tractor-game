using System;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        const float RaisedX=117,RaisedZ=131;
        float[] raisedBefore;
        float raisedLoad,raisedSent,raisedMinimum;
        double RaisedStripDelta(out int count)
        {
            count=0;double v=0;
            for(int j=0;j<=N;j++)for(int i=0;i<=N;i++)if(InRaisedStrip(wx(i),wz(j)))
            {
                int k=idx(i,j);float d=h[k]-raisedBefore[k];
                if(d!=0)count++;v+=Mathf.Abs(d)*A;
            }
            return v;
        }
        bool InRaisedStrip(float x,float z)=>x<RaisedX-8&&x>RaisedX-17&&Mathf.Abs(z-RaisedZ)<2.2f;
        internal void StageRaisedBucket(bool loaded,bool bank)
        {
            PrepareBucketQAKeyboard();
            var l=loader;l.load=loaded?1.38f:0;l.a=-.32f;PoseLoader();
            for(int j=0;j<=N;j++)for(int i=0;i<=N;i++)
            {
                float x=wx(i),z=wz(j);
                if(Mathf.Abs(x-RaisedX)>22||Mathf.Abs(z-RaisedZ)>8)continue;
                int k=idx(i,j);kind[k]=1;markS[k]=0;gnd[k]=hMin[k]=0;
                h[k]=InRaisedStrip(x,z)?(bank?1.48f:.075f):
                    (!bank&&loaded&&x<RaisedX-4.8f&&x>RaisedX-6.4f&&Mathf.Abs(z-RaisedZ)<1.45f?.24f:0);
                dirtyCell(k);
            }
            l.y=0;l.pitch=l.rollF=l.rollR=0;l.volvoSnow.sent=l.volvoSnow.overflow=0;PoseLoader();
            raisedBefore=(float[])h.Clone();raisedMinimum=float.PositiveInfinity;
        }
        internal void BeginRaisedDrive()
        {
            raisedLoad=loader.load;raisedSent=loader.volvoSnow.sent;
        }
        internal void ProbeRaisedDrive()
        {
            var b=loader.bucket;var c=loader.volvoSnow.contact;
            if(c==null)return;
            raisedMinimum=Mathf.Min(raisedMinimum,c.WorldBottom(b.localToWorldMatrix)-.075f);
        }
        internal void FrameRaisedBucket()
        {
            var b=loader.bucket;var p=b.TransformPoint(new Vector3(0,-.2f,.8f));
            var eye=p+new Vector3(-1.7f,2.2f,3.9f);
            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(p+new Vector3(-.95f,-.12f,0)-eye));
            UpdateTerrain();RenderBucketBow();
        }
        internal bool EndRaisedDrive(bool loaded,bool bank)
        {
            double delta=RaisedStripDelta(out int changed);
            float load=loader.load-raisedLoad,sent=loader.volvoSnow.sent-raisedSent;
            bool reached=loader.x<RaisedX-8.2f;
            Debug.Log($"TEST raised drive {(loader.volvo?"Volvo":"Original")} {(bank?"bank":loaded?"loaded":"empty")}: x {loader.x:F2}, thin clearance lower bound {raisedMinimum:F3} m, changed {changed} vertices, absolute strip delta {delta:F6} m3, load delta {load:F6} m3, airborne released {sent:F6} m3, controls {lastInp.fwd}/{lastInp.up}");
            return reached&&(bank?delta>.02:raisedMinimum>.025f&&changed==0&&Mathf.Abs(load)<1e-6f&&sent==0);
        }
    }
}
