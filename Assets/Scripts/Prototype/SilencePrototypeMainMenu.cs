using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

/// <summary>
/// Presents the real title screen before creating the procedural game world.
/// World creation and NavMesh generation begin only after the player presses Start.
/// </summary>
public sealed class SilencePrototypeMainMenu : MonoBehaviour
{
    private Canvas canvas;
    private Text statusText;
    private Button startButton;
    private Button retryButton;
    private bool isBuilding;

    public void Initialize()
    {
        SilenceWebGLDiagnostics.Trace("MENU|Initialize|entered");
        if (EventSystem.current == null)
            new GameObject("SILENCE Main Menu EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        SilenceWebGLDiagnostics.Trace("MENU|EventSystem|current=" +
            (EventSystem.current != null) + "|module=" +
            (EventSystem.current != null && EventSystem.current.currentInputModule != null
                ? EventSystem.current.currentInputModule.GetType().Name : "<none>"));

        var canvasObject = new GameObject("SILENCE Main Menu Canvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var background = CreatePanel(canvas.transform, "Main Background",
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
            new Color(0.008f, 0.016f, 0.022f, 1f));

        CreateText(background, "Game Title", "SILENCE", 76, FontStyle.Bold,
            new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.68f),
            new Vector2(0f, 0f), new Vector2(900f, 110f),
            new Color(0.91f, 0.95f, 0.93f, 1f));

