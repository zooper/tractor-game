using UnityEngine;

namespace Backlot
{
    // Offline recordings. Keep pitch changes small and crossfade rather than turning a single idle into a whine.
    internal sealed class RecordedAudio
    {
        static readonly string[] Motors = { "loader", "exc", "salt", "blower", "lorry", "harv", "fwd" };
        readonly AudioClip[,] engines = new AudioClip[7,2];
        readonly AudioSource[,] motorVoices = new AudioSource[2,2];
        readonly AudioSource[] tools;
        int bank, previous = -1;
        float load;
        readonly AudioClip suppliedLoader;
        internal AudioSource LoaderVoice => previous==(int)Audio.Motor.Loader && suppliedLoader ? motorVoices[bank,0] : null;
        static AudioSource Voice(Transform parent,string name,AudioClip clip=null)
        {
            var go=new GameObject(name); go.transform.SetParent(parent,false);
            var a=Settings.AddEffectsSource(go); a.clip=clip; a.loop=true; a.volume=0; a.playOnAwake=false;
            var filter=go.AddComponent<AudioLowPassFilter>(); filter.lowpassResonanceQ=1; filter.cutoffFrequency=8200;
            if(clip) a.Play();
            return a;
        }
        static AudioClip Clip(string name) => Resources.Load<AudioClip>("MachineAudio/"+name);
        public RecordedAudio(Transform parent)
        {
            var bus=new GameObject("Recorded engines and tools"); bus.transform.SetParent(parent,false);
            for(int i=0;i<Motors.Length;i++) { engines[i,0]=Clip(Motors[i]+"_idle"); engines[i,1]=Clip(Motors[i]+"_work"); }
            suppliedLoader=Clip("cat938g_loader_loop");
            for(int i=0;i<2;i++) for(int j=0;j<2;j++) motorVoices[i,j]=Voice(bus.transform,$"Engine {i}/{j}");
            var names=new[] { "hydraulics", "snow", "scrape", "gravel", "auger", "saw" };
            tools=new AudioSource[names.Length];
            for(int i=0;i<tools.Length;i++) tools[i]=Voice(bus.transform,names[i],Clip(names[i]));
        }
        public bool HasEngine(Audio.Motor motor) => engines[(int)motor,0] && engines[(int)motor,1];
        public bool Playing(Audio.Motor motor) => previous==(int)motor && motorVoices[bank,0].isPlaying && (motor==Audio.Motor.Loader && suppliedLoader || motorVoices[bank,1].isPlaying);
        public void Update(Audio.Mix m,float dt)
        {
            int id=(int)m.motor;
            if(id!=previous)
            {
                previous=id; bank=1-bank;
                for(int i=0;i<2;i++)
                {
                    var s=motorVoices[bank,i]; s.Stop(); s.volume=0; s.clip=id==(int)Audio.Motor.Loader && suppliedLoader ? (i==0?suppliedLoader:null) : engines[id,i];
                    if(s.clip) s.Play();
                }
            }
            float rev=Mathf.Clamp01(m.throttle*.55f+m.speed*.32f+m.hydraulic*.17f+m.auger*.16f+m.saw*.16f);
            load=Mathf.Lerp(load,rev,1-Mathf.Exp(-dt*3.2f));
            bool loader=m.motor==Audio.Motor.Loader;
            float work=Mathf.SmoothStep(0,1,loader?Mathf.Clamp01(load*.56f+m.effort*.78f):load), gain=m.cab>0?.68f:.88f;
            if(loader) gain*=1+.24f*m.effort;
            bool proxy=m.motor==Audio.Motor.Blower || m.motor==Audio.Motor.Harvester || m.motor==Audio.Motor.Forwarder;
            for(int i=0;i<2;i++) for(int j=0;j<2;j++)
            {
                var s=motorVoices[i,j];
                bool cat=s.clip && s.clip==suppliedLoader;
                float volume=m.engineOff || !s.clip || i!=bank?0:gain*(cat?Mathf.Lerp(.49f,.86f,work):j==0?(1-work)*.75f:work);
                if(cat && (m.engineOff || i!=bank) && s.volume<=.001f && s.isPlaying) s.Stop();
                else if(cat && volume>0 && !s.isPlaying) s.Play();
                s.volume=Mathf.MoveTowards(s.volume,volume,dt*2.9f);
                float pitch=loader ? (cat?.86f:j==0?.94f:.98f)+Mathf.Clamp01((m.rpm-710)/1450)*(cat?.23f:.39f)
                    : (j==0?.96f:proxy?1.02f:1f)+load*(j==0?.17f:.14f);
                if(i==bank) s.pitch=cat?Mathf.MoveTowards(s.pitch,pitch,dt*.45f):pitch;
                LowPass(s,m.cab);
            }
            SetTool(0,m.hydraulic*.36f+m.stall*.18f,.92f+load*.14f,m,dt);
            SetTool(1,m.snow*.60f,1,m,dt);
            SetTool(2,Mathf.Max(m.metal*.50f,m.track*.17f),.91f+m.speed*.17f,m,dt);
            SetTool(3,Mathf.Max(m.gravel*.83f,Mathf.Max(m.spinner*.35f,m.spreader*.72f)),m.spinner>0?1.31f:1,m,dt);
            SetTool(4,m.motor==Audio.Motor.Blower?m.auger*.29f:m.auger*.52f,.82f+load*.15f,m,dt);
            SetTool(5,Mathf.Max(m.saw*.65f,m.feed*.20f),m.feed>m.saw?.73f:1,m,dt);
        }
        void SetTool(int i,float volume,float pitch,Audio.Mix m,float dt)
        {
            var source=tools[i];
            if(!source.clip) return;
            source.volume=Mathf.MoveTowards(source.volume,(m.engineOff?0:Mathf.Clamp01(volume)*(m.cab>0?.78f:1)),dt*7);
            source.pitch=pitch;
            LowPass(source,m.cab);
        }
        static void LowPass(AudioSource source,float cab)
        {
            var f=source.GetComponent<AudioLowPassFilter>();
            f.cutoffFrequency=cab>0?1350:8200;
        }
    }
}
