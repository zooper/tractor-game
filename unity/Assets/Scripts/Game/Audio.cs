using UnityEngine;

namespace Backlot
{
    // Procedural sound, as in the web version (which built it from Web Audio oscillators and noise): a diesel engine
    // whose firing rate follows the throttle, the hydraulic pump's whine when the arm moves, a groan when it stalls
    // against the ground, gravel crunching when the bucket scoops or pours, and knocks. Synthesised sample by sample.
    public class Audio : MonoBehaviour
    {
        public Game G;
        const int SR = 48000;
        float rpm = 750, rpmT = 750, load, hydG, hydT, stallG, stallT, gravelG, gravelT, pourG, pourT;
        double ph, ph2, phH, phS, tA; float lp1, lp2, lpN, lpP, hpN;
        float thumpE, thumpF = 60; double thumpPh; float clangE; double clangPh1, clangPh2;
        uint seed = 22222;
        readonly object lk = new object();
        public float master = 0.6f;

        void Awake()
        {
            var src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = true; src.loop = true; src.spatialBlend = 0;
            // a silent clip keeps the source (and OnAudioFilterRead) running
            src.clip = AudioClip.Create("synth", SR, 1, SR, false); src.Play();
        }

        public void Feed(float dt, float thr, bool hyd, bool stall, float scoop, float push, float pour)
        {
            lock (lk)
            {
                rpmT = 750 + 1350 * Mathf.Clamp01(Mathf.Abs(thr) * 0.85f + (hyd ? 0.35f : 0) + (stall ? 0.4f : 0));
                hydT = hyd ? 1 : 0; stallT = stall ? 1 : 0;
                gravelT = Mathf.Clamp01((scoop + push) / Mathf.Max(dt, 0.001f) * 0.6f);
                pourT = Mathf.Clamp01(pour / Mathf.Max(dt, 0.001f) * 0.5f);
            }
        }
        public void Thump(float v) { lock (lk) { thumpE = Mathf.Max(thumpE, Mathf.Clamp01(v * 5)); thumpF = 55 + Random.value * 20; } }
        public void Clang(float v) { lock (lk) { clangE = Mathf.Max(clangE, Mathf.Clamp01(v * 3)); } }

        float Noise() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (seed & 0xffffff) / 8388608f - 1; }

        void OnAudioFilterRead(float[] data, int ch)
        {
            float rT, hT, sT, gT, pT; lock (lk) { rT = rpmT; hT = hydT; sT = stallT; gT = gravelT; pT = pourT; }
            float k = 1f / SR;
            for (int i = 0; i < data.Length; i += ch)
            {
                rpm += (rT - rpm) * 2.2f * k; load += ((rT - 750) / 1350 - load) * 3 * k;
                hydG += (hT - hydG) * 8 * k; stallG += (sT - stallG) * 6 * k; gravelG += (gT - gravelG) * 12 * k; pourG += (pT - pourG) * 10 * k;
                // engine: six cylinders, three firings a revolution; each firing a short decaying pulse through a lowpass
                double fire = rpm / 60.0 * 3;
                ph += fire * k; if (ph >= 1) ph -= 1;
                float pulse = Mathf.Exp(-(float)ph * 9) * (1 + 0.25f * Noise());
                ph2 += rpm / 60.0 * 0.5 * k; if (ph2 >= 1) ph2 -= 1;
                float rumble = Mathf.Sin((float)(ph2 * 2 * System.Math.PI)) * 0.25f;
                float e = pulse * (0.55f + 0.5f * load) + rumble * 0.4f + Noise() * 0.04f * (0.3f + load);
                float c1 = 0.06f + 0.12f * load; lp1 += (e - lp1) * c1; lp2 += (lp1 - lp2) * c1;
                float engine = lp2 * 0.9f;
                // hydraulic pump whine (rises with rpm) and the relief valve's groan when stalled
                phH += (rpm / 60.0 * 9) * k; if (phH >= 1) phH -= 1;
                float whine = (Mathf.Sin((float)(phH * 2 * System.Math.PI)) + 0.3f * Mathf.Sin((float)(phH * 4 * System.Math.PI))) * 0.05f * hydG;
                tA += k; phS += (90 + 8 * Mathf.Sin((float)(tA * 30))) * k; if (phS >= 1) phS -= 1;
                float groan = ((float)phS * 2 - 1) * 0.12f * stallG;
                // gravel: rough noise, band-limited, in bursts
                float nz = Noise(); lpN += (nz - lpN) * 0.35f; hpN = lpN - lpP; lpP += (lpN - lpP) * 0.05f;
                float crunch = hpN * (0.5f + 0.5f * Noise()) * (gravelG * 0.9f + pourG * 0.6f);
                // knocks: a low sine thump and a metallic clang, both decaying
                thumpPh += thumpF * k; float th = Mathf.Sin((float)(thumpPh * 2 * System.Math.PI)) * thumpE; thumpE *= 1 - 9 * k;
                clangPh1 += 523 * k; clangPh2 += 1399 * k;
                float cl = (Mathf.Sin((float)(clangPh1 * 2 * System.Math.PI)) + 0.6f * Mathf.Sin((float)(clangPh2 * 2 * System.Math.PI))) * clangE * 0.25f; clangE *= 1 - 5 * k;
                float s = (engine + whine + groan + crunch + th + cl) * master;
                s = s / (1 + Mathf.Abs(s)); // soft clip
                for (int c = 0; c < ch; c++) data[i + c] = s;
            }
        }
    }
}
