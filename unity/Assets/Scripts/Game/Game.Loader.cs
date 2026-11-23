using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // The wheel loader: two frames joined by a centre pin (rear: engine and cab; front: axle, lift arms, bucket).
    // Ported from buildLoader / updateLoader / bucketWork in index.html. The looks come from loader.glb, attached to
    // the joints here; the joints and every number that moves them are the web version's.
    public partial class Game
    {
        public class Loader
        {
            internal readonly LoaderRig rig=new();
            internal bool volvo;
            internal VolvoLinkage volvoLinkage,volvoLegacyLinkage;
            internal bool dimensionedBucket;
            internal FalkenArt falken;
            internal bool UsingDimensionedBucket => dimensionedBucket && tool=="bucket" && bucket && bucket.Find("approved_gp_form");
            internal readonly VolvoSnowState volvoSnow=new();
            public Transform g, fg, arm, bucket, plow, fill; public List<Transform> wheels = new List<Transform>();
            public Transform plowCoupler;
            public Transform cabInterior, steeringWheel, joystick, plowLever;
            public float engineRpm = 710, engineEffort;
            public float x, z, y, tF, tR, phi, yaw, pitch, rollF, rollR, v, vy, a = 0.05f, b = 0.15f, load, spin, cap, lastPen;
            public float[] mix = new float[MATS.Length];
            public string tool = "bucket";
            public bool bucketFloat;
            public Vector3[] spots = new Vector3[4];
            public Vector3 prevEdge;
            public Material fillMat;
        }
        public static readonly Vector3 ARM_PIVOT = new Vector3(0, 1.75f, 0.7f);
        public const float ARM_L = 2.6f, HALF_WB = 1.25f;
        public float BUCKET_CAP = 1.6f;
        public Loader loader;

        void BuildLoader(float x0, float z0, float yaw0, float a0)
        {
            loader = CreateLoader(x0,z0,yaw0,a0,true,wantsVolvoLoader);
        }

        Loader CreateLoader(float x0,float z0,float yaw0,float a0,bool player,bool volvo=false)
        {
            var L = new Loader();
            L.g = U.Node("loader_rear", world); L.fg = U.Node("loader_front", world);
            L.arm = U.Node("arm", L.fg, ARM_PIVOT.x, ARM_PIVOT.y, ARM_PIVOT.z);
            L.bucket = U.Node("bucket", L.arm, 0, 0, ARM_L);
            L.plow = U.Node("plow", L.arm, 0, 0, ARM_L);
            foreach (var x in new[] { -1.05f, 1.05f }) L.wheels.Add(U.Node("wheel_f", L.fg, x, 0.7f, HALF_WB));
            foreach (var x in new[] { -1.05f, 1.05f }) L.wheels.Add(U.Node("wheel_r", L.g, x, 0.7f, -HALF_WB));
            var model = Models.Instance("loader");
            if (model)
            {
                var rep = Models.Attach(model, new Dictionary<string, Transform> { { "frame_rear", L.g }, { "frame_front", L.fg }, { "arm", L.arm }, { "bucket", L.bucket }, { "plow", L.plow } }, L.wheels);
                L.plowCoupler = FindDeep(L.arm,"plow_coupler");
                L.cabInterior = FindDeep(L.g, "cab_interior"); L.steeringWheel = FindDeep(L.g, "steering_wheel"); L.joystick = FindDeep(L.g, "joystick");
                if(player)
                {
                    loader=L;
                    L.volvo=volvo&&FitVolvoLoader(L);
                    BindLoaderGauges();
                }
                if(player&&SNOW&&!L.volvo)L.volvoSnow.contact=new VolvoBucketContact(L.bucket,L.bucket,true);
                var shs = new System.Collections.Generic.HashSet<string>(); foreach (var r in L.g.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) shs.Add(m ? m.shader.name + (m.shader.isSupported ? "" : "(unsupported)") : "null");
                foreach (var r in L.fg.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) shs.Add(m ? m.shader.name + (m.shader.isSupported ? "" : "(unsupported)") : "null");
                Debug.Log("loader shaders: " + string.Join(", ", shs) + $" renderers {L.g.GetComponentsInChildren<Renderer>(true).Length + L.fg.GetComponentsInChildren<Renderer>(true).Length}");
                Debug.Log($"loader.glb: {rep.found.Count} parts used; missing {string.Join(", ", rep.missing)}; {string.Join("; ", rep.warn)}");
                Object.Destroy(model.gameObject);
            }
            else Debug.LogWarning("loader.glb missing: the loader has no body");
            // the load: a heap in the bucket, coloured by what is in it
            L.fillMat = Mats.New(new Color(0.6f, 0.5f, 0.4f), 0.95f);
            var mb = new MB(); mb.Sphere(1, 18, 8, 0, Mathf.PI / 2);
            L.fill = MB.Obj(mb.Mesh("load"), L.fillMat, L.bucket, "load").transform;
            L.fill.localPosition = new Vector3(0, -0.5f, 0.55f);
            L.plow.gameObject.SetActive(false);
            L.cap = BUCKET_CAP;
            L.x = x0; L.z = z0; L.tF = L.tR = L.yaw = yaw0; L.a = a0;
            L.y = supportAt(x0, z0);
            PoseLoader(L);
            L.prevEdge = L.bucket.TransformPoint(new Vector3(0, -0.57f, 1.2f));
            return L;
        }
        static Transform FindDeep(Transform t, string name)
        {
            foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (Models.BaseName(c.name) == name) return c;
            return null;
        }

        void PoseLoader() => PoseLoader(loader);
        void PoseLoader(Loader L)
        {
            L.g.SetPositionAndRotation(new Vector3(L.x, L.y, L.z), U.YXZ(-L.pitch, L.tR, L.rollR));
            L.fg.SetPositionAndRotation(new Vector3(L.x, L.y, L.z), U.YXZ(-L.pitch, L.tF, L.rollF));
            PoseLoaderArm(L);
            if(L.volvo&&L.steeringWheel)L.steeringWheel.localRotation=Quaternion.AngleAxis(L.phi*95,new Vector3(0,-.57f,.82f));
            if(L.joystick && L==loader)
            {
                var control=active=="loader" && IgnitionOn("loader")?lastInp:default;
                L.joystick.localRotation=Quaternion.Euler((control.down-control.up)*13,0,IsPlow(L.tool)?0:(control.curl-control.dump)*14);
                if(L.plowLever) L.plowLever.localRotation=Quaternion.Euler(0,0,IsPlow(L.tool)?(control.curl-control.dump)*19:0);
            }
            foreach (var w in L.wheels) w.localRotation = U.Rx(L.spin);
            L.falken?.Pose(L);
        }
        void setArm() => PoseLoaderArm(loader);
        void PoseLoaderArm(Loader L)
        {
            L.arm.localRotation = Rx(-L.a); L.bucket.localRotation = Rx(L.a - L.b);
            L.volvoLinkage?.Pose(L);L.volvoLegacyLinkage?.Pose(L);
            L.falken?.Pose(L);
            L.plow.localRotation = XYZ(L.a, L == loader ? plowAng : CoworkerBladeAngle, 0);
            if (L.plowCoupler) L.plowCoupler.gameObject.SetActive(IsPlow(L.tool));
            if (L == loader && loaderBlower) { loaderBlower.localRotation = Rx(L.a); loaderChute.localRotation = Ry(loaderChuteAngle); }
        }

        // wheel contact points, front frame first: FL(-x) FR(+x) RL RR, each (x, z, frameYaw)
        Vector3[] wheelSpots(float x, float z, float tF, float tR)
        {
            var o = new Vector3[4]; int q = 0;
            foreach (var (t, lz) in new[] { (tF, HALF_WB), (tR, -HALF_WB) })
            {
                float c = Mathf.Cos(t), s = Mathf.Sin(t);
                foreach (var lx in new[] { -1.05f, 1.05f }) o[q++] = new Vector3(x + c * lx + s * lz, z - s * lx + c * lz, t);
            }
            return o;
        }
        // Match the web version: soft snow compresses under the tyres; solid terrain still carries the machine.
        float supportAt(float x, float z) => SNOW ? snowTyreSupport(x, z) : heightAt(x, z);
        float[] wheelHeights(Vector3[] spots)
        {
            var o = new float[spots.Length];
            for (int i = 0; i < spots.Length; i++) { var p = spots[i]; float s = Mathf.Sin(p.z), c = Mathf.Cos(p.z); o[i] = Mathf.Max(supportAt(p.x, p.y), Mathf.Max(supportAt(p.x + s * 0.4f, p.y + c * 0.4f), supportAt(p.x - s * 0.4f, p.y - c * 0.4f))); }
            return o;
        }
        Vector2[] loaderPts(float x, float z, float tF, float tR) => new[] { new Vector2(x, z), new Vector2(x + Mathf.Sin(tF) * 1.7f, z + Mathf.Cos(tF) * 1.7f), new Vector2(x - Mathf.Sin(tR) * 1.7f, z - Mathf.Cos(tR) * 1.7f) };
        bool collides(float x, float z, float tF, float tR) { foreach (var p in loaderPts(x, z, tF, tR)) if (obstacleHit(p.x, p.y, 1.2f * jamR("loader"), "loader",false)) return true; return false; }

        public static float capSpeed(float v, float lo, float hi, float dt) => v > hi ? Mathf.Max(hi, v - 4 * dt) : v < lo ? Mathf.Min(lo, v + 4 * dt) : v;

        float updateLoader(Inp inp, float dt)
        {
            var L = loader; float l = HALF_WB;
            if(SNOW && IsPlow(L.tool)) RememberPlayerEdge();
            if(UsesVolvoSnowBucket(L))RememberVolvoBucket(L);
            float thr = inp.fwd - inp.back;
            float top = gearTop("loader") * (PIT ? driveFactor() : 1);
            if (L.tool == "blower") top = Mathf.Min(top, 2.25f);
            float maxF = top * (1 - L.load * (SNOW ? .028f : 0.8f / 5.5f)), maxR = Mathf.Min(3.2f, top);
            if(dryDriving) L.v=Mathf.MoveTowards(L.v,0,Mathf.Min(1.35f,dryTrackLoad*2.4f)*dt);
            float previousSpeed=L.v;
            if (thr != 0) L.v += thr * 4.2f * (dryDriving?Mathf.Clamp(1-dryTrackLoad*.65f,.62f,1):1) * dt; else L.v *= Mathf.Max(0, 1 - dt * 3);
            if (thr != 0 && Mathf.Sign(thr) != Mathf.Sign(L.v) && Mathf.Abs(L.v) > 0.1f) L.v += thr * 5 * dt;
            if(L.tool=="blower")
            {
                // Limit propulsion before it can push past the selected working speed.
                // If already over the limit after a downshift, let the loader decelerate smoothly.
                float upper=Mathf.Max(maxF,previousSpeed-4*dt);
                float lower=Mathf.Min(-maxR,previousSpeed+4*dt);
                L.v=Mathf.Clamp(L.v,lower,upper);
            }
            else L.v = capSpeed(L.v, -maxR, maxF, dt);
            if (Mathf.Abs(L.v) < 0.02f && thr == 0) L.v = 0;

            // centre-articulated kinematics: steering bends the frame at the pin; v is the front axle's speed
            float phiT = (inp.left - inp.right) * 0.7f;
            float phi = clamp(L.phi + clamp((phiT - L.phi) * 3, -0.75f, 0.75f) * dt, -0.7f, 0.7f);
            float tF = L.tF + (L.v * dt * Mathf.Sin(phi) + l * (phi - L.phi)) / (l * (1 + Mathf.Cos(phi)));
            float tR = tF - phi;
            float fax = L.x + Mathf.Sin(L.tF) * l + Mathf.Sin(tF) * L.v * dt, faz = L.z + Mathf.Cos(L.tF) * l + Mathf.Cos(tF) * L.v * dt;
            float nx = fax - Mathf.Sin(tF) * l, nzz = faz - Mathf.Cos(tF) * l;
            if (L.v != 0 || phi != L.phi)
            {
                bool Steep(float x,float z,float f,float r)
                {
                    var w=wheelHeights(wheelSpots(x,z,f,r));
                    float climb=(w[0]+w[1]-w[2]-w[3])*.5f;
                    return Mathf.Sign(L.v)*climb>2*l*.7f;
                }
                bool wasHit=collides(L.x,L.z,L.tF,L.tR);
                bool SoftHit(float x,float z,float f,float r)=>!wasHit&&collides(x,z,f,r);
                bool near=NearLoaderBoard(nx,nzz)||NearLoaderBoard(L.x,L.z);
                bool Blocked(float x,float z,float f,float r)
                {
                    if(near&&LoaderBoardBlocks(L,x,z,f,r))return true;
                    return L.tool=="wide_plow"&&WideBladeBlocked(x,z,f,false)&&!WideBladeBlocked(L.x,L.z,L.tF,false);
                }
                bool hardBoard=Blocked(nx,nzz,tF,tR);
                bool tooSteep=Steep(nx,nzz,tF,tR);
                bool hitL=!tooSteep&&SoftHit(nx,nzz,tF,tR);
                if(near&&hardBoard)
                {
                    // Preserve the tangential part of the attempted motion, not a full stop or rebound.
                    float sx=nx,sz=nzz,sf=tF,sr=tR,blend=-1;
                    void Try(float x,float z,float f,float r)
                    {
                        float score=(x-L.x)*(x-L.x)+(z-L.z)*(z-L.z)+.02f*Mathf.Abs(f-L.tF);
                        if(score>blend&&score>1e-9f&&!Blocked(x,z,f,r)&&!Steep(x,z,f,r)&&!SoftHit(x,z,f,r))
                        {sx=x;sz=z;sf=f;sr=r;blend=score;}
                    }
                    Try(nx,L.z,tF,tR);Try(L.x,nzz,tF,tR);
                    Try(nx,L.z,L.tF,L.tR);Try(L.x,nzz,L.tF,L.tR);
                    Try(L.x,L.z,tF,tR);
                    if(blend>=0)
                    {nx=sx;nzz=sz;tF=sf;tR=sr;phi=sf-sr;hardBoard=tooSteep=hitL=false;}
                }
                jamTick("loader",hitL,thr!=0||inp.left!=0||inp.right!=0,dt);
                if(hardBoard) L.v=0;
                else if(tooSteep||hitL) { if(L.v!=0)Sfx.Thump(.06f);L.v*=-.15f; }
                else
                {
                    L.spin+=Mathf.Sign(L.v)*hypot(nx-L.x,nzz-L.z)/.7f;
                    L.x=nx;L.z=nzz;L.tF=tF;L.tR=tR;L.phi=phi;
                }
            }
            L.yaw = L.tF;
            L.spots = wheelSpots(L.x, L.z, L.tF, L.tR);
            var hw = wheelHeights(L.spots);
            float hF = (hw[0] + hw[1]) / 2, hR = (hw[2] + hw[3]) / 2, ty = (hF + hR) / 2, tp = Mathf.Atan2(hF - hR, 2 * l), k = Mathf.Min(1, dt * 10);
            if (ty < L.y - 0.4f) { L.vy -= 9.8f * dt; L.y = Mathf.Max(ty, L.y + L.vy * dt); }
            else { if (L.vy < -4) Sfx.Thump(0.12f); L.vy = 0; L.y = lerp(L.y, ty, k); }
            L.pitch = lerp(L.pitch, tp, k);
            L.rollF = lerp(L.rollF, Mathf.Atan2(hw[1] - hw[0], 2.1f), k);
            L.rollR = lerp(L.rollR, Mathf.Atan2(hw[3] - hw[2], 2.1f), k);
            float previousA=L.a,previousB=L.b;
            L.a = clamp(L.a + (inp.up * (inp.up > 0 && PIT ? liftFactor() : 1) - inp.down) * 0.55f * dt, IsPlow(L.tool) || L.tool == "blower" ? -0.63f : -0.72f, 0.95f);
            if (IsPlow(L.tool)) plowAng = clamp(plowAng + (inp.curl - inp.dump) * 0.8f * dt, -0.6f, 0.6f); // J swings snow left, L right
            else if (L.tool == "blower") loaderChuteAngle = clamp(loaderChuteAngle + (inp.curl - inp.dump) * 1.6f * dt, -2.6f, 2.6f);
            else L.b = clamp(L.b + (inp.curl - inp.dump) * 1.15f * dt, -1.15f, 0.95f);
            if(L.tool=="bucket" && NearLoaderBoard(L.x,L.z) && (L.a!=previousA || L.b!=previousB) && LoaderRinkBucketHit(L.x,L.z,L.tF,L.a,L.b))
            { L.a=previousA; L.b=previousB; }
            PoseLoader();
            if(UsesVolvoSnowBucket(L)){RefreshVolvoSnowFill();return Mathf.Abs(thr);}
            float salt = SNOW && L.tool=="bucket" ? bucketSalt : 0;
            float f = (L.load + salt) / L.cap;
            L.fill.gameObject.SetActive(f > 0.01f);
            if (f > 0.01f) { L.fillMat.SetColor("_BaseColor", SNOW ? (salt>.001f?Hex(0xdce7e2).linear:SnowLoadColor) : mixColor(L.mix)); L.fill.localScale = new Vector3(1.2f, 0.35f + 0.55f * f, 0.5f + 0.2f * f); L.fill.localPosition = new Vector3(0, -0.6f + 0.25f * f, 0.6f); }
            return Mathf.Abs(thr);
        }

        // the bucket on the ground floats over bumps; raising the boom lifts it off and holds it there
        static readonly Color SnowLoadColor = new Color(.90f,.95f,1f).linear;
        float floatOnGround(System.Func<float> gap, float lo, Inp inp, ref bool floating)
        {
            var L = loader;
            if (inp.up > 0) floating = false;
            float u = gap();
            if (u > -0.03f) floating = true;
            for (int it = 0; u > 0.015f && it < 60 && L.a < 0.95f; it++) { L.a = Mathf.Min(0.95f, L.a + 0.01f); setArm(); u = gap(); }
            if (floating && inp.up == 0) for (int it = 0; u < -0.02f && it < 60 && L.a > lo; it++) { L.a = Mathf.Max(lo, L.a - 0.005f); setArm(); u = gap(); }
            return u;
        }

        static readonly Vector3[] BUCKET_UNDER = { new Vector3(-1.25f, -0.59f, 0), new Vector3(1.25f, -0.59f, 0), new Vector3(-1.25f, -0.59f, 1.25f), new Vector3(1.25f, -0.59f, 1.25f), new Vector3(0, -0.57f, 1.3f), new Vector3(-1.25f, 0.47f, -0.05f), new Vector3(1.25f, 0.47f, -0.05f) };
        struct Cell { public int k; public float x, z, lx, ex; }
        ref bool snowDumpArmed=>ref loader.rig.snowDumpArmed;
        readonly List<Cell> cells = new List<Cell>(), snowPushed = new List<Cell>();

        // The bucket's edge cuts into what is above its floor and fills it; a full bucket, or one pushed sideways
        // or backwards, dozes the extra ahead of (or behind) it. Tipped forward, it pours its load out as clumps.
        // Returns true when the bucket is pressed into the ground and can't move further (the hydraulics stall).
        bool bucketWork(float dt, bool hydMoved, bool curling, Inp inp)
        {
            var L = loader; var B = L.bucket;
            if(UsesVolvoSnowBucket(L))return WorkVolvoSnow(dt,inp);
            float priorA=L.a;
            floatOnGround(() => { float u = -1e9f; foreach (var p in BUCKET_UNDER) { var w = B.TransformPoint(p); u = Mathf.Max(u, sampleAt(hMin, w.x, w.z) - w.y); } return u; }, -0.72f, inp, ref L.bucketFloat);
            if(L.a!=priorA && NearLoaderBoard(L.x,L.z) && LoaderRinkBucketHit(L.x,L.z,L.tF,L.a,L.b)) { L.a=priorA; setArm(); }
            if(SNOW)
            {
                if(inp.dump>.05f) snowDumpArmed=true;
                if(inp.curl>.05f || L.b>=-.35f && inp.dump<=.05f || L.load<=0 && inp.dump<=.05f) snowDumpArmed=false;
            }
            bool tipped = L.b < -0.35f;
            bool dumping = tipped && (!SNOW || snowDumpArmed);
            Vector3 n = B.TransformDirection(Vector3.up), f = B.TransformDirection(Vector3.forward);
            Vector3 p0 = B.TransformPoint(new Vector3(0, -0.59f, 0)), bk = B.TransformPoint(new Vector3(0, -0.59f, -0.1f)), edge = B.TransformPoint(new Vector3(0, -0.57f, 1.2f));
            var ev = (edge - L.prevEdge) / dt; L.prevEdge = edge;
            float pushed = 0;
            if (n.y > 0.35f)
            {
                var inv = B.worldToLocalMatrix;
                float front = SNOW && L.v > .2f ? 1.22f + CS*.8f : 1.22f;
                float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f;
                foreach (var c in new[] { new Vector2(-1.25f, 0), new Vector2(1.25f, 0), new Vector2(-1.25f, front), new Vector2(1.25f, front) })
                { var w = B.TransformPoint(new Vector3(c.x, -0.59f, c.y)); x0 = Mathf.Min(x0, w.x); x1 = Mathf.Max(x1, w.x); z0 = Mathf.Min(z0, w.z); z1 = Mathf.Max(z1, w.z); }
                int i0 = clamp(Mathf.FloorToInt((x0 + HALF) / CS), 3, N - 3), i1 = clamp(Mathf.CeilToInt((x1 + HALF) / CS), 3, N - 3);
                int j0 = clamp(Mathf.FloorToInt((z0 + HALF) / CS), 3, N - 3), j1 = clamp(Mathf.CeilToInt((z1 + HALF) / CS), 3, N - 3);
                cells.Clear(); float pen = 0;
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                    {
                        int k = j * ROW + i; float x = wx(i), z = wz(j);
                        if (SNOW && (kind[k] >= 7 || CrossesRinkBoard(L.x, L.z, x, z))) continue;
                        float yb = p0.y - (n.x * (x - p0.x) + n.z * (z - p0.z)) / n.y;
                        if (h[k] <= yb - 0.3f) continue;
                        var l = inv.MultiplyPoint3x4(new Vector3(x, yb, z));
                        if (Mathf.Abs(l.x) > 1.25f || l.z < -0.1f || l.z > front) continue;
                        tufts?.Hide(k); // grass under the bucket is flattened, not left poking up through it
                        if (h[k] <= yb || l.z < 0) continue;
                        float ex = h[k] - Mathf.Max(yb, hMin[k]);
                        if (ex <= 0) continue;
                        cells.Add(new Cell { k = k, x = x, z = z, lx = l.x, ex = ex }); pen = Mathf.Max(pen, ex);
                    }
                float along = Vector3.Dot(ev, f); // how fast the lip moves the way the mouth faces
                bool cutting = (!SNOW || (L.v >= -.05f && inp.back<=.01f)) && !tipped && (!SNOW || bucketSalt<=.001f) && L.load < L.cap && (along > 0.12f || (curling && pen > 0.02f));
                bool driving = Mathf.Abs(L.v) > 0.2f;
                if (SNOW) cells.Sort((a, b) => ((b.x - a.x) * f.x + (b.z - a.z) * f.z).CompareTo(0f));
                if (!SNOW && !cutting && hydMoved && !driving && pen > 0.06f && pen > L.lastPen + 0.002f) return true;
                L.lastPen = pen;
                float hx = Mathf.Sin(L.yaw), hz = Mathf.Cos(L.yaw), rx = Mathf.Cos(L.yaw), rz = -Mathf.Sin(L.yaw);
                bool back = L.v < -0.05f;
                snowPushed.Clear();
                foreach (var C in cells)
                {
                    float excess = C.ex; int k = C.k;
                    if (cutting)
                    {
                        float take = Mathf.Min(excess, (L.cap - L.load) / A);
                        h[k] -= take; L.load += take * A; if (!SNOW) L.mix[mat[k]] += take * A; Sfx.scoop += take * A; excess -= take; disturb(k);
                    }
                    if (SNOW)
                    {
                        if (driving && excess > .001f)
                        {
                            // A full bucket still presents a solid face: displace this layer now, not after the lip passes.
                            float take = excess;
                            h[k] -= take; disturb(k);
                            var cut = C; cut.ex = take * A; snowPushed.Add(cut);
                            pushed += cut.ex; Sfx.push += cut.ex;
                        }
                        continue;
                    }
                    // a thin skin of loose stuff the bucket has settled into is shoved aside even standing still
                    if (excess > 0.001f && (cutting || driving || C.ex < 0.08f))
                    {
                        h[k] -= excess; disturb(k);
                        int em = mat[k];
                        if (!back) pushTo(C.x, C.z, edge.x + rx * C.lx + hx * 0.55f, edge.z + rz * C.lx + hz * 0.55f, excess * A, em);
                        else pushTo(C.x, C.z, bk.x + rx * C.lx - hx * 0.45f, bk.z + rz * C.lx - hz * 0.45f, excess * A, em);
                        pushed += excess * A; Sfx.push += excess * A;
                    }
                }
                var tip = back ? bk : edge;
                float gap = (CS * 2.15f + .18f) * (back ? -1 : 1);
                foreach (var C in snowPushed)
                {
                    float x=tip.x+rx*C.lx+hx*gap, z=tip.z+rz*C.lx+hz*gap;
                    if(back) DepositSnowWithCapacity(C.x,C.z,x,z,C.ex);
                    else pushTo(C.x,C.z,x,z,C.ex,-1);
                }
            }
            if (pushed > 0.02f) L.v *= SNOW ? Mathf.Max(.992f, 1 / (1 + pushed * .04f)) : 1 / (1 + pushed * 6);
            if (dumping && L.load > 0)
            {
                float rate = clamp((-L.b - 0.35f) / 0.45f, 0.15f, 1) * 2.6f;
                if (SNOW && parts.Count >= MAXP) return false;
                float vol = Mathf.Min(L.load, rate * dt); var pick = SNOW ? null : drawMix(L.mix, L.load, vol);
                if(!SNOW) L.load-=vol;
                int cnt = SNOW ? Mathf.Min(MAXP-parts.Count, Mathf.Max(1, Mathf.CeilToInt(vol/.014f))) : Mathf.Max(1, Mathf.RoundToInt(vol / .004f));
                bool nearBoard=NearLoaderBoard(L.x,L.z);
                for (int q = 0; q < cnt && parts.Count < MAXP; q++)
                {
                    float acrossWidth=(rnd()-.5f)*2.2f;
                    var w=nearBoard ? B.TransformPoint(new Vector3(acrossWidth,-.55f,1.26f)) :
                        B.TransformPoint(new Vector3(acrossWidth,-.5f+rnd()*.4f,1.15f+rnd()*.15f));
                    if(nearBoard && BoardVolumeHit(new Vector3(L.x,w.y,L.z),w)) continue;
                    bool across=nearBoard && CrossesRinkBoard(L.x,L.z,w.x,w.z);
                    // At a board, snow falls straight from the physical steel lip. No throw assist.
                    var velocity=nearBoard?Vector3.zero:new Vector3(ev.x*.6f+(rnd()-.5f)*.6f,Mathf.Min(ev.y,0)*.5f,ev.z*.6f+(rnd()-.5f)*.6f);
                    if(SNOW) L.load-=vol/cnt;
                    parts.Add(new Clump { p=w, v=velocity, vol=vol/cnt, r=rnd()*6, m=SNOW?-1:pick(), snowSource=across?new Vector2(w.x,w.z):new Vector2(L.x,L.z), snowMachine=SNOW?2:0, rinkBoardFlight=across,loaderOwner=L });
                }
                if(SNOW) L.load=Mathf.Max(0,L.load);
            }
            return false;
        }

        // take vol out of a load evenly; returns a picker that draws a material for each clump in the same proportions
        System.Func<int> drawMix(float[] mix, float load, float vol)
        {
            if (load <= 0) return () => MIXED;
            var w = new float[mix.Length];
            for (int i = 0; i < mix.Length; i++) { w[i] = mix[i] / load; mix[i] = Mathf.Max(0, mix[i] - vol * w[i]); }
            return () => { float r = rnd(); int i = 1; for (; i < w.Length - 1; i++) { r -= w[i]; if (r <= 0) break; } return i; };
        }
        Color mixColor(float[] mix)
        {
            float tot = 0; var c = new Color(0, 0, 0, 1);
            for (int i = 1; i < mix.Length; i++) if (mix[i] > 0) { c.r += MAT_COL[i].r * mix[i]; c.g += MAT_COL[i].g * mix[i]; c.b += MAT_COL[i].b * mix[i]; tot += mix[i]; }
            return tot > 0 ? new Color(c.r / tot, c.g / tot, c.b / tot, 1) : MAT_COL[MIXED];
        }
    }
}
