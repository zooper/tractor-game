using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Backlot.DrySnow
{
    /// <summary>Standalone test yard; never instantiated in the main game.</summary>
    [DefaultExecutionOrder(-40)] public sealed class DrySnowYard : MonoBehaviour
    {
        public const string ScenePath="Assets/Scenes/DrySnowYard.unity";
        const string MainPath="Assets/Scenes/Main.unity";
        public static bool Available=>SystemInfo.supportsComputeShaders&&Application.CanStreamedLevelBeLoaded(ScenePath);
        static bool menuSmokeReturned;
        public static void Enter()=>SceneManager.LoadScene(ScenePath);

        internal static void TestMenuButton(Button button)
        {
            if(menuSmokeReturned)
            {
                Debug.Log("YARD MENU PASS: returned to Backlot start menu with the yard button available");
                Application.Quit(0);return;
            }
            Debug.Log("YARD MENU: activating the start-menu button");
            using var e=NavigationSubmitEvent.GetPooled();e.target=button;button.SendEvent(e);
        }
        public ComputeShader deformation;
        public Shader snowShader,surfaceShader,sprayShader;
        readonly Vector3 spawn=new Vector3(0,.69f,-9);
        readonly Vector3 origin=new Vector3(-5.4f,0,-12);
        readonly WheelCollider[] wheels=new WheelCollider[4];
        readonly Transform[] tires=new Transform[4];
        readonly Vector3[] wheelPositions={new Vector3(-.86f,0,1.05f),new Vector3(.86f,0,1.05f),new Vector3(-.86f,0,-1.05f),new Vector3(.86f,0,-1.05f)};
        Rigidbody body;
        TractorPlowController plow;
        Transform blade,a,b,rig;
        Camera view;
        MeshFilter patch;
        SnowPhysicsConfig config;
        Material snow,sprayMaterial;
        ParticleSystem spray;
        float throttle,steer,yaw=25,lift=.045f;
        bool braking,cab,help,reset,smoke,smokeStopped,integrated;
        readonly System.Collections.Generic.List<Material> finishes=new();
        int ticks;
        double initialMass;
        float maxZ,peakSpeed,peakReaction;

        static bool Press(KeyCode a,KeyCode b)=>Input.GetKey(a)||Input.GetKey(b);
        Material Finish(Color colour)
        {
            var material=new Material(surfaceShader){color=colour};finishes.Add(material);return material;
        }
        Transform Shape(PrimitiveType shape,string label,Transform parent,Vector3 pos,Vector3 scale,Material mat,bool solid=false)
        {
            var go=GameObject.CreatePrimitive(shape);go.name=label;go.transform.SetParent(parent,false);
            go.transform.localPosition=pos;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=mat;
            if(!solid){var collider=go.GetComponent<Collider>();collider.enabled=false;Destroy(collider);}
            return go.transform;
        }
        Transform Box(string name,Transform parent,Vector3 position,Vector3 size,Material mat,bool solid=false)=>Shape(PrimitiveType.Cube,name,parent,position,size,mat,solid);
        void Start()
        {
            integrated=Application.CanStreamedLevelBeLoaded(MainPath);
            smoke=Backlot.Boot.Flag("-yard-smoke")||Backlot.Boot.Flag("-yard-menu-smoke");
            Application.targetFrameRate=60;
            if(!integrated&&!Backlot.Boot.Flag("-batchmode")) Screen.SetResolution(1280,800,FullScreenMode.Windowed);
            var asphalt=Finish(new Color(.24f,.28f,.31f));var verge=Finish(new Color(.47f,.53f,.53f));
            var orange=Finish(new Color(.91f,.44f,.062f));var black=Finish(new Color(.09f,.115f,.13f));
            var glass=Finish(new Color(.24f,.4f,.49f));var steel=Finish(new Color(.55f,.61f,.63f));var red=Finish(new Color(.73f,.15f,.12f));
            Box("Gravel outside test patch",transform,new Vector3(0,-.65f,0),new Vector3(100,1,100),verge);
            Box("Solid substrate",transform,new Vector3(0,-.50f,0),new Vector3(16,1,30),asphalt,true);
            for(int i=-2;i<=2;i++)foreach(int sign in new[]{-1,1})
            {
                Box("Reflector stake",transform,new Vector3(sign*5.6f,.5f,i*4.7f),new Vector3(.085f,1,.085f),red);
                Box("Reflector",transform,new Vector3(sign*5.6f,.86f,i*4.7f),new Vector3(.092f,.18f,.092f),steel);
            }
            var shed=Finish(new Color(.41f,.16f,.14f));
            Box("Service shed",transform,new Vector3(-10,1.65f,9),new Vector3(5,3.3f,7),shed);
            Box("Shed roof",transform,new Vector3(-10,3.4f,9),new Vector3(5.4f,.25f,7.4f),black);
            Box("Roller door",transform,new Vector3(-9,1.35f,5.48f),new Vector3(2.7f,2.7f,.04f),steel);
            for(int i=0;i<12;i++)Box("Door seam",transform,new Vector3(-9,.14f+i*.22f,5.45f),new Vector3(2.7f,.017f,.02f),asphalt);
            var light=new GameObject("Winter sun").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.35f;light.shadows=LightShadows.Soft;
            light.transform.rotation=Quaternion.Euler(31,-38,0);RenderSettings.sun=light;
            RenderSettings.ambientLight=new Color(.54f,.63f,.73f);
            var cameraObject=new GameObject("Driver view");view=cameraObject.AddComponent<Camera>();view.fieldOfView=63;view.nearClipPlane=.08f;view.farClipPlane=120;
            view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=new Color(.57f,.68f,.77f);
            rig=new GameObject("WheelCollider tractor").transform;rig.position=spawn;
            body=rig.gameObject.AddComponent<Rigidbody>();body.mass=3100;body.centerOfMass=new Vector3(0,.08f,-.09f);
            body.linearDamping=.14f;body.angularDamping=1.5f;body.interpolation=RigidbodyInterpolation.Interpolate;
            var box=rig.gameObject.AddComponent<BoxCollider>();box.center=new Vector3(0,.25f,0);box.size=new Vector3(1.38f,.43f,2.65f);
            Box("Frame",rig,new Vector3(0,.22f,0),new Vector3(1.52f,.45f,2.8f),black);
            Box("Engine hood",rig,new Vector3(0,.66f,.82f),new Vector3(1.23f,.58f,1.18f),orange);
            Box("Rear housing",rig,new Vector3(0,.54f,-.94f),new Vector3(1.48f,.57f,.83f),orange);
            Box("Cab roof",rig,new Vector3(0,1.84f,-.42f),new Vector3(1.49f,.15f,1.32f),orange);
            foreach(float x in new[]{-.67f,.67f})foreach(float z in new[]{-1,.15f})
                Box("Cab pillar",rig,new Vector3(x,1.31f,z),new Vector3(.075f,1.04f,.075f),black);
            Box("Rear cab window",rig,new Vector3(0,1.31f,-1.005f),new Vector3(1.28f,.91f,.04f),glass);
            Box("Dash",rig,new Vector3(0,1.02f,.15f),new Vector3(1.32f,.15f,.26f),black);
            foreach(float x in new[]{-.47f,.47f})Box("Headlight",rig,new Vector3(x,.69f,1.425f),new Vector3(.25f,.14f,.05f),steel);
            for(int i=0;i<4;i++)
            {
                var wheel=new GameObject("Suspension "+i).transform;wheel.SetParent(rig,false);wheel.localPosition=wheelPositions[i];
                var w=wheels[i]=wheel.gameObject.AddComponent<WheelCollider>();w.radius=.46f;w.mass=34;w.suspensionDistance=.29f;
                var spring=w.suspensionSpring;spring.spring=42000;spring.damper=5600;w.suspensionSpring=spring;
                var tire=tires[i]=new GameObject("Tire visual "+i).transform;tire.SetParent(rig,false);
                var rubber=Shape(PrimitiveType.Cylinder,"Rubber",tire,Vector3.zero,new Vector3(.92f,.185f,.92f),black);rubber.localRotation=Quaternion.Euler(0,0,90);
                var rim=Shape(PrimitiveType.Cylinder,"Hub",tire,Vector3.zero,new Vector3(.51f,.192f,.51f),steel);rim.localRotation=rubber.localRotation;
            }
            blade=new GameObject("Moldboard assembly").transform;blade.SetParent(rig,false);
            a=new GameObject("Cutting edge A").transform;b=new GameObject("Cutting edge B").transform;a.SetParent(blade,false);b.SetParent(blade,false);
            a.localPosition=Vector3.left*1.29f;b.localPosition=Vector3.right*1.29f;
            Box("Cutting edge",blade,new Vector3(0,.045f,-.045f),new Vector3(2.58f,.09f,.09f),steel);
            for(int i=0;i<5;i++)
            {
                float t=i/4f;var facet=Box("Rolled moldboard",blade,new Vector3(0,.15f+i*.139f,-.115f-t*.22f+.11f*t*t),new Vector3(2.58f,.168f,.085f),orange);
                facet.localRotation=Quaternion.Euler(-26+28*t,0,0);
            }
            foreach(float x in new[]{-.43f,.43f})Box("Plow mount",rig,new Vector3(x,.28f,1.67f),new Vector3(.12f,.14f,.7f),black);
            PlaceBlade();
            var snowObject=new GameObject("Compute snow patch");snowObject.AddComponent<MeshRenderer>();patch=snowObject.AddComponent<MeshFilter>();
            snow=new Material(snowShader);config=ScriptableObject.CreateInstance<SnowPhysicsConfig>();
            plow=rig.gameObject.AddComponent<TractorPlowController>();
            plow.KeepHeading=true;
            if(sprayShader)
            {
                spray=new GameObject("Overflow snow spray").AddComponent<ParticleSystem>();
                spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=spray.main;main.loop=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.maxParticles=320;main.startLifetime=.47f;main.startSize=new ParticleSystem.MinMaxCurve(.045f,.105f);main.gravityModifier=1;
                var emission=spray.emission;emission.enabled=false;
                sprayMaterial=new Material(sprayShader);sprayMaterial.SetColor("_BaseColor",new Color(.88f,.93f,1));
                spray.GetComponent<ParticleSystemRenderer>().sharedMaterial=sprayMaterial;plow.ConfigureSpray(spray);
            }
            maxZ=spawn.z;Seed();Follow(true);
        }
        void Seed()
        {
            plow.Configure(body,wheels,a,b,config,origin,72,160,null,InitialDepth);
            if(!plow.ConfigureVisuals(deformation,patch,snow))
            {
                Debug.LogError("Dry snow yard requires compute shader support");
                if(smoke)Application.Quit(2);
                enabled=false;
            }
            initialMass=plow.Grid.TotalMassKg();
        }
        static float InitialDepth(float x,float z)
        {
            float layers=z< -4?.20f:z<3?.33f:.53f;
            float edge=Mathf.Clamp01((5.4f-Mathf.Abs(x))/.42f)*Mathf.Clamp01((12-Mathf.Abs(z))/.55f);
            return layers*edge;
        }
        void Update()
        {
            if(smoke)return;
            throttle=(Press(KeyCode.W,KeyCode.UpArrow)?1:0)-(Press(KeyCode.S,KeyCode.DownArrow)?1:0);
            steer=(Press(KeyCode.D,KeyCode.RightArrow)?1:0)-(Press(KeyCode.A,KeyCode.LeftArrow)?1:0);
            braking=Input.GetKey(KeyCode.Space)||help;
            if(Input.GetKeyDown(KeyCode.C))cab=!cab;
            if(Input.GetKeyDown(KeyCode.F1))help=!help;
            if(Input.GetKeyDown(KeyCode.R))reset=true;
            if(Input.GetKeyDown(KeyCode.Escape)){if(integrated)help=!help;else if(help)help=false;else Application.Quit();}
        }
        void PlaceBlade()
        {
            blade.localRotation=Quaternion.Euler(0,yaw,0);
            var basePoint=rig.TransformPoint(new Vector3(0,0,1.98f));basePoint.y=lift;
            blade.position=basePoint;
        }
        void FixedUpdate()
        {
            if(!body)return;
            float dt=Time.fixedDeltaTime;
            if(reset)
            {
                reset=false;body.position=spawn;body.rotation=Quaternion.identity;rig.SetPositionAndRotation(spawn,Quaternion.identity);
                body.linearVelocity=body.angularVelocity=Vector3.zero;yaw=25;lift=.045f;PlaceBlade();if(spray)spray.Clear();Seed();Follow(true);return;
            }
            if(smoke)
            {
                ticks++;smokeStopped|=body.position.z>4.2f||ticks>=250;
                throttle=ticks>25&&!smokeStopped?1:0;braking=throttle==0;
                steer=Mathf.Clamp(-rig.forward.x*2.1f-body.position.x*.32f,-1,1);
                maxZ=Mathf.Max(maxZ,body.position.z);peakSpeed=Mathf.Max(peakSpeed,body.linearVelocity.magnitude);
                peakReaction=Mathf.Max(peakReaction,plow.LastBladeForce.magnitude);
                if(ticks==355)
                {
                    double drift=System.Math.Abs(plow.Grid.TotalMassKg()-initialMass)/initialMass;
                    float before=0,after=0;int count=0;
                    for(int z=0;z<plow.Grid.Depth;z++)for(int x=0;x<plow.Grid.Width;x++)
                    {
                        var p=plow.Grid.WorldCenter(x,z);
                        if(Mathf.Abs(p.x)>.70f || p.z< -6 || p.z> -1)continue;
                        before+=InitialDepth(p.x,p.z);after+=plow.Grid.Surface(plow.Grid.Index(x,z));count++;
                    }
                    bool pass=maxZ>-2 && peakSpeed<9 && peakReaction>300 && drift<.005 && after<before*.70f;
                    Debug.Log($"YARD {(pass?"PASS":"FAIL")}: Z {maxZ:F2}, peak speed {peakSpeed:F2} m/s, reaction {peakReaction:F0} N, mean test lane depth {before/count:F3} → {after/count:F3} m, relative mass drift {drift:E3}");
                    if(pass&&integrated&&Backlot.Boot.Flag("-yard-menu-smoke"))
                    {menuSmokeReturned=true;Leave();return;}
                    if(pass && Backlot.Boot.Arg("-yard-shot") is string shot) {ScreenCapture.CaptureScreenshot(shot);}
                    if(!pass||Backlot.Boot.Arg("-yard-shot")==null)Application.Quit(pass?0:1);
                }
                if(ticks==375)Application.Quit(0);
            }
            else
            {
                if(!help)
                {
                    yaw=Mathf.Clamp(yaw+((Input.GetKey(KeyCode.E)?1:0)-(Input.GetKey(KeyCode.Q)?1:0))*47*dt,-35,35);
                    lift=Mathf.Clamp(lift+((Input.GetKey(KeyCode.I)?1:0)-(Input.GetKey(KeyCode.K)?1:0))*.59f*dt,.024f,.82f);
                }
            }
            PlaceBlade();
            float speed=Vector3.Dot(body.linearVelocity,rig.forward);
            float target=throttle>0?6:3;
            bool opposing=throttle*speed<-.35f;
            float torque=braking||opposing?0:throttle*1900*Mathf.Clamp01((target-Mathf.Abs(speed))*1.6f);
            if(Mathf.Abs(body.position.x)>7.3f || Mathf.Abs(body.position.z)>14 || body.position.y<-.3f)reset=true;
            for(int i=0;i<4;i++)
            {
                var w=wheels[i];w.steerAngle=i<2?Mathf.MoveTowards(w.steerAngle,steer*32,125*dt):0;
                w.motorTorque=torque;w.brakeTorque=braking||opposing?2300:Mathf.Abs(throttle)<.01f?280:0;
                w.GetWorldPose(out var pos,out var rot);tires[i].SetPositionAndRotation(pos,rot);
            }
        }
        void LateUpdate(){if(body)Follow(false);}
        void Follow(bool snap)
        {
            var p=rig.position;var forward=Vector3.ProjectOnPlane(rig.forward,Vector3.up).normalized;
            var wanted=cab?rig.TransformPoint(new Vector3(-.34f,1.48f,-.37f)):p-forward*5.25f+rig.right*1.25f+Vector3.up*3.15f;
            view.transform.position=snap||cab?wanted:Vector3.Lerp(view.transform.position,wanted,1-Mathf.Exp(-10*Time.deltaTime));
            view.transform.rotation=Quaternion.LookRotation(cab?forward+Vector3.down*.14f:p+forward*2.05f-view.transform.position);
        }
        void OnGUI()
        {
            if(!body || !plow)return;
            GUI.Box(new Rect(14,14,271,79),"SNÖPROVBANA   /   −10 °C");
            var style=GUI.skin.label;
            GUI.Label(new Rect(27,40,248,22),$"{body.linearVelocity.magnitude*3.6f:0.0} km/h     Plog {yaw:+0;-0;0}°   /   {lift*100:0} cm",style);
            GUI.Label(new Rect(27,62,248,22),$"Plogmotstånd {plow.LastBladeForce.magnitude/1000:0.0} kN",style);
            if(GUI.Button(new Rect(Screen.width-132,14,118,27),"Reglage  F1"))help=!help;
            if(!help)return;
            var panel=new Rect((Screen.width-440)*.5f,(Screen.height-266)*.5f,440,266);
            GUI.Box(panel,"Reglage");
            var text=new Rect(panel.x+24,panel.y+37,402,192);
            GUI.Label(text,"W / S eller ↑ / ↓      Kör framåt / backa\nA / D eller ← / →      Styr\nMellanslag              Bromsa\nQ / E                        Vinkla plogen\nI / K                          Höj / sänk plogen\nC                              Byt kamera\nR                              Återställ traktor och snö\n"+(integrated?"Esc                           Öppna / stäng reglage":"Esc                           Stäng panelen / avsluta"));
            float left=integrated?panel.center.x-130:panel.center.x-65;
            if(GUI.Button(new Rect(left,panel.yMax-37,122,25),"Fortsätt köra"))help=false;
            if(integrated&&GUI.Button(new Rect(left+134,panel.yMax-37,122,25),"Till startmenyn"))Leave();
        }
        void Leave()=>SceneManager.LoadScene(MainPath);
        void OnDestroy()
        {
            if(config)Destroy(config);if(snow)Destroy(snow);if(sprayMaterial)Destroy(sprayMaterial);
            foreach(var material in finishes)Destroy(material);
        }
    }
}
