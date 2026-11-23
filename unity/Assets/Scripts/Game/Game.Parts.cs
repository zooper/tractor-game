using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Backlot.U;

namespace Backlot
{
    // Clumps of material in the air: poured from a bucket, they fall, and where they land they become ground
    // again (or a truck's load, or a plant's feed). Drawn as instanced little rocks in each one's material colour.
    public partial class Game
    {
        public class Clump { public Vector3 p, v, birth; public float vol, r; public int m, snowMachine; public Vector2 snowSource; public int bucketSpillSide; public bool rinkBoardFlight,volvoGravity; public Loader loaderOwner; }
        public readonly List<Clump> parts = new List<Clump>();
        public const int MAXP = 2400;
        Mesh clumpMesh; Material clumpMat;
        readonly Matrix4x4[] clumpM = new Matrix4x4[1023];
        readonly Vector4[] clumpC = new Vector4[1023];
        MaterialPropertyBlock clumpMpb;
        public float moved; // cubic metres moved this session (for the stats)

        void BuildClumps()
        {
            var mb = new MB(); mb.Sphere(0.11f, 6, 4); // three.js used a dodecahedron of 0.11 m; a low-poly ball reads the same
            clumpMesh = mb.Mesh("clump");
            clumpMat = Mats.New(Color.white, 0.95f); clumpMat.EnableKeyword("_INSTCOLOR"); clumpMat.enableInstancing = true;
            clumpMpb = new MaterialPropertyBlock();
        }

