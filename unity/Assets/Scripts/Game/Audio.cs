using UnityEngine;

namespace Backlot
{
    // A continuous engine with separate mechanical and material voices. Only the targets cross the audio-thread boundary.
    public class Audio : MonoBehaviour
    {
        internal enum Motor { Loader, Excavator, SaltTruck, Blower, Lorry, Harvester, Forwarder }
        internal struct Mix
        {
            public Motor motor;
            public bool recorded, engineOff;
            public float rpm, effort;
            public float throttle, speed, hydraulic, stall, gravel, snow, metal, auger, spinner, spreader, saw, feed, track, reverse, cab;
        }
        readonly struct Engine
        {
            public readonly float idle, redline, cylinders, bass, clatter, turbo;
            public Engine(float idle,float redline,float cylinders,float bass,float clatter,float turbo)
            { this.idle=idle; this.redline=redline; this.cylinders=cylinders; this.bass=bass; this.clatter=clatter; this.turbo=turbo; }
        }
        static readonly Engine[] Engines = {
            new Engine(710,2050,3,.88f,.38f,.33f), // wheel loader
            new Engine(830,1900,3,.64f,.27f,.46f), // tracked excavator
            new Engine(625,1750,3,1.08f,.22f,.36f), // salt lorry
            new Engine(1200,3100,1.5f,.41f,.65f,.11f), // compact blower, three-cylinder
            new Engine(565,1610,3,1.2f,.27f,.28f), // heavy tipper
            new Engine(870,2120,3,.67f,.34f,.53f), // harvester
            new Engine(740,1870,3,.96f,.32f,.26f) // forwarder
        };
        internal static Vector2 EngineRange(Motor motor) => new Vector2(Engines[(int)motor].idle,Engines[(int)motor].redline);
        readonly object sync = new object();
        Mix target, smooth;
        float pendingThump, pendingClang, rpm=710, fireCount=3, thump, clang, sawBurst, filtered;
        float rumble, body, airLo, airHi, rattle;
        double firing, crank, pump, turbo, rotor, spinner, saw, feed, track, reverse, impact, ring, clock;
        uint seed=22222;
        AudioSource source;
        int sampleRate;
        int renderedBlocks;
        float peak;
        internal int RenderedBlocks { get { lock(sync) return renderedBlocks; } }
        internal float Peak { get { lock(sync) return peak; } }
        internal Mix LastMix { get { lock(sync) return target; } }

        void Awake()
        {
            sampleRate=AudioSettings.outputSampleRate;
            source=Settings.AddEffectsSource(gameObject); source.playOnAwake=false; source.loop=true;
            if(sampleRate<=0) sampleRate=48000;
            source.clip=AudioClip.Create("Machine audio carrier",sampleRate,1,sampleRate,false);
            source.Play();
        }
        void OnDestroy() { if(source && source.clip) Destroy(source.clip); }
        internal void Feed(Mix mix) { lock(sync) target=mix; }
        public void Thump(float v) { lock(sync) pendingThump=Mathf.Max(pendingThump,Mathf.Clamp01(v*5)); }
        public void Clang(float v) { lock(sync) pendingClang=Mathf.Max(pendingClang,Mathf.Clamp01(v*3)); }
        float Noise() { seed^=seed<<13; seed^=seed>>17; seed^=seed<<5; return (seed & 0xffffff)/8388608f-1; }
        static float Tone(double ph) => Mathf.Sin((float)(ph*System.Math.PI*2));
        static float Step(ref double ph,float hz,float dt) { ph+=hz*dt; if(ph>=1) ph-=1; return (float)ph; }
        static void Approach(ref float x,float y,float k) => x+=(y-x)*k;

