using System.Collections.Generic;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        // Clone only the requested module; the authoring file shares materials and a common origin.
        Transform CabHardware(string name,Transform parent)
        {
            var set=Models.Instance("cab_hardware");
            if(!set) throw new System.InvalidOperationException("Missing native cab_hardware model");
            var part=FindDeep(set,name);
            part.SetParent(parent,false);
            Destroy(set.gameObject);
            return part;
        }

        readonly Dictionary<string,Transform> seatedDrivers=new();
        sealed class Aerial
        {
            public Transform root, whip;
            public Vector3 lastPosition, lastVelocity, bend, rate;
            public bool initialized;
        }
        readonly List<Aerial> aerials=new();
        void InstallCabDetails(string key,Transform body,Vector3 seat,Vector3 roof,float scale=1)
        {
            var driver=Models.Instance(key=="loader" || key==ParkedLoaderKey || key=="coworker" ? "loader_driver" : key=="blower" ? "blower_driver" : "seated_driver");
            driver.SetParent(body,false); driver.localPosition=seat; driver.localScale=Vector3.one*scale;
            seatedDrivers.Add(key,driver);
            driver.gameObject.SetActive(false);
            var basePart=CabHardware("antenna",body); basePart.localPosition=roof;
            aerials.Add(new Aerial{root=basePart,whip=FindDeep(basePart,"whip")});
        }
        void BuildBlenderDetails()
        {
            InstallCabDetails("loader",loader.g,new Vector3(0,2.168f,-.642f),new Vector3(.55f,3.228f,-.96f));
            if(parkedLoader!=null)InstallCabDetails(ParkedLoaderKey,parkedLoader.g,new Vector3(0,2.168f,-.642f),new Vector3(.55f,3.228f,-.96f));
            if(!SNOW) InstallCabDetails("exc",exc.house,new Vector3(.68f,1.30f,.23f),new Vector3(.98f,3.04f,.07f),.96f);
            if(SNOW)
            {
                InstallCabDetails("salt",saltTruck.g,new Vector3(.50f,1.89f,2.37f),new Vector3(.92f,2.96f,2.14f));
                InstallCabDetails("blower",blower.g,new Vector3(0,1.176f,-.03f),new Vector3(-.46f,2.365f,-.45f),.91f);
            }
            if(RURAL) InstallCabDetails("lorry",lorry.g,new Vector3(.50f,1.89f,2.37f),new Vector3(.91f,3.08f,1.85f));
            if(FOREST)
            {
                InstallCabDetails("harv",harv.g,new Vector3(harv.eye[0],harv.eye[1]-.67f,harv.eye[2]-.09f),new Vector3(.62f,3.69f,.66f));
                InstallCabDetails("fwd",fwd.g,new Vector3(fwd.eye[0],fwd.eye[1]-.67f,fwd.eye[2]-.09f),new Vector3(.64f,3.29f,1.55f));
            }
            if(CoworkerBody) InstallCabDetails("coworker",CoworkerBody,new Vector3(0,2.168f,-.642f),new Vector3(.55f,3.228f,-.96f));
            BuildRearViews();
            if(VILLAGE)
            {
                // East of the rink, opening north onto the Skolvägen turning head.
                RinkShed=Models.Instance("rink_shed"); RinkShed.SetParent(world,false);
                const float sx=102, sz=81;
                float apron=sampleAt(gnd,sx,sz);
                RinkShed.position=new Vector3(sx,apron+.025f,sz);
                RinkShed.rotation=Quaternion.Euler(0,180,0);
                RinkResurfacer=Models.Instance("ice_resurfacer"); RinkResurfacer.SetParent(RinkShed,false);
                RinkResurfacer.localPosition=new Vector3(0,.035f,-.32f);
            }
        }
        internal Transform RinkShed {get;private set;}
        internal Transform RinkResurfacer {get;private set;}
        internal bool RinkAssetCheck()
        {
            if (!RinkResurfacer || !RinkShed || !FindDeep(RinkResurfacer,"conditioner")) return false;
            var bounds=new Bounds(); bool first=true;
            foreach(var mesh in RinkResurfacer.GetComponentsInChildren<MeshFilter>())
            {
                var b=mesh.sharedMesh.bounds;
                for(int i=0;i<8;i++)
                {
                    var e=b.extents;
                    var p=RinkResurfacer.InverseTransformPoint(mesh.transform.TransformPoint(b.center+new Vector3((i&1)==0?-e.x:e.x,(i&2)==0?-e.y:e.y,(i&4)==0?-e.z:e.z)));
                    if(first) { bounds=new Bounds(p,Vector3.zero); first=false; } else bounds.Encapsulate(p);
                }
            }
            // Sweep the actual prop footprint along the centered apron and through a full turn at the mapped road end.
            bool clear=true; float grade=0, previous=0;
            for(int step=0;step<=52;step++)
            {
                var p=RinkShed.TransformPoint(new Vector3(0,0,-.32f+step*.25f));
                float ground=sampleAt(gnd,p.x,p.z);
                if(step>0) grade=Mathf.Max(grade,Mathf.Abs(previous-ground)/.25f);
                previous=ground;
                for(int i=-1;i<=1;i++) for(int j=-1;j<=1;j++)
                {
                    var q=p+RinkShed.right*i*bounds.extents.x+RinkShed.forward*j*bounds.extents.z;
                    clear &= !cityHit(q.x,q.z,.12f);
                }
            }
            var turn=RinkShed.TransformPoint(new Vector3(0,0,12.68f));
            for(int a=0;a<36;a++) for(int r=0;r<=4;r++)
            {
                float rad=a*Mathf.PI/18;
                clear &= !cityHit(turn.x+Mathf.Sin(rad)*r*.5f,turn.z+Mathf.Cos(rad)*r*.5f,.12f);
            }
            Debug.Log($"TEST rink assets: machine {bounds.size:F2} m, doorway 2.20 x 2.47 m; 13 m reversible path, 4 m turn envelope, clear {clear}, peak grade {grade:P0}");
            return !first && clear && bounds.size.x<2.20f && bounds.max.y+.035f<2.47f && bounds.size.z<4.2f;
        }

        internal void PreviewCoworkerDriver()
        {
            var body=CoworkerBody;
            cam.transform.position=body.TransformPoint(new Vector3(3.3f,3.1f,2.5f));
            cam.transform.LookAt(body.TransformPoint(new Vector3(0,2.1f,-.4f)));
        }

        internal void PreviewRinkAssets(bool shed)
        {
            if(shed)
            {
                var p=RinkShed.position;
                cam.transform.position=p+RinkShed.forward*7+Vector3.up*2+RinkShed.right*2;
                cam.transform.LookAt(p+Vector3.up*1.25f);
                return;
            }
            var tablet=Models.Instance("handheld_tablet");
            tablet.SetParent(cam.transform,false);
            tablet.localPosition=new Vector3(0,-.035f,.43f);
            tablet.localRotation=Quaternion.Euler(8,171,-4);
            var screen=FindDeep(tablet,"screen");
            var preview=TextTex.Sign(new[] { new TextTex.Line("KVARNBY",90,.68f), new TextTex.Line("ISBANA",68,.35f) },.207f,.118f,bg:0x243e47,ink:0xdceee3,border:false);
            Kit.Mesh(new MB().Plane(.195f,.110f).Mesh("Asset test screen"),Mats.Std(0xffffff,tex:preview,twoSided:true),screen,0,0,.003f,false);
        }
        internal Transform SeatedDriver(string machine) => seatedDrivers.TryGetValue(machine,out var driver)?driver:null;
        internal Transform PlayerAntenna => seatedDrivers.TryGetValue(active,out var d)?d.parent.Find("antenna"):null;
        void UpdateBlenderDetails(float dt)
        {
            foreach(var (key,driver) in seatedDrivers)
            {
                bool shown=key=="coworker" ? coworker.v>.01f : key==active && camMode!="cab" && !RinkService;
                if(driver.gameObject.activeSelf!=shown) driver.gameObject.SetActive(shown);
            }
            if(dt<=.001f) return;
            foreach(var a in aerials)
            {
                var position=a.root.position;
                if(!a.initialized) { a.initialized=true; a.lastPosition=position; continue; }
                var velocity=(position-a.lastPosition)/dt;
                var acceleration=a.root.InverseTransformDirection((velocity-a.lastVelocity)/dt);
                a.lastPosition=position; a.lastVelocity=velocity;
                var target=Vector3.ClampMagnitude(new Vector3(-acceleration.z,0,acceleration.x)*.52f,11);
                a.rate+=(target-a.bend)*85*dt;
                a.rate*=Mathf.Exp(-8*dt);
                a.bend=Vector3.ClampMagnitude(a.bend+a.rate*dt,13);
                a.whip.localRotation=Quaternion.Euler(a.bend);
            }
        }
    }
}
