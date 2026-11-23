using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        internal void PrepareBucketQAKeyboard()
        {
            active="loader";SetSnowTool("bucket");ApplyTime(0);
            var l=loader;l.x=117;l.z=131;l.y=supportAt(l.x,l.z);
            l.tF=l.tR=l.yaw=-Mathf.PI/2;l.phi=l.v=l.load=l.b=0;l.a=-.23f;
            l.bucketFloat=false;gearOf["loader"]=1;snowDumpArmed=false;PoseLoader();
            if(Boot.Flag("-qa-uneven-keys"))
            {
                for(int j=0;j<=N;j++)for(int i=0;i<=N;i++)
                {
                    float x=wx(i)-117,z=wz(j)-131;
                    if(x> -2.8f||x< -13||Mathf.Abs(z)>3.5f)continue;
                    int k=idx(i,j);if(kind[k]>=7)continue;
                    h[k]=gnd[k]+Mathf.Clamp(.57f+.22f*z+.18f*Mathf.Sin(x*2.3f),.13f,1.25f);
                    dirtyCell(k);
                }
            }
        }
        internal void FrameBucketQAKeyboard()
        {
            var l=loader;var b=l.bucket;var p=b.TransformPoint(new Vector3(0,-.526f,.69f));
            var contact=l.volvoSnow.contact;
            float shell=contact?.SurfaceAt(b.localToWorldMatrix,p.x,p.z)??p.y;
            Debug.Log($"QA keyboard x={l.x:F3} z={l.z:F3} v={l.v:F3} lift={l.a:F3} tilt={l.b:F3} load={l.load:F3} floor overlap={heightAt(p.x,p.z)-shell:F3} input={lastInp.fwd}/{lastInp.up}/{lastInp.down}/{lastInp.curl}/{lastInp.dump}");
            var eye=p+new Vector3(-1.15f,1.23f,3.7f);cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(p-eye));
            DrawClumps(0);
        }

        // QA only. There are no gameplay changes in this fixture.
        internal void RunBucketQA(string dir,Action<string> capture)
        {
            active="loader";SetSnowTool("bucket");ApplyTime(0);camMode="chase";
            var l=loader;var contact=l.volvoSnow.contact;
            const float sx=117,sz=131,dt=.02f;
            using var csv=new StreamWriter(Path.Combine(dir,"samples.csv"));
            csv.WriteLine("case,phase,tick,x,z,speed,lift,tilt,path_m,terrain_m3,load_m3,flight_m3,released_m3,landed_m3,ledger_error_m3,lip_gap_m,floor_mm,cheeks_mm,heel_mm,fill_below_mm,flight_solid_hits,flight_hit_m3");
            string F(double x)=>x.ToString("F5",CultureInfo.InvariantCulture);
            var initial=(float[])h.Clone();var initialGround=(float[])gnd.Clone();var initialMin=(float[])hMin.Clone();
            // Ledger region includes the staged path and expected landings.
            var area=new List<int>();for(int j=0;j<=N;j++)for(int i=0;i<=N;i++)if(Mathf.Abs(wx(i)-sx)<26&&Mathf.Abs(wz(j)-sz)<23)area.Add(idx(i,j));
            double Field(){double v=0;foreach(int k in area)v+=(h[k]-gnd[k])*A;return v+bowVolume;}
            string name="",phase="";int tick=0;float path=0,released=0,landed=0,hitVolume=0;int hits=0;double start=0,worst=0;float pkFloor=0,pkSide=0,pkHeel=0,pkFill=0,pkCarry=0,maxSpeed=0;
            int frames=0;bool film=false;
            var packets=new Dictionary<Clump,Vector3>();var hitPackets=new HashSet<Clump>();
            var fillAudit=new Dictionary<float,int>();int fillHits=0,births=0,birthHits=0;float clearance=1;
            void Reset(string id,string surface,float a,float b,float load,int gear)
            {
                name=id;phase="start";tick=0;path=released=landed=hitVolume=0;hits=frames=0;worst=0;pkFloor=pkSide=pkHeel=pkFill=pkCarry=maxSpeed=0;
                bowVolume=0;if(bowObject)bowObject.gameObject.SetActive(false);
                packets.Clear();hitPackets.Clear();parts.Clear();plume.Clear();fillHits=births=birthHits=0;clearance=1;
                foreach(int k in area)
                {
                    float x=wx(k%ROW)-sx,z=wz(k/ROW)-sz;
                    if(surface=="natural"){h[k]=initial[k];gnd[k]=initialGround[k];hMin[k]=initialMin[k];}
                    else
                    {
                        kind[k]=1;gnd[k]=hMin[k]=surface=="side"?.64f*z:surface=="slope"?.085f*z:0;
                        float s=surface switch {
                            "thin"=>x< -3.7f&&x> -17&&Mathf.Abs(z)<2.2f?.075f:0,
                            "uneven" or "slope"=>x<-4.0f+.55f*Mathf.Sin(z*1.8f)&&x>-17&&Mathf.Abs(z)<3.5f?Mathf.Clamp(.54f+.21f*z+.18f*Mathf.Sin(x*1.8f),.14f,1.30f):0,
                            "park"=>x<-3.1f&&x>-5.7f&&Mathf.Abs(z)<1.45f?.49f:0,
                            "deep"=>x<-4.6f&&x>-16&&Mathf.Abs(z)<1.75f?.62f:0,
                            _=>0 };
                        h[k]=gnd[k]+s;
                    }
                    dirtyCell(k);
                }
                l.x=sx;l.z=sz;l.y=l.v=l.pitch=l.rollF=l.rollR=l.phi=l.vy=0;
                l.tF=l.tR=l.yaw=-Mathf.PI/2;l.a=a;l.b=b;l.load=load;l.rig.salt=0;l.bucketFloat=false;snowDumpArmed=false;gearOf["loader"]=gear;
                l.volvoSnow.coverage.Clear();l.volvoSnow.tracked=false;l.volvoSnow.sideSent=l.volvoSnow.sent=l.volvoSnow.landed=0;
                PoseLoader();l.prevEdge=l.bucket.TransformPoint(new Vector3(0,-.57f,1.2f));
                start=Field()+l.load;
            }
            void Shot(string label,string view)
            {
                UpdateTerrain();RenderBucketBow();
                if(UsesVolvoSnowBucket(l))RefreshVolvoSnowFill();
                UpdateCamera(.1f);
                var p=l.bucket.TransformPoint(new Vector3(0,-.20f,.70f));
                if(view!="chase")
                {
                    Vector3 f=new Vector3(Mathf.Sin(l.tF),0,Mathf.Cos(l.tF)),r=new Vector3(f.z,0,-f.x);
                    Vector3 eye=view switch {"top"=>p+Vector3.up*6-f*.22f,"front"=>p+f*3.9f+r*.13f+Vector3.up*1.25f,_=>p+f*1.1f+r*3.65f+Vector3.up*.95f};
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(p-eye));
                }
                DrawClumps(0);capture(name+"_"+label+"_"+view);
            }
            void Sample()
            {
                var b=l.bucket;var pose=b.localToWorldMatrix;
                float Intrude(Vector3 local,bool exact)
                {
                    var p=b.TransformPoint(local);
                    float y=exact?(contact?.SurfaceAt(pose,p.x,p.z)??p.y):p.y;
                    return float.IsInfinity(y)?-10:heightAt(p.x,p.z)-y;
                }
                float floor=-10,side=-10,heel=-10;
                foreach(float x in new[]{-.77f,0,.77f})foreach(float z in new[]{.47f,.69f,.96f,1.17f})
                    floor=Mathf.Max(floor,Intrude(new Vector3(x,-.526f,z),true));
                foreach(float x in new[]{-1.13f,1.13f})foreach(float z in new[]{.35f,.68f,1.03f})
                    side=Mathf.Max(side,Intrude(new Vector3(x,-.49f,z),true));
                foreach(float x in new[]{-.77f,0,.77f})foreach(float z in new[]{.05f,.23f,.38f})
                    heel=Mathf.Max(heel,Intrude(new Vector3(x,-.36f,z),true));
                float fill=0;
                if(l.fill.gameObject.activeSelf&&contact!=null)
                {
                    var mesh=l.fill.GetComponent<MeshFilter>().sharedMesh;
                    if(!fillAudit.TryGetValue(l.volvoSnow.lastFill,out int intersections))
                        fillAudit[l.volvoSnow.lastFill]=intersections=contact.QAFillIntersections(mesh);
                    fillHits=Math.Max(fillHits,intersections);
                    foreach(var vertex in mesh.vertices)
                    {
                        var p=b.InverseTransformPoint(l.fill.TransformPoint(vertex));
                        float y=contact.SurfaceAt(Matrix4x4.identity,p.x,p.z);
                        if(!float.IsInfinity(y))fill=Mathf.Max(fill,y-p.y);
                    }
                }
                var lip=b.TransformPoint(new Vector3(0,-.551f,1.365f));
                Vector3 forward=new Vector3(Mathf.Sin(l.tF),0,Mathf.Cos(l.tF));
                float gap=2;
                for(int n=0;n<40;n++){var p=lip+forward*(n*.05f);if(heightAt(p.x,p.z)>lip.y+.035f){gap=n*.05f;break;}}
                float flight=0;foreach(var p in parts)flight+=p.vol;
                double field=Field(),err=field+l.load+flight-start;
                worst=Math.Max(worst,Math.Abs(err));pkFloor=Mathf.Max(pkFloor,floor);pkSide=Mathf.Max(pkSide,side);pkHeel=Mathf.Max(pkHeel,heel);pkFill=Mathf.Max(pkFill,fill);pkCarry=Mathf.Max(pkCarry,l.load);maxSpeed=Mathf.Max(maxSpeed,Mathf.Abs(l.v));
                csv.WriteLine(string.Join(",",name,phase,tick,F(l.x),F(l.z),F(l.v),F(l.a),F(l.b),F(path),F(field),F(l.load),F(flight),F(released),F(landed),F(err),F(gap),F(floor*1000),F(side*1000),F(heel*1000),F(fill*1000),hits,F(hitVolume)));
            }
            void Step(Inp inp)
            {
                lastInp=inp;float a=l.a,b=l.b,before=l.load;var pos=new Vector2(l.x,l.z);
                Matrix4x4 previous=l.bucket.worldToLocalMatrix;
                updateLoader(inp,dt);bool blocked=bucketWork(dt,a!=l.a||b!=l.b,b<l.b,inp);
                if(blocked){l.a=a;l.b=b;setArm();l.prevEdge=l.bucket.TransformPoint(new Vector3(0,-.57f,1.2f));}
                path+=Vector2.Distance(pos,new Vector2(l.x,l.z));
                float airborne=0;foreach(var p in parts)airborne+=p.vol;
                if(contact!=null)
                {
                    foreach(var p in parts)
                    {
                        if(!p.volvoGravity)continue;
                        bool born=!packets.TryGetValue(p,out var old);
                        var predicted=ContainVolvoFlight(p,p.p+(p.v+Vector3.down*(9.8f*dt))*dt);
                        Vector3 p0=born?l.bucket.InverseTransformPoint(p.birth):previous.MultiplyPoint3x4(old),p1=l.bucket.InverseTransformPoint(predicted);
                        bool crossed=contact.QASolidCrossing(p0,p1);
                        if(born){float d=p.bucketSpillSide==0?p0.z-contact.Max.z:p.bucketSpillSide>0?p0.x-contact.Max.x:contact.Min.x-p0.x;births++;clearance=Mathf.Min(clearance,d);if(crossed||d<.018f)birthHits++;}
                        if(crossed&&hitPackets.Add(p)){hits++;hitVolume+=p.vol;}
                    }
                }
                UpdateClumps(dt,false);
                packets.Clear();float left=0;foreach(var p in parts){left+=p.vol;packets[p]=p.p;}
                released+=contact!=null?Mathf.Max(0,l.volvoSnow.sent-released):Mathf.Max(0,before-l.load);
                landed+=airborne-left;
                tick++;if(tick%5==0||(film&&tick%8==0))Sample();
                if(film&&tick%8==0)Shot($"f{frames++:D3}","side");
            }
            void Hold(string id,int n,Inp inp){phase=id;for(int i=0;i<n;i++)Step(inp);Sample();}
            void Finish()
            {
                Shot("end","chase");Shot("end","top");
                if(contact!=null)Debug.Log($"QA plates {name}: fill intersecting triangles {fillHits}, first flight steps {births}, first-step failures {birthHits}, birth plate-plane clearance {clearance:F4} m");
                Debug.Log($"QA {name}: path {path:F2}m peak speed {maxSpeed:F2}m/s | overlap floor/cheek/heel {pkFloor:F3}/{pkSide:F3}/{pkHeel:F3}m; fill below shell {pkFill:F3}m | peak carried {pkCarry:F3}, released {released:F3}, landed packets {landed:F3}, flight through solid {hits} ({hitVolume:F3}m3), max ledger error {worst:F4}m3");
            }
            float throttle=.26f;
            if(Boot.Flag("-qa-natural"))
            {
                Reset("kvarnby_natural","natural",-.44f,0,0,1);Shot("start","chase");
                film=true;Hold("lower",40,new Inp{down=1});Hold("approach",220,new Inp{fwd=.35f});film=false;Finish();return;
            }
            bool volvo=l.volvo;
            foreach(float load in new[]{0f,l.cap*.86f})foreach(int attitude in new[]{0,1,-1})
            {
                string id=$"park_{(load>0?"loaded":"empty")}_{(attitude==0?"neutral":attitude>0?"curl":"dump")}";
                Reset(id,"park",-.18f,attitude*.28f,load,1);
                // No drive input: K to lower, then I to lift, adding J/L for the respective cases.
                var down=new Inp{down=1,curl=attitude>0?.45f:0,dump=attitude<0?.45f:0};
                var up=down;up.down=0;up.up=1;
                Hold("lower",29,down);Shot("down","side");Shot("down","front");
                Hold("lift",44,up);Hold("settle",65,default);Finish();
            }
            foreach(string surface in new[]{"thin","deep","uneven","slope"})
            {
                Reset("push_"+surface,surface,-.455f,0,surface=="deep"?l.cap*.96f:0,1);
                bool turning=surface=="uneven"||surface=="slope";
                film=volvo&&surface=="uneven";phase=turning?"angled_entry":"straight_entry";
                for(int i=0;i<1000&&path<10;i++)Step(new Inp{fwd=throttle,left=turning&&i>=85&&i<145?.65f:0,right=turning&&i>=220&&i<265?.40f:0});
                film=false;Shot("push","side");Shot("push","front");Shot("push","top");
                Hold("stop",90,default);
                Hold("reverse",145,new Inp{back=.36f});Finish();
            }
            foreach(bool fast in new[]{false,true})
            {
                Reset(fast?"moving_normal":"moving_low","uneven",-.455f,0,l.cap*.90f,fast?2:1);
                float speed=fast?.88f:.28f;
                film=volvo&&fast;
                Hold("nearfull_entry",125,new Inp{fwd=speed});
                Hold("drive_loaded",35,new Inp{fwd=speed});
                Hold("moving_lift_curl",62,new Inp{fwd=speed,up=1,curl=.78f,left=.16f});Shot("loaded","side");Shot("loaded","front");
                Hold("moving_dump",67,new Inp{fwd=speed,dump=1});Shot("dump","side");
                film=false;Hold("settle",150,default);Finish();
            }
            if(volvo)
            {
                Reset("side_rim","side",.08f,.28f,l.cap,1);
                film=true;Hold("crossfall",250,new Inp{fwd=.30f});film=false;Hold("land",125,default);Finish();
                Debug.Log($"QA side rim actual: {l.volvoSnow.sideSent:F5} m3, carried {l.load:F5}, terrain {Field():F5}, landing {l.volvoSnow.landed:F5}");
            }
            Reset("rehandle","bare",.33f,.32f,l.cap*.72f,1);
            Hold("dump_to_field",100,new Inp{dump=1});Hold("land",140,default);Shot("deposited","front");
            Hold("back_away",180,new Inp{back=.57f});Hold("stop",95,default);
            Hold("level",48,new Inp{curl=1});Hold("lower",102,new Inp{down=1});Hold("reenter",285,new Inp{fwd=.38f});Finish();
        }
    }
}
