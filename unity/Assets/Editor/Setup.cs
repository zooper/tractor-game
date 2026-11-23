using System.IO;
using System.Threading;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.PackageManager;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Batch-mode project setup and builds. Everything about the game is made in code at runtime (like the web
// version), so the project only needs one scene with one object, a URP pipeline asset, and these settings.
//   Unity -batchmode -projectPath unity -executeMethod Setup.Configure -quit
//   Unity -batchmode -projectPath unity -executeMethod Setup.BuildMac -quit
public static class Setup
{
    const string Scene = "Assets/Scenes/Main.unity";

    public static void AddPackages()
    {
        var req = Client.AddAndRemove(new[] {
            "com.unity.render-pipelines.universal", "com.unity.cloud.gltfast", "com.unity.burst",
            "com.unity.collections", "com.unity.mathematics", "com.unity.inputsystem" }, null);
        while (!req.IsCompleted) Thread.Sleep(200);
        if (req.Status == StatusCode.Success) foreach (var p in req.Result) Debug.Log($"PKG {p.name} {p.version}");
        else Debug.LogError("PKG FAIL " + req.Error.message);
    }

    public static void Configure()
    {
        Directory.CreateDirectory("Assets/Settings");
        Directory.CreateDirectory("Assets/Scenes");
        // the render pipeline: URP with HDR, 4x MSAA, soft shadows out to 140 m
        var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/URP.asset");
        if (asset == null)
        {
            var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rd, "Assets/Settings/URP_Renderer.asset");
            asset = UniversalRenderPipelineAsset.Create(rd);
            AssetDatabase.CreateAsset(asset, "Assets/Settings/URP.asset");
        }
        asset.supportsHDR = true;
        asset.msaaSampleCount = 4;
        asset.shadowDistance = 140f;
        asset.shadowCascadeCount = 4;
        asset.renderScale = 1f;
        asset.supportsCameraDepthTexture = true;
        asset.supportsCameraOpaqueTexture = false;
        EditorUtility.SetDirty(asset);
        // screen-space ambient occlusion (the web version's GTAO on the high setting)
        var rdata = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/URP_Renderer.asset");
        if (rdata != null && !rdata.rendererFeatures.Exists(f => f is ScreenSpaceAmbientOcclusion))
        {
            var ao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>(); ao.name = "SSAO";
            AssetDatabase.AddObjectToAsset(ao, rdata);
            rdata.rendererFeatures.Add(ao);
            var rso = new SerializedObject(rdata); var map = rso.FindProperty("m_RendererFeatureMap");
            if (map != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ao, out string _, out long lid)) { map.InsertArrayElementAtIndex(map.arraySize); map.GetArrayElementAtIndex(map.arraySize - 1).longValue = lid; rso.ApplyModifiedProperties(); }
            EditorUtility.SetDirty(rdata);
        }
        GraphicsSettings.defaultRenderPipeline = asset;
        for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = asset; }
        QualitySettings.vSyncCount = 1;

        // player: a macOS desktop game, windowed by default, both input backends (keys through the Input System)
        PlayerSettings.companyName = "Tomas Jonsson";
        PlayerSettings.productName = "Backlot Loader";
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "io.jonsson.backlotloader");
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.visibleInBackground = true;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        var ih = so.FindProperty("activeInputHandler"); if (ih != null) { ih.intValue = 2; so.ApplyModifiedProperties(); }

        // the one scene: a camera and the bootstrap object; the game builds the rest
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var boot = new GameObject("Boot");
        boot.AddComponent<Backlot.Boot>();
        EditorSceneManager.SaveScene(scene, Scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true), new EditorBuildSettingsScene(Backlot.DrySnow.DrySnowYard.ScenePath, true) };

        // the game's shaders are found by name at runtime, so keep them in every build
        var gs = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
        var gso = new SerializedObject(gs);
        var arr = gso.FindProperty("m_AlwaysIncludedShaders");
        foreach (var name in new[] { "Backlot/VertexLit", "Backlot/Unlit", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Particles/Unlit" })
        {
            var sh = Shader.Find(name); if (sh == null) { Debug.LogWarning("no shader " + name); continue; }
            bool have = false; for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) have = true;
            if (!have) { arr.InsertArrayElementAtIndex(arr.arraySize); arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh; }
        }
        // every material is made at runtime, so nothing in the build tells Unity which variants are used:
        // keep the instanced ones (trees, logs, tufts, clumps) and linear fog
        void SetInt(string n, int v) { var p = gso.FindProperty(n); if (p != null) p.intValue = v; else Debug.LogWarning("no " + n); }
        void SetBool(string n, bool v) { var p = gso.FindProperty(n); if (p != null) p.boolValue = v; else Debug.LogWarning("no " + n); }
        SetInt("m_InstancingStripping", 2); SetInt("m_FogStripping", 1); SetBool("m_FogKeepLinear", true); SetBool("m_FogKeepExp", true); SetBool("m_FogKeepExp2", true);
        gso.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        Debug.Log("CONFIGURED");
    }

    // copies the vehicle models in from the web version (assets/models) so the build is self-contained
    static void CopyModels()
    {
        var src = Path.GetFullPath(Path.Combine(Application.dataPath, "../../assets/models"));
        var dst = Path.Combine(Application.dataPath, "StreamingAssets/models");
        Directory.CreateDirectory(dst);
        foreach (var directory in new[] { src, Path.Combine(Application.dataPath, "../EnvironmentModels") })
            foreach (var f in Directory.GetFiles(directory, "*.glb")) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
        AssetDatabase.Refresh();
    }

    public static void BuildMac()
    {
        CopyModels();
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { Scene, Backlot.DrySnow.DrySnowYard.ScenePath },
            locationPathName = Backlot.Boot.Arg("-mac-output", "Build/BacklotLoader.app"),
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None,
        };
        var target = UnityEditor.Build.NamedBuildTarget.Standalone;
        string previousId = PlayerSettings.GetApplicationIdentifier(target);
        string buildId = Backlot.Boot.Arg("-mac-bundle-id");
        BuildReport rep;
        try
        {
            if (buildId != null) PlayerSettings.SetApplicationIdentifier(target, buildId);
            rep = BuildPipeline.BuildPlayer(opts);
        }
        finally
        {
            if (buildId != null) PlayerSettings.SetApplicationIdentifier(target, previousId);
        }
        Debug.Log($"BUILD {rep.summary.result} {rep.summary.totalSize / (1024 * 1024)} MB {rep.summary.totalTime}");
        if (rep.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