        void OnAudioFilterRead(float[] data,int channels)
        {
            Mix t;
            lock(sync)
            {
                t=target; thump=Mathf.Max(thump,pendingThump); clang=Mathf.Max(clang,pendingClang);
                pendingThump=pendingClang=0;
            }
            sawBurst=Mathf.Max(sawBurst,t.saw);
            var e=Engines[(int)t.motor];
            float dt=1f/sampleRate, crest=0;
            float rev=Mathf.Clamp01(.51f*t.throttle+.30f*t.speed+.25f*t.hydraulic+.31f*t.auger+.20f*t.saw+.30f*t.stall);
            float targetRpm=t.rpm>0?t.rpm:Mathf.Lerp(e.idle,e.redline,rev);
            for(int i=0;i<data.Length;i+=channels)
            {
                Approach(ref rpm,targetRpm,dt*3.4f); Approach(ref fireCount,e.cylinders,dt*8);
                Approach(ref smooth.hydraulic,t.hydraulic,dt*11); Approach(ref smooth.stall,t.stall,dt*9);
                Approach(ref smooth.gravel,t.gravel,dt*12); Approach(ref smooth.snow,t.snow,dt*13); Approach(ref smooth.metal,t.metal,dt*13);
                Approach(ref smooth.auger,t.auger,dt*4); Approach(ref smooth.spinner,t.spinner,dt*6); Approach(ref smooth.spreader,t.spreader,dt*6);
                Approach(ref smooth.saw,sawBurst,dt*14); sawBurst*=1-5*dt; Approach(ref smooth.feed,t.feed,dt*12); Approach(ref smooth.track,t.track,dt*9);
                Approach(ref smooth.reverse,t.reverse,dt*15); Approach(ref smooth.cab,t.cab,dt*11);

                float n=Noise(), n2=Noise();
                Approach(ref airLo,n,.035f); Approach(ref airHi,n,.39f);
                float grit=airHi-airLo, hiss=n-airHi;
                float f=Step(ref firing,rpm/60*fireCount,dt);
                Step(ref crank,rpm/120,dt);
                float pulse=(1-f)*(1-f)*(1-f)*(1-f);
                Approach(ref rumble,(pulse-.20f)*(1+.26f*Tone(crank)),.024f);
                Approach(ref body,pulse-.20f,.145f);
                Step(ref turbo,210+rpm*.36f,dt);
                float motor=rumble*(.35f+.20f*rev)*e.bass+body*.21f+grit*(pulse+.13f)*.17f*e.clatter;
                motor+=(Tone(turbo)+.27f*Tone(turbo*2))*(.012f*rev*rev*e.turbo);

                Step(ref pump,115+rpm*.17f,dt);
                float hydraulics=(Tone(pump)*.60f+Tone(pump*2)*.24f+grit*.27f)*.095f*smooth.hydraulic;
                hydraulics+=(Tone(pump*.5)*.09f+.11f*grit)*smooth.stall;
                float rot=Step(ref rotor,29+smooth.auger*15,dt);
                float spin=Step(ref spinner,71+smooth.spinner*22,dt);
                Step(ref saw,90+smooth.saw*67,dt); Step(ref feed,19+smooth.feed*19,dt);
                float tr=Step(ref track,12+t.speed*47,dt);
                float implements=(Tone(rotor)*.09f+Tone(rotor*3)*.038f+grit*(.20f+.19f*rot))*smooth.auger;
                implements+=(Tone(spinner)*.024f+Tone(spinner*4)*.017f+hiss*(.09f+.09f*spin))*smooth.spinner;
                implements+=(Tone(feed)*.035f+grit*.22f)*smooth.spreader;
                implements+=(Tone(saw)*.062f+Tone(saw*4)*.048f+(grit+hiss*.65f)*.20f)*smooth.saw;
                implements+=(Tone(feed*2)*.063f+grit*.14f)*smooth.feed;
                Approach(ref rattle,(tr<.17f?1f:0f)*n2,.22f);
                implements+=(rattle*.26f+Tone(track)*.036f)*smooth.track;
                float contact=grit*(.17f+n2*.09f)*smooth.gravel + (airLo*.43f+grit*.12f)*smooth.snow;
                contact+=(grit*.22f+Tone(track*5)*.048f)*smooth.metal;

                Step(ref impact,63,dt); Step(ref ring,534,dt); Step(ref reverse,910,dt); clock+=dt;
                float knocks=Tone(impact)*thump*.23f+(Tone(ring)+.41f*Tone(ring*3))*.11f*clang;
                thump*=1-12*dt; clang*=1-8*dt;
                float beep=clock%1.12<.30 ? Tone(reverse)*.038f*smooth.reverse : 0;
                float raw=t.engineOff ? 0 : t.recorded ? knocks+beep : motor+hydraulics+implements+contact+knocks+beep;
                Approach(ref filtered,raw,.084f);
                float sample=(raw+(filtered-raw)*smooth.cab*.73f)*.78f;
                sample/=1+.65f*Mathf.Abs(sample);
                crest=Mathf.Max(crest,Mathf.Abs(sample));
                for(int ch=0;ch<channels;ch++) data[i+ch]=sample;
            }
            lock(sync) { renderedBlocks++; peak=Mathf.Max(peak,crest); }
        }
    }
}
