using System;
using UnityEngine;

namespace Backlot.DrySnow
{
    /// <summary>Vertical snow column in chunk coordinates; ratio is the packed depth fraction.</summary>
    [Serializable] public struct SnowCell { public float baseGroundHeight, looseDepth, compactedDepth, compactionRatio; }

    /// <summary>Tunable dry-snow material constants; temperature is a scenario parameter, not a heat solver.</summary>
    [CreateAssetMenu(menuName="Backlot/Dry snow physics")] public sealed class SnowPhysicsConfig : ScriptableObject
    {
        public float airTemperatureC=-10f, looseDensityKgM3=200f, compactedDensityKgM3=450f;
        public float angleOfReposeDeg=40.75f, criticalAvalancheAngleDeg=43.5f, baseCohesionPa=1500f;
        public float internalFrictionAngleDeg=42f, steelDynamicFriction=.113f, steelStaticFriction=.39f, brittleStrainRateThreshold=.001f;
    }

    /// <summary>Blade snapshot in world metres and degrees, with a loose-volume equivalent of the retained mass.</summary>
    [Serializable] public struct BladeState
    {
        public Vector3 worldPos; public Quaternion worldRot; public float widthM,heightM,yawAngleDeg,attackAngleDeg;
        public Vector3 velocity; public float bowWaveVolumeM3;
    }

    /// <summary>Authoritative fixed-spacing CPU snow chunk. All material in flight is represented in the mass ledger.</summary>
    public sealed class SnowGridSimulation
    {
        public const float Spacing=.15f, Area=Spacing*Spacing;
        public readonly float CellSize,CellArea;
        public Func<int,bool> CanOccupy;
        public Func<Vector3,Vector3,bool> CanTransfer;
        public float OutletExtension;
        public float FloatingClearance;
        public Action<int> OnClearContact;
        public float LastCutKg {get;private set;}
        Vector3 lastCut;
        public readonly SnowCell[] Cells;
        public readonly int Width,Depth;
        public readonly Vector3 Origin;
        public readonly SnowPhysicsConfig Material;
        readonly Packet[] airborne=new Packet[256];
        [Serializable] public struct Packet { public Vector3 position,velocity,source; public float kg; }
        [Serializable] public sealed class Carry { public float bow; public Vector3 outlet,source; public Packet[] packets; }
        public bool HasCarry=>BowKg>0||packetCount>0;
        public Carry CaptureCarry()
        {
            if(!HasCarry)return null;
            var p=new Packet[packetCount];Array.Copy(airborne,p,packetCount);
            return new Carry{bow=BowKg,outlet=lastDeposit,source=lastCut,packets=p};
        }
        public void RestoreCarry(Carry carry)
        {
            BowKg=Mathf.Max(0,carry?.bow??0);packetCount=Mathf.Min(airborne.Length,carry?.packets?.Length??0);
            if(carry==null)return;
            hasOutlet=true;lastDeposit=carry.outlet;lastCut=carry.source;
            if(packetCount>0)Array.Copy(carry.packets,airborne,packetCount);
        }
        int packetCount;
        public float BowKg {get;private set;}
        public float LastSprayKg {get;private set;}
        public float LastDynamicForce {get;private set;}
        public Vector3 LastOutlet {get;private set;}
        public Vector3 LastLaunchVelocity {get;private set;}
        public int AirborneCount=>packetCount;
        Vector3 lastDeposit;
        bool hasOutlet;
        float repose,critical,friction;

