using UnityEngine;

namespace Backlot
{
    public static class Sfx
    {
        public static float scoop, push, ground, truck, hopper, saw;
        static Audio audio;
        static RecordedAudio recordings;
        internal static bool PlaysRecording(Audio.Motor motor) => recordings != null && recordings.Playing(motor);
        internal static Audio Output => audio;
        internal static AudioSource LoaderRecording => recordings?.LoaderVoice;
        public static void Init(Game game)
        {
            var go=new GameObject("Machine audio"); go.transform.SetParent(game.transform,false);
            audio=go.AddComponent<Audio>();
            recordings=new RecordedAudio(go.transform);
            scoop=push=ground=truck=hopper=saw=0;
        }
        public static void Thump(float v) { if(audio) audio.Thump(v); }
        public static void Clang(float v) { if(audio) audio.Clang(v); }
        public static void Update(Game game,float dt,float thr,bool hyd,bool stall)
        {
            if(audio)
            {
                var mix=game.SoundMix(dt,thr,hyd,stall);
                mix.engineOff=!game.IgnitionOn(game.active);
                mix.recorded=recordings.HasEngine(mix.motor);
                recordings.Update(mix,dt);
                audio.Feed(mix);
            }
            scoop=push=ground=truck=hopper=saw=0;
        }
    }

    public partial class Game
    {
        internal Audio.Mix SoundMix(float dt,float throttle,bool hydraulics,bool stalled)
        {
            var m=Me(); var input=lastInp;
            float rate=1/Mathf.Max(dt,.001f), contact=Mathf.Clamp01((Sfx.scoop+Sfx.push)*rate*.35f);
            float speed=Mathf.Abs(m.v);
            var s=new Audio.Mix {
                throttle=throttle, speed=Mathf.Clamp01(speed/Mathf.Max(1,gearTop(active))),
                hydraulic=hydraulics?1:0, stall=stalled?1:0, track=Mathf.Clamp01(speed*.12f)*.22f,
                reverse=m.v<-.36f?1:0, cab=camMode=="cab"?1:0,
                metal=Mathf.Clamp01((Sfx.truck+Sfx.hopper)*rate*.6f), saw=Sfx.saw
            };
            float pour=Mathf.Clamp01(Sfx.ground*rate*.38f);
            if(SNOW) s.snow=Mathf.Clamp01(contact+pour*.70f); else s.gravel=Mathf.Clamp01(contact+pour*.65f+s.track*.36f);
            switch(active)
            {
                case "exc": s.motor=Audio.Motor.Excavator; s.track=Mathf.Clamp01(speed*.70f); break;
                case "salt":
                    s.motor=Audio.Motor.SaltTruck;
                    s.spinner=saltTruck.on && saltTruck.load>0 && speed>.3f?.85f:0;
                    break;
                case "blower":
                    s.motor=Audio.Motor.Blower; s.reverse=0;
                    s.auger=blower.on?.49f+contact*.39f:0;
                    break;
                case "lorry":
                    s.motor=Audio.Motor.Lorry;
                    s.spreader=lorry.spread && lorry.load>.01f && lorry.v>.4f?.83f:0;
                    s.hydraulic=Mathf.Max(Mathf.Abs(input.up-input.down)*.82f,s.spreader*.35f);
                    break;
                case "harv":
                case "fwd":
                    s.motor=active=="harv"?Audio.Motor.Harvester:Audio.Motor.Forwarder;
                    var machine=FMc;
                    float manual=Mathf.Max(Mathf.Abs(input.up-input.down)+Mathf.Abs(input.curl-input.dump),Mathf.Abs(input.stickOut-input.stickIn)+Mathf.Abs(input.swingL-input.swingR));
                    s.hydraulic=Mathf.Clamp01(Mathf.Max(manual,machine.task!=null?.66f:0));
                    if(active=="harv" && machine.task!=null)
                    {
                        if(machine.task.phase=="fell" && machine.task.t<.6f) s.saw=1;
                        if(machine.task.phase=="process" && machine.task.feed<1) s.feed=.90f;
                    }
                    break;
                default:
                    s.motor=Audio.Motor.Loader;
                    if(loader.tool=="blower") s.auger=shift.started && !shift.over?.74f+Mathf.Clamp01(loaderBlowerBuffer/LoaderBlowerCapacity)*.24f:0;
                    if(IsPlow(loader.tool)) s.metal=Mathf.Max(s.metal,plowRest?contact*.74f:0);
                    if(loader.tool=="blower" || IsPlow(loader.tool)) s.hydraulic=Mathf.Max(s.hydraulic,Mathf.Abs(input.curl-input.dump)*.60f);
                    // Material moved by the tool, not falling clumps or throttle alone, loads the engine.
                    float work = Mathf.Clamp01((Sfx.scoop + Sfx.push) * rate * (SNOW ? .12f : .20f));
                    if(loader.tool=="blower") work=Mathf.Max(work,Mathf.Clamp01(loaderBlowerBuffer/LoaderBlowerCapacity)*.8f);
                    float rpmGoal = 710 + 990*throttle + 190*s.speed + 230*s.hydraulic + 180*s.auger;
                    rpmGoal += work*(throttle>.15f ? -340 : 180); // diesel lugs when the tool bites under throttle
                    loader.engineRpm = Mathf.Lerp(loader.engineRpm, Mathf.Clamp(rpmGoal,680,2250), 1-Mathf.Exp(-dt*5.5f));
                    loader.engineEffort = Mathf.Lerp(loader.engineEffort,work,1-Mathf.Exp(-dt*(work>loader.engineEffort?12:5)));
                    s.rpm=loader.engineRpm; s.effort=loader.engineEffort;
                    break;
            }
            if(active!="loader")
            {
                var limits = Audio.EngineRange(s.motor);
                float demand = Mathf.Clamp01(throttle*.61f+s.speed*.25f+s.hydraulic*.27f+s.auger*.28f+s.spinner*.12f);
                s.rpm = Mathf.Lerp(limits.x,limits.y,demand);
            }
            return s;
        }
    }
}
