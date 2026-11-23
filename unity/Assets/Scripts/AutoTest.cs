using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Backlot
{
    // Read-only tap on the music source, attached only during the cab-music test.
    internal sealed class CabMusicTestMeter : MonoBehaviour
    {
        internal volatile float Rms;
        void OnAudioFilterRead(float[] data,int channels)
        {
            float sum=0;
            foreach(float sample in data) sum+=sample*sample;
            Rms=Mathf.Sqrt(sum/data.Length);
        }
    }

    // Scripted build checks: -autotest dig -shots /tmp/u -logFile /tmp/u/log.txt
    public class AutoTest : MonoBehaviour
    {
        string dir;
        public void Run(string name) { dir = Boot.Arg("-shots", "/tmp/backlot"); Directory.CreateDirectory(dir); StartCoroutine(Main(name)); }

        IEnumerator Shot(string n)
        {
            var path = Path.Combine(dir, n + ".png");
            if (Application.isBatchMode && (Boot.Arg("-autotest")=="snow-bugs" || Boot.Arg("-autotest")=="blender-batch" || Boot.Arg("-autotest")=="plume" || Boot.Arg("-autotest")=="second-cabs" || Boot.Arg("-autotest")=="rink-playtest" || Boot.Arg("-autotest")=="winter-cab-playtest") &&
                SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                yield return null;
                if(n=="rink_assets") Game.I.PreviewRinkAssets(true);
                if(n=="coworker_driver") Game.I.PreviewCoworkerDriver();
                if(n.StartsWith("salt_signals_")) Game.I.FrameSaltSignals(n.EndsWith("rear"));
                CaptureCamera(path);
            }
            else
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(path);
            }
            yield return null;
            Debug.Log($"TEST shot {n}");
        }
        void CaptureCamera(string path)
        {
            var rt = RenderTexture.GetTemporary(1280, 720, 24);
            var request = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(Game.I.cam, request);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var pixels = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            File.WriteAllBytes(path, pixels.EncodeToPNG());
            Destroy(pixels);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
        }
        IEnumerator Hold(Inp i, float secs) { Inp.Override = i; float t = 0; while (t < secs) { t += Time.deltaTime; yield return null; } Inp.Override = null; }
        static void Log(string s) => Debug.Log("TEST " + s);

        IEnumerator CabMusic(Game g, string scenario)
        {
            Hud.I.Default();
            g.shift.started=true;
            var kb=InputSystem.AddDevice<Keyboard>();
            var mouse=InputSystem.AddDevice<Mouse>();
            IEnumerator Press(Key key)
            {
                InputSystem.QueueStateEvent(kb,new KeyboardState(key));
                yield return null;
                InputSystem.QueueStateEvent(kb,new KeyboardState());
                yield return null;
            }
            IEnumerator CabClick()
            {
                var state=new MouseState { position=g.CabRadioButtonPoint };
                InputSystem.QueueStateEvent(mouse,state.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse,state.WithButton(MouseButton.Left,false));
                yield return null;
            }
            void Check(bool ok,string message)
            {
                if (!ok) throw new System.InvalidOperationException(message);
            }
            UnityEngine.UIElements.VisualElement Slider(string name) => UnityEngine.UIElements.UQueryExtensions.Q(Hud.I.root,name);
            IEnumerator Point(string slider, float fraction, bool down)
            {
                var rect=Slider(slider).worldBound;
                float scale=Screen.width/Hud.I.root.worldBound.width;
                var point=new Vector2((rect.xMin+8+(rect.width-16)*fraction)*scale,Screen.height-rect.center.y*scale);
                InputSystem.QueueStateEvent(mouse,new MouseState { position=point }.WithButton(MouseButton.Left,down));
                yield return null;
            }
            var pad=InputSystem.AddDevice<Gamepad>();
            IEnumerator Dpad(GamepadButton key)
            {
                InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(key)); yield return null;
                InputSystem.QueueStateEvent(pad,new GamepadState()); yield return null;
            }
            bool Near(float a,float b) => Mathf.Abs(a-b)<.011f;
            bool volumeTest=scenario=="music-volume";
            bool restart=scenario=="music-volume-restart";
            try
            {
                if(restart)
                {
                    Check(Near(Settings.MusicVolume,.37f) && Near(Settings.EffectsVolume,.58f) && !g.CabRadioOn,"restart restores both levels but not power");
                    yield return Press(Key.Escape);
                    Check(Hud.I.HasPanel("pause") && Slider("music-volume")!=null && Slider("effects-volume")!=null,"both saved sliders appear directly on Pause");
                    var mixer=Sfx.Output.GetComponent<AudioSource>().outputAudioMixerGroup.audioMixer;
                    Check(mixer.GetFloat("EffectsGain",out float restored) && Mathf.Abs(restored-20*Mathf.Log10(Settings.EffectsVolume))<.01f,"restart applies saved effects gain");
                    Hud.I.Default();
                }
                yield return Press(Key.C);
                yield return new WaitForSecondsRealtime(.4f);
                Check(g.camMode=="cab" && !g.CabRadioOn,"cab opens with music off");
                yield return CabClick();
                var source=g.CabRadioSource;
                Check(g.CabRadioOn && source && source.isPlaying,"physical switch starts playback");
                var meter=source.gameObject.AddComponent<CabMusicTestMeter>();
                bool muted=AudioListener.volume==0;
                float Signal()
                {
                    if(!muted)return meter.Rms;
                    var window=new float[1024];
                    if(!source.clip.GetData(window,source.timeSamples))return 0;
                    double sum=0;foreach(float s in window)sum+=s*s;
                    return (float)System.Math.Sqrt(sum/window.Length)*source.volume;
                }
                yield return new WaitForSecondsRealtime(.9f);
                float on=Signal();
                Log($"cab music: initial {(muted?"pre-mute PCM":"DSP")} RMS {on:F5}, playhead {source.time:F2} s, gain {source.volume:F2}");
                Check(on>.0001f && source.volume>0 && source.timeSamples>0,"music source advances through a nonzero signal");
                if(restart)
                {
                    Check(Near(source.volume,.37f),"restart plays at saved gain");
                    Log($"restart: music {Settings.MusicVolume:P0}, effects {Settings.EffectsVolume:P0}; both applied, power started off");
                    Log("DONE"); Application.Quit(0); yield break;
                }
                if(volumeTest)
                {
                    Check(Mathf.Abs(source.volume-.65f)<.001f,"fresh default gain is 65%");
                    yield return Press(Key.Escape);
                    yield return new WaitForSecondsRealtime(.3f);
                    const string music="music-volume", fx="effects-volume";
                    Check(Hud.I.HasPanel("pause") && Slider(music)!=null && Slider(fx)!=null && Time.timeScale==0,"both controls on top-level Pause");
                    var group=Sfx.Output.GetComponent<AudioSource>().outputAudioMixerGroup;
                    var mixer=group.audioMixer;
                    float Decibels() { Check(mixer.GetFloat("EffectsGain",out float db),"effects mixer parameter available"); return db; }
                    var all=g.GetComponentsInChildren<AudioSource>();
                    Check(all.Length>12 && source.outputAudioMixerGroup==null && System.Array.TrueForAll(all,s=>s==source || s.outputAudioMixerGroup==group),"all non-music sources use effects bus, music bypasses it");
                    int playhead=source.timeSamples;
                    float initialEffects=Decibels();
                    yield return Point(music,0,true); yield return new WaitForSecondsRealtime(.18f);
                    Check(source.volume==0 && g.CabRadioOn && source.isPlaying && Decibels()==initialEffects,"music mouse press mutes without touching effects or power");
                    yield return Point(music,1,true); yield return new WaitForSecondsRealtime(.18f);
                    Check(source.volume==1 && source.timeSamples>playhead && Decibels()==initialEffects,"held drag raises music to 100% independently");
                    yield return Point(music,.37f,false); yield return new WaitForSecondsRealtime(.18f);
                    Check(Near(source.volume,.37f),"music mouse release sets 37%");
                    yield return Point(fx,0,true); yield return Point(fx,0,false);
                    Check(Decibels()<=-79.9f && Near(source.volume,.37f),"effects click mutes bus independently");
                    yield return Point(fx,1,true); yield return Point(fx,1,false);
                    Check(Mathf.Abs(Decibels())<.01f && Near(source.volume,.37f),"effects click restores bus to full independently");
                    yield return Point(fx,.53f,true); yield return Point(fx,.53f,false);
                    yield return Dpad(GamepadButton.DpadDown); yield return Dpad(GamepadButton.DpadRight);
                    Check(Near(Settings.EffectsVolume,.58f) && Mathf.Abs(Decibels()-20*Mathf.Log10(Settings.EffectsVolume))<.01f,"controller raises effects 5 points");
                    yield return Press(Key.UpArrow); yield return Press(Key.RightArrow);
                    Check(Near(Settings.MusicVolume,.42f),"keyboard navigates and raises music 5 points");
                    yield return Press(Key.LeftArrow); yield return Press(Key.Enter);
                    Check(Time.timeScale==1,"existing Enter resumes from Pause");
                    yield return Press(Key.Escape); yield return new WaitForSecondsRealtime(.18f);
                    Check(Hud.I.HasPanel("pause") && Near(Settings.MusicVolume,.37f) && Near(Settings.EffectsVolume,.58f),"reopened Pause remembers both levels");
                    Hud.I.Default();
                    Log($"Pause mouse click/drag plus keyboard and d-pad: music {Settings.MusicVolume:P0}, effects {Settings.EffectsVolume:P0} ({Decibels():F2} dB), {all.Length-1} effects voices routed separately");
                }
                var clip=source.clip;
                var pcm=new float[clip.samples*clip.channels];
                Check(clip.GetData(pcm,0) && source.loop && clip.length==24,"stereo PCM loop loads");
                float jump=0, slope=0;
                for(int c=0;c<clip.channels;c++)
                {
                    float a=pcm[c], b=pcm[pcm.Length-clip.channels+c];
                    jump=Mathf.Max(jump,Mathf.Abs(a-b));
                    slope=Mathf.Max(slope,Mathf.Abs((a-b)-(b-pcm[pcm.Length-2*clip.channels+c])));
                    slope=Mathf.Max(slope,Mathf.Abs((a-b)-(pcm[clip.channels+c]-a)));
                }
                int last=source.timeSamples;
                bool didWrap=false;
                for(float deadline=Time.realtimeSinceStartup+28; Time.realtimeSinceStartup<deadline;)
                {
                    yield return null;
                    int now=source.timeSamples;
                    if(last>clip.samples-clip.frequency && now<clip.frequency) { didWrap=true; break; }
                    last=now;
                }
                yield return new WaitForSecondsRealtime(.16f);
                float wrapped=Signal();
                Log($"cab music: 24 s loop, wrapped={didWrap}, playhead {source.time:F2} s, PCM seam step {jump:F6}, slope change {slope:F6}, source RMS {on:F4} -> {wrapped:F4}");
                // A nonzero sample step is normal on a moving waveform. Compare it with its neighbors.
                Check(didWrap && slope<.001f && wrapped>.0001f,"loop wraps without a PCM discontinuity or loss of output");
                for(int i=0;i<3;i++)
                {
                    if(i==1) yield return CabClick(); else yield return Press(Key.M);
                    yield return new WaitForSecondsRealtime(.2f);
                    Check(!g.CabRadioOn && !source.isPlaying && source.volume==0,"toggle silences the same source");
                    if(i==1) yield return Press(Key.M); else yield return CabClick();
                    yield return new WaitForSecondsRealtime(.22f);
                    Check(g.CabRadioOn && source.isPlaying && g.CabRadioSource==source && Signal()>.0001f,"toggle resumes the same source");
                }
                int blocks=Sfx.Output.RenderedBlocks;
                foreach(string machine in new[]{"salt","blower","loader"})
                {
                    yield return Press(Key.X);
                    int before=source.timeSamples;
                    if(machine=="salt") { g.saltTruck.on=true; g.saltTruck.v=1; }
                    if(machine=="blower") g.blower.on=true;
                    yield return Hold(new Inp { up=1, fwd=1 },.55f);
                    var mix=Sfx.Output.LastMix;
                    bool tool=machine=="salt"?mix.spinner>0:machine=="blower"?mix.auger>0:mix.hydraulic>0;
                    Check(g.active==machine && g.CabRadioOn && source.isPlaying && source==g.CabRadioSource && source.timeSamples>before && Signal()>.0001f,"music keeps its playhead on swap to "+machine);
                    Check(tool && mix.recorded && Sfx.PlaysRecording(mix.motor) && (muted || Sfx.Output.RenderedBlocks>blocks),"engine and tool mix while music plays on "+machine);
                    if(volumeTest) Check(Near(source.volume,.37f) && Near(Settings.EffectsVolume,.58f),"vehicle swap preserves selected music gain");
                    Log($"cab music: {machine} kept the same playhead at gain {source.volume:F2}, recorded motor and work mix active");
                }
                yield return CabClick();
                yield return new WaitForSecondsRealtime(.25f);
                Check(!g.CabRadioOn && !source.isPlaying && source.volume==0,"physical switch also stops playback");
                Check(System.Array.FindAll(g.GetComponentsInChildren<AudioSource>(),s=>s.clip==clip).Length==1,"only one music source exists after toggles and swaps");
                Log("cab music: mouse and M share playback, three repeat cycles, one source, off output silent");
                Log("DONE"); Application.Quit(0);
            }
            finally
            {
                InputSystem.RemoveDevice(pad);
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(kb);
            }
        }

        IEnumerator Main(string name)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!Game.I || !Game.I.ready) { if (Time.realtimeSinceStartup - t0 > 120) { Log("FAIL: never ready"); Application.Quit(1); yield break; } yield return null; }
            var G = Game.I;
            Log($"ready in {Time.realtimeSinceStartup - t0:F1} s");
            yield return new WaitForSeconds(1.5f);
            if(name == "cab-music" || name == "music-volume" || name == "music-volume-restart")
            {
                if(!G.VILLAGE) { Log("FAIL: music checks require Kvarnby"); Application.Quit(1); yield break; }
                var run=CabMusic(G,name);
                using var test=(System.IDisposable)run;
                while(true)
                {
                    bool more;
                    try { more=run.MoveNext(); }
                    catch(System.InvalidOperationException e) { Log("FAIL: "+e.Message); Application.Quit(1); yield break; }
                    if(!more) yield break;
                    yield return run.Current;
                }
            }
            if(name=="back-drag" || name=="coworker-bank")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test")) { Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                if(name=="coworker-bank")
                {
                    yield return new WaitForSeconds(9);
                    float progress=G.CoworkerDistance;
                    G.StageBankRemoval();
                    float before=G.BankDepth();
                    yield return Hold(new Inp{fwd=1,down=1},5.1f);
                    float after=G.BankDepth();
                    yield return new WaitForSeconds(4);
                    float settled=G.BankDepth();
                    bool passed=progress>10 && before-after>.08f && before-settled>.08f && G.CoworkerFinished;
                    Log($"bank: AI progress {progress:F2} m; depth {before:F3} → {after:F3} → {settled:F3}; finish {G.CoworkerFinished}");
                    Log(passed?"DONE":"FAIL: coworker bank"); Application.Quit(passed?0:1); yield break;
                }
                bool ok=true;
                foreach(string tool in new[]{"plow","bucket"}) foreach(bool lowered in new[]{false,true})
                {
                    G.StageBackDrag(tool,lowered);
                    var before=G.BackDragSample();
                    yield return Hold(new Inp{back=1,down=lowered?1:0},2.6f);
                    var after=G.BackDragSample();
                    var cleared=before.strip-after.strip; var mass=after.mass-before.mass;
                    bool pass=(lowered?cleared>.08f:Mathf.Abs(cleared)<.015f) && Mathf.Abs(mass)<.15f;
                    Log($"back-drag {tool} {(lowered?"lowered":"raised")}: strip {before.strip:F3} → {after.strip:F3}, area mass delta {mass:F3} m3");
                    ok &= pass;
                }
                Log(ok?"DONE":"FAIL: back drag"); Application.Quit(ok?0:1); yield break;
            }
            if(name=="mouse-parity")
            {
                if(!Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();G.shift.started=true;
                var kb=InputSystem.AddDevice<Keyboard>();
                bool ok=true;
                foreach(var configuration in G.MouseParityConfigurations())
                {
                    G.StageMouseParity(configuration);
                    Hud.I.ExpandMouseControls();
                    yield return null; yield return null;
                    int checkedCount=0;
                    foreach(var control in G.MouseControls())
                    {
                        bool sent=Hud.I.SendControlPointer(control.key,true);
                        if(control.hold)
                        {
                            var mouse=JsonUtility.ToJson(Inp.Read(G));
                            sent &= G.MouseHolding(control.key) && Hud.I.SendControlPointer(control.key,false) && !G.MouseHolding(control.key);
                            InputSystem.QueueStateEvent(kb,new KeyboardState(control.key));InputSystem.Update();
                            sent &= JsonUtility.ToJson(Inp.Read(G))==mouse;
                            InputSystem.QueueStateEvent(kb,new KeyboardState());InputSystem.Update();
                        }
                        else
                        {
                            sent &= Hud.I.SendControlPointer(control.key,false) && G.MouseQueued(control.key);
                            G.ClearMouseControls();
                        }
                        if(!sent) Log($"pointer FAILED: {configuration} {control.key}");
                        ok &= sent;checkedCount++;
                    }
                    if(!G.RinkService)
                    {
                        bool initial=G.IgnitionOn(G.active);
                        Hud.I.SendControlPointer(Key.N,true);Hud.I.SendControlPointer(Key.N,false);G.DispatchMouseParity();
                        bool changed=G.IgnitionOn(G.active)!=initial;
                        InputSystem.QueueStateEvent(kb,new KeyboardState(Key.N));InputSystem.Update();G.DispatchMouseParity();
                        InputSystem.QueueStateEvent(kb,new KeyboardState());InputSystem.Update();
                        ok &= changed && G.IgnitionOn(G.active)==initial;
                    }
                    Log($"mouse parity: {configuration} {checkedCount} bindings");
                }
                InputSystem.RemoveDevice(kb);
                Log(ok?"DONE":"FAIL: mouse parity");Application.Quit(ok?0:1);yield break;
            }
            if(name=="winter-cab-playtest")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();G.shift.started=true;G.shift.snowRate=0;
                bool ok=true;
                foreach(var cab in new[]{"loader","salt","blower"})
                {
                    G.StageWinterCab(cab);
                    ok &= G.CheckMountedSwitches();
                    yield return Shot(cab+"_panel");
                    G.StageFrost();yield return Shot(cab+"_frost");
                    ok &= G.CheckDefrost();yield return Shot(cab+"_defrost");
                }
                G.StageSaltSignals();yield return Shot("salt_signals_front");yield return Shot("salt_signals_rear");
                Log(ok?"DONE":"FAIL: winter cab");Application.Quit(ok?0:1);yield break;
            }
            if(name=="campaign-dry-snow")
            {
                if(!G.SNOW||!Boot.Flag("-silent-test")||AudioListener.volume!=0) { Application.Quit(1);yield break; }
                bool ok=G.CheckCampaignDrySnow();
                Log(ok?"DONE":"FAIL: campaign dry snow");Application.Quit(ok?0:1);yield break;
            }
            if(name=="plow-sweep")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();G.shift.started=true;G.shift.snowRate=0;
                bool ok=G.CheckPlowSweep(label=>CaptureCamera(Path.Combine(dir,label+".png")));
                Log(ok?"DONE":"FAIL: plow sweep");Application.Quit(ok?0:1);yield break;
            }
            if(name=="winter-neighbours")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();G.shift.started=true;G.shift.snowRate=0;
                bool ok=G.CheckSnowTraffic();
                ok &= G.CheckWidePlow();
                ok &= G.CheckResidents(label=>CaptureCamera(Path.Combine(dir,label+".png")));
                Log(ok?"DONE":"FAIL: winter neighbours");Application.Quit(ok?0:1);yield break;
            }
            if(name=="town-map-tablet")
            {
                if(!Boot.Flag("-silent-test") || AudioListener.volume!=0) {Application.Quit(1);yield break;}
                Hud.I.Default();G.shift.started=true;
                bool ok=G.CheckTownMapAndTablet();
                Log(ok?"DONE":"FAIL: town map and tablet");Application.Quit(ok?0:1);yield break;
            }
            if(name=="radio-hardware")
            {
                if(!Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();G.shift.started=true;
                bool ok=true;
                var machines=G.SNOW?new[]{"loader","salt","blower"}:G.FOREST?new[]{"loader","exc","harv","fwd"}:G.RURAL?new[]{"loader","exc","lorry"}:new[]{"loader","exc"};
                foreach(var machine in machines)
                {
                    G.active=machine;G.camMode="cab";
                    yield return new WaitForSeconds(.22f);
                    ok &= G.CheckRadioLoopAndTuner();
                }
                Log(ok?"DONE":"FAIL: physical FM controls");Application.Quit(ok?0:1);yield break;
            }
            if(name.StartsWith("winter-continue-"))
            {
                if(!Boot.Flag("-silent-test") || AudioListener.volume!=0 || string.IsNullOrEmpty(Boot.Arg("-save-dir"))) {Application.Quit(1);yield break;}
                bool ok=G.CheckWinterContinue(name);
                Log(ok?"DONE":"FAIL: winter Continue");Application.Quit(ok?0:1);yield break;
            }
            if(name=="windshield-defrost")
            {
                if(!G.SNOW || !Boot.Flag("-silent-test") || AudioListener.volume!=0) {Application.Quit(1);yield break;}
                Hud.I.Default();
                bool ok=G.CheckWindshieldDefrost();
                Log(ok?"DONE":"FAIL: windshield defrost");Application.Quit(ok?0:1);yield break;
            }
            if(name=="coworker-large")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) {Application.Quit(1);yield break;}
                Hud.I.Default();G.shift.started=true;G.shift.n=2;G.shift.snowRate=0;G.RestartCoworkerCheck();
                bool ok=G.CheckCoworkerRound(label=>CaptureCamera(Path.Combine(dir,label+".png")));Log(ok?"DONE":"FAIL: larger work area");Application.Quit(ok?0:1);yield break;
            }
            if(name=="town-light-approach")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) {Application.Quit(1);yield break;}
                Hud.I.Default();G.shift.started=true;G.shift.snowRate=0;
                bool ok=G.CheckTownLightApproach(label=>CaptureCamera(Path.Combine(dir,label+".png")));
                Log(ok?"DONE":"FAIL: street light and windows");Application.Quit(ok?0:1);yield break;
            }
            if(name=="gauges")
            {
                if(!Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();G.shift.started=true;G.shift.snowRate=0;
                bool ok=true;
                foreach(var key in G.SNOW?new[]{"loader","salt"}:new[]{"exc"})
                {
                    G.StageGaugeCheck(key);
                    yield return new WaitForSeconds(.5f);
                    var before=G.CheckCabGauges();
                    CaptureCamera(Path.Combine(dir,key+"_seated_idle.png"));
                    Inp.Override=new Inp{fwd=1};
                    yield return new WaitForSeconds(1.65f);
                    var after=G.CheckCabGauges();
                    CaptureCamera(Path.Combine(dir,key+"_predawn_driving.png"));
                    G.StageGaugeLight(true);
                    yield return null;
                    CaptureCamera(Path.Combine(dir,key+"_daylight_driving.png"));
                    Inp.Override=null;
                    Log($"gauges {key}: faces {after.faces}, masked {after.masked}, rpm needle {before.rpm:F1} → {after.rpm:F1}°, speed needle {before.speed:F1} → {after.speed:F1}°, visible {after.visible}");
                    ok &= after.faces==(key=="exc"?3:4) && after.masked==after.faces && after.visible && after.rpm>before.rpm+7 && (key=="exc" || after.speed>before.speed+5);
                }
                Log(ok?"DONE":"FAIL: cab gauges");Application.Quit(ok?0:1);yield break;
            }
            if(name=="mounted-blower-deep"||name=="mounted-blower-gear-one")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();G.shift.started=true;G.shift.snowRate=0;
                bool ok=G.CheckDeepMountedBlower(name=="mounted-blower-gear-one"?1:2);
                Log(ok?"DONE":"FAIL: deep mounted blower");Application.Quit(ok?0:1);yield break;
            }
            if(name=="crossing-gong")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();G.shift.started=true;G.shift.snowRate=0;
                bool ok=G.CheckCrossingGong();
                Log(ok?"DONE":"FAIL: crossing gong");Application.Quit(ok?0:1);yield break;
            }
            if(name=="windrow-speed")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();G.shift.started=true;G.shift.snowRate=0;
                bool ok=G.CheckWindrowSpeed();
                Log(ok?"DONE":"FAIL: matched windrow speeds");Application.Quit(ok?0:1);yield break;
            }
            if(name=="coworker-round")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();G.shift.started=true;G.shift.snowRate=0;
                if(Boot.Flag("-larger-shift")){G.shift.n=2;G.RestartCoworkerCheck();}
                bool ok=G.CheckCoworkerRound(label=>CaptureCamera(Path.Combine(dir,label+".png")));
                Log(ok?"DONE":"FAIL: coworker round");Application.Quit(ok?0:1);yield break;
            }
            if(name=="stake-contact")
            {
                if(!G.SNOW || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();G.shift.started=true;G.shift.snowRate=0;
                bool ok=G.CheckStakeContact(label=>CaptureCamera(Path.Combine(dir,label+".png")));
                Log(ok?"DONE":"FAIL: plow stake contact");Application.Quit(ok?0:1);yield break;
            }
            if(name is "literal-clock" or "literal-clock-continue" or "all-cab-ignition")
            {
                if(!Boot.Flag("-silent-test")||AudioListener.volume!=0){Application.Quit(1);yield break;}
                Hud.I.Default();bool ok=true;
                if(name=="literal-clock")
                {
                    G.StageLiteralClock();yield return null;
                    foreach(int rate in new[]{1,2,5,10})
                    {
                        if(rate!=1)G.CycleClockSpeed();
                        double start=G.TestWorldSeconds,t=Time.realtimeSinceStartupAsDouble;
                        yield return new WaitForSecondsRealtime(1.25f);
                        double actual=(G.TestWorldSeconds-start)/(Time.realtimeSinceStartupAsDouble-t);
                        ok &= System.Math.Abs(actual-rate)<rate*.035;
                        Log($"literal clock {rate}x: {actual:F4} simulated seconds per real second");
                    }
                    ok &= G.CheckClockJumps();
                }
                else if(name=="literal-clock-continue")ok=G.CheckSavedWorldClock();
                else
                {
                    var kb=InputSystem.AddDevice<Keyboard>();var mouse=InputSystem.AddDevice<Mouse>();
                    IEnumerator N(){InputSystem.QueueStateEvent(kb,new KeyboardState(Key.N));yield return null;InputSystem.QueueStateEvent(kb,new KeyboardState());yield return null;}
                    IEnumerator Click(Vector2 p){InputSystem.QueueStateEvent(mouse,new MouseState{position=p}.WithButton(MouseButton.Left));yield return null;InputSystem.QueueStateEvent(mouse,new MouseState{position=p});yield return null;}
                    string[] machines=G.VILLAGE?new[]{"loader",Game.VolvoLoaderId,"resurfacer","salt","blower"}:G.FOREST?new[]{"harv","fwd"}:G.RURAL?new[]{"lorry"}:new[]{"exc"};
                    foreach(string machine in machines)
                    {
                        G.StageIgnitionSeat(machine);yield return null;
                        var p=G.IgnitionScreenPoint();bool off=!G.SeatedEngineOn,visible=p.z>.10f&&p.x>0&&p.x<Screen.width&&p.y>0&&p.y<Screen.height;
                        CaptureCamera(Path.Combine(dir,machine+"_cold_seated.png"));
                        var offAngle=G.IgnitionKeyRotation();
                        yield return Click(p);bool mouseOn=G.SeatedEngineOn;
                        var onAngle=G.IgnitionKeyRotation();
                        if(G.VILLAGE&&machine is "loader" or Game.VolvoLoaderId)CaptureCamera(Path.Combine(dir,machine+"_key_on.png"));
                        yield return Click(p);bool mouseOff=!G.SeatedEngineOn;
                        yield return N();bool keyOn=G.SeatedEngineOn;
                        yield return N();bool keyOff=!G.SeatedEngineOn;
                        bool keyTurns=Quaternion.Angle(offAngle,onAngle)>75&&Quaternion.Angle(offAngle,G.IgnitionKeyRotation())<1;
                        ok &= off&&visible&&mouseOn&&mouseOff&&keyOn&&keyOff&&keyTurns;
                        Log($"key rotation {machine}: {Quaternion.Angle(offAngle,onAngle):F1}°, returns to off {keyTurns}");
                        Log($"ignition {machine}: cold {off}, visible {visible} at {p}, mouse {mouseOn}/{mouseOff}, N {keyOn}/{keyOff}");
                    }
                    if(G.VILLAGE)
                    {
                        G.StageIgnitionSeat("loader");yield return N();
                        G.StageIgnitionSeat(Game.VolvoLoaderId);ok &= !G.SeatedEngineOn;
                        G.StageIgnitionSeat("loader");ok &= G.SeatedEngineOn;
                    }
                    InputSystem.RemoveDevice(kb);InputSystem.RemoveDevice(mouse);
                }
                Log(ok?"DONE":"FAIL: clock or cab ignition");Application.Quit(ok?0:1);yield break;
            }
            if(name=="clock-daylight")
            {
                if(!G.HasSimulationClock || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();
                bool ok=G.CheckClockDaylight(label=>CaptureCamera(Path.Combine(dir,label+".png")));
                Log(ok?"DONE":"FAIL: clock daylight");Application.Quit(ok?0:1);yield break;
            }
            if(name is "fleet-new" or "fleet-continue" or "fleet-migrate")
            {
                if(!Boot.Flag("-silent-test")||AudioListener.volume!=0){Application.Quit(1);yield break;}
                bool ok;
                if(name=="fleet-new")
                {
                    Hud.I.Default();ok=G.OtherLoader!=null&&!G.HasVolvoLoader&&(!G.VILLAGE||G.CheckSnowShelter());
                    var original=G.loader;var volvo=G.OtherLoader;
                    G.StageFleetTest();
                    var kb=InputSystem.AddDevice<Keyboard>();
                    IEnumerator KeyDown(Key key)
                    {
                        InputSystem.QueueStateEvent(kb,new KeyboardState(key));yield return null;
                        InputSystem.QueueStateEvent(kb,new KeyboardState());yield return null;
                    }
                    yield return KeyDown(Key.N);
                    yield return Hold(new Inp{fwd=1},.45f);
                    for(int i=0;i<6&&!G.HasVolvoLoader;i++)yield return KeyDown(Key.X);
                    var originalPosition=new Vector2(original.x,original.z);
                    Log($"fleet first switch: Volvo {G.HasVolvoLoader}, engine {G.IgnitionOn("loader")}, moved {G.moved}");
                    ok &= G.HasVolvoLoader&&G.loader==volvo&&!G.IgnitionOn("loader")&&G.moved>=42;
                    yield return KeyDown(Key.N);yield return KeyDown(Key.Digit4);
                    var volvoStart=new Vector2(volvo.x,volvo.z);
                    yield return Hold(new Inp{fwd=1},.45f);
                    var volvoPosition=new Vector2(volvo.x,volvo.z);
                    ok &= Vector2.Distance(volvoStart,volvoPosition)>.1f&&Vector2.Distance(originalPosition,new Vector2(original.x,original.z))<.01f;
                    for(int i=0;i<6&&(G.HasVolvoLoader||G.active!="loader");i++)yield return KeyDown(Key.X);
                    Log($"fleet back: original {G.loader==original}, engine {G.IgnitionOn("loader")}, gear {G.gearOf["loader"]}, load {original.load}, Volvo travel {Vector2.Distance(volvoStart,volvoPosition)}, parked position delta {Vector2.Distance(originalPosition,new Vector2(original.x,original.z))}");
                    ok &= G.loader==original&&G.IgnitionOn("loader")&&G.gearOf["loader"]==2&&Mathf.Abs(original.load-.17f)<.001f&&Game.I==G;
                    for(int i=0;i<6&&!G.HasVolvoLoader;i++)yield return KeyDown(Key.X);
                    ok &= G.loader==volvo&&G.IgnitionOn("loader")&&G.gearOf["loader"]==4&&Vector2.Distance(volvoPosition,new Vector2(volvo.x,volvo.z))<.09f;
                    InputSystem.RemoveDevice(kb);
                    if(G.VILLAGE)G.StageShedSave();
                    Save.Write(G);ok &= Save.Read(G.SCN)?.core.parkedLoader!=null;
                    Log($"fleet new: original {originalPosition}, Volvo {volvoPosition}, switched both ways, checks {ok}");
                }
                else ok=G.CheckFleetSaved(name);
                Log(ok?"DONE":"FAIL: loader fleet");Application.Quit(ok?0:1);yield break;
            }
            if(name is "volvo-snow-work" or "volvo-snow-baseline")
            {
                if(!Boot.Flag("-silent-test")||AudioListener.volume!=0){Application.Quit(1);yield break;}
                Hud.I.Default();
                bool ok=G.CheckVolvoSnow(label=>CaptureCamera(Path.Combine(dir,label+".png")),name=="volvo-snow-baseline");
                Log(ok?"DONE":"FAIL: Volvo snow work");Application.Quit(ok?0:1);yield break;
            }
            if(name is "volvo-vertical-base" or "volvo-vertical" or "volvo-beacon-base" or "volvo-beacon")
            {
                if(!Boot.Flag("-silent-test")||AudioListener.volume!=0||string.IsNullOrEmpty(Boot.Arg("-save-dir"))){Application.Quit(1);yield break;}
                Hud.I.Default();
                void Shot(string label)=>CaptureCamera(Path.Combine(dir,label+".png"));
                bool baseline=name.EndsWith("-base");
                bool ok=name.StartsWith("volvo-vertical")?G.CheckVolvoVertical(Shot,baseline):G.CheckVolvoBeacon(Shot,baseline);
                Log(ok?"DONE":"FAIL: "+name);Application.Quit(ok?0:1);yield break;
            }
            if(name=="falken-continue")
            {
                bool ok=Boot.Flag("-silent-test")&&AudioListener.volume==0&&!string.IsNullOrEmpty(Boot.Arg("-save-dir"))&&G.CheckFalkenContinue();
                Log(ok?"DONE":"FAIL: Falken Continue");Application.Quit(ok?0:1);yield break;
            }
            if(name=="falken-parking")
            {
                if(!Boot.Flag("-silent-test")||AudioListener.volume!=0||string.IsNullOrEmpty(Boot.Arg("-save-dir"))){Application.Quit(1);yield break;}
                Hud.I.Default();
                var keys=InputSystem.AddDevice<Keyboard>();
                IEnumerator HoldKeys(float seconds,params Key[] pressed)
                {
                    InputSystem.QueueStateEvent(keys,new KeyboardState(pressed));
                    float end=Time.realtimeSinceStartup+seconds;
                    do{yield return null;}while(Time.realtimeSinceStartup<end);
                    InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
                }
                bool ok=G.FrameFalkenParking();
                if(ok)CaptureCamera(Path.Combine(dir,"falken_parked.png"));
                for(int i=0;i<10&&!G.DrivingFalken;i++) yield return HoldKeys(.06f,Key.X);
                bool boarded=G.DrivingFalken&&!G.IgnitionOn("loader");ok &= boarded;
                var start=G.FalkenTestState;
                yield return HoldKeys(.3f,Key.W);
                bool cold=Vector2.Distance(new Vector2(start.x,start.z),new Vector2(G.FalkenTestState.x,G.FalkenTestState.z))<.03f;
                ok &= cold;
                yield return HoldKeys(.06f,Key.N);
                bool started=G.IgnitionOn("loader");ok &= started;
                yield return HoldKeys(1.65f,Key.W,Key.I,Key.J);
                var drove=G.FalkenTestState;
                float curl=G.FalkenTestCurl;
                bool work=Vector2.Distance(new Vector2(start.x,start.z),new Vector2(drove.x,drove.z))>1.8f&&drove.y-start.y>.30f&&curl>.35f;
                ok &= work;
                yield return HoldKeys(.4f,Key.W,Key.A);
                yield return HoldKeys(.7f,Key.S);
                yield return HoldKeys(.55f,Key.K);
                yield return HoldKeys(.06f,Key.N);
                bool stopped=!G.IgnitionOn("loader");ok &= stopped;
                for(int i=0;i<10&&G.DrivingFalken;i++)yield return HoldKeys(.06f,Key.X);
                bool parked=G.FalkenTestParked;ok &= parked;
                Save.Write(G);
                InputSystem.RemoveDevice(keys);Log($"Falken parking: start {start}, drove {drove}, curl {curl:F3}, boarded {boarded}, cold {cold}, started {started}, work {work}, stopped {stopped}, parked {parked}, check {ok}");
                Log(ok?"DONE":"FAIL: Falken parking");Application.Quit(ok?0:1);yield break;
            }
            if(name=="raised-bucket")
            {
                if(!G.VILLAGE||!Boot.Flag("-silent-test")||AudioListener.volume!=0||string.IsNullOrEmpty(Boot.Arg("-save-dir"))){Application.Quit(1);yield break;}
                Hud.I.Default();
                var kb=InputSystem.AddDevice<Keyboard>();
                bool Track=false,ok=true;
                IEnumerator Drive(float seconds,params Key[] keys)
                {
                    InputSystem.QueueStateEvent(kb,new KeyboardState(keys));
                    float start=Time.realtimeSinceStartup;
                    while(Time.realtimeSinceStartup-start<seconds){yield return null;if(Track)G.ProbeRaisedDrive();}
                }
                void RaisedShot(string label){G.FrameRaisedBucket();CaptureCamera(Path.Combine(dir,label+".png"));}
                foreach(var scenario in new[]{"empty","loaded","bank"})
                {
                    bool loaded=scenario=="loaded",bank=scenario=="bank";
                    InputSystem.QueueStateEvent(kb,new KeyboardState());yield return null;
                    G.StageRaisedBucket(loaded,bank);
                    yield return Drive(.42f,Key.K);
                    yield return Drive(loaded?1.60f:1.10f,Key.W);
                    yield return Drive(.68f,Key.W,Key.I);
                    G.BeginRaisedDrive();RaisedShot(scenario+"_before");
                    Track=true;yield return Drive(5.1f,Key.W);Track=false;
                    ok &= G.EndRaisedDrive(loaded,bank);
                    RaisedShot(scenario+"_after");
                }
                InputSystem.RemoveDevice(kb);Log(ok?"DONE":"FAIL: raised bucket");Application.Quit(ok?0:1);yield break;
            }
            if(name=="bucket-qa")
            {
                if(!G.VILLAGE||!Boot.Flag("-silent-test")||AudioListener.volume!=0||string.IsNullOrEmpty(Boot.Arg("-save-dir"))){Application.Quit(1);yield break;}
                Hud.I.Default();
                if(Boot.Flag("-qa-keyboard"))
                {
                    G.PrepareBucketQAKeyboard();
                    var kb=InputSystem.AddDevice<Keyboard>();
                    IEnumerator KeysFor(float seconds,params Key[] keys)
                    {
                        InputSystem.QueueStateEvent(kb,new KeyboardState(keys));
                        float start=Time.realtimeSinceStartup;
                        while(Time.realtimeSinceStartup-start<seconds)yield return null;
                    }
                    void ShotKey(string label){G.FrameBucketQAKeyboard();CaptureCamera(Path.Combine(dir,label+".png"));}
                    yield return KeysFor(.48f,Key.K);ShotKey("keyboard_lower");
                    yield return KeysFor(1.35f,Key.W);yield return KeysFor(.37f,Key.W,Key.A);yield return KeysFor(.98f,Key.W);ShotKey("keyboard_push");
                    yield return KeysFor(.63f,Key.W,Key.I,Key.J);ShotKey("keyboard_lift_curl");
                    yield return KeysFor(1.15f,Key.L);ShotKey("keyboard_dump");
                    yield return KeysFor(.5f);InputSystem.RemoveDevice(kb);
                }
                else G.RunBucketQA(dir,label=>CaptureCamera(Path.Combine(dir,label+".png")));
                Log("DONE: QA capture complete (not a physics pass)");Application.Quit(0);yield break;
            }
            if(name=="volvo-bucket")
            {
                if(!Boot.Flag("-silent-test")||AudioListener.volume!=0){Application.Quit(1);yield break;}
                Hud.I.Default();G.active="loader";
                bool ok=G.CheckVolvoBucket(label=>CaptureCamera(Path.Combine(dir,label+".png")));
                Log(ok?"DONE":"FAIL: Volvo bucket");Application.Quit(ok?0:1);yield break;
            }
            if(name is "volvo-loader" or "volvo-continue")
            {
                if(!Boot.Flag("-silent-test")||AudioListener.volume!=0){Application.Quit(1);yield break;}
                Hud.I.Default();G.active="loader";
                bool ok=G.CheckVolvoLoader(label=>CaptureCamera(Path.Combine(dir,label+".png")));
                if(name=="volvo-loader")
                {
                    Save.Write(G);
                    ok &= Save.Read(G.SCN)?.core.loaderModel==Game.VolvoLoaderId;
                }
                Log(ok?"DONE":"FAIL: Volvo loader");Application.Quit(ok?0:1);yield break;
            }
            if(name=="frame-probe")
            {
                if(!G.VILLAGE||!Boot.Flag("-silent-test")||AudioListener.volume!=0){Application.Quit(1);yield break;}
                Hud.I.Default();G.shift.started=true;G.shift.snowRate=0;
                yield return new WaitForSecondsRealtime(14);
                Log("DONE");Application.Quit(0);yield break;
            }
            if(name=="frame-monitor")
            {
                if(!Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                var hud=Hud.I;Hud.I.Default();G.shift.started=true;
                var kb=InputSystem.AddDevice<Keyboard>();
                bool hidden=!hud.FpsVisible;
                IEnumerator Toggle()
                {
                    InputSystem.QueueStateEvent(kb,new KeyboardState(Key.F7));yield return null;
                    InputSystem.QueueStateEvent(kb,new KeyboardState());yield return null;
                }
                yield return Toggle();
                yield return new WaitForSecondsRealtime(5.6f);
                bool displayed=hud.FpsVisible&&hud.FpsText.Contains("FPS")&&hud.FpsText.Contains("max");
                Log($"frame monitor: {hud.FpsText}");
                yield return Toggle();
                InputSystem.RemoveDevice(kb);
                bool ok=hidden&&displayed&&!hud.FpsVisible;
                Log(ok?"DONE":"FAIL: frame monitor");Application.Quit(ok?0:1);yield break;
            }
            if(name=="terrain-bursts")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                bool ok=G.CheckSparseTerrain();
                Log(ok?"DONE":"FAIL: terrain bursts");Application.Quit(ok?0:1);yield break;
            }
            if(name=="rink-slide-gloss")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                bool ok=G.CheckRinkSlideAndGloss(label=>CaptureCamera(Path.Combine(dir,label+".png")));
                Log(ok?"DONE":"FAIL: rink slide and gloss");Application.Quit(ok?0:1);yield break;
            }
            if(name=="rink-blower-overboard")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                bool ok=G.CheckRinkBlowerOverboard();
                Log(ok?"DONE":"FAIL: rink blower overboard");Application.Quit(ok?0:1);yield break;
            }
            if(name=="rink-overboard")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();G.shift.started=true;G.shift.snowRate=0;
                bool ok=G.CheckRinkOverboard(label=>CaptureCamera(Path.Combine(dir,label+".png")));
                Log(ok?"DONE":"FAIL: raised dump over rink board");Application.Quit(ok?0:1);yield break;
            }
            if(name=="rink-playtest")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                bool ok=G.CheckRinkPlaytest();
                yield return Shot("resurfacer_pass");
                Log(ok?"DONE":"FAIL: rink playtest"); Application.Quit(ok?0:1); yield break;
            }
            if(name=="economy")
            {
                if(!Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                bool ok=G.CheckEconomy();
                Log(ok?"DONE":"FAIL: economy"); Application.Quit(ok?0:1); yield break;
            }
            if(name=="town-light-controls")
            {
                if(!Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default();
                bool ok=G.CheckTownLightsAndControls();
                Log(ok?"DONE":"FAIL: lights and controls"); Application.Quit(ok?0:1); yield break;
            }
            if(name=="town-services")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0 || string.IsNullOrEmpty(Boot.Arg("-save-dir",""))) { Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true;
                bool ok=G.CheckLocalServices();
                Log(ok?"DONE":"FAIL: town services"); Application.Quit(ok?0:1); yield break;
            }
            if(name=="cat-loader")
            {
                if(!Boot.Flag("-silent-test") || AudioListener.volume!=0 || !G.VILLAGE) { Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                yield return new WaitForSeconds(.65f);
                var voice=Sfx.LoaderRecording; var clip=voice?voice.clip:null;
                if(!clip || clip.name!="cat938g_loader_loop" || clip.channels!=1 || !voice.loop || !voice.outputAudioMixerGroup)
                { Log("FAIL: loader source binding"); Application.Quit(1); yield break; }
                float[] data=new float[clip.samples];
                if(!clip.GetData(data,0)) { Log("FAIL: loader PCM not readable"); Application.Quit(1); yield break; }
                float seam=Mathf.Abs(data[0]-data[^1]);
                float minOrder=999,maxOrder=0;
                for(int frame=0;frame<8;frame++)
                {
                    int pos=frame*data.Length/8,bestLag=0;double best=-1;
                    for(int lag=465;lag<=550;lag++)
                    {
                        double dot=0,a2=0,b2=0;
                        for(int n=0;n<clip.frequency/12;n+=4)
                        {
                            float a=data[(pos+n)%data.Length],b=data[(pos+n+lag)%data.Length];
                            dot+=a*b;a2+=a*a;b2+=b*b;
                        }
                        double score=dot/System.Math.Sqrt(a2*b2);
                        if(score>best){best=score;bestLag=lag;}
                    }
                    float order=(float)clip.frequency/bestLag;
                    minOrder=Mathf.Min(minOrder,order);maxOrder=Mathf.Max(maxOrder,order);
                }
                var mixer=voice.outputAudioMixerGroup.audioMixer;
                var effectVolume=Settings.EffectsVolume;
                Settings.EffectsVolume=.25f;
                bool bus=mixer.GetFloat("EffectsGain",out float db) && Mathf.Abs(db+12.04f)<.05f;
                Settings.EffectsVolume=effectVolume;
                float idle=voice.pitch, idleDrift=0;
                float until=Time.realtimeSinceStartup+3.2f;
                while(Time.realtimeSinceStartup<until)
                {idleDrift=Mathf.Max(idleDrift,Mathf.Abs(voice.pitch-idle));yield return null;}
                G.loader.x=116; G.loader.z=139.25f; G.loader.tF=G.loader.tR=G.loader.yaw=-Mathf.PI/2;
                yield return Hold(new Inp{fwd=1},1.8f);
                float work=voice.pitch;
                yield return Hold(default,2.4f);
                float recovery=voice.pitch;
                G.active="salt";
                yield return new WaitForSeconds(.75f);
                bool isolated=!voice.isPlaying && Sfx.LoaderRecording==null && Sfx.PlaysRecording(Backlot.Audio.Motor.SaltTruck);
                Log($"CAT loop {clip.length:F3} s; wrap step {seam:F5}, engine order {minOrder:F1}–{maxOrder:F1} Hz, idle pitch drift {idleDrift:F4}, drive and recovery {idle:F3} → {work:F3} → {recovery:F3}, effects bus {bus}, salt source isolated {isolated}, listener {AudioListener.volume:F2}");
                bool ok=clip.length<.6f && seam<.04f && maxOrder-minOrder<3 && idleDrift<.01f && work>idle+.03f && Mathf.Abs(recovery-idle)<.025f && bus && isolated;
                Log(ok?"DONE":"FAIL: loader recording"); Application.Quit(ok?0:1); yield break;
            }
            if(name=="fov" || name=="fov-restart")
            {
                if(!Boot.Flag("-silent-test") || AudioListener.volume!=0) { Application.Quit(1); yield break; }
                Hud.I.Default(); G.camMode="cab";
                var kb=InputSystem.AddDevice<Keyboard>();
                IEnumerator Press(Key key)
                {
                    InputSystem.QueueStateEvent(kb,new KeyboardState(key)); yield return null;
                    InputSystem.QueueStateEvent(kb,new KeyboardState()); yield return null;
                }
                float start=Settings.CabViewOffset;
                G.RefreshCabFieldOfView(); float before=G.cam.fieldOfView;
                yield return Press(Key.Escape);
                yield return Press(Key.DownArrow); yield return Press(Key.DownArrow);
                if(name=="fov") yield return Press(Key.RightArrow);
                float delta=Settings.CabViewOffset;
                bool ok=Hud.I.HasPanel("pause") && Mathf.Abs(G.cam.fieldOfView-(73+delta))<.01f;
                ok &= name=="fov" ? delta>start && G.cam.fieldOfView>before : delta>1 && delta<2;
                yield return Press(Key.Enter);
                yield return Press(Key.X);
                ok &= G.active=="salt" && Mathf.Abs(G.cam.fieldOfView-(84+delta))<.01f;
                yield return Press(Key.C);
                ok &= G.cam.fieldOfView==50;
                InputSystem.RemoveDevice(kb);
                Log($"cab FOV {name}: offset {start:F1} to {delta:F1}, live pause preview and vehicle/exterior checks {ok}");
                Log(ok?"DONE":"FAIL: cab FOV"); Application.Quit(ok?0:1); yield break;
            }
            if(name=="ignition" || name=="traffic" || name=="rink-board")
            {
                if(!G.VILLAGE || !Boot.Flag("-silent-test") || AudioListener.volume!=0) { Log("FAIL: requires Kvarnby and silent test mode"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                bool ok=true;
                if(name=="ignition")
                {
                    G.loader.x=110; G.loader.z=139.25f; G.loader.tF=G.loader.tR=G.loader.yaw=-Mathf.PI/2;
                    var kb=InputSystem.AddDevice<Keyboard>();
                    IEnumerator KeyPress(Key key)
                    {
                        InputSystem.QueueStateEvent(kb,new KeyboardState(key)); yield return null;
                        InputSystem.QueueStateEvent(kb,new KeyboardState()); yield return null;
                    }
                    yield return Hold(new Inp{fwd=1},.45f);
                    ok &= !G.IgnitionOn("loader") && G.loader.v==0 && G.CheckMachineLights(false,false) && Sfx.Output.LastMix.engineOff;
                    yield return KeyPress(Key.N); yield return Hold(new Inp{fwd=1},.65f);
                    ok &= G.IgnitionOn("loader") && G.loader.v>.1f && !Sfx.Output.LastMix.engineOff;
                    yield return KeyPress(Key.X); yield return Hold(new Inp{fwd=1},.4f);
                    ok &= G.active=="salt" && !G.IgnitionOn("salt") && G.saltTruck.v==0 && G.CheckMachineLights(false,false) && G.IgnitionOn("loader");
                    G.active="loader";
                    yield return KeyPress(Key.N); yield return Hold(new Inp{fwd=1},.4f);
                    ok &= !G.IgnitionOn("loader") && G.loader.v==0 && Sfx.Output.LastMix.engineOff && G.CoworkerDistance>0;
                    InputSystem.RemoveDevice(kb);
                    Log("ignition: cold dark/stopped, N starts, X leaves salt off, shutdown gates engine mix; AI distance "+G.CoworkerDistance.ToString("F2"));
                }
                if(name=="traffic")
                {
                    ok &= G.CheckTrafficTraversal();
                }
                if(name=="rink-board") ok=G.CheckRinkSnowBoundary();
                Log(ok?"DONE":"FAIL: "+name); Application.Quit(ok?0:1); yield break;
            }
            if(name=="mirror-cadence")
            {
                if(!G.VILLAGE) { Log("FAIL: mirror cadence requires Kvarnby"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                double Percentile(System.Collections.Generic.List<double> values,double q)
                {
                    if(values.Count==0) return 0;
                    values.Sort(); return values[Mathf.Clamp(Mathf.CeilToInt((float)(values.Count*q))-1,0,values.Count-1)];
                }
                bool ok=true;
                foreach(var key in new[]{"loader","salt","blower"})
                {
                    G.active=key; G.camMode="cab"; G.lookYaw=G.lookPitch=0;
                    const float z=139.25f, yaw=-Mathf.PI/2;
                    if(key=="loader") { G.loader.x=112; G.loader.z=z; G.loader.tF=G.loader.tR=G.loader.yaw=yaw; }
                    if(key=="salt") { G.saltTruck.x=112; G.saltTruck.z=z; G.saltTruck.yaw=yaw; }
                    if(key=="blower") { G.blower.x=112; G.blower.z=z; G.blower.yaw=yaw; }
                    G.gearOf[key]=1;
                    yield return Hold(new Inp{fwd=1},.55f);
                    var gaps=new[]{new System.Collections.Generic.List<double>(),new System.Collections.Generic.List<double>()};
                    var prior=new[]{0.0,0.0}; var count=new int[2];
                    var frame=new System.Collections.Generic.List<double>();
                    var submit=new System.Collections.Generic.List<double>();
                    G.MeasureRearView=(side,now,cost)=>{
                        count[side]++; submit.Add(cost*1000);
                        if(prior[side]!=0) gaps[side].Add((now-prior[side])*1000);
                        prior[side]=now;
                    };
                    double begin=Time.realtimeSinceStartupAsDouble, last=begin;
                    while(last-begin<5)
                    {
                        var phase=(last-begin)%2.5;
                        Inp.Override=new Inp{fwd=1,left=phase<.40?1:0,right=phase>=1.25 && phase<1.65?1:0};
                        yield return null;
                        double now=Time.realtimeSinceStartupAsDouble;
                        frame.Add((now-last)*1000); last=now;
                    }
                    Inp.Override=null;
                    G.MeasureRearView=null;
                    double elapsed=last-begin;
                    Log($"mirror cadence {key}: main {frame.Count/elapsed:F1} FPS, frame p50/p95/max {Percentile(frame,.5):F2}/{Percentile(frame,.95):F2}/{Percentile(frame,1):F2} ms; submit CPU p50/p95 {Percentile(submit,.5):F2}/{Percentile(submit,.95):F2} ms");
                    for(int side=0;side<2;side++)
                    {
                        var g=gaps[side];
                        Log($"mirror cadence {key} {(side==0?"left":"right")}: {count[side]/elapsed:F1} Hz ({count[side]}), gaps p50/p95/max {Percentile(g,.5):F1}/{Percentile(g,.95):F1}/{Percentile(g,1):F1} ms");
                        ok &= count[side]>5;
                    }
                    int visible=G.RearViewFrames;
                    G.lookYaw=2.35f;
                    yield return new WaitForSecondsRealtime(.4f);
                    int offscreen=G.RearViewFrames-visible;
                    visible=G.RearViewFrames;
                    G.camMode="chase";
                    yield return new WaitForSecondsRealtime(.4f);
                    int exterior=G.RearViewFrames-visible;
                    Log($"mirror cadence {key}: look-away {offscreen}, chase {exterior} renders");
                    ok &= offscreen==0 && exterior==0;
                }
                Log(ok?"DONE":"FAIL: mirror cadence visibility"); Application.Quit(ok?0:1); yield break;
            }
            yield return Shot("start");
            if(name=="second-cabs")
            {
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                foreach(string key in new[]{"loader","salt","blower"})
                {
                    G.active=key; G.camMode="cab"; G.lookYaw=G.lookPitch=0;
                    const float z=139.25f;
                    if(key=="loader") { G.loader.x=112; G.loader.z=z; G.loader.tF=G.loader.tR=G.loader.yaw=-Mathf.PI/2; }
                    if(key=="salt") { G.saltTruck.x=105; G.saltTruck.z=z; G.saltTruck.yaw=-Mathf.PI/2; }
                    if(key=="blower") { G.blower.x=94; G.blower.z=z; G.blower.yaw=-Mathf.PI/2; }
                    yield return new WaitForSeconds(.55f);
                    G.StageMirrorReferences();
                    yield return new WaitForSeconds(.35f);
                    Log(key+" parked: "+G.MirrorReferenceEvidence());
                    Log(key+" switches: "+G.TestCabRadio());
                    yield return Shot(key+"_parked");
                    yield return Hold(new Inp{fwd=1,left=1},.8f);
                    Log(key+" turning: "+G.MirrorReferenceEvidence());
                    yield return Shot(key+"_turning");
                    if(key!="loader") { G.lookPitch=-.42f; yield return Shot(key+"_down"); G.lookPitch=0; }
                    G.camMode="chase"; G.camOff=1.55f; G.camDist=6; G.camPitch=.29f;
                    yield return new WaitForSeconds(1.1f); yield return Shot(key+"_exterior");
                    G.camOff=-1.3f;
                    yield return new WaitForSeconds(1.7f); yield return Shot(key+"_opposite");
                }
                Log("DONE"); Application.Quit(0); yield break;
            }
            if (name == "blender-batch")
            {
                Hud.I.Default();
                var machines=G.SNOW?new[]{"loader","salt","blower"}:G.FOREST?new[]{"loader","exc","harv","fwd"}:G.RURAL?new[]{"loader","exc","lorry"}:new[]{"loader","exc"};
                foreach(var key in machines)
                {
                    G.active=key; G.camMode="cab";
                    yield return new WaitForSeconds(.4f);
                    bool cab=G.TestCabRadio() && !G.SeatedDriver(key).gameObject.activeSelf;
                    bool mirrorCab=key=="loader" || key=="salt" || key=="blower";
                    if(mirrorCab)
                    {
                        int frames=G.RearViewFrames;
                        yield return Hold(new Inp{fwd=1,left=1},.46f);
                        Log($"rear views {key}: {G.LiveMirrorCount} surfaces, {G.RearViewFrames-frames} updates while driving");
                        cab &= G.LiveMirrorCount==2 && G.RearViewFrames>frames;
                    }
                    yield return Shot("seated_"+key);
                    G.camMode="chase"; G.camDist=6; G.camOff=1.8f; G.camPitch=.35f;
                    yield return new WaitForSeconds(.7f);
                    int hiddenFrames=G.RearViewFrames;
                    var driver=G.SeatedDriver(key);
                    var aerial=G.PlayerAntenna;
                    bool seats=driver.gameObject.activeSelf;
                    foreach(var other in machines) if(other!=key) seats &= !G.SeatedDriver(other).gameObject.activeSelf;
                    var whip=aerial.Find("whip");
                    float bend=0;
                    Inp.Override=new Inp{fwd=1,left=1};
                    for(float t=0;t<.85f;t+=Time.deltaTime) { yield return null; bend=Mathf.Max(bend,Quaternion.Angle(Quaternion.identity,whip.localRotation)); }
                    Inp.Override=null;
                    yield return Shot("exterior_"+key);
                    yield return new WaitForSeconds(2.4f);
                    float rest=Quaternion.Angle(Quaternion.identity,whip.localRotation);
                    Log($"Blender {key}: cab actions {cab}, occupied/parked {seats}, antenna peak {bend:F2} degrees, settled {rest:F2}");
                    if(!cab || !seats || bend<.15f || rest>1f || G.RearViewFrames!=hiddenFrames) { Application.Quit(1); yield break; }
                }
                if(G.VILLAGE)
                {
                    var ai=G.SeatedDriver("coworker");
                    if(!ai.gameObject.activeSelf && !G.CoworkerFinished) yield return new WaitForSeconds(.4f);
                    Log($"coworker seat {ai.gameObject.activeSelf}, finished {G.CoworkerFinished}, route {G.CoworkerDistance:F2} m");
                    if(ai.gameObject.activeSelf==G.CoworkerFinished) { Application.Quit(1); yield break; }
                    yield return Shot("coworker_driver");
                    if (!G.RinkAssetCheck()) { Application.Quit(1); yield break; }
                    yield return Shot("rink_assets");
                    G.PreviewRinkAssets(false);
                    yield return Shot("tablet_asset");
                }
                Log("DONE"); Application.Quit(0); yield break;
            }
            if (name == "snow-bugs")
            {
                if (!G.VILLAGE) { Log("FAIL: requires Kvarnby"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true;
                var L=G.loader;
                void Stage(float x)
                {
                    L.x=x; L.z=139.25f; L.y=0; L.v=L.pitch=L.rollF=L.rollR=L.phi=0;
                    L.tF=L.tR=L.yaw=-Mathf.PI/2; L.a=-.63f;
                }
                Stage(122); G.SetSnowTool("plow");
                yield return Hold(new Inp { fwd=1, down=1 },3.5f);
                int row=Mathf.RoundToInt((L.z+G.HALF)/G.CS), col=Mathf.RoundToInt((L.x+G.HALF)/G.CS), k=G.idx(col,row);
                float depth=G.h[k]-G.gnd[k];
                yield return new WaitForSeconds(4);
                float dry=G.h[k]-G.gnd[k];
                G.shift.n=2;
                yield return new WaitForSeconds(4);
                float wet=G.h[k]-G.gnd[k];
                G.shift.clock=5*60;
                yield return new WaitForSeconds(4);
                float ended=G.h[k]-G.gnd[k];
                Log($"BUG-02 dry/wet/stopped: {depth:F5}/{dry:F5}/{wet:F5}/{ended:F5} m");
                if(depth>.06f || Mathf.Abs(depth-dry)>.00001f || wet<dry+.0001f || Mathf.Abs(wet-ended)>.00001f || G.moved<1)
                { Log("FAIL: snowfall gating"); Application.Quit(1); yield break; }
                Save.Write(G);
                var weather=Save.Read(G.SCN)?.core;
                if(weather==null || weather.snowShiftNumber!=2 || weather.snowShiftClock<300)
                { Log("FAIL: snowfall schedule save"); Application.Quit(1); yield break; }
                G=Boot.StartMap(G.SCN,true);
                float reloadDeadline=Time.realtimeSinceStartup+30;
                while(!G.ready && Time.realtimeSinceStartup<reloadDeadline) yield return null;
                if(!G.ready) { Log("FAIL: Continue did not load"); Application.Quit(1); yield break; }
                L=G.loader;
                Hud.I.Default(); G.shift.started=true;
                if(G.shift.n!=2 || G.shift.clock<300 || G.ActiveSnowfall || Mathf.Abs(G.h[k]-G.gnd[k]-ended)>.0001f)
                { Log("FAIL: snowfall schedule or snow depth after Continue"); Application.Quit(1); yield break; }
                Log("BUG-02 Continue restored dry weather and street depth");
                G.TestToggleLight(false);
                G.camDist=9f; G.camPitch=.38f; G.camOff=.36f;
                yield return new WaitForSeconds(.8f); yield return Shot("rear_stationary");
                if (!G.LoaderUsesMountedReverseLenses || G.ActiveReverseLight) { Log("FAIL: reverse lamp binding"); Application.Quit(1); yield break; }
                yield return Hold(new Inp{fwd=1},.5f); yield return Shot("rear_forward");
                if(G.ActiveReverseLight) { Log("FAIL: reverse while forward"); Application.Quit(1); yield break; }
                G.camOff=-.75f;
                yield return Hold(new Inp{back=1},1f); yield return Shot("rear_reversing");
                if(!G.ActiveReverseLight) { Log("FAIL: reverse activation"); Application.Quit(1); yield break; }
                Log("BUG-03 mounted lenses and automatic reverse verified");
                G.camOff=2.48f;
                foreach(bool raised in new[]{false,true})
                {
                    yield return Hold(raised?new Inp{up=1}:new Inp{down=1},1.15f);
                    yield return Hold(new Inp{dump=1},1.6f);
                    for(int side=-1;side<=1;side++)
                    {
                        if(side>-1)
                        {
                            Inp.Override=new Inp{curl=1};
                            for(float t=0;t<2 && G.plowAng<side*.6f-.012f;t+=Time.deltaTime) yield return null;
                            Inp.Override=null;
                        }
                        if(!L.plowCoupler || !L.plowCoupler.gameObject.activeInHierarchy || Vector3.Distance(L.plow.position,L.plowCoupler.position)>.025f || Mathf.Abs(G.plowAng-side*.6f)>.06f)
                        { Log("FAIL: plow mounting or angle"); Application.Quit(1); yield break; }
                        G.camOff=2.48f;
                        yield return Shot($"plow_{raised}_{side}");
                        if(side!=0)
                        {
                            G.camOff=side<0?-2.55f:1.52f;
                            yield return new WaitForSeconds(.45f);
                            yield return Shot($"plow_joint_{raised}_{side}");
                        }
                    }
                }
                if (L.a<-.25f) { Log("FAIL: angled lift"); Application.Quit(1); yield break; }
                yield return Hold(new Inp{down=1},1.15f); yield return Shot("plow_lowered_angled");
                if(L.a>-.35f || Mathf.Abs(G.plowAng-.6f)>.06f)
                { Log("FAIL: angled lowering"); Application.Quit(1); yield break; }
                Log("BUG-05 fixed mount and sweep checked");
                G.SetSnowTool("blower"); G.camOff=1.65f;
                yield return Hold(new Inp{dump=1},3.45f);
                var chutePivot=G.LoaderChute.localPosition;
                for(int side=-1;side<=1;side++)
                {
                    if(side>-1)
                    {
                        Inp.Override=new Inp{curl=1};
                        for(float t=0;t<3 && G.LoaderChuteAngle<side*2.6f-.025f;t+=Time.deltaTime) yield return null;
                        Inp.Override=null;
                    }
                    if(Mathf.Abs(G.LoaderChuteAngle-side*2.6f)>.09f || Vector3.Distance(chutePivot,G.LoaderChute.localPosition)>.001f)
                    { Log("FAIL: chute pivot or angle"); Application.Quit(1); yield break; }
                    if(side!=0)
                    {
                        Stage(114);
                        for(int j=row-7;j<=row+7;j++) for(int i=col-40;i<=col+30;i++)
                        { int c=G.idx(i,j); if(G.kind[c]<7) { G.h[c]=G.gnd[c]+.35f; G.dirtyCell(c); } }
                        G.parts.Clear();
                        yield return Hold(new Inp{down=1,fwd=1},.5f);
                        float throwSide=0, amount=0;
                        var across=new Vector3(Mathf.Cos(L.yaw),0,-Mathf.Sin(L.yaw));
                        foreach(var p in G.parts) if(p.snowMachine==3) { throwSide+=Vector3.Dot(across,p.v)*p.vol; amount+=p.vol; }
                        Log($"BUG-01 chute {side}: {G.LoaderChuteAngle:F2} rad, discharged {amount:F3} m3, lateral momentum {throwSide:F2}");
                        if(amount<=0 || throwSide*side<=0) { Log("FAIL: discharge direction"); Application.Quit(1); yield break; }
                    }
                    G.camOff=side<0?1.75f:2.7f;
                    yield return new WaitForSeconds(.55f); yield return Shot($"chute_{side}");
                    G.camOff=-1.7f;
                    yield return new WaitForSeconds(.45f); yield return Shot($"chute_opposite_{side}");
                }
            }
            if (name == "coworker")
            {
                if (!G.VILLAGE || G.CoworkerBody == null) { Log("FAIL: requires Kvarnby and a coworker"); Application.Quit(1); yield break; }
                string scene = G.SCN;
                var start = Game.CoworkerStart; var end = Game.CoworkerEnd;
                // Survey against the map's road centreline, not the route being tested.
                var roadStart = new Vector2(-160,5);
                var right = new Vector2(3,60).normalized; // Storgatan continues east to (-100,2).
                float RoadSide(float x,float z) => Vector2.Dot(new Vector2(x,z)-roadStart,right);
                float Measure(float lo,float hi)
                {
                    float sum=0; int count=0;
                    for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                    {
                        float x=G.wx(i); if(x<start.x+8 || x>end.x-3) continue;
                        float side=RoadSide(x,G.wz(j));
                        if(side<lo || side>hi) continue;
                        int k=G.idx(i,j); sum+=G.h[k]-G.hMin[k]; count++;
                    }
                    return sum/Mathf.Max(1,count);
                }
                float minSide=0,maxSide=0;
                void SampleLane()
                {
                    var p=G.CoworkerBody.position;
                    float side=RoadSide(p.x,p.z);
                    minSide=Mathf.Min(minSide,side); maxSide=Mathf.Max(maxSide,side);
                }
                void FollowCoworker()
                {
                    // Observer only: no input is supplied to either machine.
                    G.camDist=19; G.camPitch=.65f; G.camOff=2.05f;
                    G.loader.x=G.CoworkerBody.position.x-5; G.loader.z=G.CoworkerBody.position.z+8;
                    G.loader.tF=G.loader.tR=G.loader.yaw=Mathf.PI/2;
                    G.loader.y=G.heightAt(G.loader.x,G.loader.z);
                }
                for(int pass=1;pass<=2;pass++)
                {
                    G.shift.snowRate=0;
                    float lane=Measure(1.55f,3.45f), edge=Measure(4.5f,6.6f), opposite=Measure(-6.6f,-.25f);
                    minSide=float.PositiveInfinity; maxSide=float.NegativeInfinity;
                    SampleLane();
                    yield return new WaitForSeconds(.25f);
                    if(G.CoworkerDistance!=0 || lane<.18f) { Log($"FAIL: route not snowy or coworker started before shift: lane {lane:F3}, distance {G.CoworkerDistance:F2}"); Application.Quit(1); yield break; }
                    Hud.I.Default(); FollowCoworker();
                    if(pass==1)
                    {
                        for(float t=0;t<9 && G.CoworkerDistance<12;t+=Time.deltaTime) { yield return null; SampleLane(); }
                        FollowCoworker();
                        yield return Shot("coworker_midroute");
                        SampleLane();
                        float progress=G.CoworkerDistance, work=Measure(1.55f,3.45f);
                        var savedPosition=G.CoworkerBody.position;
                        if(progress<12) { Log($"FAIL: stalled at {progress:F1} m"); Application.Quit(1); yield break; }
                        Save.Write(G);
                        G=Boot.StartMap(scene,true);
                        float wait=Time.realtimeSinceStartup+30;
                        while(!G.ready && Time.realtimeSinceStartup<wait) yield return null;
                        if(!G.ready || Mathf.Abs(G.CoworkerDistance-progress)>.03f || Mathf.Abs(Measure(1.55f,3.45f)-work)>.001f ||
                           Vector2.Distance(new Vector2(savedPosition.x,savedPosition.z),new Vector2(G.CoworkerBody.position.x,G.CoworkerBody.position.z))>.03f)
                        { Log("FAIL: coworker Continue round trip"); Application.Quit(1); yield break; }
                        Log($"coworker Continue restored {progress:F2} m and the modified snow grid");
                        Hud.I.Default(); G.shift.snowRate=0; G.shift.started=true; FollowCoworker();
                    }
                    SampleLane();
                    for(float t=0;t<20 && !G.CoworkerFinished;t+=Time.deltaTime) { yield return null; SampleLane(); }
                    float afterLane=Measure(1.55f,3.45f), afterEdge=Measure(4.5f,6.6f), afterOpposite=Measure(-6.6f,-.25f);
                    float distance=G.CoworkerDistance;
                    FollowCoworker();
                    yield return new WaitForSeconds(.4f);
                    Log($"coworker pass {pass}: {distance:F2} m, stopped {G.CoworkerFinished}, right offset [{minSide:F2},{maxSide:F2}] m, lane {lane:F3}->{afterLane:F3} m, right roadside {edge:F3}->{afterEdge:F3} m, opposite side {opposite:F3}->{afterOpposite:F3} m");
                    if(!G.CoworkerFinished || G.CoworkerDistance!=distance || minSide<2.05f || maxSide>3f ||
                       afterLane>.09f || afterEdge-edge<.04f || Mathf.Abs(afterOpposite-opposite)>.02f)
                    { Log("FAIL: coworker lane, roadside bank or completion"); Application.Quit(1); yield break; }
                    yield return Shot($"coworker_pass_{pass}");
                    if(pass==1)
                    {
                        G=Boot.StartMap(scene);
                        float wait=Time.realtimeSinceStartup+30;
                        while(!G.ready && Time.realtimeSinceStartup<wait) yield return null;
                        if(!G.ready) { Log("FAIL: reset did not load"); Application.Quit(1); yield break; }
                    }
                }
            }
            if (name == "loader-gauges")
            {
                if (!G.VILLAGE) { Log("FAIL: requires Kvarnby"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0; G.camMode="cab";
                var L=G.loader;
                L.x=122; L.z=139.25f; L.y=L.v=L.vy=L.phi=L.pitch=L.rollF=L.rollR=0;
                L.tF=L.tR=L.yaw=-Mathf.PI/2; L.a=-.63f;
                G.SetSnowTool("plow");
                for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                {
                    float x=G.wx(i),z=G.wz(j);
                    if(x<94 || x>132 || Mathf.Abs(z-L.z)>7) continue;
                    int k=G.idx(i,j); if(G.kind[k]>=7) continue;
                    G.gnd[k]=G.hMin[k]=0; G.h[k]=x<108?.66f:0;
                    G.dirtyCell(k);
                }
                yield return Hold(new Inp{down=1},.6f);
                yield return new WaitForSeconds(.8f);
                float idle=L.engineRpm;
                Inp.Override=new Inp{fwd=1,down=1};
                float free=0, loaded=0, effort=0;
                for(float t=0;t<7;t+=Time.deltaTime)
                {
                    yield return null;
                    if(L.x>113 && L.x<117) free=Mathf.Max(free,L.engineRpm);
                    if(L.engineEffort>effort) { effort=L.engineEffort; loaded=L.engineRpm; }
                }
                var mix=Sfx.Output.LastMix;
                Inp.Override=null;
                Log($"gauges: idle {idle:F0}, free {free:F0}, plowing {loaded:F0} rpm, effort {effort:F2}, instruments {G.LoaderGaugesLive}");
                if(idle>750 || free<1500 || loaded>free-100 || effort<.4f || !G.LoaderGaugesLive || Mathf.Abs(mix.rpm-L.engineRpm)>.01f)
                { Log("FAIL: loader load or gauges"); Application.Quit(1); yield break; }
                yield return Shot("loader_gauges");
            }
            if (name == "cab-switches")
            {
                Hud.I.Default(); G.camMode="cab";
                var machines=G.SNOW ? new[] {"loader","blower","salt"} : G.FOREST ? new[] {"loader","exc","harv","fwd"} : G.RURAL ? new[] {"loader","exc","lorry"} : new[] {"loader","exc"};
                foreach (string machine in machines)
                {
                    G.active=machine;
                    yield return new WaitForSeconds(.3f);
                    bool ok=G.TestCabRadio();
                    if(machine=="loader") ok &= G.LoaderCabGlassClear;
                    else
                    {
                        var p=G.DashboardScreenPoint;
                        ok &= G.DashboardLive && p.z>0 && p.x>0 && p.x<Screen.width && p.y>0 && p.y<Screen.height;
                        string idle=G.DashboardReadout;
                        yield return Hold(new Inp { fwd=1 },.45f);
                        ok &= idle!=G.DashboardReadout;
                        Log($"dashboard {machine}: {idle} -> {G.DashboardReadout}, visible {p}");
                    }
                    if(G.SNOW) ok &= G.SnowStakeCount>0;
                    Log($"cab switches {machine}: {ok}, stakes {G.SnowStakeCount}");
                    yield return Shot($"dash_{machine}");
                    if(!ok) { Application.Quit(1); yield break; }
                }
            }
            if (name == "audio")
            {
                Hud.I.Default();
                var audio = Sfx.Output;
                var machines = G.SNOW ? new[] { "loader", "salt", "blower" } : G.FOREST ? new[] { "loader", "harv", "fwd", "exc" } : G.RURAL ? new[] { "loader", "lorry", "exc" } : new[] { "loader", "exc" };
                foreach (string machine in machines)
                {
                    G.active = machine;
                    G.camMode = "cab";
                    if (machine == "salt") { G.saltTruck.on = true; G.saltTruck.v = 1; }
                    if (machine == "blower") G.blower.on = true;
                    if (machine == "lorry") { G.lorry.spread = true; G.lorry.load = 2; G.lorry.v = 1; }
                    yield return Hold(new Inp { up = 1, fwd = 1 }, .55f);
                    var m = audio.LastMix;
                    bool tool = machine == "blower" ? m.auger > 0 : machine == "lorry" ? m.spreader > 0 : machine == "salt" ? m.spinner > 0 : m.hydraulic > 0;
                    Log($"audio {machine}: {m.motor}, tool {tool}, cab {m.cab:F0}, peak {audio.Peak:F3}, buffers {audio.RenderedBlocks}");
                    if (!tool || m.cab != 1 || audio.RenderedBlocks == 0 || !m.recorded || !Sfx.PlaysRecording(m.motor))
                    { Log("FAIL: audio mixing"); Application.Quit(1); yield break; }
                }
            }
            if (name == "dig" || name == "all")
            {
                var L = G.loader;
                // put the loader facing the naturgrus pile 9 m off, lower the bucket, drive in, curl up, lift, back off and dump
                var pile = Game.PIT_PILES[5];
                L.x = pile.x + 9; L.z = pile.z; L.tF = L.tR = L.yaw = -Mathf.PI / 2; L.phi = 0; L.y = G.heightAt(L.x, L.z);
                float x0 = L.x, z0 = L.z;
                yield return Hold(new Inp { down = 1 }, 1.4f);
                yield return Hold(new Inp { fwd = 1 }, 3.0f);
                Log($"drove {Vector2.Distance(new Vector2(x0, z0), new Vector2(L.x, L.z)):F1} m, v {L.v:F2}");
                yield return Hold(new Inp { fwd = 1 }, 1.5f);
                yield return Hold(new Inp { curl = 1 }, 1.2f);
                yield return Hold(new Inp { up = 1 }, 1.5f);
                Log($"bucket load {L.load:F2} m3 a {L.a:F2} b {L.b:F2}");
                yield return Shot("loaded");
                yield return Hold(new Inp { back = 1, left = 1 }, 2.5f);
                yield return Hold(new Inp { dump = 1 }, 1.6f);
                yield return new WaitForSeconds(1.5f);
                Log($"after dump load {L.load:F2}, moved {G.moved:F2} m3");
                yield return Shot("dumped");
                G.camMode = "cab"; yield return new WaitForSeconds(0.6f); yield return Shot("cab"); G.camMode = "chase";
                G.ApplyTime(2); yield return new WaitForSeconds(0.6f); yield return Shot("night"); G.ApplyTime(0);
                G.camOff = 2.2f; G.camPitch = 0.35f; G.camDist = 11; yield return new WaitForSeconds(1.5f); yield return Shot("side");
            }
            if (name == "fleet")
            {
                if (!G.PIT) { Log("FAIL: requires Grustaget"); Application.Quit(1); yield break; }
                Hud.I.Default();
                var L = G.loader;
                L.x = -8; L.z = 28; L.tF = L.tR = L.yaw = Mathf.PI; L.phi = 0;
                G.camOff = 1.15f; G.camDist = 12; G.camPitch = .35f;
                foreach (var (key, wheels) in new[] { ("tipper", 6), ("small", 4), ("big", 8), ("car", 2) })
                {
                    var truck = G.TestCustomerBody(key);
                    bool rigged = truck.wheels.Count == wheels && truck.wheels.TrueForAll(w => w.childCount > 0);
                    Log($"customer {key}: {truck.wheels.Count} rigged wheels, {truck.g.GetComponentsInChildren<MeshRenderer>().Length} renderers");
                    if (!rigged) { Log("FAIL: customer wheel rig"); Application.Quit(1); yield break; }
                    truck.SetCabColor(key == "car" ? 0x416782 : 0xBD7050);
                    truck.Pose(-10, G.heightAt(-10, 23), 23, .8f, 0, .2f, Color.gray);
                    yield return new WaitForSeconds(.75f);
                    yield return Shot($"vehicle_{key}");
                    truck.g.gameObject.SetActive(false);
                }
            }
            if (name == "pit" || name == "all")
            {
                // the morning: open the gate
                float w0 = Time.realtimeSinceStartup; while (!Hud.I.HasPanel("day") && Time.realtimeSinceStartup - w0 < 10) yield return null;
                yield return Shot("daychoice");
                Hud.I.Default(); Log($"gate open: choose {G.pit.choose} closed {G.pit.closed}");
                // the first customer: a gravel order (so the test can pour it)
                Game.Order O0 = null; for (int t = 0; t < 30 && (O0 == null || O0.item != null); t++) O0 = G.TestOrder();
                if (O0 != null) G.TestSpawn(O0);
                G.pit.spawnT = 0.5f; Time.timeScale = 4;
                w0 = Time.realtimeSinceStartup;
                Game.Veh V = null;
                while (Time.realtimeSinceStartup - w0 < 60) { V = G.fleet.Find(x => x.state == "parked"); if (V != null) break; yield return null; }
                Time.timeScale = 1;
                if (V == null) { Log("FAIL: no customer parked"); }
                else
                {
                    var O = V.order; Log($"parked: {O.cust} wants {(O.item ?? Game.MATS[O.m].shortName)} {(O.item != null ? O.count + " st" : O.t + " t")} with {O.v}");
                    G.camOff = 0.6f; G.camDist = 22; G.camPitch = 0.7f;
                    // stand the loader by the truck so the camera looks at it
                    G.loader.x = V.x - Mathf.Cos(V.yaw) * 6; G.loader.z = V.z + Mathf.Sin(V.yaw) * 6; G.loader.y = G.heightAt(G.loader.x, G.loader.z);
                    yield return new WaitForSeconds(1); yield return Shot("parked");
                    if (O.item == null)
                    {
                        // pour the ordered tonnes into the bed as clumps from above
                        float vol = O.t / Game.rhoOf(O.m); var B = V.body.bed; int n = 400;
                        for (int q = 0; q < n; q++) { float lx = (Random.value - 0.5f) * B.hw, lz = Mathf.Lerp(B.z0 + 0.3f, B.z1 - 0.3f, Random.value); float c = Mathf.Cos(V.yaw), s = Mathf.Sin(V.yaw);
                            G.parts.Add(new Game.Clump { p = new Vector3(V.x + lx * c + lz * s, B.floor + 2.5f + Random.value, V.z - lx * s + lz * c), v = Vector3.zero, vol = vol / n, m = O.m, r = 0 }); }
                        yield return new WaitForSeconds(1.0f); Log($"on the bed {V.load:F2} m3"); yield return Shot("loadedtruck");
                        float e0 = G.pit.earned; w0 = Time.realtimeSinceStartup;
                        while (V.state == "parked" && Time.realtimeSinceStartup - w0 < 10) yield return null;
                        Log($"state {V.state}, earned {G.pit.earned - e0} kr, served {G.pit.served}");
                    }
                }
                Hud.I.Panel("x", "x", null, null); Hud.I.ClosePanel("x");
            }
            if (name == "forest")
            {
                Log($"trees {G.ft.n}, trakts {string.Join(", ", G.fst.trakts.ConvertAll(t => t.type + ":" + t.total))}");
                yield return Shot("forest_start");
                // the harvester beside the nearest trees to the landing, facing them
                var H = G.harv; int best = -1; float bd = 1e9f;
                for (int i = 0; i < G.ft.n; i++) if (G.ft.alive[i] != 0) { float d = Vector2.Distance(new Vector2(G.ft.x[i], G.ft.z[i]), new Vector2(40, 104)); if (d < bd) { bd = d; best = i; } }
                float yaw = Mathf.Atan2(G.ft.x[best] - 40, G.ft.z[best] - 104); H.x = G.ft.x[best] - Mathf.Sin(yaw) * 8; H.z = G.ft.z[best] - Mathf.Cos(yaw) * 8; H.yaw = yaw; H.phi = 0; H.y = G.heightAt(H.x, H.z);
                G.camOff = 1.9f; G.camPitch = 0.35f; G.camDist = 16;
                for (int k = 0; k < 4; k++) { G.TestPress("harv"); for (float t = 0; t < 9 && H.task != null; t += Time.deltaTime) { if (k == 0 && t > 3.0f && t < 3.05f) yield return Shot("felling"); yield return null; } }
                int nt = G.FLOGS.FindAll(L => L.kind == 0).Count, p0 = G.FLOGS.Count - nt;
                Log($"felled {G.fst.felled}, logs {G.FLOGS.Count} ({nt} timber, {p0} pulp)");
                yield return Shot("piles");
                // the forwarder next to the logs
                G.active = "fwd"; var F = G.fwd; var L0 = G.FLOGS[0]; F.yaw = L0.yaw + Mathf.PI / 2; F.phi = 0; F.x = L0.x - Mathf.Sin(F.yaw) * 5; F.z = L0.z - Mathf.Cos(F.yaw) * 5; F.y = G.heightAt(F.x, F.z);
                for (int k = 0; k < 3; k++) { G.TestPress("fwd"); yield return null; Log($"press {k}: task {(F.task != null ? F.task.phase : "none")} bundle {(F.task?.bundle?.Count ?? 0)}"); string ph = ""; for (float t = 0; t < 20 && F.task != null; t += Time.deltaTime) { if (F.task.phase != ph) { ph = F.task.phase; Log($"  {t:F1}s {ph} slew {F.crane.slew:F2}/{F.crane.tSlew:F2} reach {F.crane.reach:F1}/{F.crane.tReach:F1} hy {F.crane.hy:F1}/{F.crane.tHy:F1}"); } yield return null; } Log($"  load {F.load.Count}"); }
                Log($"forwarder load {F.load.Count} logs, {G.FLOGS.FindAll(L => L.state == 0).Count} on the ground");
                yield return Shot("forwarder");
            }
            if (name == "rural")
            {
                yield return Shot("rural_morning");
                Hud.I.Default();
                Log($"day {G.rur.day}, jobs {G.rur.jobs.Count}: {string.Join("; ", G.rur.jobs.ConvertAll(j => $"{j.kind} {j.road} {j.pay} kr, defect {j.d0:F2}"))}");
                var J = G.rur.jobs.Count > 0 ? G.rur.jobs[0] : null;
                if (J != null)
                {
                    var L = G.loader;
                    for (int c = 0; c < 2; c++)
                    {
                        var s = Game.TestConeSpot(J, c); L.tF = L.tR = L.yaw = Mathf.Atan2(J.ux, J.uz); L.x = s.x - Mathf.Sin(L.yaw) * 2; L.z = s.y - Mathf.Cos(L.yaw) * 2; L.y = G.heightAt(L.x, L.z);
                        G.TestCone(); yield return null;
                    }
                    G.camOff = 0.4f; G.camDist = 18; G.camPitch = 0.6f; yield return new WaitForSeconds(1); yield return Shot("rural_cones");
                    foreach (var k in J.cells) { if (G.h[k] < G.orig[k]) G.h[k] = G.orig[k]; G.dirtyCell(k); } // the repair, done by hand here
                    yield return new WaitForSeconds(1.2f);
                    Log($"job state {J.state}, progress {J.prog:F2}");
                    float e0 = G.rur.earned;
                    for (int c = 0; c < 2; c++) { var s = Game.TestConeSpot(J, c); L.x = s.x - Mathf.Sin(L.yaw) * 2; L.z = s.y - Mathf.Cos(L.yaw) * 2; G.TestCone(); yield return null; }
                    Log($"earned {G.rur.earned - e0} kr, jobs left {G.rur.jobs.Count}");
                }
                G.camOff = 2.4f; G.camDist = 26; G.camPitch = 0.5f; G.loader.x = 50; G.loader.z = -20; yield return new WaitForSeconds(1.2f); yield return Shot("rural_hall");
                // the lorry: load it, spread along a job and see it fill
                var R0 = G.rur.jobs.Find(j => j.kind == "ruts") ?? (G.rur.jobs.Count > 0 ? G.rur.jobs[0] : null);
                if (R0 != null)
                {
                    var Lo = G.lorry; G.active = "lorry"; Lo.load = 6; Lo.mix[Game.GRAVEL] = 6; Lo.spread = true;
                    Lo.yaw = Mathf.Atan2(R0.ux, R0.uz); Lo.x = R0.x - R0.ux * (R0.len / 2 + 9); Lo.z = R0.z - R0.uz * (R0.len / 2 + 9); Lo.y = G.heightAt(Lo.x, Lo.z);
                    float p0 = R0.prog; yield return Hold(new Inp { fwd = 0.5f }, 7); yield return new WaitForSeconds(0.6f);
                    Log($"lorry spread over {R0.kind} {R0.road}: progress {p0:F2} -> {R0.prog:F2}, load left {Lo.load:F2}");
                    yield return Shot("lorry");
                }
            }
            if (name == "snow")
            {
                yield return Shot("snow_start"); Hud.I.Default();
                float c0 = G.streetsCleared(); var L = G.loader;
                yield return Hold(new Inp { down = 1 }, 1.0f);
                yield return Hold(new Inp { fwd = 1 }, 6f);
                G.TestClearedReset(); float c1 = G.streetsCleared();
                Log($"plowed: cleared {c0:P1} -> {c1:P1}, loader at {L.x:F0},{L.z:F0} v {L.v:F1}, rest {G.TestPlowRest()}");
                G.camOff = 2.3f; G.camPitch = 0.45f; G.camDist = 14; yield return new WaitForSeconds(1); yield return Shot("snow_plowed");
                G.camOff = 0.5f; G.camPitch = 1.0f; G.camDist = 60; yield return new WaitForSeconds(1.5f); yield return Shot("snow_city");
                // the salt truck down the plowed strip
                var S = G.saltTruck; G.active = "salt"; S.on = true; S.x = L.x - Mathf.Sin(L.yaw) * 30; S.z = L.z - Mathf.Cos(L.yaw) * 30; S.yaw = L.yaw; S.y = G.heightAt(S.x, S.z);
                yield return Hold(new Inp { fwd = 1 }, 5); G.camOff = 2.3f; G.camPitch = 0.45f; G.camDist = 16; yield return new WaitForSeconds(2);
                Log($"salt truck: load {S.load:F2} t, cleared {G.streetsCleared():P1}"); yield return Shot("salt");
            }
            if (name == "snow-support")
            {
                if (!G.SNOW) { Log("FAIL: requires a snow map"); Application.Quit(1); yield break; }
                var L = G.loader;
                Hud.I.Default(); G.shift.started = true; G.shift.snowRate = 0;
                float PeakRoll() => Mathf.Max(Mathf.Abs(L.rollF), Mathf.Abs(L.rollR)) * Mathf.Rad2Deg;
                float x0 = L.x, z0 = L.z;
                // Flat pavement with one side cleared and 65 cm of snow under the other set of wheels.
                void LayStrip(bool solid)
                {
                    for (int j = 0; j <= G.N; j++) for (int i = 0; i <= G.N; i++)
                    {
                        float x = G.wx(i) - x0, z = G.wz(j) - z0;
                        if (Mathf.Abs(x) > 24 || Mathf.Abs(z) > 6) continue;
                        int k = G.idx(i, j); float depth = z < 0 ? .65f : 0;
                        G.gnd[k] = G.hMin[k] = solid ? depth : 0;
                        G.h[k] = depth; G.dirtyCell(k);
                    }
                    L.x = x0; L.z = z0; L.v = 0;
                    L.tF = L.tR = L.yaw = -Mathf.PI / 2; L.phi = 0;
                }
                LayStrip(false);
                yield return new WaitForSeconds(.5f);
                float roll = PeakRoll();
                Inp.Override = new Inp { fwd = 1, down = 1 };
                for (float t = 0; t < 2; t += Time.deltaTime) { yield return null; roll = Mathf.Max(roll, PeakRoll()); }
                Inp.Override = null;
                bool plowed = G.moved > .1f;
                yield return Shot("snow_support");
                LayStrip(true);
                yield return new WaitForSeconds(.65f);
                float solidRoll = PeakRoll();
                Log($"loader roll: {roll:F1}° peak plowing across a snow edge; {solidRoll:F1}° at the same height difference on solid ground; plowed {plowed}");
                if (!plowed || roll >= 5 || solidRoll <= 10) { Log("FAIL: loader snow support"); Application.Quit(1); yield break; }
            }
            if (name == "windrow-lights")
            {
                if (!G.VILLAGE) { Log("FAIL: requires Kvarnby"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                var L=G.loader;
                L.x=122; L.z=139.25f; L.y=L.v=L.vy=L.phi=L.pitch=L.rollF=L.rollR=0;
                L.tF=L.tR=L.yaw=-Mathf.PI/2; L.a=-.63f;
                G.SetSnowTool("plow"); G.plowAng=-.60f; G.gearOf["loader"]=3;
                for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                {
                    float x=G.wx(i),z=G.wz(j);
                    if(x<85 || x>133 || Mathf.Abs(z-L.z)>10) continue;
                    int k=G.idx(i,j); if(G.kind[k]>=7) continue;
                    G.gnd[k]=G.hMin[k]=0; G.h[k]=.30f; G.dirtyCell(k);
                }
                float start=L.x, moved=G.moved;
                yield return Hold(new Inp{down=1,fwd=1},4.4f);
                float peak=0, clear=0;
                for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                {
                    float x=G.wx(i),z=G.wz(j);
                    // Exclude the snow behind the blade's initial position.
                    if(x<L.x+1 || x>start-5.5f || Mathf.Abs(z-L.z)>5) continue;
                    float d=G.h[G.idx(i,j)]; peak=Mathf.Max(peak,d);
                    if(Mathf.Abs(z-L.z)<.5f) clear=Mathf.Max(clear,d);
                }
                Log($"one plow pass: {start-L.x:F1} m travelled, {G.moved-moved:F1} m3 cut, max depth {peak:F2} m, centre {clear:F2} m");
                if(peak>.95f || clear>.10f || G.moved-moved>(start-L.x)*1.35f+8 || start-L.x<12)
                { Log("FAIL: single-pass windrow"); Application.Quit(1); yield break; }
                G.ApplyTime(2);
                var rotation=G.ActiveBeaconRotation;
                yield return new WaitForSeconds(.25f);
                if(!G.CheckMachineLights(true,true) || G.ActiveRampSlots==0 || Quaternion.Angle(rotation,G.ActiveBeaconRotation)<30)
                { Log("FAIL: work lights or beacon rotation"); Application.Quit(1); yield break; }
                yield return Shot("night_work_lights");
                G.TestToggleLight(false); G.TestToggleLight(true);
                if(!G.CheckMachineLights(false,false)) { Log("FAIL: light toggles"); Application.Quit(1); yield break; }
                yield return Shot("night_lights_off");
                yield return Hold(new Inp {back=1},.7f);
                if(!G.ActiveReverseLight) { Log("FAIL: reverse lights"); Application.Quit(1); yield break; }
                G.camMode="cab";
                yield return new WaitForSeconds(.25f);
                if(!G.TestCabRadio()) { Log("FAIL: cab radio click"); Application.Quit(1); yield break; }
                yield return Shot("cab_switches");
                yield return new WaitForSeconds(1.7f);
                if(G.ActiveReverseLight) { Log("FAIL: reverse lights remain on"); Application.Quit(1); yield break; }
                Log("work lights, imported ramp, reversing lights and radio passed");
            }
            if (name == "one-pass")
            {
                if (!G.VILLAGE) { Log("FAIL: requires Kvarnby"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                const float start=118, centre=139.25f;
                foreach (bool compact in new[] { false,true })
                {
                    for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                    {
                        float x=G.wx(i), z=G.wz(j);
                        if(x<91 || x>127 || Mathf.Abs(z-centre)>11) continue;
                        int k=G.idx(i,j); if(G.kind[k]>=7) continue;
                        G.gnd[k]=G.hMin[k]=0; G.h[k]=1.80f; G.dirtyCell(k);
                    }
                    G.parts.Clear();
                    var L=G.loader; var B=G.blower;
                    L.x=compact?155:start; L.z=centre; L.y=L.v=L.vy=L.phi=L.pitch=L.rollF=L.rollR=0;
                    L.tF=L.tR=L.yaw=-Mathf.PI/2; L.a=-.63f;
                    B.x=compact?start:155; B.z=compact?centre:148.75f; B.y=B.v=B.pitch=B.roll=B.steer=B.buffer=0; B.yaw=-Mathf.PI/2; B.on=compact;
                    G.SetSnowTool(compact?"plow":"blower"); G.active=compact?"blower":"loader"; G.gearOf[G.active]=1;
                    Inp.Override=new Inp { fwd=1, down=1 };
                    float minSpeed=float.PositiveInfinity;
                    for(float t=0;t<16 && G.Me().x>106;t+=Time.deltaTime)
                    {
                        yield return null;
                        if(t>1.5f) minSpeed=Mathf.Min(minSpeed, G.Me().v);
                    }
                    Inp.Override=null;
                    float max=0; int count=0, clear=0;
                    for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                    {
                        if(G.wx(i)<106 || G.wx(i)>113 || Mathf.Abs(G.wz(j)-centre)>(compact?.59f:1.19f)) continue;
                        max=Mathf.Max(max,G.h[G.idx(i,j)]); count++;
                        if(G.h[G.idx(i,j)]<.06f) clear++;
                    }
                    Log($"one pass {G.active}: {clear}/{count} cleared, max {max:F3} m, end {G.Me().x:F2}, minimum speed {minSpeed:F2} m/s after acceleration");
                    if(G.Me().x>106.2f || clear!=count || count==0 || minSpeed<G.gearTop(G.active)*.97f) { Log("FAIL: first gear did not clear in one pass"); Application.Quit(1); yield break; }
                }
            }
            if (name == "snow-flow")
            {
                if (!G.VILLAGE) { Log("FAIL: requires Kvarnby"); Application.Quit(1); yield break; }
                var thin=G.TestSnowDischarge(.15f,60);
                var deep=G.TestSnowDischarge(2.4f,60);
                var thin30=G.TestSnowDischarge(.15f,30);
                Log($"discharge: {thin.count} clumps / {thin.emitted:F3} m3 thin, {deep.count} / {deep.emitted:F3} m3 deep; {thin30.count} thin at 30 Hz");
                if(deep.count<10*thin.count || Mathf.Abs(thin.count-thin30.count)>1 ||
                   Mathf.Abs(thin.emitted-.15f)>.001f || Mathf.Abs(deep.emitted-2.4f)>.001f ||
                   !G.TestWindrow())
                { Log("FAIL: snow discharge or windrow"); Application.Quit(1); yield break; }
            }
            if(name=="plume")
            {
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                var B=G.blower; G.active="blower"; G.camMode="chase"; G.camPitch=.35f; G.camDist=8;
                for(int side=-1;side<=1;side+=2)
                {
                    const float x0=108,z0=139.25f;
                    for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                    {
                        if(Mathf.Abs(G.wx(i)-x0)>14 || Mathf.Abs(G.wz(j)-z0)>5) continue;
                        int k=G.idx(i,j); if(G.kind[k]>=7) continue;
                        G.hMin[k]=G.gnd[k]=0; G.h[k]=.41f; G.dirtyCell(k);
                    }
                    B.x=x0; B.z=z0; B.y=0; B.yaw=-Mathf.PI/2; B.v=1.4f;
                    B.chuteAngle=side*2.7f; B.buffer=B.steer=0; B.on=true;
                    G.camOff=side*1.5f; G.parts.Clear();
                    float before=G.moved;
                    yield return Hold(new Inp{fwd=1},.87f);
                    float mass=0,direction=0;
                    var cross=new Vector3(Mathf.Cos(B.yaw),0,-Mathf.Sin(B.yaw));
                    foreach(var p in G.parts) if(p.snowMachine==1) { mass+=p.vol; direction+=Vector3.Dot(p.v,cross)*p.vol; }
                    Log($"plume {side}: angle {B.chuteAngle:F2}, grains {G.SnowPlumeCount}, in flight {mass:F2} m3, lateral momentum {direction:F2}");
                    if(G.SnowPlumeCount<30 || direction*side<=0 || mass<=0) { Application.Quit(1); yield break; }
                    yield return Shot("plume_"+side);
                    B.on=false;
                    yield return new WaitForSeconds(2.3f);
                    if(G.SnowPlumeCount!=0 || G.moved<=before) { Log("FAIL: dry plume or deposition"); Application.Quit(1); yield break; }
                }
            }
            if (name == "fast-snow")
            {
                if (!G.VILLAGE) { Log("FAIL: requires Kvarnby"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                var L=G.loader; var B=G.blower;
                const float x0=114, z0=139.25f;
                G.camMode="cab";
                yield return null;
                if (G.cam.fieldOfView < 64) { Log("FAIL: cab FOV"); Application.Quit(1); yield break; }
                foreach (string tool in new[] { "bucket", "plow", "blower", "compact" })
                {
                    bool compact=tool=="compact", rotary=compact || tool=="blower";
                    for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                    {
                        float x=G.wx(i),z=G.wz(j);
                        if(x<87 || x>126 || Mathf.Abs(z-z0)>8) continue;
                        int k=G.idx(i,j); if(G.kind[k]>=7) continue;
                        G.gnd[k]=G.hMin[k]=0; G.h[k]=x<110?.72f:0; G.dirtyCell(k);
                    }
                    G.parts.Clear();
                    G.active=compact?"blower":"loader";
                    G.gearOf[G.active]=4;
                    L.x=compact?150:x0; L.z=z0; L.y=L.vy=L.phi=L.pitch=L.rollF=L.rollR=0;
                    L.tF=L.tR=L.yaw=-Mathf.PI/2; L.v=compact?0:7.5f; L.a=-.62f; L.b=.02f;
                    G.SetSnowTool(compact?"plow":tool); L.load=tool=="bucket"?L.cap:0;
                    B.x=compact?110:155; B.z=compact?z0:148.75f; B.y=0; B.yaw=-Mathf.PI/2; B.v=compact?4.2f:0;
                    B.steer=B.buffer=0; B.on=compact;
                    float origin=compact?B.x:L.x, first=origin;
                    Inp.Override=new Inp { fwd=1, down=1 };
                    for (float t=0;t<(rotary?2.5f:1.45f);t+=Time.deltaTime)
                    {
                        yield return null;
                        if(t < .17f) first=compact?B.x:L.x;
                    }
                    Inp.Override=null;
                    float end=compact?B.x:L.x, depth=0;
                    // The compact starts inside the drift; don't sample the snow behind its starting intake.
                    float last = compact ? origin - 2.4f : 109.4f;
                    for (float x=end+.3f;x<Mathf.Min(last,end+2.1f);x+=.22f) depth=Mathf.Max(depth,G.heightAt(x,z0));
                    Log($"{tool}: {origin-end:F2} m travel, {origin-first:F2} m in first 0.17 s, {depth:F2} m residual snow behind machine");
                    if (end>108.6f || depth>.27f) { Log($"FAIL: fast snow contact ({tool})"); Application.Quit(1); yield break; }
                    yield return Shot($"fast_{tool}");
                }
            }
            if (name == "loader-snow")
            {
                if (!G.SNOW) { Log("FAIL: requires a snow map"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started = true; G.shift.snowRate = 0;
                var L = G.loader;
                float x0 = G.VILLAGE ? 114 : 65, z0 = G.VILLAGE ? 139.25f : 135;
                void Stage(float depth)
                {
                    for (int j=0;j<=G.N;j++) for (int i=0;i<=G.N;i++)
                    {
                        if (Mathf.Abs(G.wx(i)-x0)>26 || Mathf.Abs(G.wz(j)-z0)>6) continue;
                        int k=G.idx(i,j);
                        if (G.kind[k]>=7) continue;
                        G.hMin[k]=G.gnd[k]=0; G.h[k]=depth; G.dirtyCell(k);
                    }
                    L.x=x0; L.z=z0; L.y=0; L.v=L.vy=L.phi=L.pitch=L.rollF=L.rollR=0;
                    L.tF=L.tR=L.yaw=G.VILLAGE?-Mathf.PI/2:Mathf.PI/2;
                    L.b=.02f; L.a=-.62f;
                }
                Stage(.65f); G.SetSnowTool("bucket");
                yield return Hold(new Inp { fwd=1, down=1 },4);
                float speed=L.v, filled=L.load;
                bool white=L.fillMat.GetColor("_BaseColor").b > .9f;
                G.camOff=1.8f; G.camDist=10; G.camPitch=.34f;
                yield return Hold(new Inp { up=1 },.9f); yield return Shot("snow_bucket");
                float before=G.moved;
                yield return Hold(new Inp { dump=1 },3.2f);
                yield return new WaitForSeconds(.65f);
                float dumped=G.moved-before;
                Log($"snow bucket: {filled:F2} m3 filled, {speed:F2} m/s driving full, white {white}, {dumped:F2} m3 dumped");
                if (filled<2 || speed<2.7f || !white || L.load>.02f || dumped<1.8f) { Log("FAIL: snow bucket"); Application.Quit(1); yield break; }
                Stage(.44f); G.SetSnowTool("blower");
                before=G.moved;
                yield return Hold(new Inp { curl=1 },.32f);
                yield return Hold(new Inp { fwd=1,down=1 },3.5f);
                yield return Shot("loader_blower");
                yield return new WaitForSeconds(2);
                float thrown=G.moved-before;
                var saved=G.MakeCore();
                Log($"loader blower: {thrown:F2} m3 thrown, save {saved.loaderSnowTool}, chute {saved.loaderChuteAngle:F2}");
                if(thrown<.4f || saved.loaderSnowTool!="blower" || saved.loaderChuteAngle<=-1.2f) { Log("FAIL: loader blower"); Application.Quit(1); yield break; }
            }
            if (name == "snow-machines")
            {
                if (!G.SNOW || G.TrainDistance < 0) { Log("FAIL: snow machines not loaded"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                var B=G.blower; G.active="blower";
                B.x=G.VILLAGE?114:66; B.z=G.VILLAGE?139.25f:135; B.yaw=G.VILLAGE?-Mathf.PI/2:Mathf.PI/2;
                float x0=B.x, angle=B.chuteAngle, moved=G.moved;
                G.camOff=1.2f; G.camPitch=.34f; G.camDist=8.5f;
                yield return Hold(new Inp { fwd=1,curl=1 },.65f);
                Inp.Override=new Inp { fwd=1 };
                int air=0;
                for(float elapsed=0;elapsed<4;elapsed+=Time.deltaTime) { yield return null; air=Mathf.Max(air,G.parts.Count); }
                yield return Shot("blower");
                Inp.Override=null;
                yield return new WaitForSeconds(1.5f);
                float travel=Mathf.Abs(x0-B.x), thrown=G.moved-moved;
                bool rig=B.auger.childCount>0 && B.chute.childCount>0 && B.wheels.TrueForAll(w=>w.childCount>0);
                Log($"blower: travel {travel:F1} m, thrown {thrown:F2} m3, {air} airborne clumps, rig {rig}");
                if(travel<2 || thrown<.2f || air==0 || !rig || B.chuteAngle<=angle) { Log("FAIL: blower work"); Application.Quit(1); yield break; }
                var saved=G.MakeCore().blower;
                if(saved==null || Mathf.Abs(saved.x-B.x)>.01f || saved.chute!=B.chuteAngle) { Log("FAIL: blower save data"); Application.Quit(1); yield break; }

                B.on=false; B.v=0; G.active="loader";
                var target=G.StageTrainTest(G.VILLAGE); float start=G.TrainDistance;
                var L=G.loader;
                L.x=target.x+3.6f; L.z=target.y-13; L.y=G.heightAt(L.x,L.z);
                L.tF=L.tR=L.yaw=.08f; L.phi=L.v=0;
                G.camOff=.05f; G.camPitch=.24f; G.camDist=11;
                yield return new WaitForSeconds(2.3f);
                yield return Shot("train");
                bool passed=G.TrainDistance>start+8 && (!G.VILLAGE || G.CrossingDown);
                if(G.VILLAGE)
                {
                    for(float t=0;t<11 && !G.CrossingClear;t+=Time.deltaTime) yield return null;
                    passed &= G.CrossingClear;
                }
                else
                {
                    for(float t=0;t<10 && G.TrainPhase!=1;t+=Time.deltaTime) yield return null;
                    passed &= G.TrainPhase==1;
                }
                Log($"train: moved {G.TrainDistance-start:F1} m, phase {G.TrainPhase}, crossing reopened {G.CrossingClear}");
                if(!passed) { Log("FAIL: train run"); Application.Quit(1); yield break; }
            }
            if (name == "winter-art")
            {
                if (!G.SNOW) { Log("FAIL: requires a snow map"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started = true;
                var L = G.loader;
                if (G.VILLAGE)
                {
                    yield return new WaitForSeconds(1.0f);
                    if (!G.TestDepotAndBoards()) { Log("FAIL: depot doors or rink board collision"); Application.Quit(1); yield break; }
                    yield return Hold(new Inp { fwd = 1 }, 6f);
                    if (L.x >= 144) { Log("FAIL: loader could not leave depot"); Application.Quit(1); yield break; }
                    Log("passed depot exit and rink board checks");
                    G.camOff = 1.58f; G.camPitch = .30f; G.camDist = 16;
                    yield return new WaitForSeconds(1.3f); yield return Shot("depot");
                }
                Vector3[] views = G.VILLAGE ? new[] { new Vector3(9,-2,1.25f), new Vector3(100,79,-Mathf.PI/2), new Vector3(-102,-129,-Mathf.PI/2) }
                    : new[] { new Vector3(48,-122,1.6f), new Vector3(-123,-43,1.4f), new Vector3(79,120,0) };
                for (int i = 0; i < views.Length; i++)
                {
                    var a = views[i]; L.x = a.x; L.z = a.y; L.tF = L.tR = L.yaw = a.z; L.phi = L.v = 0;
                    G.camOff = i == 0 ? .15f : .48f; G.camPitch = .22f; G.camDist = 12;
                    yield return new WaitForSeconds(2.4f); yield return Shot($"town_{i}");
                    Log($"town view {i}: {1f / Time.smoothDeltaTime:F0} fps");
                }
            }
            if (name == "save")
            {
                Hud.I.Default();
                var L = G.loader; L.x += 3; L.z -= 2; L.y = G.heightAt(L.x, L.z);
                int k0 = G.idx(G.N / 2, G.N / 2); G.h[k0] += 0.5f; float hk = G.h[k0];
                if (G.FOREST) { G.TestPress("harv"); for (float t = 0; t < 20 && G.harv.task != null; t += Time.deltaTime) yield return null; }
                int logs = G.FOREST ? G.FLOGS.Count : 0, felled = G.FOREST ? G.fst.felled : 0; string scn = G.SCN;
                Save.Write(G); Log($"saved {scn}: loader {L.x:F1},{L.z:F1} h {hk:F2} logs {logs} felled {felled}");
                var G2 = Boot.StartMap(scn, true); float w0 = Time.realtimeSinceStartup;
                while (!G2.ready && Time.realtimeSinceStartup - w0 < 60) yield return null;
                Log($"continued: loader {G2.loader.x:F1},{G2.loader.z:F1} h {G2.h[k0]:F2} logs {(G2.FOREST ? G2.FLOGS.Count : 0)} felled {(G2.FOREST ? G2.fst.felled : 0)}");
                yield return Shot("continued");
                Save.Delete(scn);
            }
            Log($"fps {1f / Time.smoothDeltaTime:F0}");
            Log("DONE");
            Application.Quit(0);
        }
    }
}
