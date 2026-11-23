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
        int radioStation;
        readonly List<Material> radioReadouts=new();
        readonly Texture2D[] stationCards=new Texture2D[3];
        void RefreshStationCard()
        {
            if(!stationCards[radioStation]) stationCards[radioStation]=TextTex.Sign(new[]{new TextTex.Line(StationNames[radioStation],124,.5f)},3.8f,1,bg:0x143735,ink:0xa9e4c7,border:false);
            foreach(var face in radioReadouts) face.SetTexture("_BaseMap",stationCards[radioStation]);
        }
        static readonly string[] StationNames={"FM 89,2 · Snöpass","FM 94,7 · Norrsken","FM 102,4 · Vinterväg"};
        void TuneCabRadio()
        {
            if(!IgnitionOn(active)) return;
            radioStation=(radioStation+1)%StationNames.Length;
            if(cabRadio)
            {
                cabRadio.Stop(); if(radioLoop) Destroy(radioLoop);
                radioLoop=MakeSnowMusic(radioStation); cabRadio.clip=radioLoop;
                if(radioOn) cabRadio.Play();
            }
            RefreshStationCard();
            Toast(StationNames[radioStation],2.5f);
        }
        internal AudioSource CabRadioSource => cabRadio;
        internal bool CabRadioOn => radioOn;
        internal Vector2 CabRadioButtonPoint => cam.WorldToScreenPoint(cabKeys[active][2].key.position);

        void MountParkedCabKeys()
        {
            if(parkedLoader?.cabInterior==null)return;
            var selected=cabKeys["loader"];
            cabKeys.Remove("loader");
            MountCabKeys("loader",parkedLoader.cabInterior,new Vector3(.34f,2.43f,.013f),new Vector3(0,.32f,-1),.91f);
            cabKeys[ParkedLoaderKey]=cabKeys["loader"];cabKeys["loader"]=selected;
            if(falkenSlot?.cabInterior)
            {
                cabKeys.Remove("loader");
                MountCabKeys("loader",falkenSlot.cabInterior,new Vector3(.34f,2.43f,.013f),new Vector3(0,.32f,-1),.91f);
                cabKeys[FalkenParkingKey]=cabKeys["loader"];cabKeys["loader"]=selected;
            }
        }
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
            if(machine=="exc") panel.localPosition+=new Vector3(.075f,0,.015f);
            var keys = new List<(Transform key, Material material, System.Action click, System.Func<bool> state)>();
            cabKeys.Add(machine,keys);
            var fm=CabHardware("fm_radio",panel);
            // Low-profile fascia mounts, lowered on the loader to clear its analog cluster.
            fm.localPosition=machine switch {
                "loader" => new Vector3(.064f,-.054f,.008f),
                "salt" => new Vector3(.027f,-.034f,.055f),
                _ => new Vector3(.064f,-.036f,.055f)
            };
            var switches=CabHardware("light_bank",panel);
            var work=FindDeep(switches,"work"); var beacon=FindDeep(switches,"beacon");
            if(machine=="loader")
            {
                fm.SetParent(dashboard,false);
                var tray=CabHardware("headliner_tray",dashboard);
                tray.localPosition=new Vector3(0,2.901f,.007f);
                tray.localRotation=Quaternion.LookRotation(new Vector3(0,-.38f,-1));
                fm.SetParent(tray,false); fm.localPosition=new Vector3(-.031f,0,.004f);
                fm.localRotation=Quaternion.identity; fm.localScale=Vector3.one*.89f;
                var spine=CabHardware("gauge_switch_spine",dashboard);
                spine.localPosition=new Vector3(0,2.534f,-.07f);
                spine.localRotation=Quaternion.LookRotation(new Vector3(0,.25f,-1));
                work.SetParent(spine,false); beacon.SetParent(spine,false);
                work.localPosition=new Vector3(0,.011f,.006f);
                beacon.localPosition=new Vector3(0,.039f,.006f);
                work.localScale=beacon.localScale=Vector3.one*.65f;
                Destroy(switches.gameObject);
            }
            else if(machine=="salt")
            {
                fm.localPosition=new Vector3(.04f,-.025f,.05f);
                switches.localPosition=new Vector3(-.124f,.066f,.022f);
            }
            else if(machine=="blower")
            {
                fm.localPosition=new Vector3(.01f,-.058f,.014f);
                switches.localPosition=new Vector3(-.224f,-.027f,.002f);
            }
            var comm=CabHardware("two_way",panel);
            comm.localPosition=machine switch {
                "loader" => new Vector3(.107f,-.113f,.003f),
                "blower" => new Vector3(.06f,-.143f,.038f),
                "exc" => new Vector3(.12f,-.113f,.045f),
                _ => new Vector3(.145f,-.096f,.099f)
            };
            comm.localScale=Vector3.one*.74f;
            if(machine=="loader")
            {
                comm.SetParent(fm.parent,false);
                comm.localPosition=new Vector3(.086f,.006f,-.003f);
                comm.localRotation=Quaternion.identity;
                comm.localScale=Vector3.one*.70f;
            }
            void Bind(Transform key,Transform indicator,System.Action press,System.Func<bool> state)
            {
                var material=indicator.GetComponentInChildren<MeshRenderer>().material;
                keys.Add((key,material,press,state));
            }
            Bind(work,work,()=>ToggleMachineLight(false),()=>machineLights[machine].work);
            Bind(beacon,beacon,()=>ToggleMachineLight(true),()=>machineLights[machine].beacon);
            Bind(FindDeep(fm,"power"),FindDeep(fm,"power_lamp"),ToggleCabRadio,()=>radioOn && IgnitionOn(machine));
            var knob=FindDeep(fm,"fm_tuner");
            if(knob)
            {
                // Separate small hitbox for the tuning knob; keep it clear of the FM power switch.
                var tuner=Node("FM tuner target",knob,0,0,.006f);
                tuner.localScale=Vector3.one*.48f;
                var material=knob.GetComponentInChildren<MeshRenderer>().material;
                keys.Add((tuner,material,()=>{int station=radioStation;TuneCabRadio();if(station!=radioStation)knob.Rotate(Vector3.forward,30,Space.Self);},()=>radioOn && IgnitionOn(machine)));
            }
            var face=new Material(Mats.Std(0xffffff,twoSided:true));
            face.SetFloat("_Display",1);
            Kit.Mesh(new MB().Plane(.074f,.018f).Mesh("FM station readout"),face,fm,-.037f,.008f,.0164f,false);
            radioReadouts.Add(face); RefreshStationCard();
            var extras=panel;
            if(machine=="loader" || machine=="salt" || machine=="blower")
            {
                // Bolt the switch cassette to the console top or to the truck centre fascia.
                extras=Node(machine+" mounted switch cassette",dashboard);
                extras.localPosition=machine=="loader"?new Vector3(-.53f,2.205f,-.392f):machine=="salt"?new Vector3(.045f,1.947f,3.052f):new Vector3(.27f,1.326f,.38f);
                extras.localRotation=Quaternion.LookRotation(machine=="loader"?new Vector3(.18f,1,-.28f):machine=="salt"?new Vector3(.18f,.35f,-1):new Vector3(.04f,1,-.55f));
                Kit.Box(.205f,.113f,.045f,Mats.Std(0x22272a),0,0,-.014f,extras,false);
            }
            MountExtraCabKeys(machine,extras,extras!=panel);
            var ignition=machine switch {
                "loader"=>new Vector3(.30f,2.49f,.018f), "salt"=>new Vector3(.29f,2.25f,3.06f),
                "blower"=>new Vector3(-.19f,1.55f,.52f), "exc"=>new Vector3(.49f,1.75f,.89f),
                "lorry"=>new Vector3(.33f,2.22f,3.00f),
                _=>Vector3.zero };
            if(machine=="harv"||machine=="fwd")
            {
                var eye=machine=="harv"?harv.eye:fwd.eye;
                ignition=new Vector3(eye[0]-.19f,eye[1]-.34f,eye[2]+.56f);
            }
            MountCabIgnition(machine,machine=="exc"?exc.house:dashboard,ignition);
        }

        // Pick the physical switch in its own local box, using the same mirrored projection as the display.
        bool TryCabClick(Mouse mouse)
        {
            if (walking || camMode!="cab" || (Hud.I && Hud.I.Blocking) || !mouse.leftButton.wasPressedThisFrame) return false;
            return ClickCabPoint(mouse.position.ReadValue());
        }
        bool ClickCabPoint(Vector2 point)
        {
            if (!cabKeys.TryGetValue(OccupiedSwitchBank,out var keys)) return false;
            var projection=cam.projectionMatrix;
            cam.ResetProjectionMatrix();
            var ray=cam.ScreenPointToRay(new Vector3(Screen.width-point.x,point.y));
            cam.projectionMatrix=projection;
            float best=float.PositiveInfinity; System.Action chosen=null;
            foreach(var entry in keys)
            {
                var center=cam.WorldToScreenPoint(entry.key.position);
                if(center.z<=0 || center.z>1.5f)continue;
                // Prefer the cap under the pointer rather than a neighbouring control's
                // padded hit box just in front of it (notably on the angled truck fascia).
                var local=new Ray(entry.key.InverseTransformPoint(ray.origin),entry.key.InverseTransformVector(ray.direction));
                var hitSize=entry.key.name=="ignition_click"?new Vector3(.050f,.050f,.040f):new Vector3(.043f,.040f,.029f);
                if(!new Bounds(Vector3.zero,hitSize).IntersectRay(local))continue;
                float score=((Vector2)center-point).sqrMagnitude;
                if(score<best){best=score;chosen=entry.click;}
            }
            if(chosen==null) return false;
            chosen(); return true;
        }
        void UpdateCabKeys()
        {
            if (cabRadio)
            {
                // Use unscaled time so the Audio menu previews changes while paused.
                cabRadio.volume = Mathf.MoveTowards(cabRadio.volume, radioOn && IgnitionOn(active) ? Settings.MusicVolume : 0,
                    Time.unscaledDeltaTime / .09f);
                if ((!radioOn || !IgnitionOn(active)) && cabRadio.volume == 0 && cabRadio.isPlaying) cabRadio.Pause();
                else if (radioOn && IgnitionOn(active) && !cabRadio.isPlaying) cabRadio.UnPause();
            }
            if(walking || camMode!="cab" || !cabKeys.TryGetValue(OccupiedSwitchBank,out var keys)) return;
            foreach(var entry in keys)
            {
                bool on=entry.state();
                if(entry.material)entry.material.SetColor("_Emission",on?Hex(0x75bbad).linear*.30f:Color.black);
            }
        }

        void ToggleCabRadio()
        {
            if(!radioOn && !IgnitionOn(active)) return;
            radioOn=!radioOn;
            if (radioOn)
            {
                if (!cabRadio)
                {
                    // One 2D source for the session, independent of the vehicle audio and its filters.
                    cabRadio=Node("Cab radio",transform).gameObject.AddComponent<AudioSource>();
                    cabRadio.playOnAwake=false; cabRadio.loop=true; cabRadio.volume=0;
                    radioLoop=MakeSnowMusic(radioStation); cabRadio.clip=radioLoop;
                    cabRadio.Play();
                }
                else if (!cabRadio.isPlaying) cabRadio.UnPause();
            }
            Toast(radioOn?"Musik på":"Musik av",1.2f);
        }
        static AudioClip MakeSnowMusic(int station)
        {
            const int hz=24000, frames=24*hz;
            const float beat=.75f;
            var data=new float[frames*2];
            // Original eight-bar score at 80 BPM: soft felt keys and a quiet sustained bed, no samples.
            int[,] voicings={{50,57,64},{46,57,62},{53,57,64},{48,55,62},
                            {50,57,64},{46,57,60},{43,58,62},{45,55,61}};
            (float beat,int midi,float level)[][] melody = {
                new[] {(.5f,69,.21f),(1.75f,65,.16f),(3f,64,.14f)},
                new[] {(.75f,62,.17f),(2.5f,65,.17f)},
                new[] {(.5f,67,.16f),(1.5f,69,.20f),(3.25f,72,.14f)},
                new[] {(.75f,67,.17f),(2.75f,64,.14f)},
                new[] {(.5f,69,.21f),(1.75f,65,.16f),(3f,64,.14f)},
                new[] {(.75f,62,.17f),(2.5f,60,.15f)},
                new[] {(.5f,62,.16f),(2f,65,.18f),(3.25f,69,.14f)},
                new[] {(.75f,67,.15f),(2.5f,64,.17f),(3.5f,61,.13f)}
            };
            void Note(int midi,float start,float length,float gain,float pan,bool sustained)
            {
                int first=Mathf.RoundToInt(start*hz), count=Mathf.RoundToInt(length*hz);
                float omega=2*Mathf.PI*440*Mathf.Pow(2,(midi-69+(station==1?-5:station==2?3:0))/12f);
                float left=gain*Mathf.Sqrt(.5f*(1-pan)), right=gain*Mathf.Sqrt(.5f*(1+pan));
                for(int i=0;i<count;i++)
                {
                    float t=i/(float)hz, phase=omega*t;
                    float attack=Mathf.SmoothStep(0,1,t/(sustained?.55f:.025f));
                    float release=Mathf.SmoothStep(0,1,(length-t)/(sustained?.85f:.46f));
                    float tone=Mathf.Sin(phase)+(sustained?.10f:.23f*Mathf.Exp(-3*t))*Mathf.Sin(2*phase);
                    if (!sustained) tone=(tone+.055f*Mathf.Exp(-8*t)*Mathf.Sin(3.01f*phase))*Mathf.Exp(-1.9f*t);
                    float sample=tone*attack*release;
                    // Wrap notes and quiet stereo reflections onto the loop, including their tails.
                    int k=2*((first+i)%frames), echo=2*((first+i+3197)%frames);
                    data[k]+=sample*left; data[k+1]+=sample*right;
                    data[echo]+=sample*right*.11f; data[echo+1]+=sample*left*.11f;
                }
            }
            for(int bar=0;bar<8;bar++)
            {
                float start=bar*4*beat;
                for(int voice=0;voice<3;voice++) Note(voicings[bar,voice],start,3.52f,.040f,(voice-1)*.39f,true);
                Note(voicings[bar,0],start+.15f,1.8f,.11f,-.08f,false);
                if(station==0) foreach(var note in melody[bar]) Note(note.midi,start+beat*note.beat,1.56f,note.level,.24f,false);
                else if(station==1) { Note(voicings[(bar+3)%8,2]+7,start+.36f,2.4f,.18f,-.35f,true); Note(voicings[bar,1]+12,start+1.63f,1.3f,.15f,.33f,false); }
                else for(int beatIndex=0;beatIndex<6;beatIndex++) Note(voicings[bar,(beatIndex*2+bar)%3]+12,start+beatIndex*.5f,.42f,.125f,(beatIndex%2==0?-.28f:.28f),false);
            }
            var clip=AudioClip.Create(StationNames[station],frames,2,hz,false);
            clip.SetData(data,0); return clip;
        }

        internal bool CheckRadioLoopAndTuner()
        {
            if(!TestCabRadio() || cabKeys[active].Count<4)return false;
            if(!radioOn)ToggleCabRadio();
            var source=cabRadio;
            bool ok=true;
            for(int n=0;n<3;n++)
            {
                var clip=source.clip;var start=new float[4];var end=new float[4];
                ok &= clip.GetData(start,0) && clip.GetData(end,clip.samples-2) && clip.channels==2;
                float seam=Mathf.Max(Mathf.Abs(start[0]-end[2]),Mathf.Abs(start[1]-end[3]));
                var p=cam.WorldToViewportPoint(cabKeys[active][3].key.position);
                var old=radioStation;
                bool click=p.z>0 && p.x>0 && p.x<1 && p.y>0 && p.y<1 && ClickCabPoint(cam.WorldToScreenPoint(cabKeys[active][3].key.position));
                ok &= click && old!=radioStation && source==cabRadio && clip!=source.clip && seam<.008f;
                Debug.Log($"TEST FM {active}: station {old}, PCM stereo seam {seam:F5}, physical tune {click && old!=radioStation}");
            }
            if(radioOn)ToggleCabRadio();
            return ok;
        }

        internal bool TestCabRadio()
        {
            if (!cabKeys.TryGetValue(active,out var keys) || keys.Count < 3) return false;
            for(int i=0;i<3;i++)
            {
                var entry=keys[i];
                var point=cam.WorldToScreenPoint(entry.key.position);
                if (point.z <= 0 || point.x < 0 || point.x > Screen.width || point.y < 0 || point.y > Screen.height)
                {
                    Debug.Log($"Cab switch out of view on {active}: {point}");
                    return false;
                }
                bool before=entry.state();
                if (!ClickCabPoint(point) || entry.state()==before || !ClickCabPoint(point) || entry.state()!=before) return false;
            }
            return cabRadio && cabRadio.loop && cabRadio.clip == radioLoop;
        }
        void ReleaseCabRadio()
        {
            if(radioLoop) Destroy(radioLoop);
            foreach(var card in stationCards) if(card) Destroy(card);
            foreach(var material in radioReadouts) if(material) Destroy(material);
        }
    }
}
