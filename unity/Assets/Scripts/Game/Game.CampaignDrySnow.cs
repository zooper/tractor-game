using System.Collections.Generic;
using Backlot.DrySnow;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        // Register four fine columns per axis to each campaign column. The map remains
        // authoritative for jobs, precipitation, other tools and terrain rendering.
        const int DrySubdivision=4, DrySpan=20, DryFine=DrySpan*DrySubdivision;
        internal sealed class DryPatch
        {
            public SnowGridSimulation Grid;
            public SnowGridSimulation.Carry SavedCarry;
            public readonly float[] Published=new float[DrySpan*DrySpan];
            public readonly bool[] Open=new bool[DrySpan*DrySpan];
            public readonly float[] Packed=new float[DrySpan*DrySpan];
            public int I,J;
            public bool MayOccupy(int k)=>Open[(k/DryFine/DrySubdivision)*DrySpan+k%DryFine/DrySubdivision];
            public bool Contains(int i,int j)=>Grid!=null&&(uint)(i-I)<DrySpan&&(uint)(j-J)<DrySpan;
        }
        DryPatch dryPlayer=>loader.rig.dry;
        readonly DryPatch dryHelper=new();
        SnowPhysicsConfig dryMaterial;
        readonly Dictionary<int,float> dryPack=new();
        bool dryDriving,dryLift;
        float dryThrottle,dryTrackLoad;
        float dryPackedDepth(int k)=>dryPack.TryGetValue(k,out float d)?Mathf.Clamp(d,0,Mathf.Max(0,h[k]-hMin[k])):0;
        int DryMapIndex(DryPatch patch,int x,int z)=>idx(patch.I+x,patch.J+z);
        bool UsingCampaignDryPlow=>SNOW&&active=="loader"&&!RinkService&&IsPlow(loader.tool);

        void FixedUpdate()
        {
            if(!ready||!SNOW)return;
            long probe=FrameProbe.Begin();
            UpdateCoworker(Time.fixedDeltaTime);
            if(parkedLoader!=null)SettleDryPatch(parkedLoader.rig.dry,parkedLoader,Time.fixedDeltaTime);
            if(!UsingCampaignDryPlow)
            {
                dryThrottle=dryTrackLoad=0;dryLift=false;
                SettleDryPatch(dryPlayer,loader,Time.fixedDeltaTime);
            }
            else StepCampaignDryPlow(IgnitionOn(active)?Inp.Read(this):default,Time.fixedDeltaTime);
            FrameProbe.End(FrameProbe.Slot.Fixed,probe);
        }

        void StepCampaignDryPlow(Inp input,float dt)
        {
            var patch=dryPlayer;
            EnsureDryGrid(patch,loader);ReadDryTerrain(patch);
            if(bladeDirection!=0)
            {
                // Older saves carry blade bands in loose-volume units. Land them once.
                DropBladeSnow();ReadDryTerrain(patch);
            }
            float arm=loader.a;
            dryDriving=true;
            try { dryThrottle=updateLoader(input,dt);plowWork(dt,input); }
            finally { dryDriving=false; }
            dryLift=loader.a!=arm;
            dryTrackLoad=WorkDryTires(patch,loader,Mathf.Abs(input.fwd-input.back),dt);
            bool settle=Mathf.Abs(loader.v)<.06f||input.up>0;
            patch.Grid.Step(dt,2,settle);
            PublishDryTerrain(patch);
        }

        void EnsureDryGrid(DryPatch patch,Loader machine)
        {
            int i=Mathf.Clamp(Mathf.RoundToInt((machine.x+HALF)/CS)-DrySpan/2,1,N-DrySpan);
            int j=Mathf.Clamp(Mathf.RoundToInt((machine.z+HALF)/CS)-DrySpan/2,1,N-DrySpan);
            if(patch.Grid!=null&&Mathf.Abs(i-patch.I)<4&&Mathf.Abs(j-patch.J)<4)return;
            var old=patch.Grid;int oi=patch.I,oj=patch.J;
            if(old!=null)ReadDryTerrain(patch);
            float step=CS/DrySubdivision;
            if(!dryMaterial)dryMaterial=ScriptableObject.CreateInstance<SnowPhysicsConfig>();
            patch.I=i;patch.J=j;
            patch.Grid=new SnowGridSimulation(DryFine,DryFine,new Vector3(wx(i)-CS*.5f,0,wz(j)-CS*.5f),dryMaterial,cellSize:step);
            patch.Grid.CanOccupy=patch.MayOccupy;
            patch.Grid.CanTransfer=DryMayTransfer;
            for(int z=0;z<DrySpan;z++)for(int x=0;x<DrySpan;x++)
            {
                int k=DryMapIndex(patch,x,z),slot=z*DrySpan+x;
                patch.Published[slot]=h[k];patch.Open[slot]=kind[k]<7;
                float packed=patch.Packed[slot]=dryPackedDepth(k),loose=Mathf.Max(0,h[k]-hMin[k]-packed);
                int px=i+x-oi,pz=j+z-oj;
                for(int dz=0;dz<DrySubdivision;dz++)for(int dx=0;dx<DrySubdivision;dx++)
                {
                    int q=patch.Grid.Index(x*DrySubdivision+dx,z*DrySubdivision+dz);
                    patch.Grid.Cells[q]=old!=null&&(uint)px<DrySpan&&(uint)pz<DrySpan
                        ?old.Cells[old.Index(px*DrySubdivision+dx,pz*DrySubdivision+dz)]
                        :new SnowCell{baseGroundHeight=hMin[k],looseDepth=loose,compactedDepth=packed,compactionRatio=packed/Mathf.Max(.000001f,loose+packed)};
                }
            }
            patch.Grid.RestoreCarry(old?.CaptureCarry()??patch.SavedCarry);patch.SavedCarry=null;
        }
        bool DryMayTransfer(Vector3 a,Vector3 b)=>!VILLAGE||!CrossesRinkBoard(a.x,a.z,b.x,b.z);
        bool DryActivePair(int i,int j,int ni,int nj)=>(UsingCampaignDryPlow&&dryPlayer.Contains(i,j)&&dryPlayer.Contains(ni,nj)) ||
            (CoworkerBeaconRequired&&dryHelper.Contains(i,j)&&dryHelper.Contains(ni,nj));
        void ClampInactiveDryPack(int k)
        {
            if(dryPlayer.Contains(k%ROW,k/ROW)||dryHelper.Contains(k%ROW,k/ROW)||!dryPack.TryGetValue(k,out float packed))return;
            float depth=Mathf.Max(0,h[k]-hMin[k]);
            if(depth==0)dryPack.Remove(k);else if(depth<packed)dryPack[k]=depth;
        }

        void ReadDryTerrain(DryPatch patch)
        {
            for(int z=0;z<DrySpan;z++)for(int x=0;x<DrySpan;x++)
            {
                int slot=z*DrySpan+x,k=DryMapIndex(patch,x,z);
                float delta=h[k]-patch.Published[slot];
                float prevPack=patch.Packed[slot],packed=dryPackedDepth(k);
                if(delta==0&&packed==prevPack)continue;
                float target=Mathf.Max(0,h[k]-hMin[k]),old=Mathf.Max(0,patch.Published[slot]-hMin[k]);
                float loose=Mathf.Max(0,old-prevPack),wantedLoose=Mathf.Max(0,target-packed);
                // Another patch may have changed density without changing surface height.
                float addLoose=Mathf.Max(0,wantedLoose-loose);
                float looseScale=loose>1e-7f?Mathf.Min(1,wantedLoose/loose):0;
                float packedScale=prevPack>1e-7f?Mathf.Min(1,packed/prevPack):0;
                float addPacked=Mathf.Max(0,packed-prevPack);
                for(int dz=0;dz<DrySubdivision;dz++)for(int dx=0;dx<DrySubdivision;dx++)
                {
                    ref var c=ref patch.Grid.Cells[patch.Grid.Index(x*DrySubdivision+dx,z*DrySubdivision+dz)];
                    c.looseDepth=c.looseDepth*looseScale+addLoose;
                    c.compactedDepth=c.compactedDepth*packedScale+addPacked;
                    c.compactionRatio=c.compactedDepth/Mathf.Max(1e-7f,c.looseDepth+c.compactedDepth);
                }
                patch.Published[slot]=h[k];patch.Packed[slot]=packed;
            }
        }
        void PublishDryTerrain(DryPatch patch)
        {
            const float scale=1f/(DrySubdivision*DrySubdivision);
            for(int z=0;z<DrySpan;z++)for(int x=0;x<DrySpan;x++)
            {
                int k=DryMapIndex(patch,x,z),slot=z*DrySpan+x;
                if(!patch.Open[slot])continue;
                float loose=0,packed=0;
                for(int dz=0;dz<DrySubdivision;dz++)for(int dx=0;dx<DrySubdivision;dx++)
                {
                    var cell=patch.Grid.Cells[patch.Grid.Index(x*DrySubdivision+dx,z*DrySubdivision+dz)];
                    loose+=cell.looseDepth;packed+=cell.compactedDepth;
                }
                packed*=scale;patch.Packed[slot]=packed;
                if(packed>0)dryPack[k]=packed;else dryPack.Remove(k);
                float y=hMin[k]+loose*scale+packed;
                if(Mathf.Abs(y-h[k])<.000002f)continue;
                patch.Published[slot]=h[k]=y;disturb(k);
            }
        }
        void SettleDryPatch(DryPatch patch,Loader machine,float dt)
        {
            if(!(patch.Grid?.HasCarry??false)&&patch.SavedCarry==null)return;
            EnsureDryGrid(patch,machine);ReadDryTerrain(patch);
            patch.Grid.Step(dt,2,true);PublishDryTerrain(patch);
        }
        void ShowDrySpray(SnowGridSimulation grid)
        {
            if(grid.LastSprayKg>0)AddDryOverflow(grid.LastOutlet,grid.LastLaunchVelocity,grid.LastSprayKg/dryMaterial.looseDensityKgM3);
        }
        void MarkHelperContact(int k)
        {
            int map=DryMapIndex(dryHelper,k%DryFine/DrySubdivision,k/DryFine/DrySubdivision);
            if(assignedCoworkerCells.Contains(map))servicedCoworkerCells.Add(map);
        }
        void SweepHelperDryBlade(Vector3 a,Vector3 b,float dt)
        {
            var L=coworker;var patch=dryHelper;var blade=coworkerBlade;
            if(L.v<=.05f)return;
            EnsureDryGrid(patch,L);ReadDryTerrain(patch);
            if(blade.direction!=0){DropBladeSnow(L,blade);ReadDryTerrain(patch);}
            var forward=new Vector3(Mathf.Sin(L.yaw),0,Mathf.Cos(L.yaw));
            TouchSnowStakes(a,b,forward,L.v,dt);
            var grid=patch.Grid;
            grid.FloatingClearance=.27f;grid.OutletExtension=.85f;
            grid.OnClearContact??=MarkHelperContact;
            var state=new BladeState{worldPos=new Vector3(L.x,0,L.z),widthM=Vector3.Distance(a,b),heightM=.76f,
                yawAngleDeg=CoworkerBladeAngle*Mathf.Rad2Deg,worldRot=L.plow.rotation,attackAngleDeg=65,velocity=forward*L.v};
            // Keep the surveyed front contact reach used by the helper's route.
            var reach=L.plow.TransformDirection(Vector3.forward);reach.y=0;reach.Normalize();
            // Half a campaign sample of overlap avoids skipping coarse road-cell corners through turns.
            var lateral=(b-a).normalized*.22f;
            grid.SweepBlade(blade.previousA-reach*.10f-lateral,blade.previousB-reach*.10f+lateral,
                a+reach*.70f-lateral,b+reach*.70f+lateral,ref state,dt);
            coworkerWork+=grid.LastCutKg/dryMaterial.looseDensityKgM3;
            ShowDrySpray(grid);
            L.spots=wheelSpots(L.x,L.z,L.tF,L.tR);WorkDryTires(patch,L,1,dt);
            grid.Step(dt,2);PublishDryTerrain(patch);
        }
        void SweepCampaignDryBlade(Vector3 a,Vector3 b,float dt,bool backDrag)
        {
            var oldA=playerBlade.previousA;var oldB=playerBlade.previousB;
            Vector3 motion=(a+b-oldA-oldB)*.5f;motion.y=0;
            var forward=new Vector3(Mathf.Sin(loader.tF),0,Mathf.Cos(loader.tF));
            if(!playerBlade.hasEdge||motion.sqrMagnitude<1e-7f||loader.v<=.05f&&!backDrag)return;
            TouchSnowStakes(a,b,backDrag?-forward:forward,loader.v,dt);
            if(playerBlade.rest){a.y-=.027f;b.y-=.027f;oldA.y-=.027f;oldB.y-=.027f;}
            var grid=dryPlayer.Grid;
            grid.OutletExtension=backDrag?1.45f:.55f+Mathf.Clamp01((Mathf.Abs(loader.v)-2)/4)*.65f;
            var state=new BladeState{worldPos=new Vector3(loader.x,0,loader.z),widthM=Vector3.Distance(a,b),heightM=.76f,attackAngleDeg=65,
                yawAngleDeg=plowAng*Mathf.Rad2Deg,worldRot=loader.plow.rotation,velocity=motion/dt};
            var reaction=grid.SweepBlade(oldA,oldB,a,b,ref state,dt,backDrag);
            float cut=grid.LastCutKg/dryMaterial.looseDensityKgM3;moved+=cut;Sfx.push+=cut;
            const float mass=6100;
            float opposing=Mathf.Max(0,-Vector3.Dot(reaction,motion.normalized));
            loader.v=Mathf.MoveTowards(loader.v,0,Mathf.Min(3.65f,opposing/mass)*dt);
            // Keep longitudinal resistance, but do not steer the machine for the driver.
            ShowDrySpray(grid);
        }
        float WorkDryTires(DryPatch patch,Loader machine,float throttle,float dt)
        {
            float load=0;
            if(machine.spots==null||throttle+Mathf.Abs(machine.v)<.025f)return 0;
            foreach(var wheel in machine.spots)
            {
                if(!patch.Grid.TryCell(new Vector3(wheel.x,0,wheel.y),out int k)||!patch.MayOccupy(k))continue;
                var c=patch.Grid.Cells[k];
                float slip=Mathf.Clamp01(throttle-Mathf.Abs(machine.v)/Mathf.Max(1,gearTop("loader")))*Mathf.Clamp01(c.looseDepth*4);
                load+=c.looseDepth*(1+.55f*c.compactionRatio+slip)*.25f;
                int ix=k%DryFine,iz=k/DryFine;var lateral=new Vector3(Mathf.Cos(wheel.z),0,-Mathf.Sin(wheel.z));
                for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
                    if((uint)(ix+dx)<DryFine&&(uint)(iz+dz)<DryFine)patch.Grid.WorkTrack(ix+dx,iz+dz,dt*(.24f+slip*.92f),slip,lateral);
            }
            return load;
        }
        internal bool CheckCampaignDrySnow()
        {
            // Isolate an open road strip from weather and traffic, but use the actual
            // campaign loader step, attached blade, patch recentering and save format.
            int ci=VILLAGE?Mathf.RoundToInt((-90+HALF)/CS):Mathf.RoundToInt((loader.x+HALF)/CS);
            int cj=VILLAGE?Mathf.RoundToInt((2.8f+HALF)/CS):Mathf.RoundToInt((loader.z+HALF)/CS);
            ci=Mathf.Clamp(ci,36,N-36);cj=Mathf.Clamp(cj,36,N-36);
            int radius=34;
            for(int j=cj-radius;j<=cj+radius;j++)for(int i=ci-radius;i<=ci+radius;i++)
            {
                int k=idx(i,j);kind[k]=0;gnd[k]=hMin[k]=0;h[k]=Mathf.Abs(j-cj)<=2?.31f:0;
            }
            double Mass()
            {
                double kg=0;
                for(int j=cj-radius;j<=cj+radius;j++)for(int i=ci-radius;i<=ci+radius;i++)
                {int k=idx(i,j);kg+=A*(200*h[k]+250*dryPackedDepth(k));}
                var carry=dryPlayer.Grid?.CaptureCarry()??dryPlayer.SavedCarry;
                if(carry!=null){kg+=carry.bow;foreach(var p in carry.packets)kg+=p.kg;}
                return kg;
            }
            active="loader";SetSnowTool("plow");plowAng=-.42f;
            var l=loader;l.x=wx(ci-12);l.z=wz(cj);l.y=0;l.tF=l.tR=l.yaw=Mathf.PI*.5f;
            l.v=0;l.phi=l.pitch=l.rollF=l.rollR=0;l.a=-.63f;PoseLoader();
            float start=l.x,cut=0;double before=Mass();
            for(int n=0;n<310&&l.x<start+10;n++)
            {
                float prior=moved;
                StepCampaignDryPlow(new Inp{fwd=1},.02f);
                cut+=moved-prior;
            }
            double after=Mass(),drift=System.Math.Abs(after-before)/before;
            Save.Write(this);
            var state=Save.Read(SCN)?.core;
            bool saved=state?.drySnowPacked?.Length>0&&state.drySnowCarry!=null;
            if(saved)
            {
                dryPlayer.Grid=null;dryPack.Clear();RestoreDrySnow(state);EnsureDryGrid(dryPlayer,loader);
                saved=System.Math.Abs(Mass()-after)<.05&&dryPlayer.Grid.HasCarry;
            }
            float crossTrack=Mathf.Abs(l.z-wz(cj)),headingError=Mathf.Abs(Mathf.DeltaAngle(l.tF*Mathf.Rad2Deg,90));
            Debug.Log($"TEST hands-off plowing: cross-track {crossTrack:F4} m, heading error {headingError:F4} deg");
            bool pass=cut>1&&l.x>start+6&&drift<.005&&saved&&crossTrack<.01f&&headingError<.01f;
            Debug.Log($"TEST campaign dry snow {SCN}: distance {l.x-start:F2} m, cut {cut:F2} loose m³, mass {before:F3} → {after:F3} kg (drift {drift:E2}), saved {state.drySnowPacked?.Length??0} packed cells / {state.drySnowCarry?.bow??0:F2} kg bow");
            return pass;
        }

        void StoreDrySnow(SaveCore save)
        {
            save.drySnowCarry=dryPlayer.Grid?.CaptureCarry()??dryPlayer.SavedCarry;
            save.dryHelperCarry=dryHelper.Grid?.CaptureCarry()??dryHelper.SavedCarry;
            if(dryPack.Count==0)return;
            var packed=new List<Vector2>(dryPack.Count);
            foreach(var cell in dryPack){float d=dryPackedDepth(cell.Key);if(d>0)packed.Add(new Vector2(cell.Key,d));}
            save.drySnowPacked=packed.ToArray();
        }
        void RestoreDrySnow(SaveCore save)
        {
            dryPlayer.SavedCarry=save.drySnowCarry;
            dryHelper.SavedCarry=save.dryHelperCarry;
            if(save.drySnowPacked==null)return;
            foreach(var cell in save.drySnowPacked)if(cell.x>=0&&cell.x<NV&&cell.y>0)dryPack[(int)cell.x]=cell.y;
        }
    }
}
