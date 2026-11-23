using UnityEngine;
using UnityEngine.Rendering;

namespace Backlot.DrySnow
{
    /// <summary>Opt-in fixed-step adapter for a WheelCollider tractor. Does not bind Backlot's kinematic loader.</summary>
    public sealed class TractorPlowController : MonoBehaviour
    {
        [SerializeField] SnowPhysicsConfig config;
        [SerializeField] Rigidbody tractor;
        [SerializeField] WheelCollider[] wheels;
        [SerializeField] Transform leftEdge,rightEdge;
        [SerializeField,Min(.1f)] float moldboardHeight=.76f;
        [SerializeField,Range(45,85)] float attackAngleDeg=65;
        [SerializeField,Min(.01f)] float maxDeltaSpeedPerStep=.18f;
        [SerializeField] ComputeShader deformation;
        [SerializeField] MeshFilter visualMesh;
        [SerializeField] Material visualMaterial;
        [SerializeField] ParticleSystem pooledSpray;
        public SnowGridSimulation Grid {get;private set;}
        public BladeState Blade {get;private set;}
        public Vector3 LastBladeForce {get;private set;}
        public int FixedSteps {get;private set;}
        public bool KeepHeading {get;set;}
        Vector3 previousA,previousB;
        Vector3[] contacts,baseCenters;
        bool[] connected;
        WheelFrictionCurve[] baseForward,baseSideways;
        ComputeBuffer coarse,front,back;
        Vector2[] upload;
        Mesh mesh;
        MaterialPropertyBlock properties;
        int vx,vz,resample,normals;
        readonly int[] cpuSize=new int[2], fineSize=new int[2];
        MeshRenderer patchRenderer;

        /// <summary>Bind an isolated rig and seed its CPU chunk from caller-supplied world samplers.</summary>
        public void Configure(Rigidbody body,WheelCollider[] tires,Transform a,Transform b,SnowPhysicsConfig material,
            Vector3 origin,int width,int depth,System.Func<float,float,float> ground=null,System.Func<float,float,float> surface=null)
        {
            ReleaseVisuals();
            if(baseCenters!=null)for(int i=0;i<baseCenters.Length;i++)if(wheels[i])
            {wheels[i].center=baseCenters[i];wheels[i].forwardFriction=baseForward[i];wheels[i].sidewaysFriction=baseSideways[i];}
            tractor=body;wheels=tires;leftEdge=a;rightEdge=b;config=material;
            Grid=new SnowGridSimulation(width,depth,origin,config,ground,surface);
            int count=wheels?.Length??0;
            contacts=new Vector3[count];baseCenters=new Vector3[count];connected=new bool[count];baseForward=new WheelFrictionCurve[count];baseSideways=new WheelFrictionCurve[count];
            for(int i=0;i<count;i++)if(wheels[i]) {baseForward[i]=wheels[i].forwardFriction;baseSideways[i]=wheels[i].sidewaysFriction;baseCenters[i]=wheels[i].center;}
            previousA=a.position;previousB=b.position;FixedSteps=0;
            if(deformation && visualMesh && visualMaterial && SystemInfo.supportsComputeShaders)CreateVisuals();
        }

        /// <summary>Bind the optional 3 cm subdivided visual patch to an existing configured chunk.</summary>
        public bool ConfigureVisuals(ComputeShader compute,MeshFilter filter,Material material)
        {
            ReleaseVisuals();deformation=compute;visualMesh=filter;visualMaterial=material;
            if(Grid==null || !compute || !filter || !material || !SystemInfo.supportsComputeShaders)return false;
            CreateVisuals();return true;
        }
        /// <summary>Supply an on-demand particle pool; emissions carry no simulation mass.</summary>
        public void ConfigureSpray(ParticleSystem pool)=>pooledSpray=pool;

