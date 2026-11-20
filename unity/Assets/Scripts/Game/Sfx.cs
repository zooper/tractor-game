using UnityEngine;

namespace Backlot
{
    // Sound: the game reports what moved this frame (scooped, pushed, poured) and one-shot knocks; Audio.cs turns
    // that into the engine, the hydraulics and the material sounds.
    public static class Sfx
    {
        public static float scoop, push, ground, truck, hopper;
        static Audio audio;
        public static void Init(Game G) { var go = new GameObject("Audio"); go.transform.SetParent(G.transform, false); audio = go.AddComponent<Audio>(); audio.G = G; }
        public static void Thump(float v) { if (audio) audio.Thump(v); }
        public static void Clang(float v) { if (audio) audio.Clang(v); }
        public static void Update(float dt, float thr, bool hyd, bool stall)
        {
            if (audio) audio.Feed(dt, thr, hyd, stall, scoop, push, ground + truck + hopper);
            scoop = push = ground = truck = hopper = 0;
        }
    }
}
