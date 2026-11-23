using System.Collections.Generic;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        public const string VolvoLoaderId="volvo_l70h";
        public bool HasVolvoLoader=>loader?.volvo==true;
        bool wantsVolvoLoader;

        // Fit the original artwork to the campaign's existing animated joints and tool envelope.
        // Keep the original interactive cab, dashboard and winter attachments as shared equipment.
        bool FitVolvoLoader(Loader l)
        {
            var src=Models.Instance(VolvoLoaderId);
            if(!src)return false;
            var nodes=new Dictionary<string,Transform>();
            foreach(var t in src.GetComponentsInChildren<Transform>(true))nodes[Models.BaseName(t.name)]=t;
            string[] wheels={"wheel_f_r","wheel_f_l","wheel_r_r","wheel_r_l"};
            foreach(string name in new[]{"frame_rear","frame_front","arm","bucket","cab_interior",wheels[0],wheels[1],wheels[2],wheels[3]})
                if(!nodes.ContainsKey(name)){Debug.LogWarning($"Volvo loader: missing part {name}");Destroy(src.gameObject);return false;}

            void HidePart(Transform joint,Transform keep=null,Transform alsoKeep=null)
            {
                foreach(var r in joint.GetComponentsInChildren<Renderer>(true))
                    if(!(keep&&r.transform.IsChildOf(keep))&&!(alsoKeep&&r.transform.IsChildOf(alsoKeep)))r.gameObject.SetActive(false);
            }
            // These names are looked up by the climate and mirror systems. Hide the old
            // hardware and let those systems find the fitted Volvo hardware instead.
            foreach(string name in new[]{"mirror_left","mirror_right","winter_wiper"})
            {
                var t=FindDeep(l.g,name);if(t)t.name="inactive_original_"+name;
            }
            HidePart(l.g,l.cabInterior);HidePart(l.fg,l.arm);HidePart(l.arm,l.plow,l.plowCoupler);
            for(int i=0;i<l.wheels.Count;i++)HidePart(l.wheels[i]);
            // Keep the proven live dials and display, but not the Original's seat,
            // column, trim or controls. The Volvo has its own Blender interior.
            foreach(var renderer in l.cabInterior.GetComponentsInChildren<Renderer>(true))
            {
                bool keep=false;
                foreach(var m in renderer.sharedMaterials)if(m)
                {
                    string name=Models.BaseName(m.name);
                    keep|=name.StartsWith("dial_")||name=="needle"||name=="screen";
                }
                if(!keep)renderer.gameObject.SetActive(false);
            }
            l.steeringWheel=nodes.TryGetValue("steering_wheel",out var wheel)?wheel:l.steeringWheel;
            l.joystick=nodes.TryGetValue("joystick",out var lever)?lever:l.joystick;
            // Detach the animated roots first so their scale does not inherit the body fit.
            void Bind(string name,Transform joint,Vector3 scale,Quaternion rotation)
            {
                var node=nodes[name];node.SetParent(joint,false);node.localPosition=Vector3.zero;
                node.localRotation=rotation;node.localScale=scale;
            }
            for(int i=0;i<wheels.Length;i++)Bind(wheels[i],l.wheels[i],Vector3.one*.98f,Quaternion.identity);
            Bind("bucket",l.bucket,new Vector3(.93f,.90f,.89f),Quaternion.identity);
            var arm=nodes["arm"];
            // Rotate the sculpted down-pose into the rig's neutral pose before applying lift.
            Bind("arm",l.arm,Vector3.one*.883f,Quaternion.Euler(-22.56f,0,0));
            Bind("frame_rear",l.g,new Vector3(1,1,.77f),Quaternion.identity);
            Bind("frame_front",l.fg,new Vector3(1,1,.80f),Quaternion.identity);
            const string rocker="gp_rocker",link="gp_tilt_link",sleeve="gp_ram_body",rod="gp_ram_rod";
            if(nodes.ContainsKey(rocker)&&nodes.ContainsKey(link)&&nodes.ContainsKey(sleeve)&&nodes.ContainsKey(rod))
            {
                foreach(string part in new[]{rocker,link,sleeve,rod})Bind(part,l.arm,Vector3.one,Quaternion.identity);
                l.volvoLegacyLinkage=new VolvoLinkage(nodes[rocker],nodes[link],nodes[sleeve],nodes[rod],false);
                if(!MountApprovedBucket(l)) {l.volvoLinkage=l.volvoLegacyLinkage;l.volvoLegacyLinkage=null;}
                else {nodes["bucket"].name="legacy_volvo_bucket";nodes["bucket"].gameObject.SetActive(false);}
            }
            Destroy(src.gameObject);
            return arm.parent==l.arm;
        }

        bool MountApprovedBucket(Loader l)
        {
            var source=Models.Instance("volvo_gp_approved");if(!source)return false;
            var form=FindDeep(source,"approved_gp_form");var mount=FindDeep(source,"approved_gp_mount");
            var rocker=FindDeep(source,"approved_rocker");var link=FindDeep(source,"approved_tilt_link");
            var sleeve=FindDeep(source,"approved_ram_body");var rod=FindDeep(source,"approved_ram_rod");
            if(!form||!mount||!rocker||!link||!sleeve||!rod){Destroy(source.gameObject);return false;}
            form.SetParent(l.bucket,false);
            form.localScale=Vector3.one*.91f;
            form.localPosition=new Vector3(0,-.606f,.250f);
            var study=Models.Instance("volvo_gp_dimensioned");
            var fitted=study?FindDeep(study,"Volvo GP bucket — dimensioned study"):null;
            if(fitted)
            {
                fitted.SetParent(l.bucket,false);
                fitted.localPosition=new Vector3(0,-.551f,DimensionedBucketOffset);
                var steel=Mats.Std(0x44484a,.57f,.32f);
                foreach(float side in new[]{-.48f,.48f})
                    Kit.Box(.21f,.39f,.41f,steel,side,-.08f,-.045f,mount);
                var upper=FindDeep(mount,"approved_upper_pin");
                upper.localPosition=new Vector3(0,.638f,-.432f);
                foreach(float side in new[]{-.082f,.082f})
                {
                    var plate=Kit.Box(.046f,.10f,.48f,steel,side,.57f,-.223f,mount);
                    plate.localRotation=Quaternion.Euler(-16,0,0);
                }
                fitted.name="approved_gp_form";
                // Fit the existing pinned hardware, not the study's illustrative rear lugs.
                for(int i=fitted.childCount-1;i>=0;i--)
                {
                    var part=fitted.GetChild(i);
                    if(part.name.StartsWith("07 ")){part.SetParent(study,false);}
                }
                form.SetParent(source,false);
                form=fitted;l.dimensionedBucket=true;
            }
            if(study)Destroy(study.gameObject);
            if(SNOW)l.volvoSnow.contact=new VolvoBucketContact(form,l.bucket);
            mount.SetParent(l.bucket,false);
            foreach(var t in new[]{rocker,link,sleeve,rod})t.SetParent(l.arm,false);
            l.volvoLinkage=new VolvoLinkage(rocker,link,sleeve,rod,true,l.dimensionedBucket);
            Destroy(source.gameObject);
            return true;
        }

        internal sealed class VolvoLinkage
        {
            internal readonly float RockerLength,LinkLength;
            readonly Vector3 RockerPin,CylinderPin;
            readonly bool approved,dimensioned;
            internal readonly Transform rocker,link,sleeve,rod;
            internal Transform bucketPin;
            Transform lastBucket;
            internal bool closure;
            internal VolvoLinkage(Transform rocker,Transform link,Transform sleeve,Transform rod,bool approved,bool dimensioned=false)
            {
                this.rocker=rocker;this.link=link;this.sleeve=sleeve;this.rod=rod;this.approved=approved;this.dimensioned=dimensioned;
                RockerLength=dimensioned?.941f:approved?.836f:.936f;LinkLength=dimensioned?.900f:approved?.940f:1.644f;
                RockerPin=dimensioned?new Vector3(0,.077f,1.899f):approved?new Vector3(0,-.208f,1.740f):new Vector3(0,-.100f,1.021f);
                CylinderPin=approved?new Vector3(0,-.012f,1.011f):new Vector3(0,.265f,.295f);
            }
            internal void Pose(Loader l)
            {
                if(lastBucket!=l.bucket){lastBucket=l.bucket;bucketPin=FindDeep(l.bucket,approved?"approved_upper_pin":"gp_upper_pin");}
                bool connected=l.tool=="bucket"&&bucketPin&&bucketPin.gameObject.activeInHierarchy&&l.bucket.parent==l.arm&&l.bucket.gameObject.activeSelf;
                SetVisible(connected);
                if(!connected){closure=false;return;}
                var end=l.arm.InverseTransformPoint(bucketPin.position);
                var delta=end-RockerPin;float distance=delta.magnitude;
                if(distance<.001f){closure=false;return;}
                // Two fixed pin-to-pin lengths: intersect the circles in the lift-arm plane.
                // The upper branch leaves both members behind the bucket's rolled back.
                var axis=delta/distance;
                float along=(RockerLength*RockerLength-LinkLength*LinkLength+distance*distance)/(2*distance);
                float rise=RockerLength*RockerLength-along*along;
                closure=rise>=0;
                if(!closure){SetVisible(false);return;}
                var head=RockerPin+axis*along+new Vector3(0,axis.z,-axis.y)*Mathf.Sqrt(rise);
                Aim(rocker,RockerPin,head,dimensioned?RockerLength/.836f:1);
                Aim(link,head,end,dimensioned?LinkLength/.940f:1);
                var drive=Vector3.Lerp(RockerPin,head,approved?.48f:.80f);
                var slide=drive-CylinderPin;
                var gland=CylinderPin+slide.normalized*Mathf.Min(approved?.65f:.69f,slide.magnitude*.86f);
                Aim(sleeve,CylinderPin,gland,Vector3.Distance(CylinderPin,gland));
                Aim(rod,gland-slide.normalized*.028f,drive,Vector3.Distance(gland,drive)+.028f);
            }
            void SetVisible(bool on)
            {if(rocker.gameObject.activeSelf==on)return;rocker.gameObject.SetActive(on);link.gameObject.SetActive(on);sleeve.gameObject.SetActive(on);rod.gameObject.SetActive(on);}
            static void Aim(Transform t,Vector3 a,Vector3 b,float length)
            {
                var delta=b-a;
                t.localPosition=a;
                if(delta.sqrMagnitude>1e-8f)t.localRotation=Quaternion.LookRotation(delta,new Vector3(0,delta.z,-delta.y));
                t.localScale=new Vector3(1,1,length);
            }
        }

        internal bool CheckVolvoBucket(System.Action<string> capture)
        {
            if(!HasVolvoLoader||loader.volvoLinkage==null)return false;
            var l=loader;var rig=l.volvoLinkage;
            if(SNOW)SetSnowTool("bucket");
            l.x=SNOW?114:15;l.z=SNOW?139.25f:-17;l.y=supportAt(l.x,l.z);
            l.tF=l.tR=l.yaw=l.pitch=l.phi=l.rollF=l.rollR=0;l.load=0;
            var form=FindDeep(l.bucket,"approved_gp_form");
            if(!form||!l.dimensionedBucket)return false;
            var solids=new List<(Transform part,Vector3[] vertices,int[] triangles)>();
            foreach(var part in form.GetComponentsInChildren<MeshFilter>())
                if(part.sharedMesh)solids.Add((part.transform,part.sharedMesh.vertices,part.sharedMesh.triangles));
            if(solids.Count==0)return false;
            bool ThroughBowl(Vector3 start,Vector3 end)
            {
                foreach(var (part,vertices,triangles) in solids)
                {
                var a=part.InverseTransformPoint(start);var b=part.InverseTransformPoint(end);
                var ray=b-a;
                for(int t=0;t<triangles.Length;t+=3)
                {
                    var v=vertices[triangles[t]];var e=vertices[triangles[t+1]]-v;var f=vertices[triangles[t+2]]-v;
                    var p=Vector3.Cross(ray,f);float d=Vector3.Dot(e,p);
                    if(Mathf.Abs(d)<1e-8f)continue;
                    var w=a-v;float u=Vector3.Dot(w,p)/d;if(u<0||u>1)continue;
                    var v2=Vector3.Cross(w,e);float s=Vector3.Dot(ray,v2)/d;
                    if(s<0||u+s>1)continue;
                    float at=Vector3.Dot(f,v2)/d;if(at>=0&&at<=1)return true;
                }
                }
                return false;
            }
            float worst=0;int count=0,intersections=0;bool ok=true;
            for(int i=0;i<=30;i++)for(int j=0;j<=42;j++)
            {
                l.a=Mathf.Lerp(-.72f,.95f,i/30f);l.b=Mathf.Lerp(-1.15f,.95f,j/42f);PoseLoader();
                if(!rig.closure){ok=false;continue;}
                var tip=rig.link.TransformPoint(Vector3.forward*.940f);
                var joint=rig.rocker.TransformPoint(Vector3.forward*.836f);
                worst=Mathf.Max(worst,Vector3.Distance(tip,rig.bucketPin.position),Vector3.Distance(joint,rig.link.position));count++;
                if(ThroughBowl(rig.rocker.position,joint)||ThroughBowl(rig.link.position,tip))intersections++;
            }
            ApplyTime(0);
            if(machineLights.TryGetValue("loader",out var lighting)){lighting.work=false;lighting.beacon=false;lighting.refresh=true;UpdateMachineLights();}
            foreach(var pose in new[]{("low_level",-.55f,.01f),("low_curl",-.40f,.75f),("raised_curl",.59f,.95f),("raised_dump",.67f,-1.10f)})
            {
                l.a=pose.Item2;l.b=pose.Item3;PoseLoader();
                Vector3 focus=Vector3.Lerp(l.bucket.position,l.arm.position,.13f)+Vector3.up*.14f;
                foreach(var view in new[]{("side",new Vector3(-4.9f,.48f,.20f)),("oblique",new Vector3(-3.9f,1.4f,2.85f)),("bracket",new Vector3(-3.6f,.8f,-2.05f))})
                {
                    var eye=focus+view.Item2;cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
                    capture?.Invoke(pose.Item1+"_"+view.Item1);
                }
                camMode="cab";lookYaw=lookPitch=lookKey=0;UpdateCamera(0);
                capture?.Invoke(pose.Item1+"_seated");
            }
            if(SNOW)
            {
                foreach(var tool in new[]{"plow","wide_plow","blower"})
                {SetSnowTool(tool);ok&=!rig.link.gameObject.activeSelf;}
                SetSnowTool("bucket");ok &= rig.closure;
            }
            else
            {
                couple("forks");ok &= !rig.link.gameObject.activeSelf;
                couple("big");ok &= !rig.closure&&l.volvoLegacyLinkage.closure;
                couple("bucket");ok &= rig.closure;
            }
            Debug.Log($"TEST Volvo GP bucket: {count}/1333 linkage poses, worst pin error {worst*1000:F3} mm, shell intersections on rigid link centerlines {intersections}, tool visibility {ok}");
            return ok&&count==1333&&worst<.0002f&&intersections==0;
        }

        internal bool CheckVolvoLoader(System.Action<string> capture)
        {
            var l=loader;
            var bucket=FindDeep(l.bucket,"approved_gp_form");
            bool fitted=HasVolvoLoader&&FindDeep(l.g,"engine_cover")&&bucket&&bucket.gameObject.activeInHierarchy;
            if(SNOW){SetSnowTool("bucket");bucket=FindDeep(l.bucket,"approved_gp_form");fitted=HasVolvoLoader&&FindDeep(l.g,"engine_cover")&&bucket&&bucket.gameObject.activeInHierarchy;}
            bool interior=l.cabInterior&&l.steeringWheel&&l.joystick&&loaderGauges.Count>=2;
            bool mirrors=rearViews.TryGetValue("loader",out var views)&&views.Length==2;
            bool originalHelper=coworker==null||!FindDeep(coworker.g,"engine_cover");
            ApplyTime(0);l.a=-.47f;l.b=.16f;PoseLoader();
            Vector3 focus=l.g.TransformPoint(new Vector3(0,1.36f,.7f));
            Vector3 eye=l.g.TransformPoint(new Vector3(-6.6f,3.75f,7.5f));
            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));capture?.Invoke("volvo_exterior");
            eye=l.g.TransformPoint(new Vector3(0,2.75f,-.45f));
            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(l.g.TransformPoint(new Vector3(0,1.65f,5))-eye));capture?.Invoke("volvo_cab");
            if(SNOW)
            {
                SetSnowTool("wide_plow");fitted&=l.plow.gameObject.activeSelf&&!l.bucket.gameObject.activeSelf;
                SetSnowTool("blower");fitted&=loaderBlower.gameObject.activeInHierarchy;
                SetSnowTool("bucket");
            }
            Debug.Log($"TEST Volvo {SCN}: fitted {fitted}; interactive cab {interior}, mirrors {mirrors}, original helper {originalHelper}");
            return fitted&&interior&&mirrors&&originalHelper;
        }
    }
}
