using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        Transform serviceBlade, saltHeap;
        bool bladeMounted;
        float saltStock=16;
        ref float bucketSalt=>ref loader.rig.salt;
        readonly Vector2 saltBayPoint=new(147,121);
        readonly Vector2 bladeRack=new(140,124);
        void BuildSaltService()
        {
            if(!SNOW) return;
            serviceBlade=Models.Instance("salt_blade"); serviceBlade.SetParent(world,false);
            PlaceServiceBlade();
            if(!VILLAGE) return;
            var bay=Models.Instance("salt_bay"); bay.SetParent(world,false);
            bay.position=ServicePosition(saltBayPoint);
            var mb=new MB(); mb.Sphere(1,16,8,0,Mathf.PI/2);
            saltHeap=Kit.Mesh(mb.Mesh("Salt stock"),Mats.Std(0xdce7e2),bay);
            PoseSaltStock();
        }
        Vector3 ServicePosition(Vector2 p)=>new(p.x,sampleAt(gnd,p.x,p.y),p.y);
        void PoseSaltStock() { if(saltHeap) saltHeap.localScale=new Vector3(1.4f,Mathf.Max(.001f,saltStock/16)*.83f,1.1f); }
        void PlaceServiceBlade()
        {
            if(!serviceBlade) return;
            serviceBlade.SetParent(bladeMounted?saltTruck.g:world,false);
            if(bladeMounted) {serviceBlade.localPosition=new Vector3(0,.30f,4.91f); serviceBlade.localRotation=Quaternion.identity;}
            else {var p=VILLAGE?bladeRack:new Vector2(66,137); serviceBlade.position=ServicePosition(p)+Vector3.up*.27f; serviceBlade.rotation=Quaternion.Euler(0,270,0);}
        }
        void SaltServiceAction()
        {
            if(!SNOW) return;
            if(active=="salt")
            {
                var rack=VILLAGE?bladeRack:new Vector2(66,137);
                if(Vector2.Distance(new Vector2(saltTruck.x,saltTruck.z),rack)>8 || Mathf.Abs(saltTruck.v)>.2f) {Toast("Stanna vid plogstället");return;}
                bladeMounted=!bladeMounted; PlaceServiceBlade(); Toast(bladeMounted?"Plogblad monterat":"Plogblad avställt");return;
            }
            if(!VILLAGE || active!="loader" || loader.tool!="bucket" || Mathf.Abs(loader.v)>.2f) return;
            var tip=loader.bucket.TransformPoint(new Vector3(0,-.55f,1));
            if(bucketSalt<=0 && loader.load<.01f && Vector2.Distance(new Vector2(tip.x,tip.z),saltBayPoint)<3)
            {
                bucketSalt=Mathf.Min(loader.cap,saltStock); saltStock-=bucketSalt; PoseSaltStock();
            }
            else if(bucketSalt>0 && Vector3.Distance(tip,saltTruck.g.TransformPoint(new Vector3(0,2.55f,-1.25f)))<2.35f)
            {
                float moved=RefillSalt(ref bucketSalt);
                Toast($"Lastat {moved:0.00} m³ salt");return;
            }
            else {Toast("Ställ skopan vid saltfickan eller flaket");return;}
            Toast($"I skopan: {bucketSalt:0.00} m³ · Lager: {saltStock:0.00} m³");
        }
        float RefillSalt(ref float supply)
        {
            float transfer=Mathf.Min(Mathf.Max(0,supply),Mathf.Max(0,SALT_CAP-saltTruck.load));
            supply-=transfer; saltTruck.load+=transfer; return transfer;
        }
        void WorkSaltBlade(float dt)
        {
            if(!bladeMounted || !IgnitionOn("salt") || saltTruck.v<.12f) return;
            var p=serviceBlade.position; var f=serviceBlade.forward; var r=serviceBlade.right;
            var (i0,i1,j0,j1)=relaxBox(p.x,p.z,Mathf.CeilToInt(2/CS)+1);
            for(int j=j0;j<=j1;j++) for(int i=i0;i<=i1;i++)
            {
                int k=idx(i,j); if(kind[k]>=7) continue;
                float dx=wx(i)-p.x,dz=wz(j)-p.z, across=dx*r.x+dz*r.z, along=dx*f.x+dz*f.z;
                if(Mathf.Abs(across)>1.57f || along<-.25f || along>CS+saltTruck.v*dt || CrossesRinkBoard(saltTruck.x,saltTruck.z,wx(i),wz(j))) continue;
                float take=Mathf.Max(0,h[k]-hMin[k]); if(take<.007f) continue;
                h[k]-=take; disturb(k);
                pushTo(wx(i),wz(j),p.x-r.x*1.98f+f.x*.15f,p.z-r.z*1.98f+f.z*.15f,take*A,-1);
                moved+=take*A; if(active=="salt") Sfx.push+=take*A;
            }
        }
        void StoreSaltService(SaveCore c)
        {
            if(!SNOW) return;
            c.hasSaltService=true;c.saltStock=saltStock;c.bucketSalt=bucketSalt;c.saltLoad=saltTruck.load;c.saltBlade=bladeMounted;
            c.saltPosition=new Vector3(saltTruck.x,saltTruck.y,saltTruck.z);c.saltYaw=saltTruck.yaw;
        }
        void RestoreSaltService(SaveCore c)
        {
            if(!SNOW || !c.hasSaltService) return;
            saltStock=c.saltStock;bucketSalt=c.bucketSalt;saltTruck.load=c.saltLoad;bladeMounted=c.saltBlade;
            saltTruck.x=c.saltPosition.x;saltTruck.y=c.saltPosition.y;saltTruck.z=c.saltPosition.z;saltTruck.yaw=c.saltYaw;
            saltTruck.g.SetPositionAndRotation(c.saltPosition,Quaternion.Euler(0,c.saltYaw*Mathf.Rad2Deg,0));
            PlaceServiceBlade();PoseSaltStock();
        }
    }
}
