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
        public static float Volume { get => PlayerPrefs.GetFloat("volume", 1); set { PlayerPrefs.SetFloat("volume", value); Apply(); } }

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
            AudioListener.volume = Volume;
            var G = Game.I; if (G) G.SetBloom(High);
        }
    }
}
