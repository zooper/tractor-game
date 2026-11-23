using UnityEditor;
using UnityEditor.Build;

namespace Backlot.DrySnow
{
    public static class BuildDrySnowYard
    {
        public static void Build()
        {
            var target=NamedBuildTarget.Standalone;
            var id=PlayerSettings.GetApplicationIdentifier(target);
            var name=PlayerSettings.productName;
            int exit=1;
            try
            {
                PlayerSettings.SetApplicationIdentifier(target,"io.jonsson.backlotloader.drysnowyard");
                PlayerSettings.productName="Backlot Snow Yard";
                var output=Backlot.Boot.Arg("-yard-output","/tmp/backlot-snow-yard.app");
                var report=BuildPipeline.BuildPlayer(new[]{DrySnowYard.ScenePath},output,BuildTarget.StandaloneOSX,BuildOptions.None);
                exit=report.summary.result==UnityEditor.Build.Reporting.BuildResult.Succeeded?0:1;
            }
            finally
            {
                PlayerSettings.SetApplicationIdentifier(target,id);
                PlayerSettings.productName=name;
                AssetDatabase.SaveAssets();
                EditorApplication.Exit(exit);
            }
        }
    }
}
