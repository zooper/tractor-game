using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Backlot.U;

namespace Backlot
{
    // Light and air: the sun (with shadows that follow the machine), a sky dome painted from the horizon colour up
    // to the zenith, sky and ground ambient, fog, and filmic tone mapping with bloom for the lamps. The times of day
    // are the web version's TIMES; their numbers are kept, with Unity's light units tuned to look the same.
    public partial class Game
    {
        public class TimeOfDay { public string name; public int hs, hg, sc, fog, top, hor; public float hi, si, fn, ff, exp, head, bea; }
        public static readonly TimeOfDay[] TIMES_DIRT = {
            new TimeOfDay { name = "Dag", hs = 0xfff1d2, hg = 0x7a5d3c, hi = 0.5f, sc = 0xfff0d2, si = 1.0f, fog = 0xe4d8b6, fn = 60, ff = 220, exp = 0.78f, top = 0x9ec4cf, hor = 0xefe2bd, head = 0.06f, bea = 0.08f },
            new TimeOfDay { name = "Skymning", hs = 0xffc9a0, hg = 0x5b4330, hi = 0.42f, sc = 0xffa060, si = 0.7f, fog = 0xc6977a, fn = 55, ff = 210, exp = 0.88f, top = 0x5f6f98, hor = 0xf0a56f, head = 0.45f, bea = 0.45f },
            new TimeOfDay { name = "Natt", hs = 0x5e6c94, hg = 0x2a241c, hi = 0.26f, sc = 0xa4b4ff, si = 0.14f, fog = 0x1f2533, fn = 40, ff = 180, exp = 1.1f, top = 0x0a0f1d, hor = 0x2a3348, head = 0.85f, bea = 1 },
        };
        public static readonly TimeOfDay[] TIMES_SNOW = {
            new TimeOfDay { name = "Dag", hs = 0xe9eff6, hg = 0x8e959f, hi = 0.78f, sc = 0xf4f7ff, si = 0.5f, fog = 0xc9d2dc, fn = 70, ff = 380, exp = 0.55f, top = 0xaebccb, hor = 0xe2e7ec, head = 0.12f, bea = 0.1f },
            new TimeOfDay { name = "Skymning", hs = 0xc9d4e4, hg = 0x5e6673, hi = 0.52f, sc = 0xdfe6f5, si = 0.26f, fog = 0x8a97a8, fn = 50, ff = 320, exp = 0.82f, top = 0x4f5f75, hor = 0xa9b3bf, head = 0.6f, bea = 0.55f },
            new TimeOfDay { name = "Natt", hs = 0x5a6680, hg = 0x262b34, hi = 0.3f, sc = 0x9aaad0, si = 0.08f, fog = 0x222935, fn = 35, ff = 260, exp = 1.1f, top = 0x0c1220, hor = 0x343d4b, head = 0.85f, bea = 1 },
        };
        public int timeIdx = 0;
        public TimeOfDay[] TIMES = (TimeOfDay[])TIMES_DIRT.Clone();
        static readonly int[] ClockRates={1,2,5,10};
        public int ClockSpeed {get;private set;}=1;
        internal bool HasSimulationClock=>true;
        static readonly int[] TimePresets={240,720,1080,1320};
        double clockOffset,freeClock=720,preciseWorkClock;
        float lastWorkClock=float.NaN;
        float clockDelta;
        double WorkClock=>SNOW?ExactWorkClock(shift.clock):PIT?ExactWorkClock(pit.clock):freeClock;
        double WorldClock=>WorkClock+clockOffset;
        double ExactWorkClock(float clock)=>clock==lastWorkClock?preciseWorkClock:clock;
        float AdvanceWorkClock(float clock,float realSeconds)
        {
            preciseWorkClock=ExactWorkClock(clock)+(double)realSeconds*ClockSpeed/60;
            return lastWorkClock=(float)preciseWorkClock;
        }
        void ResetClockJump(){clockOffset=0;lastWorkClock=float.NaN;}
        void StoreWorldClock(SaveCore c)
        {c.hasWorldClock=true;c.worldClockOffset=clockOffset;c.freeWorldMinutes=freeClock;c.preciseWorkMinutes=WorkClock;c.savedClockRate=ClockSpeed;}
        void LoadWorldClock(SaveCore c)
        {
            if(System.Array.IndexOf(ClockRates,c.savedClockRate)>=0)ClockSpeed=c.savedClockRate;
            if(!c.hasWorldClock)return;
            clockOffset=c.worldClockOffset;freeClock=c.freeWorldMinutes;
            if(SNOW||PIT){lastWorkClock=SNOW?shift.clock:pit.clock;preciseWorkClock=c.preciseWorkMinutes;}
        }
        int lightPreview=-1;
        float previousLightClock=-1;
        float SimulationClock=>(float)(WorldClock%1440);
        Light sun; Transform sunT; Mesh skyMesh; Volume volume; ColorAdjustments colorAdj; Bloom bloom;

