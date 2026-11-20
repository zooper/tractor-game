using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        class RailPath
        {
            public readonly Vector2[] p;
            readonly float[] s;
            public float Length => s[s.Length-1];
            public RailPath(float[] flat)
            {
                p=new Vector2[flat.Length/2]; s=new float[p.Length];
                for (int i=0;i<p.Length;i++) { p[i]=new Vector2(flat[2*i],flat[2*i+1]); if(i>0) s[i]=s[i-1]+Vector2.Distance(p[i-1],p[i]); }
            }
            public Vector2 At(float d)
            {
                if(d<=0) return p[0]+(p[1]-p[0]).normalized*d;
                if(d>=Length) return p[p.Length-1]+(p[p.Length-1]-p[p.Length-2]).normalized*(d-Length);
                int i=System.Array.BinarySearch(s,d); if(i>=0) return p[i]; i=~i;
                return Vector2.Lerp(p[i-1],p[i],(d-s[i-1])/(s[i]-s[i-1]));
            }
            public float Nearest(Vector2 xy)
            {
                float best=float.PositiveInfinity, result=0;
                for (int i=1;i<p.Length;i++)
                {
                    var e=p[i]-p[i-1]; if(e.sqrMagnitude<.0001f) continue;
                    float t=Mathf.Clamp01(Vector2.Dot(xy-p[i-1],e)/e.sqrMagnitude);
                    float d=(p[i-1]+e*t-xy).sqrMagnitude;
                    if(d<best) { best=d; result=lerp(s[i-1],s[i],t); }
                }
                return result;
            }
        }
        class Train
        {
            public RailPath[] tracks;
            public readonly Transform[] cars=new Transform[3];
            public readonly BoxO[] hitBoxes=new BoxO[3];
            public readonly float[] stop=new float[2], crossing=new float[2];
            public int route, state; // 0 running, 1 dwelling, 2 between trips
            public float s,v,timer;
            public bool served;
            public AudioSource rolling;
        }
        Train train;
        readonly Transform[] gates=new Transform[2];
        readonly Renderer[,] crossingLamps=new Renderer[2,2];
        Material crossingOff,crossingOn;
        float gateAngle=1.45f,crossingX,crossingZ;
        bool crossingClosed;
        AudioSource crossingBell;
        float nextBell;

        void MarkRailGround()
        {
            var rail=Json.O(Json.Get(snowMap,"rail")); if(rail==null) return;
            foreach(var key in new[] { "t1", "t2" })
            {
                var p=Json.Floats(Json.Get(rail,key));
                for(int q=0;q+3<p.Length;q+=2)
                {
                    float x=p[q],z=p[q+1],u=p[q+2],v=p[q+3];
                    int i0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(x,u)-1.25f+HALF)/CS)),i1=Mathf.Min(N,Mathf.CeilToInt((Mathf.Max(x,u)+1.25f+HALF)/CS));
                    int j0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(z,v)-1.25f+HALF)/CS)),j1=Mathf.Min(N,Mathf.CeilToInt((Mathf.Max(z,v)+1.25f+HALF)/CS));
                    for(int j=j0;j<=j1;j++) for(int i=i0;i<=i1;i++)
                    {
                        int k=idx(i,j);
                        if(kind[k]<7 && markS[k]==0 && distSeg(wx(i),wz(j),x,z,u,v)<1.18f) markS[k]=2;
                    }
                }
            }
        }

        void BuildTrain()
        {
            var rail=Json.O(Json.Get(snowMap,"rail")); if(rail==null) return;
            var T=train=new Train { tracks=new[] { new RailPath(Json.Floats(Json.Get(rail,"t1"))),new RailPath(Json.Floats(Json.Get(rail,"t2"))) },v=6 };
            var station=Json.Floats(Json.Get(rail,"station"));
            for(int i=0;i<2;i++) T.stop[i]=T.tracks[i].Nearest(new Vector2(station[0],station[1]))+8;
            for(int i=0;i<3;i++)
            {
                T.cars[i]=Models.Instance(i==1?"railcar_centre":"railcar_cab");
                if(!T.cars[i]) { Debug.LogWarning("Passenger train asset missing"); train=null; return; }
                T.cars[i].SetParent(world,false); T.cars[i].gameObject.SetActive(false);
            }
            T.rolling = BuildTrainAudio(T.cars[1]);
            // Spawn upstream of the station rather than making the player wait for the entire off-map run.
            T.s=Mathf.Max(0,T.stop[0]-160);
            if(VILLAGE) BuildCrossing();
            UpdateTrainPose();
        }

        AudioSource BuildTrainAudio(Transform coach)
        {
            const int sr = 24000;
            var samples = new float[sr * 2];
            uint rng = 3417;
            float low = 0, middle = 0;
            // Generate a rolling loop with paired steel-wheel impacts and a continuous bearing bed.
            for (int i = 0; i < samples.Length; i++)
            {
                rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                float noise = (rng & 65535) / 32768f - 1;
                low += (noise - low) * .044f; middle += (noise - middle) * .23f;
                float t = (float)i / sr, joint = t % .5f;
                float a = Mathf.Exp(-joint * 46) * Mathf.Min(1,joint * 200);
                float b = joint < .107f ? 0 : Mathf.Exp(-(joint - .107f) * 51) * Mathf.Min(1,(joint - .107f) * 200);
                samples[i] = low * .33f + (middle - low) * .16f + Mathf.Sin(t * 2 * PI * 51) * .055f +
                    (a + b) * (.17f * Mathf.Sin(t * 2 * PI * 86) + .13f * (noise - middle));
            }
            // Smooth the repeating sound's seam to keep the ambient loop click-free.
            for (int i = 0; i < 240; i++)
            {
                float f = Mathf.Min(1,i / 240f);
                samples[i] *= f; samples[samples.Length - 1 - i] *= f;
            }
            var src = coach.gameObject.AddComponent<AudioSource>();
            src.clip = AudioClip.Create("Rail rolling stock", samples.Length, 1, sr, false);
            src.clip.SetData(samples, 0); src.loop = true; src.playOnAwake = false;
            src.spatialBlend = 1; src.minDistance = 12; src.maxDistance = 115; src.volume = 0;
            return src;
        }
        void BuildCrossing()
        {
            var data=Json.O(Json.Get(snowData,"crossing"));
            crossingX=Json.F(Json.Get(data,"x")); crossingZ=Json.F(Json.Get(data,"z"));
            crossingBell=Node("crossing bell",world,crossingX,1.8f,crossingZ).gameObject.AddComponent<AudioSource>();
            crossingBell.spatialBlend=1; crossingBell.minDistance=12; crossingBell.maxDistance=120; crossingBell.volume=.42f;
            const int sampleRate=24000;
            var samples=new float[sampleRate/3];
            for(int i=0;i<samples.Length;i++)
            {
                float t=(float)i/sampleRate;
                samples[i]=(.68f*Mathf.Sin(2*PI*880*t)+.28f*Mathf.Sin(2*PI*2210*t))*Mathf.Exp(-15*t)*Mathf.Min(1,t*800);
            }
            crossingBell.clip=AudioClip.Create("Crossing bell",samples.Length,1,sampleRate,false);
            crossingBell.clip.SetData(samples,0);
            for(int i=0;i<2;i++) train.crossing[i]=train.tracks[i].Nearest(new Vector2(crossingX,crossingZ));
            Material white=Mats.Std(0xf0efe1), red=Mats.Std(0xb3262c), iron=Mats.Std(0x303b43);
            crossingOff=Mats.Std(0x401216); crossingOn=Mats.Std(0xff2522,emissive:new Color(2f,.04f,.02f));
            for(int i=0;i<2;i++)
            {
                int side=i==0?-1:1;
                float x=crossingX+side*5.2f,z=crossingZ+side*6.6f;
                var post=Node("rail crossing",world,x,sampleAt(gnd,x,z),z);
                Kit.Box(.18f,3.1f,.18f,white,0,1.55f,0,post);
                for(int j=0;j<6;j++) Kit.Box(.19f,.21f,.19f,red,0,.4f+j*.47f,0,post);
                for(int j=-1;j<=1;j+=2)
                {
                    var cross=Kit.Box(1.22f,.17f,.075f,red,0,3.04f,side*.14f,post);
                    cross.localRotation=Rz(j*.58f);
                    Kit.Box(1.11f,.095f,.011f,white,0,0,side*.043f,cross);
                }
                Kit.Box(.91f,.35f,.14f,iron,0,2.26f,side*.115f,post);
                for(int j=0;j<2;j++)
                {
                    var lamp=Kit.Cyl(.117f,.073f,crossingOff,post,'z',16);
                    lamp.localPosition=new Vector3((j-.5f)*.50f,2.26f,side*.217f);
                    crossingLamps[i,j]=lamp.GetComponent<Renderer>();
                }
                gates[i]=Node("barrier hinge",post,0,1.1f,side*.24f);
                for(int j=0;j<7;j++) Kit.Box(.68f,.106f,.116f,j%2==0?red:white,-side*(j+.5f)*.68f,0,0,gates[i]);
                gates[i].localRotation=Rz(-side*gateAngle);
                townObstacles.Add(new Vector3(x,z,.22f));
            }
        }

        void UpdateTrain(float dt)
        {
            var T=train; if(T==null) return;
            var path=T.tracks[T.route];
            if(T.state!=0)
            {
                T.timer-=dt;
                if(T.timer<=0)
                {
                    if(T.state==2) { T.route=1-T.route; T.s=0; T.v=6; T.served=false; }
                    else T.served=true;
                    T.state=0;
                }
            }
            else
            {
                float left=T.stop[T.route]-T.s;
                float limit=T.served?9:Mathf.Min(9,Mathf.Sqrt(2*1.05f*Mathf.Max(0,left)));
                for(float d=2.5f;d<=21;d+=1.5f)
                {
                    var q=path.At(T.s+d);
                    bool Blocked(float x,float z)=>(q-new Vector2(x,z)).sqrMagnitude<9;
                    if(Blocked(loader.x,loader.z) || Blocked(saltTruck.x,saltTruck.z) || Blocked(blower.x,blower.z))
                    { limit=Mathf.Min(limit,Mathf.Sqrt(2*2.5f*Mathf.Max(0,d-4.5f))); break; }
                }
                T.v=Mathf.MoveTowards(T.v,limit,dt*(limit<T.v?2.8f:1.1f));
                T.s+=T.v*dt;
                if(!T.served && left<=.15f && T.v<.35f) { T.state=1; T.timer=12; T.v=0; }
                if(T.s>path.Length+28) { T.state=2; T.timer=10; }
            }
            UpdateTrainPose();
            if (T.rolling && T.rolling.gameObject.activeInHierarchy)
            {
                T.rolling.pitch = Mathf.Lerp(.63f, 1.32f, Mathf.Clamp01(T.v / 9));
                T.rolling.volume = Mathf.MoveTowards(T.rolling.volume, Mathf.Clamp01(T.v / 9) * .74f, dt * 2);
                if (!T.rolling.isPlaying) T.rolling.Play();
            }
            if(!VILLAGE) return;
            float ds=T.crossing[T.route]-T.s;
            crossingClosed=T.state==0 && ds<75 && ds>-34;
            if(crossingClosed && time>=nextBell && crossingBell) { crossingBell.Play(); nextBell=time+.56f; }
            gateAngle=Mathf.MoveTowards(gateAngle,crossingClosed?0:1.45f,dt*.9f);
            int lamp=Mathf.FloorToInt(time*2.8f)%2;
            for(int i=0;i<2;i++)
            {
                gates[i].localRotation=Rz((i==0?1:-1)*gateAngle);
                for(int j=0;j<2;j++)
                {
                    var mat=crossingClosed && lamp==j?crossingOn:crossingOff;
                    if(crossingLamps[i,j].sharedMaterial!=mat) crossingLamps[i,j].sharedMaterial=mat;
                }
            }
        }
        internal float TrainDistance => train?.s ?? -1;
        internal int TrainPhase => train?.state ?? -1;
        internal bool CrossingDown => crossingClosed && gateAngle < .04f;
        internal bool CrossingClear => !crossingClosed && gateAngle > 1.40f;
        internal Vector2 StageTrainTest(bool atCrossing)
        {
            var T=train; T.route=0; T.state=0; T.served=atCrossing;
            T.s=(atCrossing?T.crossing[0]:T.stop[0])-30; T.v=6;
            return T.tracks[0].At(T.s+(atCrossing?10:13));
        }

        void UpdateTrainPose()
        {
            var T=train; var path=T.tracks[T.route];
            for(int i=0;i<3;i++)
            {
                float ds=T.s-4.6f-i*9.25f;
                bool visible=T.state!=2 && ds>0 && ds<path.Length;
                var car=T.cars[i]; if(car.gameObject.activeSelf!=visible) car.gameObject.SetActive(visible);
                if(!visible) continue;
                var a=path.At(ds-3); var b=path.At(ds+3); var centre=(a+b)/2;
                float yaw=Mathf.Atan2(b.x-a.x,b.y-a.y);
                car.SetPositionAndRotation(new Vector3(centre.x,.395f,centre.y),Ry(yaw+(i==2?Mathf.PI:0)));
                T.hitBoxes[i]=new BoxO { x=centre.x,z=centre.y,yaw=yaw,hw=1.33f,hl=4.55f };
            }
        }
        bool RailObstacle(float x,float z,float r)
        {
            if(train==null) return false;
            for(int i=0;i<3;i++) if(train.cars[i].gameObject.activeSelf && boxHit(train.hitBoxes[i],x,z,r)) return true;
            if(VILLAGE && gateAngle<.55f)
                for(int i=0;i<2;i++) { int s=i==0?-1:1; if(distSeg(x,z,crossingX+s*5.2f,crossingZ+s*6.84f,crossingX+s*.55f,crossingZ+s*6.84f)<r+.06f) return true; }
            return false;
        }
    }
}
