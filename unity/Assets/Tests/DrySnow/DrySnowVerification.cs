using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace Backlot.DrySnow.Tests
{
    // Production lives in Assembly-CSharp. Reflection keeps the opt-in test assembly
    // from requiring a new production assembly definition or changing the game assembly.
    public sealed class DrySnowVerification
    {
        static Type Api(string name)=>Type.GetType("Backlot.DrySnow."+name+", Assembly-CSharp",true);
        static object Call(object instance,string name,params object[] args)=>instance.GetType().GetMethod(name).Invoke(instance,args);
        static T Property<T>(object instance,string name)=>(T)instance.GetType().GetProperty(name).GetValue(instance);
        ScriptableObject config;
        float listener;
        [SetUp] public void Setup(){listener=AudioListener.volume;AudioListener.volume=0;config=ScriptableObject.CreateInstance(Api("SnowPhysicsConfig"));}
        [TearDown] public void Cleanup(){Object.Destroy(config);AudioListener.volume=listener;}
        object Grid(float depth,int width=70,int length=110)=>Activator.CreateInstance(Api("SnowGridSimulation"),width,length,new Vector3(-5,0,-2),config,null,(Func<float,float,float>)((x,z)=>depth),.15f);
        double Mass(object grid)=>(double)Call(grid,"TotalMassKg");
        static void Set(object v,string field,object value)=>v.GetType().GetField(field).SetValue(v,value);
        (Vector3 force,float dynamic) Cut(object grid,float angle,float speed,float start,float dt)
        {
            object state=Activator.CreateInstance(Api("BladeState"));
            Set(state,"attackAngleDeg",65f);Set(state,"widthM",2.4f);Set(state,"heightM",.74f);Set(state,"velocity",Vector3.forward*speed);
            var edge=Quaternion.Euler(0,angle,0)*Vector3.right*1.2f;
            var a=new Vector3(0,0,start);var b=a+Vector3.forward*(speed*dt);
            var force=(Vector3)Call(grid,"SweepBlade",a-edge,a+edge,b-edge,b+edge,state,dt,false);
            return(force,Property<float>(grid,"LastDynamicForce"));
        }
        [Test] public void AngledTenMetrePassConservesMass()
        {
            var g=Grid(.33f);double initial=Mass(g);float z=0;
            for(int i=0;i<250;i++){Cut(g,25,2,z,.02f);Call(g,"Step",.02f,1,false);z+=.04f;}
            Assert.Greater(Property<float>(g,"BowKg"),0);
            for(int i=0;i<80;i++)Call(g,"Step",.02f,2,true);
            double final=Mass(g);
            Assert.That(final,Is.EqualTo(initial).Within(initial*.005));
            Debug.Log($"Dry snow mass: {initial:F6} → {final:F6} kg");
            Assert.Zero(Property<int>(g,"AirborneCount"));
            Assert.Zero(Property<float>(g,"BowKg"));
        }
        [Test] public void ColumnSettlesNearReposeAndStaysStable()
        {
            var g=Grid(0,31,31);var cells=(Array)g.GetType().GetField("Cells").GetValue(g);
            int k=15*31+15;var c=cells.GetValue(k);Set(c,"looseDepth",1.5f);cells.SetValue(c,k);
            double initial=Mass(g);for(int i=0;i<250;i++)Call(g,"Step",.02f,4,false);
            float[] snapshot=new float[cells.Length];float steepest=0;
            for(int i=0;i<snapshot.Length;i++)snapshot[i]=(float)Call(g,"Surface",i);
            for(int z=0;z<30;z++)for(int x=0;x<30;x++)
            {int p=z*31+x;steepest=Mathf.Max(steepest,Mathf.Abs(snapshot[p]-snapshot[p+1]),Mathf.Abs(snapshot[p]-snapshot[p+31]));}
            float angle=Mathf.Atan(steepest/.15f)*Mathf.Rad2Deg;
            Assert.That(angle,Is.EqualTo(40.75f).Within(3));
            Debug.Log($"Dry snow steepest stable slope: {angle:F2} degrees");
            for(int i=0;i<100;i++)Call(g,"Step",.02f,4,false);
            for(int i=0;i<snapshot.Length;i++)Assert.That((float)Call(g,"Surface",i),Is.EqualTo(snapshot[i]).Within(.0001f));
            Assert.That(Mass(g),Is.EqualTo(initial).Within(initial*.005));
        }
        [Test] public void DynamicCastingScalesQuadratically()
        {
            float Sample(float v)
            {
                var g=Grid(.20f);float z=0,sum=0,dt=.075f;
                for(int i=0;i<20;i++){sum+=Cut(g,0,v,z,dt).dynamic;z+=v*dt;}
                return sum;
            }
            float ratio=Sample(4)/Sample(2);
            Assert.That(ratio,Is.EqualTo(4).Within(.10f));
            Debug.Log($"Dry snow dynamic casting force ratio: {ratio:F3}x");
        }
        [Test] public void LateralReactionAndYawOpposeDischarge()
        {
            foreach(float angle in new[]{25f,-25f})
            {
                var g=Grid(.20f);var result=Cut(g,angle,3,0,.12f);
                float discharge=Property<Vector3>(g,"LastOutlet").x;
                Assert.Less(result.force.x*discharge,0);
                Assert.Greater(Mathf.Abs(Vector3.Cross(Vector3.forward*2,result.force).y),.1f);
            }
        }
#if UNITY_EDITOR
        [UnityTest] public IEnumerator MetalVisualResampleAndNormals()
        {
            if(!SystemInfo.supportsComputeShaders || !SystemInfo.supportsAsyncGPUReadback)Assert.Ignore("Compute/readback unavailable on this device");
            var compute=UnityEditor.AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Shaders/SnowDeformation.compute");
            var shader=UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/SnowTessellation.shader");
            Assert.IsTrue(compute && shader && shader.isSupported);
            var rig=new GameObject("Visual chunk test");
            var material=new Material(shader);
            try
            {
                var body=rig.AddComponent<Rigidbody>();body.isKinematic=true;
                var a=new GameObject("Edge A").transform;var b=new GameObject("Edge B").transform;
                a.SetParent(rig.transform);b.SetParent(rig.transform);b.localPosition=Vector3.right;
                var filter=rig.AddComponent<MeshFilter>();rig.AddComponent<MeshRenderer>();
                var adapter=rig.AddComponent(Api("TractorPlowController"));
                Call(adapter,"Configure",body,Array.Empty<WheelCollider>(),a,b,config,new Vector3(10000,0,10000),8,8,
                    (Func<float,float,float>)((x,z)=>(x-10000)*.4f),(Func<float,float,float>)((x,z)=>(x-10000)*.4f+.2f));
                Assert.IsTrue((bool)Call(adapter,"ConfigureVisuals",compute,filter,material));
                Assert.AreEqual(41*41,filter.sharedMesh.vertexCount);
                var type=adapter.GetType();
                var front=(ComputeBuffer)type.GetField("front",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(adapter);
                var back=(ComputeBuffer)type.GetField("back",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(adapter);
                Assert.AreNotSame(front,back);
                var request=UnityEngine.Rendering.AsyncGPUReadback.Request(front);
                for(int frame=0;frame<180 && !request.done;frame++)yield return null;
                Assert.IsTrue(request.done && !request.hasError);
                Vector4 sample=request.GetData<Vector4>()[20*41+20];
                Assert.That(sample.x,Is.EqualTo(.44f).Within(.002f));
                Assert.That(sample.y,Is.EqualTo(-.371f).Within(.02f));
                Assert.That(sample.z,Is.EqualTo(0).Within(.001f));
                Debug.Log($"Dry snow GPU readback: {SystemInfo.graphicsDeviceType}, sample height {sample.x:F3} m, normal X {sample.y:F3}");
            }
            finally {Object.Destroy(rig);Object.Destroy(material);}
        }
#endif
        [UnityTest] public IEnumerator HighSlipSixHundredFixedSteps()
        {
            var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);ground.transform.localScale=new Vector3(35,1,35);ground.transform.position=Vector3.down*.5f;
            var rig=new GameObject("Isolated dry snow WheelCollider rig");rig.transform.position=Vector3.up*.57f;
            var body=rig.AddComponent<Rigidbody>();body.mass=3600;
            body.constraints=RigidbodyConstraints.FreezePositionX|RigidbodyConstraints.FreezePositionZ|RigidbodyConstraints.FreezeRotation;
            var wheels=new WheelCollider[4];
            for(int i=0;i<4;i++)
            {
                var go=new GameObject("Wheel "+i);go.transform.SetParent(rig.transform,false);
                go.transform.localPosition=new Vector3(i%2==0?-.82f:.82f,0,i<2?1:-1);
                var wheel=go.AddComponent<WheelCollider>();wheel.radius=.45f;wheel.suspensionDistance=.26f;
                wheel.mass=34;wheel.motorTorque=5200;wheels[i]=wheel;
            }
            var left=new GameObject("Blade left").transform;left.SetParent(rig.transform,false);left.localPosition=new Vector3(-1.2f,0,1.9f);
            var right=new GameObject("Blade right").transform;right.SetParent(rig.transform,false);right.localPosition=new Vector3(1.2f,0,1.9f);
            var adapter=rig.AddComponent(Api("TractorPlowController"));
            Call(adapter,"Configure",body,wheels,left,right,config,new Vector3(-4,0,-4),60,60,null,(Func<float,float,float>)((x,z)=>.30f));
            var g=Property<object>(adapter,"Grid");double mass=Mass(g);var cells=g.GetType().GetField("Cells").GetValue(g);
            float slip=0,peak=0;var wait=new WaitForFixedUpdate();
            try
            {
                for(int i=0;i<600;i++)
                {
                    yield return wait;
                    foreach(var wheel in wheels)if(wheel.GetGroundHit(out var hit))slip=Mathf.Max(slip,Mathf.Abs(hit.forwardSlip));
                    var v=body.linearVelocity;peak=Mathf.Max(peak,v.magnitude);
                    Assert.That(float.IsNaN(v.sqrMagnitude)||float.IsInfinity(v.sqrMagnitude),Is.False);
                }
                Assert.Greater(slip,.5f);Assert.Less(peak,3);
                Assert.GreaterOrEqual(Property<int>(adapter,"FixedSteps"),600);
                Assert.AreSame(cells,g.GetType().GetField("Cells").GetValue(g));
                bool packed=false;
                foreach(var cell in (Array)cells)
                    if((float)cell.GetType().GetField("compactedDepth").GetValue(cell)>.03f){packed=true;break;}
                Assert.IsTrue(packed,"The spinning contacts must actually compact snow");
                Assert.That(Mass(g),Is.EqualTo(mass).Within(mass*.005));
                Assert.LessOrEqual(Property<int>(g,"AirborneCount"),256);
                // Measure the managed hot path without reflection invocation or coroutine allocations.
                var tick=(Action)Delegate.CreateDelegate(typeof(Action),adapter,adapter.GetType().GetMethod("FixedUpdate",BindingFlags.Instance|BindingFlags.NonPublic));
                for(int i=0;i<8;i++)tick();
                long allocated=GC.GetAllocatedBytesForCurrentThread();
                for(int i=0;i<600;i++)tick();
                allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;
                Assert.LessOrEqual(allocated,1024,"Fixed-update managed hot path after warm-up");
                Debug.Log($"Dry snow fixture: 600 fixed steps, slip {slip:F2}, peak speed {peak:F2} m/s, repeated hot-path managed allocation {allocated} B");
            }
            finally{Object.Destroy(rig);Object.Destroy(ground);}
        }
    }
}
