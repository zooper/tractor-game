using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        internal const string FalkenLoaderId="volvo_l70h_falken";
        const string FalkenParkingKey="loader_falken_slot";
        Loader falkenSlot;
        internal sealed class FalkenArt
        {
            public Transform arm, bucket, wheel, rocker, tiltRam, tiltLink, lift;
            public readonly Transform[] tyres=new Transform[4];
            // Source coordinates at the authored lowered rest pose (Unity axes).
            static readonly Vector3 Heel=new(0,2.13f,1),Hitch=new(0,.65f,2.6f);
            static readonly Vector3 RockerBase=new(0,1.12f,2.23f),RockerTop=new(0,2.52f,2.05f);
            static readonly Vector3 RamBase=new(0,1.77f,1.17f),LinkTop=new(0,2.30f,2.04f),LinkBottom=new(0,.83f,2.57f);
            static void Span(Transform t,Vector3 oldA,Vector3 oldB,Vector3 a,Vector3 b)
            {
                if(!t)return;
                var axis=oldB-oldA;var next=b-a;
                var rotation=Quaternion.FromToRotation(axis,next);
                // Keep authored mesh dimensions; these are display members, not collision joints.
                t.SetLocalPositionAndRotation((a+b)*.5f-rotation*((oldA+oldB)*.5f),rotation);
            }
            public void Pose(Loader l)
            {
                var liftDelta=Quaternion.Euler(-(l.a+.63f)*Mathf.Rad2Deg,0,0);
                arm.localRotation=liftDelta;
                Vector3 ArmPoint(Vector3 p)=>Heel+liftDelta*(p-Heel);
                if(l.bucket==bucket)
                {
                    if(bucket.parent!=l.fg)bucket.SetParent(l.fg,false);
                    bucket.SetLocalPositionAndRotation(ArmPoint(Hitch),Quaternion.Euler(-l.b*Mathf.Rad2Deg,0,0));
                    var tilt=Quaternion.Euler(-l.b*Mathf.Rad2Deg,0,0);
                    Vector3 BucketPoint(Vector3 p)=>ArmPoint(Hitch)+tilt*(p-Hitch);
                    var rockerDelta=liftDelta*Quaternion.Euler(l.b*24,0,0);
                    var basePoint=ArmPoint(RockerBase);
                    if(rocker)rocker.SetLocalPositionAndRotation(basePoint-rockerDelta*RockerBase,rockerDelta);
                    Span(tiltRam,RamBase,RockerTop,ArmPoint(RamBase),basePoint+rockerDelta*(RockerTop-RockerBase));
                    Span(tiltLink,LinkTop,LinkBottom,basePoint+rockerDelta*(LinkTop-RockerBase),BucketPoint(LinkBottom));
                    bool attached=l.tool=="bucket";
                    if(tiltLink)tiltLink.gameObject.SetActive(attached);
                }
                Span(lift,new Vector3(0,.76f,1.23f),new Vector3(0,1.6f,1.93f),new Vector3(0,.76f,1.23f),ArmPoint(new Vector3(0,1.6f,1.93f)));
                for(int i=0;i<tyres.Length;i++)tyres[i].localRotation=U.Rx(l.spin*.7f/.84f);
                if(wheel)wheel.localRotation=Quaternion.AngleAxis(l.phi*95,new Vector3(0,-.57f,.82f));
            }
        }
        bool FitFalkenLoader(Loader l)
        {
            var source=Models.Instance(FalkenLoaderId);
            if(!source)return false;
            string[] required={"recon_rear","recon_front","recon_arm","approved_gp_form","recon_front_right","recon_front_left","recon_rear_right","recon_rear_left"};
            foreach(string name in required)if(!FindDeep(source,name)){Destroy(source.gameObject);return false;}
            // Reuse working HVAC/ignition/gauges and hit targets from the Volvo cab, not its shell.
            foreach(var r in l.g.GetComponentsInChildren<Renderer>(true))
            {
                bool keep=r.transform.IsChildOf(l.cabInterior)||CabControlRenderer(r);
                if(!keep)r.gameObject.SetActive(false);
            }
            foreach(var r in l.fg.GetComponentsInChildren<Renderer>(true))
                if(!r.transform.IsChildOf(l.plow))r.gameObject.SetActive(false);
            foreach(var t in new[]{l.volvoLinkage,l.volvoLegacyLinkage})if(t!=null)
                foreach(var obj in new[]{t.rocker,t.link,t.sleeve,t.rod})obj.gameObject.SetActive(false);
            // Drop only the old visual linkage for this added machine.
            l.volvoLinkage=null;l.volvoLegacyLinkage=null;l.dimensionedBucket=false;
            var oldBucket=l.bucket;var oldForm=oldBucket.Find("approved_gp_form");
            if(oldForm)oldForm.name="inactive_old_form";
            Transform Take(string name,Transform into)
            {
                var t=FindDeep(source,name);if(t)t.SetParent(into,false);return t;
            }
            Take("recon_rear",l.g);Take("recon_front",l.fg);
            var arm=Take("recon_arm",l.fg);
            var form=Take("approved_gp_form",l.fg);
            var bucket=U.Node("Falken working bucket pivot",l.fg,0,.65f,2.6f);
            form.SetParent(bucket,false);form.localPosition=Vector3.zero;
            l.fill.SetParent(bucket,false);l.bucket=bucket;
            if(SNOW)l.volvoSnow.contact=new VolvoBucketContact(form,bucket,false,true);
            var art=new FalkenArt{arm=arm,bucket=bucket,wheel=Take("recon_wheel",l.g),rocker=Take("recon_rocker",l.fg),
                tiltLink=Take("recon_tilt_link",l.fg),tiltRam=Take("recon_tilt_ram",l.fg),lift=Take("recon_lift",l.fg)};
            for(int i=0;i<4;i++)art.tyres[i]=Take(required[4+i],i<2?l.fg:l.g);
            var beacon=Take("recon_beacon",l.g);if(beacon)
            {
                var mesh=beacon.GetComponentInChildren<MeshRenderer>();
                if(mesh)mesh.name="mount_beacon_Amber marker";
            }
            var wiper=Take("recon_wiper",l.g);
            if(wiper){var former=FindDeep(l.g,"winter_wiper");if(former)former.name="inactive_volvo_wiper";wiper.name="winter_wiper";}
            l.falken=art;Destroy(source.gameObject);PoseLoader(l);return true;
        }
        static bool CabControlRenderer(Renderer r)
        {
            for(var t=r.transform;t;t=t.parent)
                if(t.name is "joystick" or "mirror_left" or "mirror_right")return true;
            foreach(var m in r.sharedMaterials)
                if(m&&(m.name.StartsWith("dial_")||m.name=="needle"||m.name=="screen"))return true;
            return false;
        }
        string LoaderModel(Loader l)=>l.falken!=null?FalkenLoaderId:l.volvo?VolvoLoaderId:"loader";
        void SelectLoaderModel(string model)
        {
            if(LoaderModel(loader)==model)return;
            if(parkedLoader!=null&&LoaderModel(parkedLoader)==model)ExchangeLoaders();
            else if(falkenSlot!=null&&LoaderModel(falkenSlot)==model)ExchangeLoaders(FalkenParkingKey);
        }
        void BuildFalkenParking(SaveCore save)
        {
            if(!VILLAGE&&!RURAL)return;
            var primary=loader;
            var p=VILLAGE?new Vector2(135.5f,145f):new Vector2(48,-22);
            float yaw=VILLAGE?-Mathf.PI/2:Mathf.PI;
            bool Clear(Vector2 q)
            {
                if(Vector2.Distance(q,loaderHome)<6||Vector2.Distance(q,new Vector2(parkedLoader.x,parkedLoader.z))<6)return false;
                var f=new Vector2(Mathf.Sin(yaw),Mathf.Cos(yaw));var side=new Vector2(f.y,-f.x);
                for(float s=-3;s<8;s+=.8f)foreach(float w in new[]{-1.5f,0f,1.5f})
                {
                    var at=q+f*s+side*w;
                    if(obstacleHit(at.x,at.y,.55f,"parking")||SNOW&&ShedSnowBlocked(at.x,at.y)||Mathf.Abs(supportAt(at.x,at.y)-supportAt(q.x,q.y))>.72f)return false;
                }
                return true;
            }
            if(!Clear(p))
            {
                bool found=false;var centre=p;
                for(int r=2;r<=18&&!found;r+=2)for(int i=0;i<16;i++)
                {
                    float a=i*Mathf.PI/8;var q=centre+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*r;
                    if(!Clear(q))continue;p=q;found=true;break;
                }
                if(!found){Debug.LogWarning("Falken loader: no clear garage apron position");return;}
            }
            var model=save?.falkenParkingModel??FalkenLoaderId;
            loaderGauges.Clear();loaderDisplay=null;
            falkenSlot=CreateLoader(p.x,p.y,yaw,SNOW?-.51f:-.55f,true,model!="loader");
            if(model==FalkenLoaderId&&!FitFalkenLoader(falkenSlot))Debug.LogWarning("Falken loader art unavailable");
            if(SNOW){BuildLoaderBlower();SetSnowTool("bucket");MountLoaderLever();}
            loader=primary;loaderGauges.Clear();loaderDisplay=null;BindLoaderGauges();
            if(SNOW)PosePlowSelection();
            gearOf[FalkenParkingKey]=2;
            Debug.Log($"Falken garage parking {p.x:F2},{p.y:F2}, yaw {yaw:F3}");
        }
        internal bool FrameFalkenParking()
        {
            var l=falkenSlot;
            if(l?.falken==null)return false;
            ApplyTime(0);camMode="chase";
            var centre=l.g.position+Vector3.up*1.28f;
            var eye=centre+l.g.TransformDirection(new Vector3(-7.5f,2.45f,7.4f));
            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(centre-eye));
            return !IgnitionOn(FalkenParkingKey)&&l.v==0;
        }
        internal bool CheckFalkenContinue()
        {
            var s=Save.Read(SCN)?.core;
            if(s==null||falkenSlot==null||parkedLoader==null)return false;
            bool Slot(Loader l,ParkedLoaderSave p,string model,string key)=>
                p!=null&&LoaderModel(l)==model&&Vector2.Distance(new Vector2(l.x,l.z),new Vector2(p.x,p.z))<.02f&&
                IgnitionOn(key)==p.running&&Mathf.Abs(l.a-p.arm)<.001f;
            bool ok=LoaderModel(loader)==(string.IsNullOrEmpty(s.loaderModel)?"loader":s.loaderModel)&&
                Slot(parkedLoader,s.parkedLoader,s.parkedLoaderModel,ParkedLoaderKey)&&
                Slot(falkenSlot,s.falkenParking,s.falkenParkingModel,FalkenParkingKey)&&FalkenTestParked;
            Debug.Log($"TEST Falken Continue: {LoaderModel(loader)}, {LoaderModel(parkedLoader)}, {LoaderModel(falkenSlot)}; {ok}");
            return ok;
        }
        internal bool DrivingFalken=>loader.falken!=null;
        internal Vector3 FalkenTestState=>new(loader.x,loader.a,loader.z);
        internal float FalkenTestCurl=>loader.b;
        internal bool FalkenTestParked=>(falkenSlot?.falken!=null&&falkenSlot.v==0&&!IgnitionOn(FalkenParkingKey))||
            (parkedLoader?.falken!=null&&parkedLoader.v==0&&!IgnitionOn(ParkedLoaderKey));
    }
}
