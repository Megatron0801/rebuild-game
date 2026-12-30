using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Rebuild.EditorTools
{
    /// <summary>Command line builds: -executeMethod Rebuild.EditorTools.AndroidBuild.TestApk</summary>
    public static class AndroidBuild
    {
        [MenuItem("RE:BUILD/Build test APK")]
        public static void TestApk()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            Directory.CreateDirectory("Builds");
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = "Builds/rebuild-prototype.apk",
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Android build failed with {report.summary.totalErrors} errors.");
        }
    }
}
