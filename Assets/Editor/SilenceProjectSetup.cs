#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[InitializeOnLoad]
public static class SilenceProjectSetup
{
    private const string SettingsFolder = "Assets/Settings";
    private const string RendererPath = SettingsFolder + "/SilenceRenderer.asset";
    private const string PipelinePath = SettingsFolder + "/SilenceURPAsset.asset";

    static SilenceProjectSetup()
    {
        EditorApplication.delayCall += ConfigureProject;
    }


    private static void ConfigureLegacyInputHandling()
    {
        // The current prototype uses UnityEngine.Input for keyboard, mouse and
        // multi-touch. Keep the legacy Input Manager backend enabled explicitly.
        var settings = Resources.FindObjectsOfTypeAll<PlayerSettings>();
        if (settings == null || settings.Length == 0)
        {
            Debug.LogWarning("SILENCE: PlayerSettings object was not available for input configuration.");
            return;
        }

        var serializedSettings = new SerializedObject(settings[0]);
        var activeInputHandler = serializedSettings.FindProperty("activeInputHandler");
        if (activeInputHandler == null)
        {
            Debug.LogWarning("SILENCE: Active Input Handling setting was not found.");
            return;
        }

        if (activeInputHandler.intValue != 0)
        {
            activeInputHandler.intValue = 0; // Input Manager (Old)
            serializedSettings.ApplyModifiedProperties();
            Debug.Log("SILENCE: Active Input Handling set to Input Manager (Old). Restart the Editor if Unity requests it.");
        }
    }

    private static void ConfigureRuntimeShaders()
    {
        // Runtime-created materials cannot rely on Shader.Find unless the
        // shader is retained by the player build. Explicitly include the URP
        // shaders used by the procedural environment.
        var requiredNames = new[]
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Unlit"
        };

        var included = new List<Shader>(GraphicsSettings.alwaysIncludedShaders);
        foreach (string shaderName in requiredNames)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new BuildFailedException("SILENCE: Required URP shader is unavailable in the Editor: " + shaderName);
            }

            if (!included.Contains(shader))
                included.Add(shader);
        }

        GraphicsSettings.alwaysIncludedShaders = included.ToArray();
        EditorUtility.SetDirty(GraphicsSettings.GetGraphicsSettings());
        AssetDatabase.SaveAssets();
    }

    private static void ConfigureProject()
    {
        if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.delayCall += ConfigureProject;
            return;
        }

        if (!AssetDatabase.IsValidFolder(SettingsFolder))
            AssetDatabase.CreateFolder("Assets", "Settings");

        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (pipeline == null)
        {
            pipeline = ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
            var renderer = pipeline.LoadBuiltinRendererData();
            if (renderer == null)
            {
                Debug.LogError("SILENCE: URP default renderer could not be initialized.");
                return;
            }

            AssetDatabase.CreateAsset(renderer, RendererPath);
            var serializedPipeline = new SerializedObject(pipeline);
            var rendererList = serializedPipeline.FindProperty("m_RendererDataList");
            if (rendererList == null)
            {
                Debug.LogError("SILENCE: URP renderer list property was not found.");
                Object.DestroyImmediate(pipeline);
                return;
            }

            rendererList.arraySize = 1;
            rendererList.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            serializedPipeline.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(pipeline, PipelinePath);
            AssetDatabase.SaveAssets();
        }

        ConfigureLegacyInputHandling();
        ConfigureRuntimeShaders();

        PlayerSettings.colorSpace = ColorSpace.Linear;
        // SILENCE is strictly landscape-only. Keep the initial orientation
        // on LandscapeLeft and disable every autorotation target so Android
        // cannot flip or rotate the game after launch.
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = false;
        PlayerSettings.allowedAutorotateToLandscapeRight = false;

        // Android distribution: use IL2CPP and ship both common ARM ABIs.
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;

        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        PlayerSettings.companyName = "Silence Project";
        PlayerSettings.productName = "SILENCE";
        PlayerSettings.colorSpace = ColorSpace.Linear;

        // WebGL PWA: Gzip keeps downloads reasonably small; fallback supports static
        // hosts that do not provide the expected Content-Encoding response header.
        PlayerSettings.WebGL.template = "PROJECT:SilencePWA";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        // Unity 6 uses the WebAssembly heap settings; memorySize is deprecated
        // and has no effect on WebAssembly builds.
        PlayerSettings.WebGL.maximumMemorySize = 2048;

        AssetDatabase.SaveAssets();
    }
}
#endif