        void BuildEnv()
        {
            var sg = new GameObject("Sun"); sunT = sg.transform; sunT.SetParent(transform, false); sun = sg.AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.85f; sun.shadowBias = 0.05f; sun.shadowNormalBias = 0.4f;
            // sky dome
            var mb = new MB(); mb.Sphere(450, 24, 12);
            skyMesh = mb.Mesh("sky");
            // seen from inside: the dome's faces point out, so draw both sides
            var sky = MB.Obj(skyMesh, Mats.Unlit(Color.white, vcol: true, fog: false, twoSided: true), world, "sky", shadows: false);
            sky.GetComponent<MeshRenderer>().receiveShadows = false;
            // the land round the pit, far below its rim (the skirt in BuildPitScene covers the near part)
            if (SNOW) TIMES = (TimeOfDay[])TIMES_SNOW.Clone();
            var g = new MB(); g.Ground(RURAL || FOREST ? 1400 : 700, RURAL || FOREST ? 1400 : 700);
            if (!SNOW) { var meadow = g.Obj(Mats.Std(RURAL || FOREST ? 0x4f6a36 : 0xd0ab62), world, "meadow"); meadow.transform.position = new Vector3(0, RURAL || FOREST ? -9 : -1.5f, 0); }
            if (RURAL || FOREST) { var d = TIMES_DIRT[0]; TIMES[0] = new TimeOfDay { name = d.name, hs = d.hs, hg = 0x5d6b45, hi = d.hi, sc = d.sc, si = d.si, fog = 0xd3dbd5, fn = 80, ff = 320, exp = d.exp, top = 0x86afd4, hor = 0xe4ece9, head = d.head, bea = d.bea }; }
            // post-processing: ACES tone mapping, exposure, bloom for real lights only
            var vgo = new GameObject("Volume"); vgo.transform.SetParent(transform, false); volume = vgo.AddComponent<Volume>(); volume.isGlobal = true;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>(); volume.sharedProfile = prof;
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            colorAdj = prof.Add<ColorAdjustments>(true);
            bloom = prof.Add<Bloom>(true); bloom.intensity.Override(0.6f); bloom.threshold.Override(1.6f); bloom.scatter.Override(0.6f);
            ApplyTimePreset(timeIdx);
            UpdateClockLighting();
        }

