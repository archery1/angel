#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ARStrike.Editor
{
    /// <summary>
    /// Reproducible Android configuration and development-build entry point.
    /// This does not run during import: the developer explicitly starts setup/build
    /// after Unity has generated the multiplayer scene and installed Android modules.
    /// </summary>
    public static class ARStrikeAndroidBuild
    {
        private const string PackageId = "com.arstrike.game";
        private const string MultiplayerScene = "Assets/ARStrike/Scenes/ARStrike_Multiplayer.unity";

        [MenuItem("AR STRIKE/Android/Configure Android Player")]
        public static void ConfigureAndroidPlayer()
        {
            if (!File.Exists(MultiplayerScene))
            {
                EditorUtility.DisplayDialog(
                    "AR STRIKE scene not generated",
                    "Open the project in Unity and run AR STRIKE > Generate Multiplayer Arena Scene first.",
                    "OK");
                return;
            }

            PlayerSettings.productName = "AR STRIKE";
            PlayerSettings.companyName = "AR STRIKE Studio";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageId);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(
                BuildTargetGroup.Android,
                ApiCompatibilityLevel.NET_Standard_2_1);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.MTRendering = true;

            RegisterMultiplayerScene();
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            EditorUserBuildSettings.development = true;
            EditorUserBuildSettings.connectProfiler = false;

            AssetDatabase.SaveAssets();
            Debug.Log("AR STRIKE: Android player configured for landscape, ARM64 and IL2CPP. No APK has been built yet.");
            EditorUtility.DisplayDialog(
                "Android configuration saved",
                "Android is configured for ARM64 development builds. Use Build Development APK when the Android Build Support module is installed.",
                "OK");
        }

        [MenuItem("AR STRIKE/Android/Build Development APK")]
        public static void BuildDevelopmentApk()
        {
            if (!File.Exists(MultiplayerScene))
            {
                EditorUtility.DisplayDialog(
                    "AR STRIKE scene missing",
                    "Generate the Multiplayer Arena Scene before building.",
                    "OK");
                return;
            }

            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                EditorUtility.DisplayDialog(
                    "Android module missing",
                    "Install Android Build Support, Android SDK & NDK Tools, and OpenJDK from Unity Hub for this Unity version.",
                    "OK");
                return;
            }

            ConfigureBuildSettingsWithoutDialog();
            string output = EditorUtility.SaveFilePanel(
                "Save AR STRIKE Android development APK",
                "",
                "AR-STRIKE-Android-Development.apk",
                "apk");
            if (string.IsNullOrEmpty(output))
                return;

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = GetEnabledScenes(),
                locationPathName = output,
                target = BuildTarget.Android,
                options = BuildOptions.Development
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                EditorUtility.DisplayDialog(
                    "AR STRIKE build succeeded",
                    "Development APK created. Install it on an Android device and test gameplay before treating the build as release-ready.\n\n" + output,
                    "OK");
                Debug.Log("AR STRIKE Android APK: " + output + " (" + report.summary.totalSize + " bytes)");
            }
            else
            {
                Debug.LogError(
                    "AR STRIKE Android build failed: " + report.summary.result +
                    " | " + report.summary.totalErrors + " errors, " +
                    report.summary.totalWarnings + " warnings.");
                EditorUtility.DisplayDialog(
                    "AR STRIKE build failed",
                    "Unity reported " + report.summary.totalErrors +
                    " errors. Open the Console and inspect the first compiler/build error.",
                    "OK");
            }
        }

        private static void ConfigureBuildSettingsWithoutDialog()
        {
            PlayerSettings.productName = "AR STRIKE";
            PlayerSettings.companyName = "AR STRIKE Studio";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageId);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(
                BuildTargetGroup.Android,
                ApiCompatibilityLevel.NET_Standard_2_1);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.MTRendering = true;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            EditorUserBuildSettings.development = true;
            RegisterMultiplayerScene();
            AssetDatabase.SaveAssets();
        }

        private static void RegisterMultiplayerScene()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && scene.path != MultiplayerScene)
                    scenes.Add(scene);
            }

            scenes.Insert(0, new EditorBuildSettingsScene(MultiplayerScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static string[] GetEnabledScenes()
        {
            var scenes = new List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && File.Exists(scene.path))
                    scenes.Add(scene.path);
            }

            return scenes.ToArray();
        }
    }
}
#endif
