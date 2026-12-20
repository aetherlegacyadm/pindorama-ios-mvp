#if UNITY_EDITOR
using System;
using System.IO;
using Pindorama.Config;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PindoramaIOSBuild
{
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string DefaultIosOutput = "Builds/iOS";

    [MenuItem("Pindorama/iOS/Gerar Cena Main")]
    public static void BuildMainScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(ScenePath, true),
        };
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[PindoramaIOSBuild] Cena criada: " + ScenePath);
    }

    public static void ConfigureIOSPlayerSettings()
    {
        PlayerSettings.companyName = "BRClan Games";
        PlayerSettings.productName = PindoramaConfig.DisplayName;
        PlayerSettings.bundleVersion = PindoramaConfig.AppVersion;
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, PindoramaConfig.BundleIdentifier);

        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;

        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetArchitecture(UnityEditor.Build.NamedBuildTarget.iOS, 1); // ARM64
        PlayerSettings.iOS.targetOSVersionString = "13.0";
        PlayerSettings.iOS.appleEnableAutomaticSigning = false;
        PlayerSettings.iOS.appleDeveloperTeamID = "";
        PlayerSettings.iOS.iOSManualProvisioningProfileID = "";
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
        PlayerSettings.iOS.statusBarStyle = iOSStatusBarStyle.LightContent;
        PlayerSettings.iOS.hideHomeButton = true;
        PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;
        PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { UnityEngine.Rendering.GraphicsDeviceType.Metal });
        PlayerSettings.stripEngineCode = true;
    }

    [MenuItem("Pindorama/iOS/Exportar Projeto Xcode")]
    public static void ExportIOSXcode()
    {
        if (!File.Exists(ScenePath))
        {
            BuildMainScene();
        }
        ConfigureIOSPlayerSettings();

        var outputDir = Environment.GetEnvironmentVariable("PINDORAMA_IOS_OUT");
        if (string.IsNullOrWhiteSpace(outputDir)) outputDir = DefaultIosOutput;
        Directory.CreateDirectory(outputDir);

        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outputDir,
            target = BuildTarget.iOS,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new Exception("[PindoramaIOSBuild] Exportacao iOS falhou: " + report.summary.result);
        }
        Debug.Log("[PindoramaIOSBuild] Projeto Xcode exportado em: " + Path.GetFullPath(outputDir));
    }

    [MenuItem("Pindorama/Windows/Smoke Build Windows")]
    public static void BuildWindowsSmoke()
    {
        if (!File.Exists(ScenePath))
        {
            BuildMainScene();
        }
        var outputPath = "Builds/WindowsSmoke/PindoramaIOSMvp.exe";
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outputPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new Exception("[PindoramaIOSBuild] Build Windows Smoke falhou: " + report.summary.result);
        }
        Debug.Log("[PindoramaIOSBuild] Build Windows Smoke OK: " + Path.GetFullPath(outputPath));
    }
}
#endif