        /// <summary>Initialize the chunk with optional ground and surface samplers in world coordinates.</summary>
        public SnowGridSimulation(int width,int depth,Vector3 origin,SnowPhysicsConfig config,Func<float,float,float> ground=null,Func<float,float,float> surface=null,float cellSize=Spacing)
        {
            if(width<2 || depth<2 || !config || config.looseDensityKgM3<=0 || config.compactedDensityKgM3<=config.looseDensityKgM3)throw new ArgumentException("Invalid snow chunk or densities");
            Width=width;Depth=depth;Origin=origin;Material=config;Cells=new SnowCell[width*depth];
            CellSize=cellSize;CellArea=cellSize*cellSize;
            repose=Mathf.Tan(config.angleOfReposeDeg*Mathf.Deg2Rad);critical=Mathf.Max(repose,Mathf.Tan(config.criticalAvalancheAngleDeg*Mathf.Deg2Rad));
            friction=Mathf.Tan(config.internalFrictionAngleDeg*Mathf.Deg2Rad);
            for(int z=0;z<Depth;z++)for(int x=0;x<Width;x++)
            {
                var p=WorldCenter(x,z);float baseY=ground?.Invoke(p.x,p.z)??origin.y;
                Cells[Index(x,z)]=new SnowCell{baseGroundHeight=baseY-origin.y,looseDepth=Mathf.Max(0,(surface?.Invoke(p.x,p.z)??baseY)-baseY)};
            }
        }
        public int Index(int x,int z)=>x+z*Width;
        public Vector3 WorldCenter(int x,int z)=>Origin+new Vector3((x+.5f)*CellSize,0,(z+.5f)*CellSize);
        Vector3 Center(int k)=>WorldCenter(k%Width,k/Width);
        bool Permits(int k)=>CanOccupy?.Invoke(k)??true;
        bool Transfers(Vector3 from,Vector3 to)=>CanTransfer?.Invoke(from,to)??true;
        public bool TryCell(Vector3 world,out int k)
        {
            var p=world-Origin;int x=Mathf.FloorToInt(p.x/CellSize),z=Mathf.FloorToInt(p.z/CellSize);
            bool valid=(uint)x<(uint)Width&&(uint)z<(uint)Depth;k=valid?Index(x,z):-1;return valid;
        }
        public float Surface(int k)=>Cells[k].baseGroundHeight+Cells[k].looseDepth+Cells[k].compactedDepth;
        /// <summary>Counts terrain, retained bow snow and in-flight snow, in kilograms.</summary>
        public double TotalMassKg()
        {
            double mass=BowKg;
            foreach(var c in Cells)mass+=CellArea*((double)c.looseDepth*Material.looseDensityKgM3+(double)c.compactedDepth*Material.compactedDensityKgM3);
            for(int i=0;i<packetCount;i++)mass+=airborne[i].kg;
            return mass;
        }
        static void UpdateRatio(ref SnowCell c)=>c.compactionRatio=c.compactedDepth/Mathf.Max(1e-6f,c.looseDepth+c.compactedDepth);
        public void Compact(int k,float depth)
        {
            ref var c=ref Cells[k];float packed=Mathf.Min(c.looseDepth,Mathf.Max(0,depth));
            c.looseDepth-=packed;c.compactedDepth+=packed*Material.looseDensityKgM3/Material.compactedDensityKgM3;UpdateRatio(ref c);
        }
        /// <summary>Compact a tire contact and squeeze a smaller loose share into its shoulders when spinning.</summary>
        public void WorkTrack(int x,int z,float depth,float slip,Vector3 lateral)
        {
            int k=Index(x,z);if(!Permits(k))return;
            float squeeze=Mathf.Min(Cells[k].looseDepth,depth*Mathf.InverseLerp(.25f,2.5f,slip)*.24f);
            if(squeeze>0)
            {
                int dx=Mathf.Abs(lateral.x)>=Mathf.Abs(lateral.z)?1:0,dz=1-dx;
                TrackSide(k,Index(Mathf.Clamp(x-dx,0,Width-1),Mathf.Clamp(z-dz,0,Depth-1)),squeeze*.5f);
                TrackSide(k,Index(Mathf.Clamp(x+dx,0,Width-1),Mathf.Clamp(z+dz,0,Depth-1)),squeeze*.5f);
            }
            Compact(k,depth-squeeze);
        }
        void TrackSide(int from,int to,float d)
        {
            if(from!=to&&Permits(to)&&Transfers(Center(from),Center(to))){Add(from,-d);Add(to,d);}
        }
        void Deposit(Vector3 source,Vector3 world,float kg)
        {
            if(kg<=0)return;
            var p=world-Origin;
            float x=Mathf.Clamp(p.x/CellSize-.5f,0,Width-1),z=Mathf.Clamp(p.z/CellSize-.5f,0,Depth-1);
            int i=Mathf.Min((int)x,Width-2),j=Mathf.Min((int)z,Depth-2);
            float wx=x-i,wz=z-j,d=kg/(CellArea*Material.looseDensityKgM3);
            void Put(int k,float weight)
            {
                if(weight<=0)return;
                if(Permits(k)&&Transfers(source,Center(k))){Add(k,d*weight);return;}
                // A blocked packet falls back at its legal source, never through a board.
                if(TryCell(source,out int fallback)&&Permits(fallback)){Add(fallback,d*weight);return;}
                for(int n=0;n<Cells.Length;n++)if(Permits(n)&&Transfers(source,Center(n))){Add(n,d*weight);return;}
                // The patch was replaced/closed under a saved packet: keep it in the ledger.
                BowKg+=kg*weight;
            }
            Put(Index(i,j),(1-wx)*(1-wz));Put(Index(i+1,j),wx*(1-wz));
            Put(Index(i,j+1),(1-wx)*wz);Put(Index(i+1,j+1),wx*wz);
        }
        void Add(int k,float d){Cells[k].looseDepth+=d;UpdateRatio(ref Cells[k]);}
        static bool Triangle(Vector3 a,Vector3 b,Vector3 c,float x,float z,out float y)
        {
            var u=b-a;var v=c-a;float det=u.x*v.z-u.z*v.x;y=0;if(Mathf.Abs(det)<1e-7f)return false;
            x-=a.x;z-=a.z;float s=(x*v.z-z*v.x)/det,t=(u.x*z-u.z*x)/det;
            if(s<-.00001f||t<-.00001f||s+t>1.00001f)return false;
            y=a.y+s*u.y+t*v.y;return true;
        }
        /// <summary>Sweep the physical edge and return the force on the blade before rigidbody impulse limiting.</summary>
        public Vector3 SweepBlade(Vector3 oldA,Vector3 oldB,Vector3 a,Vector3 b,ref BladeState state,float dt,bool reverseDrag=false)
        {
            LastSprayKg=LastDynamicForce=LastCutKg=0;
            if(dt<=0)return Vector3.zero;
            var edge=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
            var n=Vector3.Cross(Vector3.up,edge);float vn=Vector3.Dot(state.velocity,n);
            if(vn<0){n=-n;vn=-vn;}
            if(vn<.015f)return Vector3.zero;
            var along=Vector3.Dot(state.velocity,edge)*edge;
            Vector3 side=!reverseDrag&&along.sqrMagnitude>.0001f?-along.normalized:Vector3.zero;
            LastOutlet=side==Vector3.zero?(a+b)*.5f:Vector3.Dot(b-a,side)>0?b:a;
            LastOutlet+=n*(CellSize*.5f+(side==Vector3.zero?OutletExtension:0))+side*OutletExtension;
            lastDeposit=LastOutlet;hasOutlet=true;
            a-=Origin;b-=Origin;oldA-=Origin;oldB-=Origin;
            int xmin=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(Mathf.Min(a.x,b.x),Mathf.Min(oldA.x,oldB.x))/CellSize));
            int xmax=Mathf.Min(Width-1,Mathf.FloorToInt(Mathf.Max(Mathf.Max(a.x,b.x),Mathf.Max(oldA.x,oldB.x))/CellSize));
            int zmin=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(Mathf.Min(a.z,b.z),Mathf.Min(oldA.z,oldB.z))/CellSize));
            int zmax=Mathf.Min(Depth-1,Mathf.FloorToInt(Mathf.Max(Mathf.Max(a.z,b.z),Mathf.Max(oldA.z,oldB.z))/CellSize));
            float cutKg=0,packedKg=0;
            float attack=Mathf.Clamp(state.attackAngleDeg,45,85);
            for(int z=zmin;z<=zmax;z++)for(int x=xmin;x<=xmax;x++)
            {
                int k=Index(x,z);if(!Permits(k))continue;
                float px=(x+.5f)*CellSize,pz=(z+.5f)*CellSize;
                var world=Origin+new Vector3(px,0,pz);if(!Transfers(state.worldPos,world))continue;
                bool low=Triangle(oldA,oldB,b,px,pz,out float y1),high=Triangle(oldA,b,a,px,pz,out float y2);
                if(!low&&!high)continue;
                float y=low&&high?Mathf.Min(y1,y2):low?y1:y2;
                ref var c=ref Cells[Index(x,z)];
                if(FloatingClearance>0&&y<c.baseGroundHeight+FloatingClearance)y=c.baseGroundHeight;
                if(y<=c.baseGroundHeight+.055f)OnClearContact?.Invoke(k);
                float loose=Mathf.Min(c.looseDepth,Mathf.Max(0,c.baseGroundHeight+c.looseDepth+c.compactedDepth-y));
                float packed=Mathf.Min(c.compactedDepth,Mathf.Max(0,c.baseGroundHeight+c.compactedDepth-y))*Mathf.Lerp(.52f,1,Mathf.InverseLerp(55,75,attack));
                c.looseDepth-=loose;c.compactedDepth-=packed;
                // The heel compacts only the residual loose layer, not the material entering the bow.
                if(loose>0 && attack<65)Compact(Index(x,z),loose*(65-attack)*.007f);
                UpdateRatio(ref c);
                if(loose+packed>0)lastCut=world;
                cutKg+=loose*CellArea*Material.looseDensityKgM3;packedKg+=packed*CellArea*Material.compactedDensityKgM3;
            }
            LastCutKg=cutKg+packedKg;BowKg+=LastCutKg;
            float cap=Mathf.Max(.001f,state.widthM*state.heightM*state.heightM*.30f)*Material.looseDensityKgM3;
            float overflow=Mathf.Max(0,BowKg-cap);
            float casting=reverseDrag?BowKg:Mathf.Min(BowKg,overflow+BowKg*Mathf.Abs(Vector3.Dot(state.velocity,edge))*dt/Mathf.Max(.3f,state.widthM)*2.8f);
            if(casting>0)
            {
                float eject=reverseDrag?0:Mathf.Min(casting,Mathf.Max(overflow,vn>3?casting*Mathf.Clamp01((vn-3)*.27f):0));
                if(eject>0 && packetCount<airborne.Length)
                {
                    LastLaunchVelocity=side*(vn*.65f)+n*(vn*.18f)+Vector3.up*(.5f+vn*.24f);
                    airborne[packetCount++]=new Packet{position=LastOutlet+Vector3.up*.14f,velocity=LastLaunchVelocity,source=lastCut,kg=eject};
                    LastSprayKg=eject;
                }
                BowKg-=casting;Deposit(lastCut,LastOutlet,casting-LastSprayKg);
            }
            state.bowWaveVolumeM3=BowKg/Material.looseDensityKgM3;
            float mass=cutKg+packedKg;
            if(mass<=0)return Vector3.zero;
            float packedFraction=packedKg/mass;
            float area=(cutKg/Material.looseDensityKgM3+packedKg/Material.compactedDensityKgM3)/Mathf.Max(.0001f,vn*dt);
            float density=Mathf.Lerp(Material.looseDensityKgM3,Material.compactedDensityKgM3,packedFraction);
            float height=area/Mathf.Max(.1f,state.widthM);
            float brittle=vn/Mathf.Max(.02f,height)>Material.brittleStrainRateThreshold?1:0;
            float cohesion=Material.baseCohesionPa*(1+7*packedFraction*packedFraction)*(1-.12f*brittle);
            float normal=density*9.81f*height;
            float shear=area*(cohesion+normal*friction)*(1+Mathf.Abs(attack-65)*.024f);
            float steel=Mathf.Lerp(Material.steelStaticFriction,Material.steelDynamicFriction,Mathf.Clamp01(vn));
            LastDynamicForce=density*area*vn*vn;
            return -n*(shear+LastDynamicForce+normal*area*steel)-side*(casting/dt)*Mathf.Abs(Vector3.Dot(state.velocity,edge))*.7f;
        }
        /// <summary>Advance ballistic mass and relax local slopes. Settle retained mass when a pass ends.</summary>
        public void Step(float dt,int relaxationPasses=2,bool settleBlade=false)
        {
            if(settleBlade&&hasOutlet&&BowKg>0){float kg=BowKg;BowKg=0;Deposit(lastCut,lastDeposit,kg);}
            for(int i=packetCount-1;i>=0;i--)
            {
                var p=airborne[i];p.velocity+=Vector3.down*(9.81f*dt);p.position+=p.velocity*dt;
                if(!TryCell(p.position,out int k)||!Permits(k)||!Transfers(p.source,p.position)||p.position.y-Origin.y<=Surface(k))
                {Deposit(p.source,p.position,p.kg);airborne[i]=airborne[--packetCount];}
                else airborne[i]=p;
            }
            for(int pass=0;pass<relaxationPasses;pass++)
                for(int z=0;z<Depth;z++)for(int x=0;x<Width;x++)
                {
                    int k=Index(x,z);
                    if(x+1<Width)Relax(k,k+1);
                    if(z+1<Depth)Relax(k,k+Width);
                }
        }
        void Relax(int a,int b)
        {
            float dh=Surface(a)-Surface(b);
            if(Mathf.Abs(dh)<=critical*CellSize||!Permits(a)||!Permits(b)||!Transfers(Center(a),Center(b)))return;
            if(dh<0)(a,b)=(b,a);
            // Packed depth is not flux; transfer only the loose layer of the high column.
            float flux=Mathf.Min(Cells[a].looseDepth,(Mathf.Abs(dh)-repose*CellSize)*.45f);
            Add(a,-flux);Add(b,flux);
        }
    }
}
