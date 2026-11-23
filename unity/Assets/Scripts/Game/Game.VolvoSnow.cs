using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        // Fitted cutting edge of volvo_gp_approved (including its uniform scale and offset).
        const float VolvoLipZ=1.365f,VolvoLipY=-.551f;
        const float DimensionedBucketOffset=.878f,DimensionedLipZ=DimensionedBucketOffset+.82f;
        static float BucketLipHalf(Loader l)=>l.falken!=null||l.UsingDimensionedBucket?1.55f:1.20f;
        internal sealed class VolvoSnowState
        {
            public VolvoBucketContact contact;
            public Vector3 oldA,oldB;
            public bool tracked;
            public float overflow;
            public Mesh fillMesh;
            public float lastFill=-1;
            public int sweep;
            public Dictionary<int,(float used,int tick)> coverage=new();
            public readonly List<int> expired=new();
            public readonly Vector3[] fillVertices=new Vector3[13*11];
            public float landed,sent,aboveRink,sideSent;
            public Vector3 landedMoment,releaseMoment;
        }
        bool UsesVolvoSnowBucket(Loader l)=>SNOW&&l.tool=="bucket"&&l.volvoSnow.contact!=null;
        float VolvoSnowSpillForCheck=>loader.volvoSnow.overflow;
        static Vector3 VolvoLip(Loader l,float x)=>l.bucket.TransformPoint(new Vector3(x,l.falken!=null?-.62f:l.volvo?VolvoLipY:-.570f,l.falken!=null?1.32f:l.UsingDimensionedBucket?DimensionedLipZ:l.volvo?VolvoLipZ:1.42f));
        void RememberVolvoBucket(Loader l)
        {
            var w=l.volvoSnow;
            if(w.contact!=null)w.contact.previous=l.bucket.localToWorldMatrix;
            w.oldA=VolvoLip(l,-BucketLipHalf(l));w.oldB=VolvoLip(l,BucketLipHalf(l));w.tracked=true;
        }
        // Clip the actual swept edge to the square terrain columns; fractional coverage
        // avoids cutting a whole 61 cm column as soon as its first corner is touched.
        readonly Vector2[] volvoClipA=new Vector2[12],volvoClipB=new Vector2[12];
        float VolvoSweptArea(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float x,float z)
        {
            Vector2 Local(Vector3 p)=>new Vector2(p.x-x,p.z-z);
            var src=volvoClipA;var dst=volvoClipB;
            src[0]=Local(a);src[1]=Local(b);src[2]=Local(c);src[3]=Local(d);
            int count=4;
            for(int k=0;k<4&&count>=3;k++)
            {
                int n=0;float half=CS*.5f;
                float Side(Vector2 p)=>half+((k&1)==0?1:-1)*(k<2?p.x:p.y);
                var prev=src[count-1];float before=Side(prev);
                for(int j=0;j<count;j++)
                {
                    var p=src[j];float after=Side(p);
                    if((before>=0)!=(after>=0))dst[n++]=Vector2.LerpUnclamped(prev,p,before/(before-after));
                    if(after>=0)dst[n++]=p;
                    before=after;prev=p;
                }
                (src,dst)=(dst,src);count=n;
            }
            float area=0;for(int i=0;i<count;i++){var p=src[i];var q=src[(i+1)%count];area+=p.x*q.y-p.y*q.x;}
            return Mathf.Abs(area)*.5f;
        }
        bool WorkVolvoSnow(float dt,Inp input)
        {
            var l=loader;var b=l.bucket;var state=l.volvoSnow;
            float prior=l.a;float half=BucketLipHalf(l);
            floatOnGround(()=>{
                var a=VolvoLip(l,-half);var c=VolvoLip(l,half);
                var middle=b.TransformPoint(new Vector3(0,-.524f,.67f));
                return (l.volvo?.032f:.085f)+Mathf.Max(sampleAt(hMin,a.x,a.z)-a.y,sampleAt(hMin,c.x,c.z)-c.y,
                    sampleAt(hMin,middle.x,middle.z)-middle.y);
            },-.72f,input,ref l.bucketFloat);
            if(l.a!=prior&&NearLoaderBoard(l.x,l.z)&&LoaderRinkBucketHit(l.x,l.z,l.tF,l.a,l.b)){l.a=prior;setArm();}
            var left=VolvoLip(l,-half);var right=VolvoLip(l,half);var lip=(left+right)*.5f;
            if(!state.tracked){state.oldA=left;state.oldB=right;state.tracked=true;}
            var a0=state.oldA;var b0=state.oldB;state.oldA=left;state.oldB=right;
            var forward=new Vector3(Mathf.Sin(l.yaw),0,Mathf.Cos(l.yaw));
            var across=new Vector3(forward.z,0,-forward.x);
            float travel=Vector3.Dot(lip-(a0+b0)*.5f,forward);
            // Ground work occurs only when the lip advances with the machine; reverse is retreat,
            // not a second bulldozing pass. Stationary lift/curl cannot add snow through the back.
            if(l.v>.01f&&input.back<.01f&&travel>.0001f&&travel<.6f&&l.b>-.29f)
            {
                int Cell(float x)=>Mathf.Clamp(Mathf.RoundToInt((x+HALF)/CS),3,N-3);
                int minI=Cell(Mathf.Min(Mathf.Min(left.x,right.x),Mathf.Min(a0.x,b0.x)))-1;
                int maxI=Cell(Mathf.Max(Mathf.Max(left.x,right.x),Mathf.Max(a0.x,b0.x)))+1;
                int minJ=Cell(Mathf.Min(Mathf.Min(left.z,right.z),Mathf.Min(a0.z,b0.z)))-1;
                int maxJ=Cell(Mathf.Max(Mathf.Max(left.z,right.z),Mathf.Max(a0.z,b0.z)))+1;
                snowPushed.Clear();float displaced=0;int tick=++state.sweep;
                if(tick%16==0)
                {
                    state.expired.Clear();
                    foreach(var p in state.coverage)if(p.Value.tick<tick-12)state.expired.Add(p.Key);
                    foreach(int k in state.expired)state.coverage.Remove(k);
                }
                var span=right-left;span.y=0;
                for(int j=minJ;j<=maxJ;j++)for(int i=minI;i<=maxI;i++)
                {
                    int k=idx(i,j);float x=wx(i),z=wz(j);
                    if(kind[k]>=7||CrossesRinkBoard(l.x,l.z,x,z)||h[k]<=hMin[k]+.0001f)continue;
                    float area=VolvoSweptArea(a0,b0,right,left,x,z);
                    if(area<1e-7f)continue;
                    var offset=new Vector3(x-left.x,0,z-left.z);
                    float t=Mathf.Clamp01(Vector3.Dot(offset,span)/Mathf.Max(span.sqrMagnitude,.001f));
                    float floor=Mathf.Max(hMin[k],Mathf.Lerp((a0.y+left.y)*.5f,(b0.y+right.y)*.5f,t));
                    state.coverage.TryGetValue(k,out var passed);
                    float remaining=passed.tick==tick-1?Mathf.Max(A*.015f,A-passed.used):A;
                    float volume=Mathf.Clamp01(area/remaining)*Mathf.Max(0,h[k]-floor)*A;
                    state.coverage[k]=(Mathf.Min(A,A-remaining+area),tick);
                    if(volume<.000001f)continue;
                    float paste=Mathf.Min(Mathf.Max(0,l.cap-l.load),volume);
                    if(bucketSalt>.001f)paste=0;
                    float excess=volume-paste;
                    h[k]-=volume/A;disturb(k);
                    l.load+=paste;Sfx.scoop+=paste;
                    if(excess>0){snowPushed.Add(new Cell{k=k,x=x,z=z,lx=Mathf.Lerp(-half,half,t),ex=excess});displaced+=excess;}
                }
                // Each removed column feeds a shallow wedge, closest to the lip in the centre.
                // Outer strips feed the shoulders; the field is the only authoritative pile.
                foreach(var c in snowPushed)
                {
                    float side=Mathf.Abs(c.lx)/half;
                    Vector3 p=lip+across*c.lx;
                    PutVolvoWedge(c.x,c.z,p+forward*(CS*.39f),forward,c.ex*.57f);
                    PutVolvoWedge(c.x,c.z,p+forward*(CS*.94f),forward,c.ex*.23f);
                    float sign=c.lx<0?-1:1;
                    PutVolvoWedge(c.x,c.z,p+across*(sign*Mathf.Lerp(.34f,.67f,side))+forward*(CS*.52f),forward,c.ex*.20f);
                }
                if(displaced>.00001f)RelaxVolvoWedge(lip,forward,across,dt);
                state.overflow+=displaced;Sfx.push+=displaced;
                if(displaced>.02f)l.v*=Mathf.Max(.992f,1/(1+displaced*.04f));
            }
            else if(l.v<-.01f)state.coverage.Clear();
            if(l.volvo&&bowVolume>0&&l.v>.01f&&input.back<.01f&&travel>.0001f&&l.b>-.29f&&lip.y<bowOrigin.y+.15f&&Vector3.Distance(lip,bowOrigin)<.35f)
                FeedBucketBow(0,lip,forward);
            WorkVolvoShell(l,lip,forward,l.v>.01f&&input.back<.01f&&travel>.0001f&&travel<.6f&&l.b>-.29f);
            if(input.dump>.05f)snowDumpArmed=true;
            if(input.curl>.05f||(l.b>=-.34f&&input.dump<=.05f)||l.load<=0)snowDumpArmed=false;
            if(snowDumpArmed&&l.b<-.35f&&l.load>.00001f&&parts.Count<MAXP)
            {
                bool board=NearLoaderBoard(l.x,l.z);
                float rate=Mathf.Lerp(.13f,2.6f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.86f,-l.b)));
                float amount=Mathf.Min(l.load,rate*dt);
                int count=Mathf.Min(MAXP-parts.Count,Mathf.Max(1,Mathf.CeilToInt(amount/.010f)));
                for(int i=0;i<count;i++)
                {
                    float x=(rnd()-.5f)*(l.UsingDimensionedBucket?2.72f:2.10f);
                    var edge=VolvoLip(l,x);
                    var p=state.contact!=null?b.TransformPoint(new Vector3(x,(l.falken!=null?-.62f:VolvoLipY)+.035f,state.contact.MouthZ)):edge;
                    if(state.contact!=null&&board&&BoardVolumeHit(edge,p))continue;
                    if(board&&BoardVolumeHit(new Vector3(l.x,p.y,l.z),p))continue;
                    bool crossed=board&&CrossesRinkBoard(l.x,l.z,p.x,p.z);
                    if(board)
                    {
                        var approach=p;approach.y=0;
                        // Don't start a stream on the near face just before the tipped lip
                        // crosses the board. Keep that snow in the cavity until the outlet clears.
                        if(!crossed&&BoardVolumeHit(approach,approach+forward*.32f))continue;
                        if(crossed&&(p.y<=RinkBoardTop+.018f||BoardVolumeHit(approach,approach)))continue;
                    }
                    float volume=amount/count;l.load-=volume;
                    state.sent+=volume;state.releaseMoment+=p*volume;
                    if(crossed&&p.y>RinkBoardTop)state.aboveRink+=volume;
                    parts.Add(new Clump{p=p,v=Vector3.zero,vol=volume,m=-1,r=rnd()*6,snowMachine=2,loaderOwner=l,
                        rinkBoardFlight=crossed,volvoGravity=true,birth=p,snowSource=crossed?new Vector2(p.x,p.z):new Vector2(l.x,l.z)});
                }
                l.load=Mathf.Max(0,l.load);
            }
            if(!snowDumpArmed) SpillBucketSide(l,dt);
            RefreshVolvoSnowFill();
            return false;
        }
        void SpillBucketSide(Loader l,float dt)
        {
            var state=l.volvoSnow;var c=state.contact;var b=l.bucket;
            if(c==null||l.load<l.cap*.70f||Mathf.Abs(b.right.y)<.19f||parts.Count>=MAXP||NearLoaderBoard(l.x,l.z))return;
            float side=b.right.y<0?1:-1,outer=side>0?c.Max.x:c.Min.x;
            float rimY=float.NegativeInfinity;
            const float z=.80f;
            for(int i=0;i<12;i++)
            {
                float x=outer-side*(.012f+i*.015f);
                rimY=c.SurfaceAt(Matrix4x4.identity,x,z,true);
                if(!float.IsInfinity(rimY))break;
            }
            if(float.IsInfinity(rimY))return;
            float amount=l.load/l.cap;
            var lip=b.TransformPoint(new Vector3(outer, rimY,z));
            var surface=b.TransformPoint(new Vector3(side*.30f,-.49f+.40f*amount,z));
            float head=surface.y-lip.y;
            if(head<.012f)return;
            var p=b.TransformPoint(new Vector3(outer+side*.048f,rimY+.052f,z));
            float volume=Mathf.Min(l.load-l.cap*.70f,dt*Mathf.Min(1.3f,head*5));
            if(volume<=0)return;
            l.load-=volume;state.sent+=volume;state.sideSent+=volume;state.releaseMoment+=p*volume;
            parts.Add(new Clump{p=p,v=Vector3.zero,birth=p,vol=volume,m=-1,r=rnd()*6,snowMachine=2,loaderOwner=l,
                volvoGravity=true,bucketSpillSide=(int)side,snowSource=new Vector2(p.x,p.z)});
        }
        void RelaxVolvoWedge(Vector3 lip,Vector3 forward,Vector3 across,float dt)
        {
            int ci=Mathf.RoundToInt((lip.x+HALF)/CS),cj=Mathf.RoundToInt((lip.z+HALF)/CS);
            float slope=.81f*CS,share=Mathf.Min(.27f,dt*10);
            bool Zone(int i,int j)
            {
                var delta=new Vector3(wx(i)-lip.x,0,wz(j)-lip.z);
                float ahead=Vector3.Dot(delta,forward);
                return ahead>=-.05f&&ahead<3.7f&&Mathf.Abs(Vector3.Dot(delta,across))<2.7f;
            }
            for(int j=Mathf.Max(3,cj-7);j<=Mathf.Min(N-4,cj+7);j++)
            for(int i=Mathf.Max(3,ci-7);i<=Mathf.Min(N-4,ci+7);i++)
            {
                int k=idx(i,j);if(kind[k]>=7||!Zone(i,j))continue;
                for(int direction=0;direction<2;direction++)
                {
                    int x=i+(direction==0?1:0),z=j+(direction==1?1:0),q=idx(x,z);
                    if(kind[q]>=7||!Zone(x,z)||CrossesRinkBoard(wx(i),wz(j),wx(x),wz(z)))continue;
                    float difference=h[k]-h[q];
                    int from=difference>0?k:q,to=difference>0?q:k;
                    float depth=Mathf.Min(Mathf.Max(0,Mathf.Abs(difference)-slope)*share,Mathf.Max(0,h[from]-hMin[from]-dryPackedDepth(from)));
                    if(depth<=.000001f)continue;
                    h[from]-=depth;h[to]+=depth;disturb(from);disturb(to);
                }
            }
        }
        void PutVolvoWedge(float sx,float sz,Vector3 target,Vector3 forward,float volume)
        {
            // Bilinear spreading keeps the ridge continuous. Route capacity overflow ahead
            // or sideways instead of silently clamping a cell or filling the cleared swath.
            float x=Mathf.Clamp((target.x+HALF)/CS,3,N-4),z=Mathf.Clamp((target.z+HALF)/CS,3,N-4);
            int i=(int)x,j=(int)z;float tx=x-i,tz=z-j,used=0;
            void Put(int a,int b,float weight)
            {
                int k=idx(a,b);float px=wx(a),pz=wz(b);
                if(kind[k]>=7||CrossesRinkBoard(sx,sz,px,pz))return;
                float v=Mathf.Min(volume*weight,Mathf.Max(0,1.02f+gnd[k]-h[k])*A);
                if(v<=0)return;
                h[k]+=v/A;used+=v;disturb(k);
            }
            Put(i,j,(1-tx)*(1-tz));Put(i+1,j,tx*(1-tz));Put(i,j+1,(1-tx)*tz);Put(i+1,j+1,tx*tz);
            float rest=volume-used;
            for(int step=1;rest>.000001f&&step<=4;step++)
            {
                var p=target+forward*(step*CS*.65f);
                int k=idx(Mathf.Clamp(Mathf.RoundToInt((p.x+HALF)/CS),3,N-3),Mathf.Clamp(Mathf.RoundToInt((p.z+HALF)/CS),3,N-3));
                if(kind[k]>=7||CrossesRinkBoard(sx,sz,wx(k%ROW),wz(k/ROW)))continue;
                float v=Mathf.Min(rest,Mathf.Max(0,1.02f+gnd[k]-h[k])*A);
                if(v<=0)continue;h[k]+=v/A;rest-=v;disturb(k);
            }
            if(rest>.000001f)DepositSnowWithCapacity(sx,sz,target.x,target.z,rest);
        }

        Vector3 ContainVolvoFlight(Clump packet,Vector3 next)
        {
            // Snow leaves just beyond the fitted cutting edge. The moving mouth can
            // catch up with a released packet; keep that contact on the discharge side.
            // Outside the plate's swept bounds the packet is in free gravity flight.
            var owner=packet.loaderOwner;
            if(owner.tool!="bucket")return next;
            var contact=owner.volvoSnow.contact;var bucket=owner.bucket;
            var p=bucket.InverseTransformPoint(next);
            var a=bucket.InverseTransformPoint(packet.p);
            if(packet.bucketSpillSide!=0)
            {
                float side=packet.bucketSpillSide,plane=side>0?contact.Max.x+.048f:contact.Min.x-.048f;
                if(side*(p.x-plane)>=0||Mathf.Max(a.y,p.y)<contact.Min.y-.05f||Mathf.Min(a.y,p.y)>contact.Max.y+.05f)return next;
                p.x=plane;return bucket.TransformPoint(p);
            }
            if(p.z>=contact.MouthZ)return next;
            if(Mathf.Max(a.x,p.x)<contact.Min.x-.05f||Mathf.Min(a.x,p.x)>contact.Max.x+.05f||
                Mathf.Max(a.y,p.y)<contact.Min.y-.05f||Mathf.Min(a.y,p.y)>contact.Max.y+.05f||
                Mathf.Max(a.z,p.z)<contact.Min.z-.1f)return next;
            p.z=contact.MouthZ;
            return bucket.TransformPoint(p);
        }

        void DepositVolvoLanding(Clump packet)
        {
            DepositSnowWithCapacity(packet.snowSource.x,packet.snowSource.y,packet.p.x,packet.p.z,packet.vol);
            var state=packet.loaderOwner?.volvoSnow;
            if(state!=null){state.landed+=packet.vol;state.landedMoment+=packet.p*packet.vol;}
        }

        void RefreshVolvoSnowFill()
        {
            if(!UsesVolvoSnowBucket(loader))return;
            var l=loader;var state=l.volvoSnow;float amount=Mathf.Clamp01((l.load+bucketSalt)/Mathf.Max(l.cap,.001f));
            l.fill.gameObject.SetActive(amount>.004f);
            if(amount<=.004f||Mathf.Abs(state.lastFill-amount)<.001f)return;
            state.lastFill=amount;
            // Surface inside the fitted Volvo bowl. At low fill expose the rolled back,
            // cheeks and cutting edge; the settled layer rises through the cavity.
            var mesh=state.fillMesh;
            if(!mesh){state.fillMesh=mesh=new Mesh{name="Volvo loose snow surface"};mesh.MarkDynamic();}
            const int width=13,depth=11;var vertices=state.fillVertices;
            bool topology=mesh.vertexCount==0;
            var faces=topology?new List<int>((width-1)*(depth-1)*6):null;
            float front=Mathf.Lerp(.79f,l.UsingDimensionedBucket?1.16f:l.volvo?1.245f:1.115f,Mathf.Sqrt(amount));
            float rear=Mathf.Lerp(.48f,l.UsingDimensionedBucket?.33f:l.volvo?.035f:.405f,Mathf.Sqrt(amount));
            for(int j=0;j<depth;j++)for(int i=0;i<width;i++)
            {
                float u=i/(float)(width-1)*2-1,v=j/(float)(depth-1);
                float x=u*Mathf.Lerp(l.volvo?.80f:.72f,l.UsingDimensionedBucket?1.24f:l.volvo?1.065f:.94f,Mathf.Sqrt(amount))*(.96f+.04f*v);
                float z=Mathf.Lerp(rear+.09f*u*u,front-.12f*u*u,v)+(l.UsingDimensionedBucket?DimensionedBucketOffset-.545f:0);
                float floor=-.527f+.28f*Mathf.Pow(Mathf.Clamp01((.55f-z)/.65f),1.6f);
                float y=floor+amount*.39f*(1-.20f*u*u)*Mathf.Sin(Mathf.PI*Mathf.Lerp(.12f,.91f,v))+.017f;
                y+=(Mathf.Sin(i*7.21f+j*3.17f)*.009f)*(1-u*u)*Mathf.Sin(v*Mathf.PI);
                if(l.UsingDimensionedBucket)
                {
                    // Use the clear front basin, away from the rolled heel and the guard.
                    x=u*Mathf.Lerp(.82f,1.29f,amount);
                    z=Mathf.Lerp(.77f+.06f*u*u,1.47f-.08f*u*u,v);
                    y=-.421f+amount*(.09f+.24f*Mathf.Sin(Mathf.PI*v)*(1-.25f*u*u));
                }
                float steel=state.contact?.SurfaceAt(Matrix4x4.identity,x,z,true)??float.NegativeInfinity;
                vertices[j*width+i]=new Vector3(x,Mathf.Max(y,steel+(l.volvo?.034f:.066f)),z);
                if(topology&&i+1<width&&j+1<depth){int k=j*width+i;faces.Add(k);faces.Add(k+width);faces.Add(k+1);faces.Add(k+1);faces.Add(k+width);faces.Add(k+width+1);}
            }
            mesh.vertices=vertices;if(topology)mesh.SetTriangles(faces,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            l.fill.GetComponent<MeshFilter>().sharedMesh=mesh;
            l.fill.localPosition=Vector3.zero;l.fill.localScale=Vector3.one;
            l.fillMat.SetColor("_BaseColor",bucketSalt>.001f?U.Hex(0xdce7e2).linear:SnowLoadColor);
        }
    }
}
