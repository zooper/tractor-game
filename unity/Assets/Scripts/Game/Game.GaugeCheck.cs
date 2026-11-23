using System.Collections.Generic;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        internal void StageGaugeCheck(string key)
        {
            active=key;camMode="cab";lookPitch=lookYaw=0;gearOf[key]=2;
            if(key=="loader")
            {
                loader.x=109;loader.z=139.25f;loader.tF=loader.tR=loader.yaw=-Mathf.PI/2;
                loader.y=supportAt(loader.x,loader.z);loader.v=loader.pitch=loader.phi=0;
                PoseLoader();
            }
            if(key=="salt")
            {
                saltTruck.x=109;saltTruck.z=145.6f;saltTruck.yaw=-Mathf.PI/2;saltTruck.v=0;
                saltTruck.y=supportAt(saltTruck.x,saltTruck.z);
            }
            if(key=="exc") {pit.choose=false;exc.v=0;}
            StageGaugeLight(false);
        }
        internal void StageGaugeLight(bool day)
        {
            if(day)ApplyTime(0);
            else
            {
                if(SNOW)shift.clock=300;else pit.clock=300;
                RestoreClockView(timeIdx);
            }
        }
        internal (int faces,int masked,float rpm,float speed,bool visible) CheckCabGauges()
        {
            var root=active=="loader"?loader.g:active=="salt"?saltTruck.g:exc.house;
            var faces=new HashSet<Material>();
            foreach(var r in root.GetComponentsInChildren<Renderer>(true)) foreach(var m in r.sharedMaterials)
                if(m && m.name.StartsWith("dial_")) faces.Add(m);
            int masked=0;foreach(var m in faces)if(m.GetTexture("_EmissionMap") is Texture t && t.width>=128)masked++;
            float rpm=0,speed=0;int count=0;bool visible=true;
            void Needle(Transform t,Quaternion rest,bool engine)
            {
                float value=Quaternion.Angle(rest,t.localRotation);
                if(engine)rpm=value;else speed=value;
                var p=cam.WorldToViewportPoint(t.position);
                visible&=p.z>0&&p.x>.02f&&p.x<.98f&&p.y>.02f&&p.y<.98f;count++;
            }
            if(active=="loader") foreach(var g in loaderGauges)Needle(g.node,g.rest,g.kind=="rpm");
            else if(otherDisplays.TryGetValue(active,out var d))foreach(var g in d.needles) Needle(g.node,g.rest,g.rpm);
            return(faces.Count,masked,rpm,speed,visible&&count==(active=="exc"?1:2));
        }
    }
}
