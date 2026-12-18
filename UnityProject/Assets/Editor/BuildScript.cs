using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WormArena.Editor
{
    /// <summary>CI entry points: WormArena.Editor.BuildScript.BuildAndroid / BuildLinuxServer.</summary>
    public static class BuildScript
    {
        const string ScenePath = "Assets/Scenes/Boot.unity";

        static string Arg(string name, string def = null)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return def;
        }

        [MenuItem("WormArena/Create Boot Scene")]
        public static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory("Assets/Scenes");
                var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(s, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        static void Run(BuildPlayerOptions o)
        {
            var report = BuildPipeline.BuildPlayer(o);
            Debug.Log("Build result: " + report.summary.result + " -> " + report.summary.outputPath);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        [MenuItem("WormArena/Build Android APK")]
        public static void BuildAndroid()
        {
            EnsureScene();
            PlayerSettings.companyName = "WormArena"; PlayerSettings.productName = "Worm Arena Online";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.wormarena.online");
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true; PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.Android.forceInternetPermission = true;
            EditorUserBuildSettings.buildAppBundle = false; EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            if (int.TryParse(Arg("-wormVersionCode"), out int vc)) PlayerSettings.Android.bundleVersionCode = vc;
            string ks = Arg("-wormKeystore", "none");
            if (ks != "none" && File.Exists(ks))
            {
                PlayerSettings.Android.useCustomKeystore = true; PlayerSettings.Android.keystoreName = Path.GetFullPath(ks);
                PlayerSettings.Android.keystorePass = Arg("-wormKeystorePass"); PlayerSettings.Android.keyaliasName = Arg("-wormKeyAlias"); PlayerSettings.Android.keyaliasPass = Arg("-wormKeyPass");
            }
            else { PlayerSettings.Android.useCustomKeystore = false; Debug.LogWarning("No release keystore: building with the debug keystore (not for store release)."); }
            string dir = Arg("-customBuildPath", "build/Android"); Directory.CreateDirectory(dir);
            Run(new BuildPlayerOptions { scenes = new[] { ScenePath }, target = BuildTarget.Android, locationPathName = Path.Combine(dir, Arg("-customBuildName", "WormArena") + ".apk"), options = BuildOptions.None });
        }

        [MenuItem("WormArena/Build Linux Dedicated Server")]
        public static void BuildLinuxServer()
        {
            EnsureScene();
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Server, ScriptingImplementation.Mono2x);
            EditorUserBuildSettings.standaloneBuildSubtarget = StandaloneBuildSubtarget.Server;
            string dir = Arg("-customBuildPath", "build/StandaloneLinux64"); Directory.CreateDirectory(dir);
            Run(new BuildPlayerOptions { scenes = new[] { ScenePath }, target = BuildTarget.StandaloneLinux64, subtarget = (int)StandaloneBuildSubtarget.Server,
                locationPathName = Path.Combine(dir, Arg("-customBuildName", "WormArenaServer") + ".x86_64"), options = BuildOptions.None });
        }
    }
}
