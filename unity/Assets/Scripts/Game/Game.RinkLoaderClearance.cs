using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        // The cap is 0.18 m deep; the posts reach 0.20 m. Use the visible outer envelope.
        const float RinkBoardHalfDepth=.10f;
        bool NearLoaderBoard(float x,float z)=>VILLAGE && x>60 && x<96 && z>66 && z<94;
        float DistanceToRinkBoard(float x,float z)
        {
            float distance=float.PositiveInfinity;
            foreach(var b in rinkBoards)distance=Mathf.Min(distance,distSeg(x,z,b.x,b.y,b.z,b.w));
            return distance;
        }
        bool LoaderBoardBlocks(Loader l,float x,float z,float front,float rear)
        {
            if(CrossesRinkBoard(l.x,l.z,x,z) ||
                LoaderRinkBodyOverlap(x,z,front,rear)>LoaderRinkBodyOverlap(l.x,l.z,l.tF,l.tR)+.0001f)return true;
            bool ToolHit(float px,float pz,float yaw)
            {
                if(l.tool=="bucket")return LoaderRinkBucketHit(px,pz,yaw,l.a,l.b);
                if(IsPlow(l.tool))return LoaderRinkPlowHit(px,pz,yaw,BladeHalfWidth(l));
                if(l.tool!="blower")return false;
                var axis=new Vector3(Mathf.Sin(yaw),0,Mathf.Cos(yaw));
                var side=new Vector3(axis.z,0,-axis.x);
                var center=new Vector3(px,l.y+.23f,pz)+axis*(ARM_PIVOT.z+Mathf.Cos(l.a)*ARM_L+1.40f);
                return BoardVolumeHit(center-side*1.40f,center+side*1.40f);
            }
            if(!ToolHit(x,z,front))return false;
            // An attachment already touching after a tool swap or a bump may back out.
            return !ToolHit(l.x,l.z,l.tF)||DistanceToRinkBoard(x,z)<=DistanceToRinkBoard(l.x,l.z)+.0001f;
        }
        bool LoaderRinkPlowHit(float x,float z,float yaw,float half)
        {
            var l=loader;
            var frame=YXZ(-l.pitch,yaw,l.rollF);
            var hinge=new Vector3(x,l.y,z)+frame*(ARM_PIVOT+Rx(-l.a)*Vector3.forward*ARM_L);
            var rotation=frame*XYZ(l.a,plowAng,0);
            return BoardVolumeHit(hinge+rotation*new Vector3(-half,-.35f,PLOW_Z),
                                  hinge+rotation*new Vector3(half,-.35f,PLOW_Z));
        }
        float LoaderRinkBodyOverlap(float x,float z,float front,float rear)
        {
            float overlap=0;
            // Two articulated footprints, sized from the wheel tread and front/rear bumper.
            void Frame(float yaw,float lo,float hi)
            {
                var f=new Vector2(Mathf.Sin(yaw),Mathf.Cos(yaw));
                var r=new Vector2(f.y,-f.x);
                var c=new Vector2(x,z)+f*((hi+lo)*.5f);
                float length=(hi-lo)*.5f;
                const float width=1.37f;
                foreach(var b in rinkBoards)
                {
                    var offset=c-new Vector2((b.x+b.z)*.5f,(b.y+b.w)*.5f);
                    float w=Mathf.Abs(b.z-b.x)*.5f+RinkBoardHalfDepth;
                    float d=Mathf.Abs(b.w-b.y)*.5f+RinkBoardHalfDepth;
                    float dx=w+length*Mathf.Abs(f.x)+width*Mathf.Abs(r.x)-Mathf.Abs(offset.x);
                    float dz=d+length*Mathf.Abs(f.y)+width*Mathf.Abs(r.y)-Mathf.Abs(offset.y);
                    float df=length+w*Mathf.Abs(f.x)+d*Mathf.Abs(f.y)-Mathf.Abs(Vector2.Dot(f,offset));
                    float dr=width+w*Mathf.Abs(r.x)+d*Mathf.Abs(r.y)-Mathf.Abs(Vector2.Dot(r,offset));
                    overlap=Mathf.Max(overlap,Mathf.Min(Mathf.Min(dx,dz),Mathf.Min(df,dr)));
                }
            }
            Frame(front,-.13f,2.11f);
            Frame(rear,-2.75f,.13f);
            return overlap;
        }
        static bool ClipBoardAxis(float p,float d,float low,float high,ref float enter,ref float leave)
        {
            if(Mathf.Abs(d)<1e-6f) return p>=low && p<=high;
            float a=(low-p)/d,b=(high-p)/d;
            enter=Mathf.Max(enter,Mathf.Min(a,b));leave=Mathf.Min(leave,Mathf.Max(a,b));
            return enter<=leave;
        }
        bool BoardVolumeHit(Vector3 p,Vector3 q)
        {
            foreach(var b in rinkBoards)
            {
                var d=q-p;
                float enter=0,leave=1;
                if(ClipBoardAxis(p.x,d.x,b.x-RinkBoardHalfDepth,b.z+RinkBoardHalfDepth,ref enter,ref leave) &&
                   ClipBoardAxis(p.z,d.z,b.y-RinkBoardHalfDepth,b.w+RinkBoardHalfDepth,ref enter,ref leave) &&
                   Mathf.Min(p.y+d.y*enter,p.y+d.y*leave)<RinkBoardTop+.015f) return true;
            }
            return false;
        }
        bool LoaderRinkBucketHit(float x,float z,float yaw,float a,float b)
        {
            var l=loader;
            var frame=YXZ(-l.pitch,yaw,l.rollF);
            var lift=frame*Rx(-a);
            var hinge=new Vector3(x,l.y,z)+frame*ARM_PIVOT+lift*(Vector3.forward*ARM_L);
            var bucket=lift*Rx(a-b);
            if(l.falken!=null)
            {
                var heel=new Vector3(0,2.13f,1);
                hinge=new Vector3(x,l.y,z)+frame*(heel+Rx(-a-.63f)*(new Vector3(0,.65f,2.6f)-heel));
                bucket=frame*Rx(-b);
            }
            // Check the cutting lip, underside strips and rear lower edge, including the teeth.
            Vector3 Floor(float u,float v,float h)=>hinge+bucket*new Vector3(u,h,v);
            float half=l.falken!=null||l.UsingDimensionedBucket?1.55f:1.27f;
            float reach=l.falken!=null?1.32f:l.UsingDimensionedBucket?DimensionedLipZ:1.49f;
            float cuttingHeight=l.UsingDimensionedBucket?-.551f:-.61f;
            var lipL=Floor(-half,reach,cuttingHeight);
            var lipR=Floor(half,reach,cuttingHeight);
            var backL=Floor(-half,-.13f,-.62f);var backR=Floor(half,-.13f,-.62f);
            return BoardVolumeHit(lipL,lipR) || BoardVolumeHit(backL,backR) ||
                BoardVolumeHit(backL,lipL) || BoardVolumeHit(backR,lipR) ||
                BoardVolumeHit((backL+backR)*.5f,(lipL+lipR)*.5f);
        }
    }
}
