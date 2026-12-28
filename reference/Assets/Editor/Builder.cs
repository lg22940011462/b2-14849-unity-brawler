using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AlleyDock.EditorTools
{
    /// <summary>命令行打包入口。输出目录取环境变量 ALLEYDOCK_BUILD_DIR，未设置时用工程内的 Builds/。</summary>
    public static class Builder
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string LicensePath = "Assets/Fonts/OFL.txt";

        [MenuItem("AlleyDock/打包 Windows")]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Windows", "AlleyDock.exe");

        [MenuItem("AlleyDock/打包 WebGL")]
        public static void BuildWebGL() => Build(BuildTarget.WebGL, "WebGL", "");

        private static void Build(BuildTarget target, string folder, string fileName)
        {
            var directory = Environment.GetEnvironmentVariable("ALLEYDOCK_BUILD_DIR");
            if (string.IsNullOrEmpty(directory)) directory = Path.Combine("Builds", folder);
            directory = Path.GetFullPath(directory);
            Directory.CreateDirectory(directory);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                target = target,
                locationPathName = fileName.Length > 0 ? Path.Combine(directory, fileName) : directory,
                options = BuildOptions.None,
            });

            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"Build failed: {report.summary.result}, errors={report.summary.totalErrors}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            // OFL 要求字体许可证随分发副本一起提供
            File.Copy(LicensePath, Path.Combine(directory, "NotoSansSC-OFL.txt"), true);
            Debug.Log($"Build succeeded: {target} -> {directory}");
        }
    }
}
