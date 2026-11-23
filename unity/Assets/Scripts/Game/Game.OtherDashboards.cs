using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        sealed class CabDisplay
        {
            public Transform face;
            public Material material;
            public RenderTexture texture;
            public float next;
            public string speed, rpm;
            public readonly List<(Transform node, Quaternion rest, Vector3 axis, bool rpm)> needles = new();
        }
        readonly Dictionary<string,CabDisplay> otherDisplays=new();

        void BuildOtherDashboards()
        {
            if(!SNOW) AddCabDisplay("exc",exc.house,exc.cabInterior,new Vector3(.68f,1.95f,.3f),new Vector3(.34f,1.82f,.777f),.155f);
            if(SNOW)
            {
                AddCabDisplay("salt",saltTruck.g,saltTruck.g,new Vector3(.5f,2.55f,2.45f),new Vector3(-.17f,2.382f,3.10f),.165f);
                AddCabDisplay("blower",blower.g,null,new Vector3(0,1.85f,.05f),new Vector3(-.21f,1.39f,.51f),.15f);
            }
            if(RURAL) AddCabDisplay("lorry",lorry.g,null,new Vector3(.5f,2.55f,2.45f),new Vector3(.58f,2.244f,3.012f),.20f);
            if(FOREST)
            {
                AddCabDisplay("harv",harv.g,null,new Vector3(.05f,2.85f,.8f),new Vector3(-.29f,2.44f,1.50f),.20f);
                AddCabDisplay("fwd",fwd.g,null,new Vector3(.05f,2.55f,1.75f),new Vector3(-.24f,2.19f,2.27f),.175f);
            }
        }
        void AddCabDisplay(string key,Transform root,Transform needleRoot,Vector3 eye,Vector3 pos,float width)
        {
            var d=new CabDisplay();
            otherDisplays.Add(key,d);
            var mount=Node("Instrument display",root,pos.x,pos.y,pos.z);
            mount.localRotation=Quaternion.LookRotation(eye-pos);
            var bezel=CabHardware("display_bezel",mount);
            bezel.localScale=new Vector3(width+.014f,width+.022f,.5f);
            if(key=="salt")
            {
                var foot=CabHardware("salt_lcd_mount",root);
                var back=mount.localRotation*new Vector3(0,-.025f,-.022f);
                foot.localPosition=new Vector3(pos.x+back.x,2.286f,pos.z+back.z);
                foot.localRotation=Quaternion.Euler(0,mount.localEulerAngles.y,0);
            }
            d.material=Mats.Std(0xffffff,.9f,twoSided:true);
            d.face=Kit.Mesh(new MB().Plane(width,width*.56f).Mesh("Dashboard LCD"),d.material,mount,0,0,.007f,false);
            if(!needleRoot) return;
            foreach (string name in new[]{"rpm","speed"})
            {
                var n=FindDeep(needleRoot,"needle_"+name);
                if (!n) continue;
                // Match the common normal of the pod; it was modelled square to the eye at its centre.
                var centre=key=="salt"?new Vector3(.5f,2.24f,3.14f):new Vector3(.31f,2.5f-.95f,.8f);
                var axis=n.InverseTransformDirection(root.TransformDirection((eye-centre).normalized));
                d.needles.Add((n,n.localRotation,axis,name=="rpm"));
            }
        }
        void UpdateOtherDashboard()
        {
            if(!otherDisplays.TryGetValue(active,out var d)) return;
            float speed=Mathf.Abs(Me().v)*3.6f;
            var output=Sfx.Output;
            float rpm=output?output.LastMix.rpm:0;
            foreach(var n in d.needles)
                n.node.localRotation=n.rest*Quaternion.AngleAxis(-270*Mathf.Clamp01(n.rpm?rpm/2500:speed/40),n.axis);
            if(time<d.next) return;
            d.next=time+.12f;
            d.speed=$"{speed:0} km/h · V{gearOf[active]}";
            d.rpm=$"{rpm:0} varv/min";
            d.texture=TextTex.Draw(d.texture,256,144,new[]{new TextTex.Line(d.speed,42,.28f),new TextTex.Line(d.rpm,32,.70f)},Hex(0x112337),Hex(0xc8e7ff),false);
            d.material.SetTexture("_BaseMap",d.texture);
            d.material.SetColor("_Emission",new Color(.018f,.028f,.038f));
        }
        void ReleaseOtherDashboards()
        {
            foreach(var d in otherDisplays.Values)
            {
                if(d.texture) { d.texture.Release(); Destroy(d.texture); }
                if(d.material) Destroy(d.material);
            }
        }
        internal bool DashboardLive => otherDisplays.TryGetValue(active,out var d) && d.texture && d.rpm!="0 varv/min";
        internal string DashboardReadout => otherDisplays.TryGetValue(active,out var d) ? $"{d.speed} / {d.rpm}" : null;
        internal Vector3 DashboardScreenPoint => cam.WorldToScreenPoint(otherDisplays[active].face.position);
    }
}
