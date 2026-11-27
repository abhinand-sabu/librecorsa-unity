using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LibreCorsa.Editor
{
    internal sealed class RiseShortBuild : IPreprocessBuildWithReport
    {
        private const string Scene = "Assets/Scenes/RiseShort.unity";
        private const string AndroidPlugin = "Assets/Plugins/Android/arm64-v8a/libLibreCorsaSim.so";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            const string root = "Assets/PrivateAssets/Resources/RiseShort/";
            foreach (string name in new[] { "AMG.glb", "RISE.glb", "Layout.bytes", "Road.bytes", "Walls.bytes", "ASSET_CREDITS.txt" })
            {
                if (!File.Exists(root + name))
                    throw new BuildFailedException($"Missing {name}. Run unity/prepare-playable.sh before building.");
            }

            if (report.summary.platform == BuildTarget.Android && !File.Exists(AndroidPlugin))
                throw new BuildFailedException("Missing native Android plug-in. Run unity/prepare-playable.sh before building.");
        }

        public static void BuildAndroid()
        {
            string output = "Builds/LibreCorsa-Unity-RISE-Short.apk";
            var args = Environment.GetCommandLineArgs();
            int outputArg = Array.IndexOf(args, "-buildOutput");
            if (outputArg >= 0 && outputArg + 1 < args.Length)
                output = args[outputArg + 1];

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            EditorUserBuildSettings.buildAppBundle = false;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                target = BuildTarget.Android,
                locationPathName = output,
                options = BuildOptions.CompressWithLz4
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"RISE Short APK build ended with {report.summary.result}.");

            Debug.Log($"RISE Short APK built: {Path.GetFullPath(output)}");
        }
    }
}
