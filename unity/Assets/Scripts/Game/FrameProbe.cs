using System;
using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;
using Debug=UnityEngine.Debug;

namespace Backlot
{
    // Explicit opt-in. Only log slow frames, and account for the previous completed frame.
    [DefaultExecutionOrder(-10000)] internal sealed class FrameProbe : MonoBehaviour
    {
        static FrameProbe live;
        static readonly double ToMs=1000.0/Stopwatch.Frequency;
        internal enum Slot { Fixed, Tick, Terrain, Save, Camera, Presentation, Hud, Minimap }
        readonly long[] ticks=new long[8];
        long frameStart;
        double mapPeak;
        int collections,frames,spikes,mapRefreshes;
        ProfilerRecorder gc,gpu,wait;
        internal static long Begin()=>live?Stopwatch.GetTimestamp():0;
        internal static void End(Slot slot,long start){if(start!=0&&live)live.ticks[(int)slot]+=Stopwatch.GetTimestamp()-start;}
        void OnEnable()
        {
            live=this;
            gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC.Collect",1);
            gpu=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Gfx.WaitForPresentOnGfxThread",1);
            wait=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"WaitForTargetFPS",1);
            Debug.Log($"FRAME PROBE counters: GC={gc.Valid}, present={gpu.Valid}, pacing={wait.Valid}, refresh={Screen.currentResolution.refreshRateRatio.value:F1} Hz, vsync={QualitySettings.vSyncCount}");
        }
        void Update()
        {
            long now=Stopwatch.GetTimestamp();
            if(ticks[(int)Slot.Minimap]>0){mapRefreshes++;mapPeak=Math.Max(mapPeak,Ms(Slot.Minimap));}
            int count=GC.CollectionCount(0);
            float ms=(float)((now-frameStart)*ToMs);
            if(frameStart!=0&&Game.I&&Game.I.ready)
            {
                frames++;
                if(ms>45)
                {
                    spikes++;
                    Debug.Log($"FRAME PROBE #{frames}: {ms:F1} ms; fixed {Ms(Slot.Fixed):F1}, tick {Ms(Slot.Tick):F1}, terrain {Ms(Slot.Terrain):F1}, save {Ms(Slot.Save):F1}, camera {Ms(Slot.Camera):F1}, presentation {Ms(Slot.Presentation):F1}, HUD {Ms(Slot.Hud):F1}, minimap {Ms(Slot.Minimap):F1}; GC count +{count-collections}, gc marker {Metric(gc)}, present marker {Metric(gpu)}, pacing marker {Metric(wait)}");
                }
            }
            Array.Clear(ticks,0,ticks.Length);frameStart=now;collections=count;
        }
        double Ms(Slot slot)=>ticks[(int)slot]*ToMs;
        static string Metric(ProfilerRecorder r)=>r.Valid?$"{r.LastValue/1000000f:F1} ms":"unavailable";
        void OnDisable(){gc.Dispose();gpu.Dispose();wait.Dispose();if(live==this)live=null;Debug.Log($"FRAME PROBE totals: {frames} frames, {spikes} over 45 ms; {mapRefreshes} minimap refreshes, peak {mapPeak:F1} ms");}
    }
}
