#if UNITY_EDITOR
using System;
using System.IO;
using Pindorama.Config;
using Pindorama.Net;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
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

    public static void EnsureFallbackMaterialsAndShaders()
    {
        Directory.CreateDirectory("Assets/Resources");
        CreateOrUpdateMaterial("Assets/Resources/PindoramaLit.mat", "Standard", "Universal Render Pipeline/Lit", "Legacy Shaders/Diffuse");
        CreateOrUpdateMaterial("Assets/Resources/PindoramaUnlit.mat", "Unlit/Color");

        // Keep PindoramaLit.mat / PindoramaUnlit.mat in Resources so Unity compiles the exact needed
        // Metal variants without exploding build time/RAM by forcing all "Standard" variants.
        var shaderNames = new[] { "Unlit/Color", "UI/Default", "Sprites/Default" };
        var gfxAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (gfxAssets != null && gfxAssets.Length > 0)
        {
            var so = new SerializedObject(gfxAssets[0]);
            var prop = so.FindProperty("m_AlwaysIncludedShaders");
            if (prop != null && prop.isArray)
            {
                foreach (var shaderName in shaderNames)
                {
                    var shader = Shader.Find(shaderName);
                    if (shader == null) continue;
                    var found = false;
                    for (var i = 0; i < prop.arraySize; i++)
                    {
                        if (prop.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                        {
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                    {
                        var idx = prop.arraySize;
                        prop.InsertArrayElementAtIndex(idx);
                        prop.GetArrayElementAtIndex(idx).objectReferenceValue = shader;
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void CreateOrUpdateMaterial(string assetPath, params string[] shaderCandidates)
    {
        Shader shader = null;
        foreach (var candidate in shaderCandidates)
        {
            shader = Shader.Find(candidate);
            if (shader != null) break;
        }
        if (shader == null)
        {
            Debug.LogWarning("[PindoramaIOSBuild] Shader ausente para " + assetPath);
            return;
        }
        var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (existing == null)
        {
            var mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else if (existing.shader != shader)
        {
            existing.shader = shader;
            EditorUtility.SetDirty(existing);
        }
    }

    public static void ConfigureIOSPlayerSettings()
    {
        PlayerSettings.companyName = "BRClan Games";
        PlayerSettings.productName = PindoramaConfig.DisplayName;
        PlayerSettings.bundleVersion = PindoramaConfig.AppVersion;
        PlayerSettings.iOS.buildNumber = PindoramaConfig.BuildNumber;
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, PindoramaConfig.BundleIdentifier);

        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;

        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetArchitecture(UnityEditor.Build.NamedBuildTarget.iOS, 1); // ARM64
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.appleEnableAutomaticSigning = false;
        PlayerSettings.iOS.appleDeveloperTeamID = "";
        PlayerSettings.iOS.iOSManualProvisioningProfileID = "";
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
        PlayerSettings.iOS.statusBarStyle = iOSStatusBarStyle.LightContent;
        PlayerSettings.iOS.hideHomeButton = true;
        PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;
        PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { GraphicsDeviceType.Metal });
        PlayerSettings.stripEngineCode = true;
    }

    [MenuItem("Pindorama/iOS/Exportar Projeto Xcode")]
    public static void ExportIOSXcode() => Export(false);

    [MenuItem("Pindorama/iOS/Exportar simulador ARM64")]
    public static void ExportSimulator() => Export(true);

    private static void Export(bool simulator)
    {
        var dash = new MovePayload {attackSeq = 1, attackState = -706565624};
        var during = PindoramaApiClient.MovementForm(dash);
        dash.attackState = 0;
        var after = PindoramaApiClient.MovementForm(dash);
        if (during["attackSeq"] != "1" || during["attackState"] != "-706565624" ||
            after.ContainsKey("attackSeq") || after.ContainsKey("attackState"))
            throw new InvalidDataException("Sequência de esquiva inválida.");
        var sample = JsonUtility.FromJson<JoinResponse>(
            "{\"id\":\"ios-test\",\"position\":[1,2,3],\"progression\":{\"writer\":7},\"character\":{\"name\":\"Teste\"}}");
        if (sample.id != "ios-test" || sample.position[2] != 3 || sample.progression.writer != 7 ||
            sample.character.name != "Teste" ||
            !PindoramaApiClient.IsLoginUrl(PindoramaApiClient.Origin + "/auth/bridge/test/begin") ||
            PindoramaApiClient.IsLoginUrl("https://example.org/auth/bridge/test/begin"))
            throw new InvalidDataException("Contrato de entrada iOS inválido.");
        if (!File.Exists(ScenePath))
        {
            BuildMainScene();
        }
        EnsureFallbackMaterialsAndShaders();
        ConfigureIOSPlayerSettings();
        if (simulator)
        {
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
            PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
        }

        var outputDir = Environment.GetEnvironmentVariable("PINDORAMA_IOS_OUT");
        if (string.IsNullOrWhiteSpace(outputDir)) outputDir = simulator ? "Builds/iOS-Simulator" : DefaultIosOutput;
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
#if UNITY_IOS
        var path = UnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(outputDir);
        var project = new UnityEditor.iOS.Xcode.PBXProject();
        project.ReadFromFile(path);
        project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "Security.framework", false);
        project.WriteToFile(path);
#endif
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
