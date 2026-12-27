using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FireCommand.Editor
{
    /// <summary>
    /// Baut die Windows-Version. Per Kommandozeile:
    /// Unity -batchmode -quit -projectPath Game -executeMethod FireCommand.Editor.WindowsBuild.Run
    /// </summary>
    public static class WindowsBuild
    {
        private const string OutputPath = "Builds/Windows/FireCommand.exe";

        [MenuItem("Fire Command/Windows-Build erstellen")]
        public static void Run()
        {
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone
            });

            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception($"Windows-Build fehlgeschlagen: {report.summary.totalErrors} Fehler.");

            Debug.Log($"Windows-Build erstellt: {OutputPath}");
        }
    }
}
