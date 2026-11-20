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
            ApplyTime(timeIdx);
        }

        public void ApplyTime(int i)
        {
            timeIdx = i; var P = TIMES[i];
            sun.color = Hex(P.sc); sun.intensity = P.si * 1.55f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = (Hex(P.top).linear * 0.55f + Hex(P.hs).linear * 0.45f) * P.hi * 1.1f;
            RenderSettings.ambientEquatorColor = Hex(P.hor).linear * P.hi * 0.8f;
            RenderSettings.ambientGroundColor = Hex(P.hg).linear * P.hi * 0.9f;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = Hex(P.fog);
            RenderSettings.fogStartDistance = P.fn; RenderSettings.fogEndDistance = P.ff;
            colorAdj.postExposure.Override(Mathf.Log(P.exp / 0.78f, 2));
            if (cam) cam.backgroundColor = Hex(P.hor).linear;
            PaintSky(P.top, P.hor);
            foreach (var (l, b) in headlights) l.intensity = b * P.head;
        }

        void PaintSky(int topHex, int horHex)
        {
            var v = skyMesh.vertices; var col = new Color[v.Length];
            Color top = Hex(topHex), hor = Hex(horHex);
            for (int i = 0; i < v.Length; i++) { float t = clamp(v[i].y / 450, 0, 1); col[i] = Color.Lerp(hor, top, Mathf.Pow(t, 0.6f)).linear; }
            skyMesh.colors = col;
        }

        void UpdateEnv() { }
        // work lights on the machines (addHeadlight): spotlights ahead of the cab, brighter as it gets dark
        readonly System.Collections.Generic.List<(Light l, float b)> headlights = new System.Collections.Generic.List<(Light, float)>();
        public void AddHeadlight(Transform parent, float x, float y, float z, float range)
        {
            var t = U.Node("headlight", parent, x, y, z); t.localRotation = U.Rx(0.32f);
            var l = t.gameObject.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 70; l.innerSpotAngle = 40; l.range = range * 1.6f; l.color = Hex(0xfff2d8); l.shadows = LightShadows.None;
            headlights.Add((l, 18)); l.intensity = 18 * TIMES[timeIdx].head;
        }
        public void SetBloom(bool on) { if (bloom) bloom.active = on; }
    }
}
