#if UNITY_EDITOR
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

    // Build callbacks run before Unity starts producing a player. Do not rely
    // on InitializeOnLoad's delayed editor callback in batch-mode CI.
    public static void ConfigureProjectForBuild()
    {
        if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new BuildFailedException("SILENCE: Project setup cannot run while the Editor is compiling or entering Play Mode.");

        ConfigureProject();

        if (GraphicsSettings.defaultRenderPipeline == null)
            throw new BuildFailedException("SILENCE: URP was not configured before the player build.");
        if (PlayerSettings.companyName != "Silence Project" || PlayerSettings.productName != "SILENCE")
            throw new BuildFailedException("SILENCE: Player identity settings were not applied before the player build.");
        if (PlayerSettings.WebGL.template != "PROJECT:SilencePWA")
            throw new BuildFailedException("SILENCE: The custom SilencePWA WebGL template was not selected.");
        if (!PlayerSettings.WebGL.decompressionFallback)
            throw new BuildFailedException("SILENCE: WebGL decompression fallback must be enabled for static hosting.");
        if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.LandscapeLeft ||
            PlayerSettings.allowedAutorotateToPortrait ||
            PlayerSettings.allowedAutorotateToPortraitUpsideDown ||
            PlayerSettings.allowedAutorotateToLandscapeLeft ||
            PlayerSettings.allowedAutorotateToLandscapeRight)
            throw new BuildFailedException("SILENCE: Strict landscape-only orientation settings were not applied.");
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
        // Unity 6 exposes the Graphics Settings asset through a serialized
        // property. Retain runtime-created URP shaders here so player builds
        // do not strip them.
        var graphicsSettings = GraphicsSettings.GetGraphicsSettings();
        if (graphicsSettings == null)
            throw new BuildFailedException("SILENCE: Graphics Settings asset is unavailable.");

        var serializedSettings = new SerializedObject(graphicsSettings);
        var includedShaders = serializedSettings.FindProperty("m_AlwaysIncludedShaders");
        if (includedShaders == null || !includedShaders.isArray)
            throw new BuildFailedException("SILENCE: Always Included Shaders setting was not found.");

        var requiredNames = new[]
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Unlit"
        };

        foreach (string shaderName in requiredNames)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
                throw new BuildFailedException("SILENCE: Required URP shader is unavailable in the Editor: " + shaderName);

            bool alreadyIncluded = false;
            for (int i = 0; i < includedShaders.arraySize; i++)
            {
                if (includedShaders.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                {
                    alreadyIncluded = true;
                    break;
                }
            }

            if (!alreadyIncluded)
            {
                int index = includedShaders.arraySize;
                includedShaders.InsertArrayElementAtIndex(index);
                includedShaders.GetArrayElementAtIndex(index).objectReferenceValue = shader;
            }
        }

        serializedSettings.ApplyModifiedPropertiesWithoutUndo();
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

            // URP may already have created the built-in renderer as a project asset
            // (for example Assets/UniversalRenderer.asset) during package import.
            // Reuse persistent renderer assets instead of trying to create the same
            // Unity object at a second path, which aborts project configuration.
            string rendererAssetPath = AssetDatabase.GetAssetPath(renderer);
            if (string.IsNullOrEmpty(rendererAssetPath))
            {
                AssetDatabase.CreateAsset(renderer, RendererPath);
            }
            else
            {
                Debug.Log("SILENCE: Reusing existing URP renderer asset: " + rendererAssetPath);
            }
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
