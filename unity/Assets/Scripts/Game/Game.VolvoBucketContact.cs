using System.Collections.Generic;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        internal sealed class VolvoBucketContact
        {
            readonly List<Vector3> triangles=new();
            public readonly Dictionary<int,float> floor=new();
            public readonly List<int> columns=new();
            public readonly HashSet<int> support=new();
            public Matrix4x4 previous;
            public float MouthZ {get;private set;}
            public Vector3 Min {get;private set;}=Vector3.one*100;
            public Vector3 Max {get;private set;}=Vector3.one*-100;
            public VolvoBucketContact(Transform form,Transform bucket,bool original=false,bool falken=false)
            {
                foreach(var filter in form.GetComponentsInChildren<MeshFilter>())
                {
                    // Use the exact approved solids, including cheek wear plates and the cutting edge.
                    if(!falken&&(original?!filter.name.StartsWith("bucket_"):!(filter.name.Contains(" · ")||filter.name.Length>3&&char.IsDigit(filter.name[0])&&char.IsDigit(filter.name[1])&&filter.name[2]==' ')))continue;
                    var mesh=filter.sharedMesh;if(!mesh)continue;
                    var toBucket=bucket.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                    var verts=mesh.vertices;
                    foreach(int index in mesh.triangles)
                    {
                        var v=toBucket.MultiplyPoint3x4(verts[index]);
                        triangles.Add(v);Min=Vector3.Min(Min,v);Max=Vector3.Max(Max,v);
                    }
                }
                MouthZ=Max.z+.050f;
            }
            internal float WorldBottom(Matrix4x4 pose)
            {
                float y=float.PositiveInfinity;
                foreach(var v in triangles)y=Mathf.Min(y,pose.MultiplyPoint3x4(v).y);
                return y;
            }
            internal float SurfaceAt(Matrix4x4 pose,float x,float z,bool upper=false)
            {
                float low=upper?float.NegativeInfinity:float.PositiveInfinity;
                for(int i=0;i<triangles.Count;i+=3)
                    if(BladeTriangle(pose.MultiplyPoint3x4(triangles[i]),pose.MultiplyPoint3x4(triangles[i+1]),
                        pose.MultiplyPoint3x4(triangles[i+2]),x,z,out float y,out _,out _))low=upper?Mathf.Max(low,y):Mathf.Min(low,y);
                return low;
            }
            static bool SegmentTriangle(Vector3 start,Vector3 end,Vector3 a,Vector3 b,Vector3 c)
            {
                var d=end-start;var e=b-a;var f=c-a;
                var p=Vector3.Cross(d,f);float det=Vector3.Dot(e,p);
                if(Mathf.Abs(det)<1e-8f)return false;
                var s=start-a;float u=Vector3.Dot(s,p)/det;
                if(u<0||u>1)return false;
                var q=Vector3.Cross(s,e);float v=Vector3.Dot(d,q)/det;
                if(v<0||u+v>1)return false;
                float t=Vector3.Dot(f,q)/det;
                return t>.0001f&&t<.9999f;
            }
            internal bool QASolidCrossing(Vector3 start,Vector3 end)
            {
                if(start.z>Max.z&&end.z>Max.z)return false;
                for(int i=0;i<triangles.Count;i+=3)
                    if(SegmentTriangle(start,end,triangles[i],triangles[i+1],triangles[i+2]))return true;
                return false;
            }
            internal int QAFillIntersections(Mesh mesh)
            {
                var verts=mesh.vertices;var ids=mesh.triangles;
                int count=0;
                for(int i=0;i<ids.Length;i+=3)
                {
                    var a=verts[ids[i]];var b=verts[ids[i+1]];var c=verts[ids[i+2]];
                    var min=Vector3.Min(a,Vector3.Min(b,c));var max=Vector3.Max(a,Vector3.Max(b,c));
                    for(int j=0;j<triangles.Count;j+=3)
                    {
                        var d=triangles[j];var e=triangles[j+1];var f=triangles[j+2];
                        if(Mathf.Max(d.x,e.x,f.x)<min.x||Mathf.Min(d.x,e.x,f.x)>max.x||
                           Mathf.Max(d.y,e.y,f.y)<min.y||Mathf.Min(d.y,e.y,f.y)>max.y||
                           Mathf.Max(d.z,e.z,f.z)<min.z||Mathf.Min(d.z,e.z,f.z)>max.z)continue;
                        if(SegmentTriangle(a,b,d,e,f)||SegmentTriangle(b,c,d,e,f)||SegmentTriangle(c,a,d,e,f)||
                           SegmentTriangle(d,e,a,b,c)||SegmentTriangle(e,f,a,b,c)||SegmentTriangle(f,d,a,b,c)){count++;break;}
                    }
                }
                return count;
            }
            // Test the clipped plate against the actual terrain, before allowing the
            // taper to lower supporting vertices. Clear plates impose no constraints.
            static bool TouchesSnow(Game g,Vector3[] poly,int count,int cell,float x,float z,float step,float bottom)
            {
                float a=g.h[cell],b=g.h[cell+1],c=g.h[cell+g.ROW],d=g.h[cell+g.ROW+1];
                if(Mathf.Max(Mathf.Max(a,b),Mathf.Max(c,d))<bottom-.001f)return false;
                Vector3 Local(Vector3 p)=>new Vector3(Mathf.Clamp01((p.x-x)/step),p.y,Mathf.Clamp01((p.z-z)/step));
                float RenderDepth(Vector3 p)=>p.x+p.z<=1?a+(b-a)*p.x+(c-a)*p.z-p.y:d+(c-d)*(1-p.x)+(b-d)*(1-p.z)-p.y;
                float BilinearDepth(Vector3 p)=>Mathf.LerpUnclamped(Mathf.LerpUnclamped(a,b,p.x),Mathf.LerpUnclamped(c,d,p.x),p.z)-p.y;
                var prev=Local(poly[count-1]);
                for(int i=0;i<count;i++)
                {
                    var next=Local(poly[i]);
                    if(RenderDepth(next)>=-.001f||BilinearDepth(next)>=-.001f)return true;
                    // The renderer switches planes at the cell diagonal. Physics is
                    // bilinear (a saddle); its edge restriction can peak between vertices.
                    float pa=prev.x+prev.z-1,pb=next.x+next.z-1;
                    if(pa*pb<0&&RenderDepth(Vector3.LerpUnclamped(prev,next,pa/(pa-pb)))>=-.001f)return true;
                    float qa=(a-b-c+d)*(next.x-prev.x)*(next.z-prev.z);
                    if(qa< -1e-8f)
                    {
                        float q0=BilinearDepth(prev),q1=BilinearDepth(next);
                        float t=-(q1-q0-qa)/(2*qa);
                        if(t>0&&t<1&&BilinearDepth(Vector3.LerpUnclamped(prev,next,t))>=-.001f)return true;
                    }
                    prev=next;
                }
                return false;
            }
            readonly Vector3[] rasterA=new Vector3[10],rasterB=new Vector3[10];
            public void Raster(Game game,Matrix4x4 pose,Vector3 lip,Vector3 forward,bool shapeFront)
            {
                float step=game.CS,half=game.HALF;
                float Grid(float x)=>(x+half)/step;
                for(int i=0;i<triangles.Count;i+=3)
                {
                    var a=pose.MultiplyPoint3x4(triangles[i]);var b=pose.MultiplyPoint3x4(triangles[i+1]);var c=pose.MultiplyPoint3x4(triangles[i+2]);
                    int minI=Mathf.Max(3,Mathf.FloorToInt(Grid(Mathf.Min(a.x,b.x,c.x))));
                    int maxI=Mathf.Min(game.N-4,Mathf.FloorToInt(Grid(Mathf.Max(a.x,b.x,c.x))));
                    int minJ=Mathf.Max(3,Mathf.FloorToInt(Grid(Mathf.Min(a.z,b.z,c.z))));
                    int maxJ=Mathf.Min(game.N-4,Mathf.FloorToInt(Grid(Mathf.Max(a.z,b.z,c.z))));
                    for(int j=minJ;j<=maxJ;j++)for(int k=minI;k<=maxI;k++)
                    {
                        var src=rasterA;var dst=rasterB;
                        src[0]=a;src[1]=b;src[2]=c;int count=3;
                        float x=k*step-half,z=j*step-half;
                        for(int plane=0;plane<4&&count>0;plane++)
                        {
                            int n=0;
                            float Side(Vector3 p)=>plane switch{0=>p.x-x,1=>x+step-p.x,2=>p.z-z,_=>z+step-p.z};
                            var prev=src[count-1];float before=Side(prev);
                            for(int q=0;q<count;q++)
                            {
                                var p=src[q];float after=Side(p);
                                if((before>=0)!=(after>=0))dst[n++]=Vector3.LerpUnclamped(prev,p,before/(before-after));
                                if(after>=0)dst[n++]=p;
                                prev=p;before=after;
                            }
                            (src,dst)=(dst,src);count=n;
                        }
                        if(count==0)continue;
                        // Clamp supporting vertices to the minimum height of the actual clipped plate.
                        // Both the terrain triangles and the bilinear physics surface then stay below it.
                        float y=src[0].y,minX=1,maxX=0,minZ=1,maxZ=0;
                        for(int q=0;q<count;q++)
                        {
                            y=Mathf.Min(y,src[q].y);
                            float u=Mathf.Clamp01((src[q].x-x)/step),v=Mathf.Clamp01((src[q].z-z)/step);
                            minX=Mathf.Min(minX,u);maxX=Mathf.Max(maxX,u);minZ=Mathf.Min(minZ,v);maxZ=Mathf.Max(maxZ,v);
                        }
                        int a0=game.idx(k,j);int stride=game.ROW;
                        // A currently clear cell still supports the rendered surface under
                        // the tool and is not a safe receiver for displaced snow.
                        support.Add(a0);support.Add(a0+1);support.Add(a0+stride);support.Add(a0+stride+1);
                        if(!game.bucketLipBaseline&&!TouchesSnow(game,src,count,a0,x,z,step,y))continue;
                        bool Leading(int dx,int dz)=>shapeFront&&Vector3.Dot(new Vector3(x+dx*step,lip.y,z+dz*step)-lip,forward)>.045f;
                        float MaxGround()=>Mathf.Max(Mathf.Max(game.hMin[a0],game.hMin[a0+1]),Mathf.Max(game.hMin[a0+stride],game.hMin[a0+stride+1]));
                        bool al=Leading(0,0),bl=Leading(1,0),cl=Leading(0,1),dl=Leading(1,1);
                        float maxWeight=al&&cl&&!bl&&!dl?1-minX:bl&&dl&&!al&&!cl?maxX:
                            al&&bl&&!cl&&!dl?1-minZ:cl&&dl&&!al&&!bl?maxZ:1;
                        bool taper=maxWeight<.88f&&y>MaxGround()+.004f;
                        for(int dz=0;dz<=1;dz++)for(int dx=0;dx<=1;dx++)
                        {
                            int cell=game.idx(k+dx,j+dz);
                            float ceiling=y-(game.bucketLipBaseline?.024f:.008f);
                            if(taper)
                                ceiling=game.hMin[cell]+(Leading(dx,dz)?Mathf.Max(0,y-MaxGround()-.004f)/Mathf.Max(.018f,maxWeight):0);
                            if(!floor.TryGetValue(cell,out var was)||ceiling<was)floor[cell]=ceiling;
                        }
                    }
                }
            }
        }

        void WorkVolvoShell(Loader l,Vector3 lip,Vector3 forward,bool advancing)
        {
            var hit=l.volvoSnow.contact;
            if(hit==null)return;
            var now=l.bucket.localToWorldMatrix;
            var point=new Vector3(0,-.54f,.72f);
            hit.floor.Clear();hit.columns.Clear();hit.support.Clear();
            // Retain the preceding pose in a lift or turn; a retreat need not rework the cleared wake.
            if(l.volvoSnow.tracked&&l.v>=-.025f)
            {
                var middle=now;
                for(int i=0;i<16;i++)middle[i]=(now[i]+hit.previous[i])*.5f;
                hit.Raster(this,hit.previous,lip,forward,!bucketLipBaseline);hit.Raster(this,middle,lip,forward,!bucketLipBaseline);
            }
            hit.Raster(this,now,lip,forward,!bucketLipBaseline);
            foreach(var pair in hit.floor)
            {
                int k=pair.Key;
                if(kind[k]<7&&h[k]>Mathf.Max(hMin[k],pair.Value)+.0001f&&
                    !CrossesRinkBoard(l.x,l.z,wx(k%ROW),wz(k/ROW)))hit.columns.Add(k);
            }
            var centre=now.MultiplyPoint3x4(point);
            var axis=l.bucket.right;axis.y=0;axis.Normalize();
            foreach(int k in hit.columns)
            {
                int i=k%ROW,j=k/ROW;
                float depth=h[k]-Mathf.Max(hMin[k],hit.floor[k]);
                var origin=new Vector3(wx(i),centre.y,wz(j));
                float lateral=Vector3.Dot(origin-lip,axis),lead=Vector3.Dot(origin-lip,forward);
                float support=CS*(Mathf.Abs(forward.x)+Mathf.Abs(forward.z));
                bool atMouth=advancing&&lead>=-support*.7f&&lead<=support+.09f&&Mathf.Abs(lateral)<=BucketLipHalf(l)+.16f;
                // The terrain vertex influences the neighboring squares. If the
                // mouth meets that column first, the displaced loose material can enter
                // there. Heel and side contact always stay on the terrain ledger.
                if(atMouth&&bucketSalt<=.001f&&l.load<l.cap)
                {
                    float taken=Mathf.Min(depth,(l.cap-l.load)/A);
                    h[k]-=taken;depth-=taken;l.load+=taken*A;Sfx.scoop+=taken*A;disturb(k);
                }
                if(l.volvo&&atMouth&&depth>.000001f)
                {
                    float captured=FeedBucketBow(depth*A,lip,forward)/A;
                    if(captured>0){h[k]-=captured;depth-=captured;disturb(k);l.volvoSnow.overflow+=captured*A;}
                }
                float side=lateral<0?-1:1;
                // Use the nearest reachable receiver; only remove what it accepts.
                for(int ring=1;ring<=10&&depth>.000001f;ring++)
                {
                    int best=-1;float score=float.NegativeInfinity;
                    for(int z=Mathf.Max(3,j-ring);z<=Mathf.Min(N-3,j+ring);z++)
                    for(int x=Mathf.Max(3,i-ring);x<=Mathf.Min(N-3,i+ring);x++)
                    {
                        if(Mathf.Max(Mathf.Abs(x-i),Mathf.Abs(z-j))!=ring)continue;
                        int q=idx(x,z);
                        if(hit.support.Contains(q)||kind[q]>=7||h[q]>=gnd[q]+2||CrossesRinkBoard(origin.x,origin.z,wx(x),wz(z)))continue;
                        var delta=new Vector3(wx(x)-origin.x,0,wz(z)-origin.z);
                        float preference=atMouth?Vector3.Dot(delta,forward)*1.35f-.9f*Mathf.Abs(Vector3.Dot(delta,axis))+.2f*(h[q]-gnd[q]):side*Vector3.Dot(delta,axis)-.85f*(h[q]-gnd[q]);
                        if(preference>score){score=preference;best=q;}
                    }
                    if(best<0)continue;
                    float moved=Mathf.Min(depth,gnd[best]+2-h[best]);
                    h[best]+=moved;h[k]-=moved;depth-=moved;disturb(best);disturb(k);
                    if(advancing){l.volvoSnow.overflow+=moved*A;Sfx.push+=moved*A;}
                }
            }
        }
    }
}
