#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using UnityEngine.SceneManagement;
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
        // In batch-mode CI, do not mutate assets during domain reload. GameCI
        // can observe SourceAssetDB timestamp mismatches when InitializeOnLoad
        // callbacks create or save assets before the actual build starts.
        // The build preprocessor calls ConfigureProjectForBuild synchronously.
        if (!Application.isBatchMode)
            EditorApplication.delayCall += ConfigureProject;
    }

    // Build callbacks run before Unity starts producing a player. Do not rely
    // on InitializeOnLoad's delayed editor callback in batch-mode CI.
    public static void ConfigureProjectForBuild()
    {
        if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new BuildFailedException("SILENCE: Project setup cannot run while the Editor is compiling or entering Play Mode.");

        ConfigureProject();
        ValidateKoreanUIFont();

        if (!(GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset))
            throw new BuildFailedException("SILENCE: A valid URP asset was not assigned to Graphics Settings.");
        if (QualitySettings.renderPipeline != GraphicsSettings.defaultRenderPipeline)
            throw new BuildFailedException("SILENCE: Quality Settings and Graphics Settings use different render pipelines.");

        EnsureUrpGlobalSettings();
        ValidateRuntimeRenderer();

        const string scenePath = "Assets/Scenes/SilencePrototype.unity";
        if (!System.IO.File.Exists(scenePath))
            throw new BuildFailedException("SILENCE: The startup scene file is missing: " + scenePath);
        bool sceneEnabled = false;
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled && scene.path == scenePath)
            {
                sceneEnabled = true;
                break;
            }
        }
        if (!sceneEnabled)
            throw new BuildFailedException("SILENCE: The startup scene is not enabled in Build Settings.");

        if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP)
            throw new BuildFailedException("SILENCE: Android must use IL2CPP.");
        if ((PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) == 0)
            throw new BuildFailedException("SILENCE: Android ARM64 architecture is not enabled.");
        if ((PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARMv7) == 0)
            throw new BuildFailedException("SILENCE: Android ARMv7 architecture is not enabled.");
        if (PlayerSettings.WebGL.compressionFormat != WebGLCompressionFormat.Gzip)
            throw new BuildFailedException("SILENCE: WebGL compression must be Gzip.");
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

        ValidateProceduralNavigation();
    }

    private static object GetMemberValue(object target, string memberName)
    {
        if (target == null) return null;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            PropertyInfo property = type.GetProperty(memberName, flags | BindingFlags.DeclaredOnly);
            if (property != null && property.GetIndexParameters().Length == 0)
                return property.GetValue(target, null);
            FieldInfo field = type.GetField(memberName, flags | BindingFlags.DeclaredOnly);
            if (field != null)
                return field.GetValue(target);
        }
        return null;
    }

    private static void SetMemberValue(object target, string memberName, object value)
    {
        if (target == null) throw new ArgumentNullException("target");
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            PropertyInfo property = type.GetProperty(memberName, flags | BindingFlags.DeclaredOnly);
            if (property != null && property.GetIndexParameters().Length == 0 && property.CanWrite)
            {
                property.SetValue(target, value, null);
                return;
            }
            FieldInfo field = type.GetField(memberName, flags | BindingFlags.DeclaredOnly);
            if (field != null && !field.IsInitOnly)
            {
                field.SetValue(target, value);
                return;
            }
        }
        throw new MissingMemberException(target.GetType().FullName, memberName);
    }

    private static void EnsureUrpGlobalSettings()
    {
        // URP 17 moved renderer-wide shaders out of UniversalRendererData and
        // into IRenderPipelineGraphicsSettings stored by the URP Global Settings
        // asset. In batch-mode CI the package postprocessor that normally creates
        // this asset is not guaranteed to run before the first player build.
        // Ensure it explicitly, using URP's own version-matched creation routine.
        Type settingsType = typeof(UniversalRenderPipeline).Assembly.GetType(
            "UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings");
        if (settingsType == null)
            throw new BuildFailedException(
                "SILENCE: URP Global Settings type was not found in the installed URP assembly.");

        MethodInfo ensureMethod = settingsType.GetMethod(
            "Ensure", BindingFlags.Static | BindingFlags.NonPublic);
        if (ensureMethod == null)
            throw new BuildFailedException(
                "SILENCE: Installed URP version does not expose its Global Settings ensure routine.");

        RenderPipelineGlobalSettings globalSettings;
        try
        {
            globalSettings = ensureMethod.Invoke(null, new object[] { true }) as RenderPipelineGlobalSettings;
        }
        catch (TargetInvocationException exception)
        {
            throw new BuildFailedException(
                "SILENCE: URP Global Settings initialization failed: " +
                (exception.InnerException != null ? exception.InnerException.Message : exception.Message));
        }

        if (globalSettings == null)
            throw new BuildFailedException(
                "SILENCE: URP Global Settings asset could not be created or loaded.");

        // Ensure() registers the asset through EditorGraphicsSettings. Verify
        // that the exact object is now active before any renderer is constructed.
        RenderPipelineGlobalSettings registered =
            GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>();
        if (registered != globalSettings)
        {
            EditorGraphicsSettings.SetRenderPipelineGlobalSettingsAsset<UniversalRenderPipeline>(globalSettings);
            registered = GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>();
        }

        if (registered == null || registered != globalSettings)
            throw new BuildFailedException(
                "SILENCE: URP Global Settings asset was not registered with Graphics Settings.");

        // SILENCE creates VolumeProfiles dynamically at runtime. URP's
        // unused post-processing stripper cannot discover those profiles at
        // build time, so preserve their variants. RenderPipelineGlobalSettings
        // exposes its settings collection as a non-public member in this Unity
        // version; inspect it reflectively instead of compiling against it.
        object settingsCollection = GetMemberValue(globalSettings, "settingsList");
        var settingsEnumerable = settingsCollection as System.Collections.IEnumerable;
        if (settingsEnumerable == null)
            throw new BuildFailedException(
                "SILENCE: Could not read URP Global Settings entries; runtime VolumeProfile shader preservation cannot be verified.");

        object urpStripping = null;
        foreach (object setting in settingsEnumerable)
        {
            if (setting != null && setting.GetType().Name == "URPShaderStrippingSetting")
            {
                urpStripping = setting;
                break;
            }
        }

        if (urpStripping == null)
            throw new BuildFailedException(
                "SILENCE: URP Global Settings has no URPShaderStrippingSetting; runtime VolumeProfile shader preservation cannot be guaranteed.");

        object stripValue = GetMemberValue(urpStripping, "stripUnusedPostProcessingVariants");
        if (!(stripValue is bool))
            throw new BuildFailedException(
                "SILENCE: Could not read URP unused post-processing stripping setting.");

        bool changedStripping = (bool)stripValue;
        if (changedStripping)
            SetMemberValue(urpStripping, "stripUnusedPostProcessingVariants", false);
        if (changedStripping)
            Debug.LogWarning("[SILENCE URP SHADER STRIPPING] Disabled unused post-processing stripping because SILENCE creates VolumeProfiles at runtime.");
        else
            Debug.Log("[SILENCE URP SHADER STRIPPING] Runtime VolumeProfile variants are preserved.");

        // The player must be able to recover the exact URP global settings asset
        // even if the build's GraphicsSettings registration is not serialized into
        // the WebGL player. Keep a Resources copy so runtime can explicitly activate it.
        const string runtimeGlobalSettingsPath =
            "Assets/Resources/Silence/UniversalRenderPipelineGlobalSettings.asset";
        EnsureFolder("Assets/Resources");
        EnsureFolder("Assets/Resources/Silence");
        string registeredGlobalSettingsPath = AssetDatabase.GetAssetPath(globalSettings);
        if (string.IsNullOrEmpty(registeredGlobalSettingsPath))
            throw new BuildFailedException("SILENCE: URP Global Settings has no persistent asset path.");
        if (registeredGlobalSettingsPath != runtimeGlobalSettingsPath)
        {
            RenderPipelineGlobalSettings runtimeGlobalSettings =
                AssetDatabase.LoadAssetAtPath<RenderPipelineGlobalSettings>(runtimeGlobalSettingsPath);
            if (runtimeGlobalSettings == null)
            {
                if (System.IO.File.Exists(runtimeGlobalSettingsPath) ||
                    !AssetDatabase.CopyAsset(registeredGlobalSettingsPath, runtimeGlobalSettingsPath))
                    throw new BuildFailedException(
                        "SILENCE: Could not create the runtime Resources copy of URP Global Settings.");
                AssetDatabase.ImportAsset(runtimeGlobalSettingsPath, ImportAssetOptions.ForceSynchronousImport);
                runtimeGlobalSettings =
                    AssetDatabase.LoadAssetAtPath<RenderPipelineGlobalSettings>(runtimeGlobalSettingsPath);
            }
            else
            {
                EditorUtility.CopySerialized(globalSettings, runtimeGlobalSettings);
                EditorUtility.SetDirty(runtimeGlobalSettings);
            }

            if (runtimeGlobalSettings == null ||
                runtimeGlobalSettings.GetType() != globalSettings.GetType())
                throw new BuildFailedException(
                    "SILENCE: Runtime Resources copy of URP Global Settings has the wrong type.");
            Debug.Log("[SILENCE URP GLOBAL SETTINGS RESOURCE] " +
                registeredGlobalSettingsPath + " -> " + runtimeGlobalSettingsPath +
                " (runtime fallback asset verified).");
        }

        EditorUtility.SetDirty(globalSettings);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("[SILENCE URP GLOBAL SETTINGS] Registered " + globalSettings.name + ".");
    }

    private static void ValidateRuntimeRenderer()
    {
        var pipeline = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        if (pipeline == null)
            throw new BuildFailedException("SILENCE: URP renderer preflight could not find the active pipeline asset.");

        var rendererDataList = pipeline.rendererDataList;
        if (rendererDataList.Length == 0 || rendererDataList[0] == null)
            throw new BuildFailedException("SILENCE: URP pipeline has no valid renderer data at index 0.");

        var rendererData = rendererDataList[0] as UniversalRendererData;
        if (rendererData == null)
            throw new BuildFailedException("SILENCE: URP renderer data at index 0 is not UniversalRendererData.");
        if (rendererData.postProcessData == null || rendererData.postProcessData.shaders == null)
            throw new BuildFailedException("SILENCE: URP post-processing shader resource group is null.");

        // URP 17's UniversalRenderer constructor creates engine materials from
        // these global shader containers. A valid renderer asset and PostProcessData
        // are not sufficient: missing global shader references produce the exact
        // null-Shader / LocalKeyword errors seen only after the first WebGL Camera.
        var globalShaderErrors = new System.Collections.Generic.List<string>();
        PropertyInfo backdropProperty = null;
        PropertyInfo coreBlitColorAndDepthProperty = null;
        if (!GraphicsSettings.TryGetRenderPipelineSettings<UniversalRenderPipelineRuntimeShaders>(
            out var runtimeShaders) || runtimeShaders == null)
        {
            globalShaderErrors.Add("UniversalRenderPipelineRuntimeShaders settings container");
        }
        else
        {
            if (runtimeShaders.coreBlitPS == null) globalShaderErrors.Add("RuntimeShaders.coreBlitPS");
            if (runtimeShaders.blitHDROverlay == null) globalShaderErrors.Add("RuntimeShaders.blitHDROverlay");
            if (runtimeShaders.samplingPS == null) globalShaderErrors.Add("RuntimeShaders.samplingPS");

            coreBlitColorAndDepthProperty = typeof(UniversalRenderPipelineRuntimeShaders).GetProperty(
                "coreBlitColorAndDepthPS", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (coreBlitColorAndDepthProperty == null ||
                coreBlitColorAndDepthProperty.GetValue(runtimeShaders, null) as Shader == null)
                globalShaderErrors.Add("RuntimeShaders.coreBlitColorAndDepthPS");

            backdropProperty = typeof(UniversalRenderPipelineRuntimeShaders).GetProperty(
                "uiBackdropFilterCompositePS", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (backdropProperty == null || backdropProperty.GetValue(runtimeShaders, null) == null)
                globalShaderErrors.Add("RuntimeShaders.uiBackdropFilterCompositePS");
        }

        if (!GraphicsSettings.TryGetRenderPipelineSettings<UniversalRendererResources>(
            out var rendererShaders) || rendererShaders == null)
        {
            globalShaderErrors.Add("UniversalRendererResources settings container");
        }
        else
        {
            if (rendererShaders.copyDepthPS == null) globalShaderErrors.Add("RendererResources.copyDepthPS");
            if (rendererShaders.cameraMotionVector == null) globalShaderErrors.Add("RendererResources.cameraMotionVector");
            if (rendererShaders.stencilDeferredPS == null) globalShaderErrors.Add("RendererResources.stencilDeferredPS");
            if (rendererShaders.clusterDeferred == null) globalShaderErrors.Add("RendererResources.clusterDeferred");
            if (rendererShaders.stencilDitherMaskSeedPS == null) globalShaderErrors.Add("RendererResources.stencilDitherMaskSeedPS");
        }

        if (globalShaderErrors.Count > 0)
            throw new BuildFailedException(
                "SILENCE: URP Global Settings is missing required renderer shader resources: " +
                string.Join(", ", globalShaderErrors));

        // The first runtime Camera constructs these engine materials inside
        // UniversalRenderer. Editor-side references alone do not prove that the
        // player build retained the shader assets, so explicitly preserve every
        // shader consumed by that constructor in Always Included Shaders.
        EnsureShaderAlwaysIncluded(runtimeShaders.coreBlitPS);
        EnsureShaderAlwaysIncluded(runtimeShaders.blitHDROverlay);
        EnsureShaderAlwaysIncluded(runtimeShaders.samplingPS);
        EnsureShaderAlwaysIncluded(coreBlitColorAndDepthProperty.GetValue(runtimeShaders, null) as Shader);
        EnsureShaderAlwaysIncluded(backdropProperty.GetValue(runtimeShaders, null) as Shader);
        EnsureShaderAlwaysIncluded(rendererShaders.copyDepthPS);
        EnsureShaderAlwaysIncluded(rendererShaders.cameraMotionVector);
        EnsureShaderAlwaysIncluded(rendererShaders.stencilDeferredPS);
        EnsureShaderAlwaysIncluded(rendererShaders.clusterDeferred);
        EnsureShaderAlwaysIncluded(rendererShaders.stencilDitherMaskSeedPS);

        // URP package revisions add shader references to these containers over time.
        // Preserve every direct Shader field/property, not only the fields known to this patch.
        EnsureShaderMembersIncluded(runtimeShaders, "UniversalRenderPipelineRuntimeShaders");
        EnsureShaderMembersIncluded(rendererShaders, "UniversalRendererResources");
        EnsureShaderMembersIncluded(rendererData, "UniversalRendererData");

        Debug.Log("[SILENCE URP GLOBAL SHADERS] Runtime and Universal Renderer shader containers passed; all constructor shaders are explicitly retained.");

        // Do not bind directly to UniversalRendererData.shaders here: the
        // Unity 6000.7 / URP package assembly used by this project does not
        // expose that member at compile time, despite it appearing in older
        // package API documentation. The renderer construction below is the
        // authoritative validation of its internal shader resources.
        // Validate every serialized Shader field, not only the four previously
        // sampled fields. URP constructs materials for the complete post-process
        // resource set when the renderer is created, including passes that are
        // inactive in the current Volume stack.
        var postShaders = rendererData.postProcessData.shaders;
        var missingShaders = new System.Collections.Generic.List<string>();
        foreach (FieldInfo field in postShaders.GetType().GetFields(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (!typeof(Shader).IsAssignableFrom(field.FieldType))
                continue;

            Shader shader = field.GetValue(postShaders) as Shader;
            if (shader == null)
            {
                missingShaders.Add("PostProcessData." + field.Name);
                continue;
            }

            // Runtime VolumeProfiles are generated from code after the player
            // starts; keep every referenced post-process shader in the player
            // rather than relying solely on build-time profile discovery.
            EnsureShaderAlwaysIncluded(shader);
            Debug.Log("[SILENCE URP POST SHADER] " + field.Name +
                " -> " + AssetDatabase.GetAssetPath(shader) +
                " (supported=" + shader.isSupported + ", alwaysIncluded=true)");
        }

        if (missingShaders.Count > 0)
            throw new BuildFailedException(
                "SILENCE: URP PostProcessData has missing shader references: " +
                string.Join(", ", missingShaders));

        // Instantiate the renderer object in the Editor and capture native
        // material/shader errors from that path. This does NOT initialize the
        // complete ScriptableRenderPipeline or execute the first Camera render;
        // the WebGL browser test remains authoritative for player initialization.
        var rendererErrors = new System.Collections.Generic.List<string>();
        Application.LogCallback captureRendererError = (condition, stackTrace, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                rendererErrors.Add(type + ": " + condition +
                    (string.IsNullOrEmpty(stackTrace) ? string.Empty : "\\n" + stackTrace));
        };

        Application.logMessageReceived += captureRendererError;
        try
        {
            if (pipeline.GetRenderer(0) == null)
                throw new BuildFailedException("SILENCE: URP GetRenderer(0) returned null during preflight.");
        }
        finally
        {
            Application.logMessageReceived -= captureRendererError;
        }

        if (rendererErrors.Count > 0)
            throw new BuildFailedException(
                "SILENCE: URP renderer initialization logged errors before player build:\\n" +
                string.Join("\\n", rendererErrors));

        Debug.Log("[SILENCE URP PREFLIGHT] Renderer data, post-processing shaders, and Editor renderer-object construction passed; player pipeline initialization still requires browser verification.");
    }

    private static void ValidateProceduralNavigation()
    {
        // Use an isolated Preview Scene so this build preflight never replaces
        // or requires saving the user's currently open scene. NavMesh data is
        // registered explicitly by the smoke-test entry point because AI
        // Navigation intentionally skips AddData for Preview Scene objects.
        Scene smokeScene = EditorSceneManager.NewPreviewScene();
        GameObject root = null;
        UnityEngine.AI.NavMeshDataInstance smokeTestNavMesh = default;

        try
        {
            root = SilencePrototypeBootstrap.CreateRuntimeRoot();
            SceneManager.MoveGameObjectToScene(root, smokeScene);
            SilencePrototypeBootstrap.BuildAtrium(root.transform);
            SilencePrototypeBootstrap.BuildHospitalDressing(root.transform);
            SilencePrototypeBootstrap.BuildObjectiveObjects(root.transform);
            SilencePrototypeBootstrap.BuildExit(root.transform);
            SilencePrototypeBootstrap.ValidatePhysicalRampClearance(smokeScene.GetPhysicsScene());
            smokeTestNavMesh = SilencePrototypeBootstrap.BuildNavigationForEditorSmokeTest(root.transform);

            // Recharge stations are trigger volumes. Create them after the bake
            // so their own colliders cannot mask a missing floor under a station.
            SilencePrototypeBootstrap.BuildRechargeStations(root.transform);
            SilencePrototypeBootstrap.ValidateRechargeStationNavigation(root.transform);

            GameObject player = SilencePrototypeBootstrap.BuildPlayer(root.transform);
            GameObject monster = SilencePrototypeBootstrap.BuildMonster(root.transform, player.transform);
            SilencePrototypeBootstrap.ValidatePlayerMonsterNavigation(player, monster);
            SilencePrototypeBootstrap.ValidatePhysicalRampClearance(smokeScene.GetPhysicsScene());
            // Match the runtime startup gate: fallback NavMeshLinks must not hide
            // a physically disconnected staircase in the PC or Android build.
            SilencePrototypeBootstrap.ValidatePhysicalFloorConnectivity(smokeScene.GetPhysicsScene());

            Debug.Log("[SILENCE BUILD PREFLIGHT] Full environment, physical ramps, objective routes, recharge stations and player-to-monster path passed.");
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
            throw new BuildFailedException(
                "SILENCE: Procedural navigation smoke test failed: " + exception.Message);
        }
        finally
        {
            if (root != null)
                Object.DestroyImmediate(root);

            // The smoke test builds objective state in static gameplay systems;
            // clear it so an Editor build cannot contaminate a later Play Mode run.
            SilencePrototypeObjectives.Reset();
            SilencePrototypeGameState.Reset();

            if (smokeTestNavMesh.valid)
                smokeTestNavMesh.Remove();

            if (smokeScene.IsValid())
                EditorSceneManager.ClosePreviewScene(smokeScene);
        }
    }


    private static void ValidateKoreanUIFont()
    {
        const string fontPath = "Assets/Resources/Silence/Fonts/NanumGothic.ttf";
        Font font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
        if (font == null)
            throw new BuildFailedException("SILENCE: Korean UI font is missing or failed to import: " + fontPath);

        const string requiredCharacters = "한글감지기탈출SILENCE";
        font.RequestCharactersInTexture(requiredCharacters, 32, FontStyle.Normal);
        foreach (char character in requiredCharacters)
        {
            if (!font.HasCharacter(character))
                throw new BuildFailedException("SILENCE: Korean UI font is missing required glyph U+" +
                    ((int)character).ToString("X4") + ".");
        }

        // Legacy UGUI Text reads Font.material at runtime. Preserve the exact
        // shader owned by the imported dynamic Font; retaining UI/Default alone
        // does not retain the separate font-atlas material shader.
        Material fontMaterial = font.material;
        if (fontMaterial == null || fontMaterial.shader == null)
            throw new BuildFailedException(
                "SILENCE: Imported Korean UI font has no valid Font.material shader.");
        EnsureShaderAlwaysIncluded(fontMaterial.shader);
        ValidateShaderAlwaysIncluded(fontMaterial.shader);
        Debug.Log("[SILENCE FONT SHADER] " + fontMaterial.shader.name +
            " explicitly retained for runtime UGUI Text.");
    }

    private static void ConfigureLegacyInputHandling()
    {
        // The current prototype uses UnityEngine.Input for keyboard, mouse and
        // multi-touch. Keep the legacy Input Manager backend enabled explicitly.
        var settings = Resources.FindObjectsOfTypeAll<PlayerSettings>();
        if (settings == null || settings.Length == 0)
            throw new BuildFailedException("SILENCE: PlayerSettings object was not available for input configuration.");

        var serializedSettings = new SerializedObject(settings[0]);
        var activeInputHandler = serializedSettings.FindProperty("activeInputHandler");
        if (activeInputHandler == null)
            throw new BuildFailedException("SILENCE: Active Input Handling setting was not found.");

        if (activeInputHandler.intValue != 0)
        {
            activeInputHandler.intValue = 0; // Input Manager (Old)
            serializedSettings.ApplyModifiedProperties();
            Debug.Log("SILENCE: Active Input Handling set to Input Manager (Old). Restart the Editor if Unity requests it.");
        }
    }

    private static void ConfigureRuntimeShaders()
    {
        // Shader.Find alone is not enough to retain dynamically created URP
        // materials in a player. Keep concrete Resources material assets instead
        // of adding URP/Lit to Always Included Shaders, which forces Unity to
        // compile a very large number of unnecessary shader variants.
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (lit == null || unlit == null)
            throw new BuildFailedException("SILENCE: Required URP/Lit or URP/Unlit shader is unavailable in the Editor.");

        EnsureFolder("Assets/Resources");
        EnsureFolder("Assets/Resources/Silence");

        EnsureRuntimeMaterial("Assets/Resources/Silence/RuntimeLitTemplate.mat", lit, false);
        EnsureRuntimeMaterial("Assets/Resources/Silence/RuntimeLitEmissionTemplate.mat", lit, true);
        EnsureRuntimeMaterial("Assets/Resources/Silence/RuntimeUnlitTemplate.mat", unlit, false);
        EnsureRuntimeMaterial("Assets/Resources/Silence/RuntimeUnlitEmissionTemplate.mat", unlit, true);

        // These assets are created by the build setup itself. Force Unity to
        // import and index the Resources folder before BuildPipeline starts
        // collecting player assets; otherwise runtime Resources.Load can miss
        // freshly-created templates even though AssetDatabase can see them.
        EnsureShaderAlwaysIncluded(lit);
        EnsureShaderAlwaysIncluded(unlit);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        ValidateRuntimeMaterialTemplate(
            "Assets/Resources/Silence/RuntimeLitTemplate.mat", lit,
            "Silence/RuntimeLitTemplate");
        ValidateRuntimeMaterialTemplate(
            "Assets/Resources/Silence/RuntimeLitEmissionTemplate.mat", lit,
            "Silence/RuntimeLitEmissionTemplate");
        ValidateRuntimeMaterialTemplate(
            "Assets/Resources/Silence/RuntimeUnlitTemplate.mat", unlit,
            "Silence/RuntimeUnlitTemplate");
        ValidateRuntimeMaterialTemplate(
            "Assets/Resources/Silence/RuntimeUnlitEmissionTemplate.mat", unlit,
            "Silence/RuntimeUnlitEmissionTemplate");

        ValidateShaderAlwaysIncluded(lit);
        ValidateShaderAlwaysIncluded(unlit);
    }

    private static void EnsureShaderMembersIncluded(object source, string owner)
    {
        if (source == null)
            throw new BuildFailedException("SILENCE: Cannot inspect null shader container: " + owner);

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Type type = source.GetType();
        foreach (FieldInfo field in type.GetFields(flags))
        {
            if (!typeof(Shader).IsAssignableFrom(field.FieldType))
                continue;

            Shader shader = field.GetValue(source) as Shader;
            if (shader == null)
            {
                Debug.LogWarning("[SILENCE URP SHADER MEMBER] " + owner + "." + field.Name + " is null.");
                continue;
            }

            EnsureShaderAlwaysIncluded(shader);
            Debug.Log("[SILENCE URP SHADER MEMBER] " + owner + "." + field.Name +
                " -> " + shader.name + " (supported=" + shader.isSupported + ").");
        }

        foreach (PropertyInfo property in type.GetProperties(flags))
        {
            if (!typeof(Shader).IsAssignableFrom(property.PropertyType) ||
                !property.CanRead || property.GetIndexParameters().Length != 0)
                continue;

            Shader shader;
            try
            {
                shader = property.GetValue(source, null) as Shader;
            }
            catch (Exception exception)
            {
                throw new BuildFailedException(
                    "SILENCE: Could not inspect shader property " + owner + "." +
                    property.Name + ": " + exception.Message);
            }

            if (shader == null)
            {
                Debug.LogWarning("[SILENCE URP SHADER MEMBER] " + owner + "." + property.Name + " is null.");
                continue;
            }

            EnsureShaderAlwaysIncluded(shader);
            Debug.Log("[SILENCE URP SHADER MEMBER] " + owner + "." + property.Name +
                " -> " + shader.name + " (supported=" + shader.isSupported + ").");
        }
    }

    private static void EnsureShaderAlwaysIncluded(Shader shader)
    {
        if (shader == null)
            throw new BuildFailedException("SILENCE: Cannot include a null runtime shader.");

        UnityEngine.Object settings = GraphicsSettings.GetGraphicsSettings();
        if (settings == null)
            throw new BuildFailedException("SILENCE: Graphics Settings object is unavailable.");

        var serializedSettings = new SerializedObject(settings);
        SerializedProperty shaders = serializedSettings.FindProperty("m_AlwaysIncludedShaders");
        if (shaders == null || !shaders.isArray)
            throw new BuildFailedException(
                "SILENCE: Always Included Shaders setting could not be accessed.");

        for (int i = 0; i < shaders.arraySize; i++)
        {
            if (shaders.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                return;
        }

        int index = shaders.arraySize;
        shaders.InsertArrayElementAtIndex(index);
        shaders.GetArrayElementAtIndex(index).objectReferenceValue = shader;
        serializedSettings.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);
        Debug.Log("[SILENCE SHADER] Explicitly included runtime shader: " + shader.name);
    }

    private static void ValidateShaderAlwaysIncluded(Shader shader)
    {
        UnityEngine.Object settings = GraphicsSettings.GetGraphicsSettings();
        var serializedSettings = new SerializedObject(settings);
        SerializedProperty shaders = serializedSettings.FindProperty("m_AlwaysIncludedShaders");
        bool found = false;
        if (shaders != null && shaders.isArray)
        {
            for (int i = 0; i < shaders.arraySize; i++)
            {
                if (shaders.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                {
                    found = true;
                    break;
                }
            }
        }

        if (!found)
            throw new BuildFailedException(
                "SILENCE: Runtime shader was not persisted in Always Included Shaders: " + shader.name);
    }

    private static void ValidateRuntimeMaterialTemplate(
        string assetPath, Shader expectedShader, string resourcePath)
    {
        Material assetMaterial = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        Material resourceMaterial = Resources.Load<Material>(resourcePath);

        if (assetMaterial == null || assetMaterial.shader == null ||
            assetMaterial.shader != expectedShader)
            throw new BuildFailedException(
                "SILENCE: Runtime material asset has a missing or unexpected shader: " + assetPath);

        if (resourceMaterial == null || resourceMaterial.shader == null ||
            resourceMaterial.shader != expectedShader)
            throw new BuildFailedException(
                "SILENCE: Runtime Resources lookup failed or returned a material with a missing shader: " +
                resourcePath);

        Debug.Log("[SILENCE RESOURCE PREFLIGHT] " + resourcePath +
            " loaded with shader " + resourceMaterial.shader.name + ".");
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
            return;

        string parent = System.IO.Path.GetDirectoryName(folderPath).Replace('\\', '/');
        string name = System.IO.Path.GetFileName(folderPath);
        if (!AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static void EnsureRuntimeMaterial(string assetPath, Shader shader, bool emission)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (material == null)
        {
            if (System.IO.File.Exists(assetPath))
                throw new BuildFailedException("SILENCE: Runtime material path exists but cannot be loaded: " + assetPath);
            material = new Material(shader);
            material.enableInstancing = true;
            if (emission)
                material.EnableKeyword("_EMISSION");
            AssetDatabase.CreateAsset(material, assetPath);
        }
        else
        {
            if (material.shader != shader)
                material.shader = shader;
            material.enableInstancing = true;
            if (emission)
                material.EnableKeyword("_EMISSION");
            else
                material.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
        }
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
                throw new BuildFailedException("SILENCE: URP default renderer could not be initialized.");

            // URP may already have created the built-in renderer as a project asset
            // (for example Assets/UniversalRenderer.asset) during package import.
            // Reuse persistent renderer assets instead of trying to create the same
            // Unity object at a second path, which aborts project configuration.
            string rendererAssetPath = AssetDatabase.GetAssetPath(renderer);
            if (string.IsNullOrEmpty(rendererAssetPath))
            {
                var existingRenderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
                if (existingRenderer != null)
                {
                    Object.DestroyImmediate(renderer);
                    renderer = existingRenderer;
                }
                else
                {
                    if (System.IO.File.Exists(RendererPath))
                        throw new BuildFailedException("SILENCE: Renderer asset path exists but cannot be loaded: " + RendererPath);
                    AssetDatabase.CreateAsset(renderer, RendererPath);
                }
            }
            else
            {
                Debug.Log("SILENCE: Reusing existing URP renderer asset: " + rendererAssetPath);
            }
            var serializedPipeline = new SerializedObject(pipeline);
            var rendererList = serializedPipeline.FindProperty("m_RendererDataList");
            if (rendererList == null)
            {
                Object.DestroyImmediate(pipeline);
                throw new BuildFailedException("SILENCE: URP renderer list property was not found.");
            }

            rendererList.arraySize = 1;
            rendererList.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            serializedPipeline.ApplyModifiedPropertiesWithoutUndo();
            if (System.IO.File.Exists(PipelinePath))
                throw new BuildFailedException("SILENCE: A pipeline asset file exists but Unity could not load it: " + PipelinePath);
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
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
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
