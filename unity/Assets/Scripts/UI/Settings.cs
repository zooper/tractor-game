using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Backlot
{
    // Desktop settings, kept in PlayerPrefs: fullscreen or a window, the graphics level (high: ambient occlusion,
    // long soft shadows, bloom; low: none of those, for slower Macs), and the sound volume.
    public static class Settings
    {
        public static bool Fullscreen { get => PlayerPrefs.GetInt("fullscreen", 0) == 1; set { PlayerPrefs.SetInt("fullscreen", value ? 1 : 0); Apply(); } }
        public static bool High { get => PlayerPrefs.GetInt("quality", 1) == 1; set { PlayerPrefs.SetInt("quality", value ? 1 : 0); Apply(); } }
        // Keep the previous volume preference as the initial effects level for existing players.
        public static float EffectsVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat("volume", 1));
            set
            {
                PlayerPrefs.SetFloat("volume", Mathf.Clamp01(value));
                ApplyEffectsVolume();
            }
        }
        static UnityEngine.Audio.AudioMixer effectsMixer;
        static UnityEngine.Audio.AudioMixerGroup effectsGroup;

        internal static AudioSource AddEffectsSource(GameObject owner)
        {
            var source = owner.AddComponent<AudioSource>();
            if (!effectsMixer) effectsMixer = Resources.Load<UnityEngine.Audio.AudioMixer>("Effects");
            if (!effectsGroup) effectsGroup = effectsMixer.FindMatchingGroups("Master")[0];
            source.outputAudioMixerGroup = effectsGroup;
            return source;
        }

        static void ApplyEffectsVolume()
        {
            if (effectsMixer) effectsMixer.SetFloat("EffectsGain", 20 * Mathf.Log10(Mathf.Max(.0001f, EffectsVolume)));
        }
        public static float CabViewOffset
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat("cabViewOffset",0),-10,20);
            set => PlayerPrefs.SetFloat("cabViewOffset",Mathf.Clamp(value,-10,20));
        }
        public const float DefaultMusicVolume = .65f;
        public static float MusicVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat("musicVolume", DefaultMusicVolume));
            set => PlayerPrefs.SetFloat("musicVolume", Mathf.Clamp01(value));
        }

        public static void Apply()
        {
            if (Fullscreen && Screen.fullScreenMode == FullScreenMode.Windowed) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            else if (!Fullscreen && Screen.fullScreenMode != FullScreenMode.Windowed) Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
            var asset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (asset)
            {
                asset.shadowDistance = High ? 140 : 70; asset.shadowCascadeCount = High ? 4 : 2; asset.msaaSampleCount = High ? 4 : 2;
                var f = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance);
                if (f?.GetValue(asset) is ScriptableRendererData[] list) foreach (var rd in list) if (rd) foreach (var feat in rd.rendererFeatures) if (feat is ScreenSpaceAmbientOcclusion) feat.SetActive(High);
            }
            ApplyEffectsVolume();
            var G = Game.I; if (G) G.SetBloom(High);
        }
    }
}