        CreateText(background, "Game Subtitle", "THE FACILITY IS LISTENING", 22, FontStyle.Bold,
            new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f),
            new Vector2(0f, 0f), new Vector2(760f, 42f),
            new Color(0.42f, 0.72f, 0.75f, 1f));

        CreateText(background, "Menu Description",
            "소리를 감지하고, 단서를 찾고, 시설에서 탈출하세요.",
            20, FontStyle.Normal, new Vector2(0.5f, 0.45f),
            new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(900f, 48f),
            new Color(0.7f, 0.78f, 0.8f, 1f));

        startButton = CreateButton(background, "Start Game Button", "게임 시작",
            new Vector2(0.5f, 0.31f), new Vector2(0.5f, 0.31f),
            new Vector2(0f, 0f), new Vector2(300f, 82f));
        startButton.onClick.AddListener(BeginGame);

        statusText = CreateText(background, "Startup Status", "",
            18, FontStyle.Normal, new Vector2(0.5f, 0.19f),
            new Vector2(0.5f, 0.19f), Vector2.zero, new Vector2(1000f, 64f),
            new Color(0.68f, 0.78f, 0.8f, 1f));

        retryButton = CreateButton(background, "Retry Button", "다시 시도",
            new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.1f),
            Vector2.zero, new Vector2(240f, 66f));
        retryButton.gameObject.SetActive(false);
        retryButton.onClick.AddListener(BeginGame);
        SilenceWebGLDiagnostics.Trace("MENU|READY|startButton=" +
            (startButton != null) + "|interactable=" +
            (startButton != null && startButton.interactable) +
            "|canvas=" + (canvas != null && canvas.isActiveAndEnabled));
        StartCoroutine(TraceInputReadiness());
    }

    private IEnumerator TraceInputReadiness()
    {
        // EventSystem.currentInputModule can legitimately be null during the
        // first initialization frame. Do not let the browser test click until
        // Unity has completed an update and activated its input module.
        for (int frame = 0; frame < 180; frame++)
        {
            yield return null;
            var current = EventSystem.current;
            var module = current != null ? current.currentInputModule : null;
            if (current != null && current.isActiveAndEnabled &&
                module != null && module.isActiveAndEnabled)
            {
                SilenceWebGLDiagnostics.Trace("MENU|INPUT_READY|frame=" +
                    Time.frameCount + "|module=" + module.GetType().Name +
                    "|eventSystemEnabled=" + current.isActiveAndEnabled);
                yield break;
            }
        }

        var finalEventSystem = EventSystem.current;
        var finalModule = finalEventSystem != null ? finalEventSystem.currentInputModule : null;
        SilenceWebGLDiagnostics.Trace("MENU|INPUT_NOT_READY|frame=" + Time.frameCount +
            "|eventSystem=" + (finalEventSystem != null) +
            "|eventSystemEnabled=" + (finalEventSystem != null && finalEventSystem.isActiveAndEnabled) +
            "|module=" + (finalModule != null ? finalModule.GetType().Name : "<none>"));
    }

    private void BeginGame()
    {
        SilenceWebGLDiagnostics.Trace("INPUT|BeginGame|ENTER|isBuilding=" + isBuilding);
        if (isBuilding)
        {
            SilenceWebGLDiagnostics.Trace("INPUT|BeginGame|IGNORED_ALREADY_BUILDING");
            return;
        }
        isBuilding = true;
        Debug.Log("[SILENCE STARTUP TRACE] BeginGame entered; frame=" + Time.frameCount +
            ", realtime=" + Time.realtimeSinceStartup.ToString("F3") + ".");
        startButton.interactable = false;
        retryButton.gameObject.SetActive(false);
        statusText.text = "게임 환경을 준비하고 있습니다...";

        // Reset state before requesting pointer lock. Reset releases the cursor,
        // so it must never run after this user-gesture-bound WebGL request.
        SilencePrototypeGameState.Reset();
        SilencePrototypeObjectives.Reset();
        SilenceWebGLDiagnostics.Trace("INPUT|BeginGame|state-reset-complete");

        // WebGL browsers require pointer-lock requests to originate directly
        // from a user gesture. Keep this request in the actual Start button callback.
        SilenceWebGLDiagnostics.Trace("INPUT|BeginGame|cursor-lock-request-starting");
        SilencePrototypeGameState.RequestCursorLockFromUserGesture();
        SilenceWebGLDiagnostics.Trace("INPUT|BeginGame|cursor-lock-request-returned");
        StartCoroutine(BuildGameRoutine());
        SilenceWebGLDiagnostics.Trace("INPUT|BeginGame|coroutine-started");
    }

    private IEnumerator BuildGameRoutine()
    {
        SilenceWebGLDiagnostics.Trace("STARTUP|BuildGameRoutine|entered");
        // Let Unity render the menu and the loading message before doing work.
        yield return null;

        GameObject root = null;
        NavMeshSurface surface = null;
        AsyncOperation navigationBuild = null;

        try
        {
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_1|platform-config|begin");
            Debug.Log("[SILENCE STARTUP TRACE] Phase 1: runtime platform configuration starting.");
            SilencePrototypeBootstrap.ConfigurePlatformRuntime();
            Debug.Log("[SILENCE STARTUP TRACE] Phase 1: runtime platform configuration complete.");
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_1|platform-config|complete");
            root = SilencePrototypeBootstrap.CreateRuntimeRoot();
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_2|BuildAtrium|begin");
            Debug.Log("[SILENCE STARTUP TRACE] Phase 2: runtime root created; BuildAtrium starting.");
            SilencePrototypeBootstrap.BuildAtrium(root.transform);
            Debug.Log("[SILENCE STARTUP TRACE] Phase 2: BuildAtrium complete.");
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_2|BuildAtrium|complete");
        }
        catch (Exception exception)
        {
            ShowFailure(root, exception);
            yield break;
        }

        statusText.text = "이동 경로를 계산하고 있습니다...";
        yield return null;

        try
        {
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_3|NavMesh-build|begin");
            Debug.Log("[SILENCE STARTUP TRACE] Phase 3: runtime NavMesh build starting.");
            navigationBuild = SilencePrototypeBootstrap.BeginRuntimeNavigation(root.transform, out surface);
            if (navigationBuild == null)
                throw new InvalidOperationException("NavMesh 비동기 작업을 시작하지 못했습니다.");
        }
        catch (Exception exception)
        {
            ShowFailure(root, exception);
            yield break;
        }

        // A failed or stalled runtime bake must not leave the title screen
        // displaying an endless loading message. Use realtime so the timeout
        // still works if the game clock is paused by another system.
        const float navigationBuildTimeoutSeconds = 120f;
        float navigationBuildStartedAt = Time.realtimeSinceStartup;
        while (!navigationBuild.isDone)
        {
            if (Time.realtimeSinceStartup - navigationBuildStartedAt > navigationBuildTimeoutSeconds)
            {
                try
                {
                    if (surface != null && surface.navMeshData != null)
                        NavMeshBuilder.Cancel(surface.navMeshData);
                }
                catch (Exception cancelException)
                {
                    Debug.LogException(cancelException);
                }

                ShowFailure(root, new TimeoutException(
                    "NavMesh 생성이 " + navigationBuildTimeoutSeconds +
                    "초 안에 완료되지 않았습니다. 기기 성능이나 경로 생성 상태를 확인해야 합니다."));
                yield break;
            }

            int progress = Mathf.Clamp(Mathf.RoundToInt(navigationBuild.progress * 100f), 0, 100);
            statusText.text = "이동 경로 계산 중... " + progress + "%";
            yield return null;
        }

        try
        {
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_3|NavMesh-build|complete");
            Debug.Log("[SILENCE STARTUP TRACE] Phase 3: NavMesh async operation complete; finalizing navigation.");
            SilencePrototypeBootstrap.CompleteRuntimeNavigation(surface);
            Debug.Log("[SILENCE STARTUP TRACE] Phase 3: navigation finalization complete.");
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_3|navigation-finalize|complete");
        }
        catch (Exception exception)
        {
            ShowFailure(root, exception);
            yield break;
        }

        statusText.text = "시설 내부를 구성하고 있습니다...";
        yield return null;

        try
        {
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_4|hospital-dressing|begin");
            Debug.Log("[SILENCE STARTUP TRACE] Phase 4: hospital dressing starting.");
            SilencePrototypeBootstrap.BuildHospitalDressing(root.transform);
            Debug.Log("[SILENCE STARTUP TRACE] Phase 4: hospital dressing complete.");
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_4|hospital-dressing|complete");
        }
        catch (Exception exception)
        {
            ShowFailure(root, exception);
            yield break;
        }

        statusText.text = "목표와 상호작용 지점을 배치하고 있습니다...";
        yield return null;

        try
        {
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_5|objectives|begin");
            Debug.Log("[SILENCE STARTUP TRACE] Phase 5: objective objects starting.");
            SilencePrototypeBootstrap.BuildObjectiveObjects(root.transform);
            Debug.Log("[SILENCE STARTUP TRACE] Phase 5: objective objects complete.");
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_5|objectives|complete");
        }
        catch (Exception exception)
        {
            ShowFailure(root, exception);
            yield break;
        }

        statusText.text = "플레이어와 게임 시스템을 준비하고 있습니다...";
        yield return null;

        GameObject player = null;
        GameObject monster = null;
        try
        {
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_6|player-camera|begin");
            Debug.Log("[SILENCE STARTUP TRACE] Phase 6: player and camera creation starting.");
            player = SilencePrototypeBootstrap.BuildPlayer(root.transform);
            Debug.Log("[SILENCE STARTUP TRACE] Phase 6: player and camera creation complete.");
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_6|player-camera|complete");
            monster = SilencePrototypeBootstrap.BuildMonster(root.transform, player.transform);
            SilencePrototypeBootstrap.BuildExit(root.transform);
            SilencePrototypeBootstrap.BuildRechargeStations(root.transform);
            SilencePrototypeBootstrap.BuildLighting(root.transform);

            Debug.Log("[SILENCE STARTUP TRACE] Phase 7: monster, exit, stations and lighting complete; audio setup starting.");
            SilencePrototypeAudio.Initialize(root.transform);
            SilencePrototypeAudio.AttachPlayer(player.transform);
            SilencePrototypeAudio.AttachMonster(monster.transform);

            var hud = root.AddComponent<SilencePrototypeHUD>();
            hud.Initialize(player.GetComponent<SilencePrototypePlayerController>(),
                player.GetComponent<SilencePrototypeSensor>());

            root.AddComponent<SilencePrototypeApplicationLifecycle>();
            root.AddComponent<SilenceQualitySettings>();
            Debug.Log("[SILENCE STARTUP TRACE] Phase 7: gameplay systems and HUD setup complete.");
            SilenceWebGLDiagnostics.Trace("STARTUP|PHASE_7|gameplay-systems|complete");
        }
        catch (Exception exception)
        {
            ShowFailure(root, exception);
            yield break;
        }

        // NavMeshObstacle carving is asynchronous. Wait for every stationary
        // bed, cabinet, prop and closed exit door to update the baked route
        // before the final connectivity checks; checking immediately can pass
        // against stale polygons that disappear a frame later.
        statusText.text = "충돌과 층간 이동을 최종 점검하고 있습니다...";
        yield return new WaitForSecondsRealtime(1.5f);

        try
        {
            var physicsScene = root.scene.GetPhysicsScene();
            SilencePrototypeBootstrap.ValidatePhysicalRampClearance(physicsScene);
            SilencePrototypeBootstrap.ValidatePhysicalFloorConnectivity(physicsScene);
            SilencePrototypeBootstrap.ValidateRuntimeNavigation();
            SilencePrototypeBootstrap.ValidateGameplayReady(root, player, monster);
            root.AddComponent<SilencePrototypeNavDiagnostics>();

            // The title screen is a separate overlay (sorting order 100).
            // Explicitly disable it before starting gameplay so it cannot
            // cover or intercept the HUD if destruction is deferred.
            if (canvas != null)
                canvas.gameObject.SetActive(false);

            SilenceWebGLDiagnostics.Trace("STARTUP|FINAL_VALIDATION|complete");
            Debug.Log("[SILENCE STARTUP TRACE] Final validation complete; transitioning to gameplay.");
            SilencePrototypeGameState.StartGame();
            Destroy(gameObject);
        }
        catch (Exception exception)
        {
            ShowFailure(root, exception);
        }
    }

    private void ShowFailure(GameObject runtimeRoot, Exception exception)
    {
        SilenceWebGLDiagnostics.Trace("STARTUP|ShowFailure|" +
            exception.GetType().Name + "|" + exception.Message + "|" + exception.StackTrace);
        Debug.LogException(exception);
        if (runtimeRoot != null)
            Destroy(runtimeRoot);

        // Keep the retry/error UI visible even if an exception happened after
        // the title canvas had already been hidden for the gameplay transition.
        if (canvas != null)
            canvas.gameObject.SetActive(true);

        // Roll back every global state flag as well as the runtime objects.
        // This also handles an exception during the final gameplay transition.
        SilencePrototypeGameState.Reset();
        SilencePrototypeObjectives.Reset();
        isBuilding = false;
        startButton.gameObject.SetActive(false);
        retryButton.gameObject.SetActive(true);
        statusText.text = "초기화에 실패했습니다.\n" +
            exception.GetType().Name + ": " + exception.Message;
    }

    private static RectTransform CreatePanel(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        go.GetComponent<Image>().color = color;
        return rect;
    }

    private static Text CreateText(Transform parent, string name, string value, int size,
        FontStyle style, Vector2 anchorMin, Vector2 anchorMax, Vector2 position,
        Vector2 sizeDelta, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = sizeDelta;

        var text = go.GetComponent<Text>();
        text.font = SilencePrototypeFont.Load();
        text.text = value;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static Button CreateButton(Transform parent, string name, string label,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        var image = go.GetComponent<Image>();
        image.color = new Color(0.12f, 0.36f, 0.39f, 1f);
        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;

        CreateText(rect, name + " Label", label, 22, FontStyle.Bold,
            Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-16f, -8f),
            new Color(0.94f, 0.97f, 0.95f, 1f));
        return button;
    }
}