        public void ApplyTime(int i)
        {
            lightPreview=i;
            ApplyTimePreset(i);
        }
        void ApplyTimePreset(int i)
        {
            timeIdx=i;
            ApplyLighting(TIMES[i],TIMES[i],0);
            if(sunT) sunT.rotation=Quaternion.LookRotation(new Vector3(-16,-26,-10));
            UpdateMachineLights();
        }
        internal void RestoreClockView(int preset)
        {
            lightPreview=-1;previousLightClock=-1;UpdateClockLighting();
            lightRefresh=0;TickTownLighting();UpdateMachineLights();
        }
        internal void CycleClockSpeed()
        {
            int i=System.Array.IndexOf(ClockRates,ClockSpeed);
            ClockSpeed=ClockRates[(i+1)%ClockRates.Length];
            Toast($"Tidshastighet: {ClockSpeed}×");
        }
        void CycleLightView()
        {
            double now=WorldClock,day=System.Math.Floor(now/1440)*1440;
            double next=day+1440+TimePresets[0];
            foreach(int preset in TimePresets)if(day+preset>now+1e-8){next=day+preset;break;}
            clockOffset=next-WorkClock;
            RestoreClockView(timeIdx);Toast($"Klockan {ClockLabel()}");
        }
        string ClockLabel(){int c=Mathf.FloorToInt(SimulationClock);return $"{c/60:00}:{c%60:00}";}
        void UpdateClockLighting()
        {
            if(!HasSimulationClock || lightPreview>=0 || !sunT) return;
            float c=Mathf.Repeat(SimulationClock,1440);
            // Winter shifts finish at dawn. The quarry runs a longer day with an evening transition.
            float dawn=SNOW?235:400, day=SNOW?420:500, dusk=SNOW?930:945, night=SNOW?1035:1080;
            int a=2,b=2;float t=0;
            if(c>=dawn && c<day)
            {
                float f=Mathf.InverseLerp(dawn,day,c)*2;
                a=f<1?2:1;b=f<1?1:0;t=Mathf.Repeat(f,1);
            }
            else if(c>=day && c<dusk) {a=b=0;}
            else if(c>=dusk && c<night)
            {
                float f=Mathf.InverseLerp(dusk,night,c)*2;
                a=f<1?0:1;b=f<1?1:2;t=Mathf.Repeat(f,1);
            }
            timeIdx=t<.5f?a:b;
            if(previousLightClock<0 || Mathf.Abs(c-previousLightClock)>=.19f)
            {
                ApplyLighting(TIMES[a],TIMES[b],t);
                previousLightClock=c;
            }
            float arc=(c/1440f)*Mathf.PI*2;
            float height=Mathf.Lerp(8,SNOW?29:57,Mathf.Clamp01(-Mathf.Cos(arc)));
            float azimuth=52+(c/1440f)*280;
            sunT.rotation=Quaternion.Euler(height,azimuth,0);
        }
        void ApplyLighting(TimeOfDay a,TimeOfDay b,float t)
        {
            Color C(int x,int y)=>Color.Lerp(Hex(x),Hex(y),t);
            float F(float x,float y)=>Mathf.Lerp(x,y,t);
            sun.color=C(a.sc,b.sc); sun.intensity=F(a.si,b.si)*1.55f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            var top=C(a.top,b.top);var horizon=C(a.hor,b.hor);
            float ambient=F(a.hi,b.hi);
            RenderSettings.ambientSkyColor=(top.linear*.55f+C(a.hs,b.hs).linear*.45f)*ambient*1.1f;
            RenderSettings.ambientEquatorColor=horizon.linear*ambient*.8f;
            RenderSettings.ambientGroundColor=C(a.hg,b.hg).linear*ambient*.9f;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=C(a.fog,b.fog);
            RenderSettings.fogStartDistance=F(a.fn,b.fn);RenderSettings.fogEndDistance=F(a.ff,b.ff);
            colorAdj.postExposure.Override(Mathf.Log(F(a.exp,b.exp)/.78f,2));
            if(cam) cam.backgroundColor=horizon.linear;
            PaintSky(top,horizon);
        }

        void PaintSky(Color top,Color hor)
        {
            var v = skyMesh.vertices; var col = new Color[v.Length];
            for (int i = 0; i < v.Length; i++) { float t = clamp(v[i].y / 450, 0, 1); col[i] = Color.Lerp(hor, top, Mathf.Pow(t, 0.6f)).linear; }
            skyMesh.colors = col;
        }

        void UpdateEnv() { UpdateClockLighting(); UpdateMachineLights(); TickTownLighting(); TickSignals(); DrawReflectors(); }
        public void SetBloom(bool on) { if (bloom) bloom.active = on; }
    }
}
