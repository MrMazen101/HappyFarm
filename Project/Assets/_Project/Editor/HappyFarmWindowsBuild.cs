using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HappyFarm.EditorTools
{
    /// <summary>
    /// Builds a Windows 64-bit player: Tools > Happy Farm > Build Windows EXE
    /// Output: &lt;project&gt;/../Build/Windows/HappyFarm.exe
    /// </summary>
    public static class HappyFarmWindowsBuild
    {
        static string OutputDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../../Build/Windows"));
        static string ExePath => Path.Combine(OutputDir, "HappyFarm.exe");

        [MenuItem("Tools/Happy Farm/Build Windows EXE", priority = 40)]
        public static void BuildFromMenu()
        {
            var ok = Build();
            if (ok) EditorUtility.RevealInFinder(ExePath);
        }

        /// <summary>Unity.exe -batchmode -quit -projectPath ... -executeMethod HappyFarm.EditorTools.HappyFarmWindowsBuild.BuildFromCommandLine</summary>
        public static void BuildFromCommandLine()
        {
            EditorApplication.Exit(Build() ? 0 : 1);
        }

        static bool Build()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                // scenes not generated yet -> run the project builder first
                HappyFarmProjectBuilder.BuildAll();
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            }

            Directory.CreateDirectory(OutputDir);
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = ExePath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var sum = report.summary;
            Debug.Log("[Happy Farm] Windows build " + sum.result + " -> " + ExePath +
                      "  (" + (sum.totalSize / (1024f * 1024f)).ToString("0.0") + " MB, " + sum.totalErrors + " errors)");
            return sum.result == BuildResult.Succeeded;
        }
    }
}