        void FixedUpdate()
        {
            if(Grid==null || !tractor || !leftEdge || !rightEdge)return;
            float dt=Time.fixedDeltaTime;
            var a=leftEdge.position;var b=rightEdge.position;var center=(a+b)*.5f;
            var worldVelocity=(a+b-previousA-previousB)*(.5f/dt);
            var bladeAxis=(b-a).normalized;
            float yaw=Vector3.SignedAngle(transform.right,Vector3.ProjectOnPlane(bladeAxis,Vector3.up),Vector3.up);
            var state=new BladeState{worldPos=center,worldRot=Quaternion.LookRotation(Vector3.Cross(bladeAxis,Vector3.up)),widthM=Vector3.Distance(a,b),heightM=moldboardHeight,yawAngleDeg=yaw,attackAngleDeg=attackAngleDeg,velocity=worldVelocity};
            int sub=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(Vector3.Distance(a,previousA),Vector3.Distance(b,previousB))/(SnowGridSimulation.Spacing*.5f)),1,16);
            Vector3 impulse=Vector3.zero;float spray=0;
            for(int n=0;n<sub;n++)
            {
                float u=n/(float)sub,v=(n+1f)/sub,h=dt/sub;
                impulse+=Grid.SweepBlade(Vector3.Lerp(previousA,a,u),Vector3.Lerp(previousB,b,u),Vector3.Lerp(previousA,a,v),Vector3.Lerp(previousB,b,v),ref state,h)*h;
                spray+=Grid.LastSprayKg;
            }
            float budget=tractor.mass*maxDeltaSpeedPerStep;
            var bounded=Vector3.ClampMagnitude(impulse,budget*.72f);
            if(KeepHeading)
            {
                var forward=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
                bounded=Vector3.Project(bounded,forward);
                tractor.AddForce(bounded,ForceMode.Impulse);
            }
            else tractor.AddForceAtPosition(bounded,center+Vector3.up*(moldboardHeight*.27f),ForceMode.Impulse);
            LastBladeForce=bounded/dt;
            for(int i=0;i<contacts.Length;i++)WorkTire(i,dt,budget*.28f/Mathf.Max(1,contacts.Length));
            Grid.Step(dt,2,worldVelocity.sqrMagnitude<.01f);
            state.bowWaveVolumeM3=Grid.BowKg/config.looseDensityKgM3;Blade=state;
            if(pooledSpray && spray>0)
            {
                var main=pooledSpray.main;
                var space=main.simulationSpace==ParticleSystemSimulationSpace.Custom?main.customSimulationSpace:pooledSpray.transform;
                bool local=main.simulationSpace!=ParticleSystemSimulationSpace.World && space;
                var emission=new ParticleSystem.EmitParams{position=local?space.InverseTransformPoint(Grid.LastOutlet):Grid.LastOutlet,
                    velocity=local?space.InverseTransformVector(Grid.LastLaunchVelocity):Grid.LastLaunchVelocity};
                int count=Mathf.Min(16,Mathf.Min(Mathf.CeilToInt(spray*4),main.maxParticles-pooledSpray.particleCount));
                if(count>0)pooledSpray.Emit(emission,count);
            }
            previousA=a;previousB=b;FixedSteps++;
            if(coarse!=null)SyncVisuals();
        }
        void WorkTire(int i,float dt,float maxImpulse)
        {
            var wheel=wheels[i];if(!wheel)return;
            if(!wheel.GetGroundHit(out var hit)||!Grid.TryCell(hit.point,out int k))
            {connected[i]=false;wheel.forwardFriction=baseForward[i];wheel.sidewaysFriction=baseSideways[i];wheel.center=Vector3.MoveTowards(wheel.center,baseCenters[i],dt*.22f);return;}
            var c=Grid.Cells[k];float slip=Mathf.Abs(hit.forwardSlip);
            float sink=Mathf.Min(wheel.radius*.80f,c.looseDepth*Mathf.Lerp(.48f,1,Mathf.InverseLerp(0,2,slip))*(1-.72f*c.compactionRatio));
            // Colliders ride the substrate; the suspension offset supports the vehicle on
            // the part of the snow column that did not yield under this tire.
            var center=baseCenters[i]-Vector3.up*Mathf.Min(wheel.suspensionDistance*.8f,Mathf.Max(0,c.looseDepth+c.compactedDepth-sink));
            wheel.center=Vector3.MoveTowards(wheel.center,center,dt*.22f);
            float grip=Mathf.Clamp(1-sink*1.6f-slip*.31f,.2f,1);
            var f=baseForward[i];var s=baseSideways[i];
            f.extremumValue*=grip;f.asymptoteValue*=grip;s.extremumValue*=grip;s.asymptoteValue*=grip;
            wheel.forwardFriction=f;wheel.sidewaysFriction=s;
            var a=connected[i]?contacts[i]:hit.point;
            var local=a-Grid.Origin;var b=hit.point-Grid.Origin;
            float width=Mathf.Max(.13f,wheel.radius*.56f)*.5f;
            float radius=Mathf.Max(width,.12f);
            int x0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(local.x,b.x)-radius)/SnowGridSimulation.Spacing));
            int x1=Mathf.Min(Grid.Width-1,Mathf.FloorToInt((Mathf.Max(local.x,b.x)+radius)/SnowGridSimulation.Spacing));
            int z0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(local.z,b.z)-radius)/SnowGridSimulation.Spacing));
            int z1=Mathf.Min(Grid.Depth-1,Mathf.FloorToInt((Mathf.Max(local.z,b.z)+radius)/SnowGridSimulation.Spacing));
            var segment=new Vector2(b.x-local.x,b.z-local.z);
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
            {
                var p=new Vector2((x+.5f)*SnowGridSimulation.Spacing-local.x,(z+.5f)*SnowGridSimulation.Spacing-local.z);
                float t=Mathf.Clamp01(Vector2.Dot(p,segment)/Mathf.Max(1e-6f,segment.sqrMagnitude));
                if((p-segment*t).sqrMagnitude<=radius*radius)Grid.WorkTrack(x,z,dt*(.30f+Mathf.Min(3,slip)*1.1f),slip,wheel.transform.right);
            }
            contacts[i]=hit.point;connected[i]=true;
            var forward=Vector3.ProjectOnPlane(wheel.transform.forward,hit.normal).normalized;
            float speed=Vector3.Dot(tractor.GetPointVelocity(hit.point),forward);
            if(Mathf.Abs(speed)>.05f)
            {
                float delta=Mathf.Min(maxImpulse,Mathf.Max(0,hit.force)*sink*(.18f+c.compactionRatio*.34f)*dt);
                tractor.AddForceAtPosition(-forward*Mathf.Sign(speed)*delta,hit.point,ForceMode.Impulse);
            }
        }
        void CreateVisuals()
        {
            vx=Grid.Width*5+1;vz=Grid.Depth*5+1;
            cpuSize[0]=Grid.Width;cpuSize[1]=Grid.Depth;fineSize[0]=vx;fineSize[1]=vz;
            upload=new Vector2[Grid.Cells.Length];coarse=new ComputeBuffer(upload.Length,8);
            front=new ComputeBuffer(vx*vz,16);back=new ComputeBuffer(vx*vz,16);
            resample=deformation.FindKernel("Resample");normals=deformation.FindKernel("Normals");
            var vertices=new Vector3[vx*vz];var triangles=new int[(vx-1)*(vz-1)*6];
            for(int z=0;z<vz;z++)for(int x=0;x<vx;x++)vertices[z*vx+x]=new Vector3(x*.03f,0,z*.03f);
            int n=0;for(int z=0;z<vz-1;z++)for(int x=0;x<vx-1;x++)
            {int k=z*vx+x;triangles[n++]=k;triangles[n++]=k+vx;triangles[n++]=k+1;triangles[n++]=k+1;triangles[n++]=k+vx;triangles[n++]=k+vx+1;}
            mesh=new Mesh{name="Snow 3 cm visual patch",indexFormat=IndexFormat.UInt32,vertices=vertices,triangles=triangles};
            visualMesh.sharedMesh=mesh;visualMesh.transform.position=Grid.Origin;
            properties=new MaterialPropertyBlock();
            if(visualMesh.TryGetComponent(out patchRenderer))patchRenderer.sharedMaterial=visualMaterial;
            SyncVisuals();
        }
        void SyncVisuals()
        {
            float min=0,max=0;
            for(int i=0;i<upload.Length;i++)
            {float h=Grid.Surface(i);upload[i]=new Vector2(h,Grid.Cells[i].compactionRatio);min=Mathf.Min(min,h);max=Mathf.Max(max,h);}
            coarse.SetData(upload);
            mesh.bounds=new Bounds(new Vector3((vx-1)*.015f,(min+max)*.5f,(vz-1)*.015f),new Vector3(vx*.03f,max-min+.1f,vz*.03f));
            deformation.SetInts("_CpuSize",cpuSize);deformation.SetInts("_FineSize",fineSize);
            deformation.SetBuffer(resample,"_Cpu",coarse);deformation.SetBuffer(resample,"_Destination",back);
            deformation.Dispatch(resample,(vx+7)/8,(vz+7)/8,1);
            deformation.SetBuffer(normals,"_Source",back);deformation.SetBuffer(normals,"_Destination",front);
            deformation.Dispatch(normals,(vx+7)/8,(vz+7)/8,1);
            properties.SetBuffer("_Snow",front);
            if(patchRenderer)patchRenderer.SetPropertyBlock(properties);
        }
        void ReleaseVisuals()
        {
            if(patchRenderer)patchRenderer.SetPropertyBlock(null);
            if(visualMesh && visualMesh.sharedMesh==mesh)visualMesh.sharedMesh=null;
            coarse?.Release();front?.Release();back?.Release();coarse=front=back=null;
            if(mesh)Destroy(mesh);
            patchRenderer=null;mesh=null;
        }
        void OnDestroy()=>ReleaseVisuals();
    }
}
