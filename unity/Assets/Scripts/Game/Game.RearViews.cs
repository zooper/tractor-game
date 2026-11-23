using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Backlot
{
    public partial class Game
    {
        const int MirrorLayer=27;
        sealed class RearView
        {
            public Transform body, face;
            public Renderer glass;
            public Material material;
            public RenderTexture image;
        }
        readonly Dictionary<string,RearView[]> rearViews=new();
        Camera rearCamera;
        const double RearViewInterval=1.0/30; // Shared cap: up to 15 Hz per side, never two submissions in one frame.
        double nextRearView;
        int rearCursor;
        string lastRearCab;
        internal int RearViewFrames { get; private set; }
        internal System.Action<int,double,double> MeasureRearView; // Optional standalone autotest probe.

        void BuildRearViews()
        {
            void Add(string key,Transform body)
            {
                var views=new List<RearView>();
                foreach(string name in new[]{"mirror_left","mirror_right"})
                {
                    var face=FindDeep(body,name);
                    if(!face) continue;
                    var glass=(key=="loader"&&HasVolvoLoader||key==ParkedLoaderKey&&parkedLoader.volvo||key==FalkenParkingKey)
                        ?System.Array.Find(face.GetComponentsInChildren<MeshRenderer>(),r=>r.sharedMaterial&&r.sharedMaterial.name=="Cylinder rods")
                        :face.GetComponentInChildren<MeshRenderer>();
                    if(!glass) continue;
                    glass.gameObject.layer=MirrorLayer;
                    var mat=new Material(Mats.Std(0xffffff,.82f,twoSided:true));
                    mat.SetFloat("_Display",1);
                    glass.sharedMaterial=mat;
                    views.Add(new RearView{body=body,face=face,glass=glass,material=mat});
                }
                rearViews.Add(key,views.ToArray());
            }
            Add("loader",loader.g);
            if(parkedLoader!=null)Add(ParkedLoaderKey,parkedLoader.g);
            if(falkenSlot!=null)Add(FalkenParkingKey,falkenSlot.g);
            if(SNOW) { Add("salt",saltTruck.g); Add("blower",blower.g); }
        }
        void UpdateRearViews()
        {
            if(camMode!="cab" || (Hud.I && Hud.I.Blocking) || !rearViews.TryGetValue(active,out var views) || views.Length==0 || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            { lastRearCab=null; return; }
            double now=Time.unscaledTimeAsDouble;
            if(lastRearCab!=active) { lastRearCab=active; nextRearView=now; }
            if(now<nextRearView) return;
            var frustum=GeometryUtility.CalculateFrustumPlanes(cam);
            for(int i=0;i<views.Length;i++)
            {
                var view=views[rearCursor++%views.Length];
                if(!GeometryUtility.TestPlanesAABB(frustum,view.glass.bounds)) continue;
                // Keep the deadline on cadence rather than adding the frame's scheduling delay each time.
                // Drop missed slots after a hitch or while neither mirror is visible.
                nextRearView+=RearViewInterval;
                if(nextRearView<=now) nextRearView=now+RearViewInterval;
                if(!rearCamera)
                {
                    rearCamera=new GameObject("Rear view render camera").AddComponent<Camera>();
                    rearCamera.transform.SetParent(transform,false); rearCamera.enabled=false;
                    rearCamera.nearClipPlane=.13f; rearCamera.farClipPlane=105;
                    rearCamera.cullingMask=cam.cullingMask & ~(1<<MirrorLayer);
                    rearCamera.allowHDR=false; rearCamera.allowMSAA=false;
                    var data=rearCamera.GetUniversalAdditionalCameraData();
                    data.renderPostProcessing=false; data.renderShadows=false;
                }
                if(!view.image)
                {
                    view.image=new RenderTexture(160,184,16,RenderTextureFormat.ARGB32){name="Mirror view",wrapMode=TextureWrapMode.Clamp};
                    view.material.SetTexture("_BaseMap",view.image);
                }
                var body=view.body;
                float side=Mathf.Sign(body.InverseTransformPoint(view.face.position).x);
                rearCamera.transform.SetPositionAndRotation(view.face.position+body.right*(side*(active=="salt"?.35f:.27f))-body.forward*.13f,
                    Quaternion.LookRotation(-body.forward+body.right*side*(active=="loader"?.44f:active=="salt"?.36f:.35f)-body.up*.20f,body.up));
                rearCamera.backgroundColor=active=="blower" ? cam.backgroundColor : RenderSettings.fogColor; // Short rear frustum ends before the sky dome.
                rearCamera.clearFlags=CameraClearFlags.SolidColor;
                rearCamera.fieldOfView=59;
                rearCamera.aspect=(float)view.image.width/view.image.height;
                rearCamera.ResetProjectionMatrix();
                // The world uses inverted winding with a reflected projection in the player camera.
                // Without that projection, single-sided surfaces (notably the road) are culled.
                // Counter-flip the sampled UV so the mirror keeps its reflective orientation.
                if(active=="loader" || active=="salt")
                {
                    rearCamera.projectionMatrix=Matrix4x4.Scale(new Vector3(-1,1,1))*rearCamera.projectionMatrix;
                    view.material.SetTextureScale("_BaseMap",new Vector2(-1,1));
                    view.material.SetTextureOffset("_BaseMap",new Vector2(1,0));
                }
                var probe=MeasureRearView;
                double start=probe==null ? 0 : Time.realtimeSinceStartupAsDouble;
                RenderPipeline.SubmitRenderRequest(rearCamera,new UniversalRenderPipeline.SingleCameraRequest{destination=view.image});
                probe?.Invoke(view.face.name.Contains("left")?0:1,start,Time.realtimeSinceStartupAsDouble-start);
                RearViewFrames++;
                return;
            }
        }
        internal void StageMirrorReferences()
        {
            if(!rearViews.TryGetValue(active,out var views)) return;
            foreach(var view in views)
            {
                var body=view.body;
                float side=Mathf.Sign(body.InverseTransformPoint(view.face.position).x);
                var p=view.face.position-body.forward*6+body.right*side*2.25f;
                var marker=Kit.Box(.54f,1.15f,.40f,Mats.Std(side>0?0xff22cf:0x16ffb0),0,0,0,world);
                marker.position=new Vector3(p.x,heightAt(p.x,p.z)+.55f,p.z);
            }
        }
        internal string MirrorReferenceEvidence()
        {
            if(!rearViews.TryGetValue(active,out var views)) return "none";
            var report=new List<string>();
            var frustum=GeometryUtility.CalculateFrustumPlanes(cam);
            foreach(var view in views)
            {
                int pixels=0;
                if(view.image)
                {
                    var saved=RenderTexture.active; RenderTexture.active=view.image;
                    var tex=new Texture2D(view.image.width,view.image.height,TextureFormat.RGB24,false);
                    tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);
                    bool left=view.face.name.Contains("left");
                    foreach(var c in tex.GetPixels32())
                        if(left ? c.r>2*c.g && c.b>1.4*c.g && c.r>100 : c.g>2*c.r && c.b>1.35*c.r && c.g>100) pixels++;
                    RenderTexture.active=saved; Destroy(tex);
                }
                var point=cam.WorldToViewportPoint(view.face.position);
                report.Add($"{view.face.name}: marker {pixels}px, viewport ({point.x:F2},{point.y:F2}), frustum {GeometryUtility.TestPlanesAABB(frustum,view.glass.bounds)}");
            }
            return string.Join("; ",report);
        }
        internal int LiveMirrorCount => rearViews.TryGetValue(active,out var views)?System.Array.FindAll(views,v=>v.image).Length:0;
        void ReleaseRearViews()
        {
            foreach(var views in rearViews.Values) foreach(var view in views)
            {
                if(view.image) { view.image.Release(); Destroy(view.image); }
                if(view.material) Destroy(view.material);
            }
        }
    }
}