        struct SnowGrain { public Vector3 p,v; public float life,size; }
        readonly List<SnowGrain> plume = new(2048);
        uint plumeSeed=91531;
        float PlumeRandom()
        {
            plumeSeed^=plumeSeed<<13; plumeSeed^=plumeSeed>>17; plumeSeed^=plumeSeed<<5;
            return (plumeSeed&65535)/65535f;
        }
        void AddSnowPlume(Clump packet)
        {
            // Visual only: use a separate RNG, and leave the original material packet and its landing unchanged.
            int count=Mathf.Clamp(Mathf.CeilToInt(packet.vol*1150),6,27);
            for(int i=0;i<count && plume.Count<3000;i++)
            {
                var scatter=new Vector3(PlumeRandom()-.5f,PlumeRandom()-.5f,PlumeRandom()-.5f);
                plume.Add(new SnowGrain{p=packet.p+scatter*.075f,v=packet.v*(.81f+PlumeRandom()*.36f)+scatter*2.4f,
                    life=.64f+PlumeRandom()*.74f,size=.045f+PlumeRandom()*.092f});
            }
        }
        void AddDryOverflow(Vector3 position,Vector3 velocity,float volume)
        {
            int count=Mathf.Clamp(Mathf.CeilToInt(volume*350),1,21);
            for(int i=0;i<count&&plume.Count<3000;i++)
            {
                var scatter=new Vector3(PlumeRandom()-.5f,PlumeRandom()-.5f,PlumeRandom()-.5f);
                plume.Add(new SnowGrain{p=position+Vector3.up*.18f+scatter*.12f,v=velocity+scatter*1.4f,life=.40f+PlumeRandom()*.35f,size=.035f+PlumeRandom()*.065f});
            }
        }
        internal int SnowPlumeCount => plume.Count;
        void ShowBladeRoll(BladeFlow blade,Vector3 a,Vector3 b,Vector3 tip,Vector3 side,Vector3 forward,float pace,float volume)
        {
            // Cosmetic only: all displaced snow has already gone into the terrain windrow.
            blade.visualCredit=Mathf.Min(65,blade.visualCredit+volume*Mathf.Lerp(77,170,pace));
            int count=Mathf.Min(24,(int)blade.visualCredit);blade.visualCredit-=count;
            for(int n=0;n<count && plume.Count<3000;n++)
            {
                float u=PlumeRandom();var p=Vector3.Lerp(tip,Vector3.Distance(tip,a)<.01f?b:a,u*u*.66f);
                p.y=Mathf.Max(p.y+.16f,heightAt(p.x,p.z)+.07f);
                var v=side*(Mathf.Lerp(1.3f,4.7f,pace)*(.72f+PlumeRandom()*.52f))+forward*.4f;
                v.y=.8f+pace*.9f+PlumeRandom()*1.25f;
                plume.Add(new SnowGrain{p=p,v=v,life=.55f+pace*.3f,size=.048f+PlumeRandom()*.09f});
            }
        }
        void DrawSnowPlume(float dt,RenderParams rp)
        {
            for(int i=plume.Count-1;i>=0;i--)
            {
                var p=plume[i]; p.life-=dt;
                if(p.life<=0 || p.p.y<heightAt(p.p.x,p.p.z)) { plume[i]=plume[plume.Count-1]; plume.RemoveAt(plume.Count-1); continue; }
                var prev=p.p;
                p.v.y-=dt*8; p.p+=p.v*dt;
                if(VILLAGE&&RinkBoardCrossing(prev.x,prev.z,p.p.x,p.p.z,prev.y,p.p.y,RinkBoardTop+p.size*.5f))
                {p.p.x=prev.x;p.p.z=prev.z;p.v.x=p.v.z=0;}
                plume[i]=p;
            }
            rp.shadowCastingMode=ShadowCastingMode.Off;
            for(int start=0;start<plume.Count;start+=1023)
            {
                int count=Mathf.Min(1023,plume.Count-start);
                for(int i=0;i<count;i++)
                {
                    var p=plume[start+i];
                    clumpM[i]=Matrix4x4.TRS(p.p,Quaternion.identity,Vector3.one*(p.size*Mathf.Min(1,p.life*9)));
                    clumpC[i]=Hex(0xeaf4fc).linear;
                }
                clumpMpb.SetVectorArray("_InstColor",clumpC);
                Graphics.RenderMeshInstanced(rp,clumpMesh,0,clumpM,count);
            }
        }
        void UpdateClumps(float dt,bool draw=true)
        {
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var P = parts[i];
                var prev=P.p;
                P.v.y -= 9.8f * dt;
                var next=P.p+P.v*dt;
                if(P.volvoGravity&&P.loaderOwner?.volvoSnow.contact!=null)
                    next=ContainVolvoFlight(P,next);
                P.p=next;P.r+=dt*5;
                // Split the ground-deposit path at each actual airborne crossing. The
                // chute origin must not veto a landing after the packet clears the cap.
                if(VILLAGE && P.snowMachine is 1 or 2 or 3 && CrossesRinkBoard(prev.x,prev.z,P.p.x,P.p.z))
                {
                    if(RinkBoardCrossing(prev.x,prev.z,P.p.x,P.p.z,prev.y,P.p.y,RinkBoardTop+.04f))
                    {
                        // The stream hits the solid face and falls on the approach side.
                        P.p.x=prev.x;P.p.z=prev.z;P.v.x=P.v.z=0;
                    }
                    P.rinkBoardFlight=true;
                    P.snowSource=new Vector2(P.p.x,P.p.z);
                }
                if (CatchClump(P)) { parts.RemoveAt(i); continue; }
                float gy = heightAt(P.p.x, P.p.z);
                if (P.p.y <= gy)
                {
                    if (P.vol > 0)
                    {
                        if(P.snowMachine==3) DepositMountedBlowerSnow(P);
                        else if(P.volvoGravity&&!P.rinkBoardFlight)DepositVolvoLanding(P);
                        else if(P.rinkBoardFlight) DepositSnowWithCapacity(P.p.x,P.p.z,P.p.x,P.p.z,P.vol);
                        else if (P.m == -1) pushTo(P.snowSource.x,P.snowSource.y,P.p.x,P.p.z,P.vol,-1);
                        else depositAt(P.p.x,P.p.z,P.vol,P.m);
                    }
                    moved += P.vol; Sfx.ground += P.vol;
                    parts.RemoveAt(i);
                }
            }
            if(draw) DrawClumps(dt);
        }
        void DrawClumps(float dt)
        {
            // draw, in batches of up to 1023
            var rp = new RenderParams(clumpMat) { shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, matProps = clumpMpb };
            for (int pass = 0; pass < (SNOW ? 2 : 1); pass++)
            for (int s = 0; s < parts.Count; s += 1023)
            {
                int count = Mathf.Min(1023, parts.Count - s), n=0;
                for (int q = 0; q < count; q++)
                {
                    var P = parts[s + q];
                    bool snow=P.m<0;
                    if (snow!=(pass==1)) continue;
                    float scale=snow? .26f+.19f*Mathf.Sin(P.r*3.1f)*Mathf.Sin(P.r*3.1f) : 1;
                    if(P.volvoGravity)scale=Mathf.Min(scale,.16f);
                    if (P.snowMachine == 1 || P.snowMachine == 3) continue; // Their mass travels invisibly behind the fine plume.
                    clumpM[n] = Matrix4x4.TRS(P.p, U.XYZ(P.r, P.r * 0.7f, 0), Vector3.one*scale);
                    clumpC[n++] = snow ? Hex(0xebf4fa).linear : MAT_COL[P.m < MAT_COL.Length ? P.m : MIXED];
                }
                if(n==0) continue;
                rp.shadowCastingMode=pass==1?ShadowCastingMode.Off:ShadowCastingMode.On;
                clumpMpb.SetVectorArray("_InstColor", clumpC);
                Graphics.RenderMeshInstanced(rp, clumpMesh, 0, clumpM, n);
            }
            if(plume.Count>0) DrawSnowPlume(dt,rp);
        }
    }
}
