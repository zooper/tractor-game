using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        readonly Dictionary<string,List<(Transform key, Material material, System.Action click, System.Func<bool> state)>> cabKeys = new();
        AudioSource cabRadio;
        AudioClip radioLoop;
        bool radioOn;

        void BuildCabKeys()
        {
            // Mount coordinates are relative to the body/house or imported interior in metres.
            MountCabKeys("loader",loader.cabInterior,new Vector3(.34f,2.43f,.013f),new Vector3(0,.32f,-1),.91f);
            if (!SNOW)
                MountCabKeys("exc",exc.cabInterior,new Vector3(.35f,2.605f,.752f),new Vector3(.5f,.48f,-1),.73f);
            if (SNOW)
            {
                MountCabKeys("salt",saltTruck.g,new Vector3(.02f,2.174f,3.22f),new Vector3(.42f,.78f,-1));
                MountCabKeys("blower",blower.g,new Vector3(.23f,1.39f,.52f),new Vector3(0,1.5f,-1),.85f);
            }
            if (RURAL) MountCabKeys("lorry",lorry.g,new Vector3(.24f,2.223f,3.00f),new Vector3(.27f,1f,-1));
            if (FOREST)
            {
                MountCabKeys("harv",harv.g,new Vector3(.29f,2.427f,1.49f),new Vector3(-.25f,1f,-1));
                MountCabKeys("fwd",fwd.g,new Vector3(.29f,2.178f,2.24f),new Vector3(-.25f,1f,-1));
            }
        }

        void MountCabKeys(string machine,Transform dashboard,Vector3 position,Vector3 facing,float size=1)
        {
            if (!dashboard) return;
            var panel = U.Node(machine+" dashboard switch bank",dashboard);
            panel.localPosition=position;
            panel.localRotation=Quaternion.LookRotation(facing);
            panel.localScale=Vector3.one*size;
            var keys = new List<(Transform key, Material material, System.Action click, System.Func<bool> state)>();
            cabKeys.Add(machine,keys);
            // Recess the bezel into the fascia; only the caps and labels stand proud.
            Kit.Box(.198f,.063f,machine=="blower"?.19f:.060f,Mats.Std(0x232c33),0,0,machine=="blower"?-.09f:-.024f,panel);
            void Button(float x,string label,int color,System.Action press,System.Func<bool> state)
            {
                var m=Mats.Std(color);
                var key=Kit.Box(.050f,.041f,.013f,m,x,0,.009f,panel);
                var text=TextTex.Sign(new[] { new TextTex.Line(label,240,.5f) },1,1,bg:color,ink:0xffffff,border:false);
                var face=new MB().Plane(.043f,.040f).Mesh("switch label");
                Kit.Mesh(face,Mats.Std(0xffffff,tex:text,twoSided:true),key,0,0,.0075f,false);
                keys.Add((key,m,press,state));
            }
            Button(.06f,"U",0x385976,()=>ToggleMachineLight(false),()=>machineLights[machine].work);
            Button(0,"Y",0x815424,()=>ToggleMachineLight(true),()=>machineLights[machine].beacon);
            Button(-.06f,"M",0x345850,ToggleCabRadio,()=>radioOn);
        }

        // Pick the physical switch in its own local box, using the same mirrored projection as the display.
        bool TryCabClick(Mouse mouse)
        {
            if (camMode!="cab" || !mouse.leftButton.wasPressedThisFrame) return false;
            return ClickCabPoint(mouse.position.ReadValue());
        }
        bool ClickCabPoint(Vector2 point)
        {
            if (!cabKeys.TryGetValue(active,out var keys)) return false;
            var projection=cam.projectionMatrix;
            cam.ResetProjectionMatrix();
            var ray=cam.ScreenPointToRay(new Vector3(Screen.width-point.x,point.y));
            cam.projectionMatrix=projection;
            float nearest=1.5f; System.Action chosen=null;
            foreach(var entry in keys)
            {
                var local=new Ray(entry.key.InverseTransformPoint(ray.origin),entry.key.InverseTransformVector(ray.direction));
                if(new Bounds(Vector3.zero,new Vector3(.054f,.049f,.029f)).IntersectRay(local,out float d) && d<nearest)
                { nearest=d; chosen=entry.click; }
            }
            if(chosen==null) return false;
            chosen(); return true;
        }
        void UpdateCabKeys()
        {
            if(camMode!="cab" || !cabKeys.TryGetValue(active,out var keys)) return;
            foreach(var entry in keys) entry.material.SetColor("_Emission",entry.state()?Hex(0x75bbad).linear*.30f:Color.black);
        }

        void ToggleCabRadio()
        {
            radioOn=!radioOn;
            if(radioOn && !cabRadio)
            {
                cabRadio=gameObject.AddComponent<AudioSource>();
                cabRadio.playOnAwake=false; cabRadio.loop=true; cabRadio.volume=.22f;
                radioLoop=MakeSnowMusic(); cabRadio.clip=radioLoop;
            }
            if(radioOn) cabRadio.Play(); else cabRadio.Pause();
            Toast(radioOn?"Musik på":"Musik av",1.2f);
        }
        static AudioClip MakeSnowMusic()
        {
            const int hz=24000, seconds=24;
            var data=new float[hz*seconds];
            // Original eight-bar loop: a soft electric-piano arpeggio and a quiet bass.
            int[,] chords={{50,57,60,64},{46,53,57,60},{53,60,64,67},{48,55,58,62},
                           {50,57,60,64},{46,53,57,60},{55,62,65,69},{48,55,60,64}};
            int[] order={0,1,2,3,1,2,3,2};
            void Note(int midi,int start,float length,float level)
            {
                float f=440*Mathf.Pow(2,(midi-69)/12f), tau=Mathf.PI*2;
                int n=(int)(hz*length);
                for(int i=0;i<n;i++)
                {
                    float t=i/(float)hz;
                    float env=Mathf.Min(1,t*65)*Mathf.Min(1,(length-t)*12)*Mathf.Exp(-t*2.1f);
                    data[(start+i)%data.Length]+=(Mathf.Sin(t*tau*f)+.22f*Mathf.Sin(t*tau*f*2)+.07f*Mathf.Sin(t*tau*f*3))*env*level;
                }
            }
            for(int bar=0;bar<8;bar++)
            {
                for(int q=0;q<8;q++) Note(chords[bar,order[q]]+12,(int)((bar*3+q*.375f)*hz),1.28f,.075f);
                for(int q=0;q<2;q++) Note(chords[bar,q]-12,(int)((bar*3+q*1.5f)*hz),2.15f,.10f);
            }
            var clip=AudioClip.Create("Snöpass",data.Length,1,hz,false);
            clip.SetData(data,0); return clip;
        }

        internal bool TestCabRadio()
        {
            if (!cabKeys.TryGetValue(active,out var keys) || keys.Count != 3) return false;
            foreach (var entry in keys)
            {
                var point=cam.WorldToScreenPoint(entry.key.position);
                if (point.z <= 0 || point.x < 0 || point.x > Screen.width || point.y < 0 || point.y > Screen.height)
                {
                    Debug.Log($"Cab switch out of view on {active}: {point}");
                    return false;
                }
                bool before=entry.state();
                if (!ClickCabPoint(point) || entry.state()==before || !ClickCabPoint(point) || entry.state()!=before) return false;
            }
            return cabRadio && !cabRadio.isPlaying && radioLoop.samples==576000;
        }
        void ReleaseCabRadio() { if(radioLoop) Destroy(radioLoop); }
    }
}
