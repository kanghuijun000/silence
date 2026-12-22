using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Responsive UGUI HUD for PC and Android. Gameplay state remains owned by the
/// player, sensor and monster components; this class only presents that state.
/// </summary>
public sealed class SilencePrototypeHUD : MonoBehaviour
{
    public static bool IsActive { get; private set; }
    public static float TouchSafeBottom { get; private set; }
    public static float TouchSafeTop { get; private set; }
    private static RectTransform interactionButtonRect;

    public static bool IsTouchOnInteractionButton(Vector2 screenPoint)
    {
        return interactionButtonRect != null &&
               interactionButtonRect.gameObject.activeInHierarchy &&
               RectTransformUtility.RectangleContainsScreenPoint(interactionButtonRect, screenPoint, null);
    }

    private static readonly string[] FloorNames = { "2F", "1F", "B1", "B2", "B3" };

    private SilencePrototypePlayerController player;
    private SilencePrototypeSensor sensor;
    private SilencePrototypeInteraction interaction;
    private Canvas canvas;
    private RectTransform safeAreaRoot;
    private Rect lastSafeArea;
    private RectTransform statusPanelRect;
    private RectTransform mapPanelRect;
    private RectTransform survivalPanelRect;
    private Text floorText;
    private Text batteryText;
    private Text objectiveText;
    private Text statusText;
    private Text monsterText;
    private Text staminaText;
    private Text chargeText;
    private Text endText;
    private Image excitementFill;
    private Image staminaFill;
    private Image chargeFill;
    private Image playerDot;
    private Image monsterDot;
    private Image exitDot;
    private Image objectiveDot;
    private Button sensorButton;
    private Button runButton;
    private Button pauseButton;
    private Button interactionButton;
    private Text interactionButtonText;
    private Text interactionPromptText;
    private RectTransform startPanel;
    private RectTransform pausePanel;
    private Text sensorButtonText;
    private Text runButtonText;
    private RectTransform actionPanel;
    private RectTransform endPanel;
    private bool built;

    public void Initialize(SilencePrototypePlayerController playerController, SilencePrototypeSensor sensorController)
    {
        player = playerController;
        sensor = sensorController;
        interaction = playerController != null
            ? playerController.GetComponent<SilencePrototypeInteraction>()
            : null;
        if (!built) BuildUI();

        // The title menu is the sole owner of the game-state transition.
        // HUD initialization must never start gameplay as a side effect.
        if (startPanel != null)
            startPanel.gameObject.SetActive(false);
    }

    private void BuildUI()
    {
        if (built || player == null || sensor == null) return;
        built = true;
        IsActive = true;

        if (EventSystem.current == null)
            new GameObject("SILENCE EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        var canvasObject = new GameObject("SILENCE HUD Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = Application.isMobilePlatform
            ? new Vector2(1280f, 720f)
            : new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var safeAreaObject = new GameObject("Safe Area", typeof(RectTransform));
        safeAreaObject.transform.SetParent(canvas.transform, false);
        safeAreaRoot = safeAreaObject.GetComponent<RectTransform>();
        ApplySafeArea();

        BuildTopLeft();
        BuildMap();
        BuildBottomPanels();
        BuildInteractionButton();
        BuildStartPausePanels();
        BuildEndPanel();
        UpdateTouchSafeMargins();
    }

    private void BuildTopLeft()
    {
        var panel = CreatePanel(safeAreaRoot, "Status Panel",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(390f, 118f), new Vector2(28f, -28f),
            new Color(0.015f, 0.025f, 0.032f, 0.82f));
        statusPanelRect = panel.GetComponent<RectTransform>();

        CreateText(panel, "SILENCE", 27, FontStyle.Bold, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -12f),
            new Vector2(-36f, 38f), new Color(0.88f, 0.93f, 0.92f, 1f)).text = "SILENCE";

        floorText = CreateText(panel, "1F", 24, FontStyle.Bold, TextAnchor.MiddleLeft,
            new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(18f, -8f),
            new Vector2(150f, 42f), new Color(0.56f, 0.82f, 0.84f, 1f));

        batteryText = CreateText(panel, "감지기 5 / 5", 20, FontStyle.Normal, TextAnchor.MiddleRight,
            new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, -8f),
            new Vector2(190f, 42f), new Color(0.82f, 0.88f, 0.88f, 1f));

        pauseButton = CreateButton(panel, "Pause Button", "Ⅱ",
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-54f, -28f),
            new Vector2(54f, 42f), new Color(0.18f, 0.22f, 0.24f, 0.98f), out _);
        pauseButton.onClick.AddListener(SilencePrototypeGameState.PauseGame);
        pauseButton.gameObject.SetActive(Application.isMobilePlatform);

        objectiveText = CreateText(panel, "Objective Text", 15, FontStyle.Normal, TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(18f, 10f),
            new Vector2(-36f, 22f), new Color(0.72f, 0.82f, 0.82f, 1f));
    }

    private void BuildMap()
    {
        var mapPanel = CreatePanel(safeAreaRoot, "Minimap Panel",
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(176f, 176f), new Vector2(-28f, -28f),
            new Color(0.015f, 0.025f, 0.032f, 0.78f));
        mapPanelRect = mapPanel.GetComponent<RectTransform>();

        CreateText(mapPanel, "RADAR", 15, FontStyle.Bold, TextAnchor.UpperCenter,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -8f),
            new Vector2(-20f, 25f), new Color(0.58f, 0.72f, 0.73f, 1f)).text = "레이더";

        playerDot = CreateDot(mapPanel, "Player Dot", new Color(0.22f, 0.94f, 0.64f, 1f), 11f);
        monsterDot = CreateDot(mapPanel, "Monster Dot", new Color(1f, 0.18f, 0.14f, 1f), 12f);
        exitDot = CreateDot(mapPanel, "Exit Dot", new Color(0.95f, 0.78f, 0.32f, 1f), 10f);
        objectiveDot = CreateDot(mapPanel, "Objective Dot", new Color(0.2f, 0.82f, 1f, 1f), 11f);
    }

    private void BuildBottomPanels()
    {
        var leftPanel = CreatePanel(safeAreaRoot, "Survival Panel",
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(430f, 112f), new Vector2(28f, 28f),
            new Color(0.015f, 0.025f, 0.032f, 0.82f));
        survivalPanelRect = leftPanel.GetComponent<RectTransform>();

        staminaText = CreateText(leftPanel, "스태미나 100%", 18, FontStyle.Bold, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -12f),
            new Vector2(-36f, 30f), new Color(0.8f, 0.9f, 0.87f, 1f));
        staminaFill = CreateBar(leftPanel, "Stamina Bar",
            new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(18f, -4f),
            new Vector2(-36f, 13f), new Color(0.25f, 0.76f, 0.55f, 1f));

        monsterText = CreateText(leftPanel, "괴물 흥분도 0% · 배회", 17, FontStyle.Normal, TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(18f, 12f),
            new Vector2(-36f, 28f), new Color(0.78f, 0.83f, 0.84f, 1f));
        excitementFill = CreateBar(leftPanel, "Excitement Bar",
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(18f, 43f),
            new Vector2(-36f, 8f), new Color(0.88f, 0.3f, 0.18f, 1f));

        actionPanel = CreatePanel(safeAreaRoot, "Action Panel",
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(300f, 240f), new Vector2(-28f, 28f),
            new Color(0.015f, 0.025f, 0.032f, 0.82f));

        sensorButton = CreateButton(actionPanel, "Detector Button", "감지기 사용",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -44f),
            new Vector2(-24f, 80f), new Color(0.12f, 0.34f, 0.38f, 0.96f), out sensorButtonText);
        sensorButton.onClick.AddListener(() => sensor?.UseSensor());

        runButton = CreateButton(actionPanel, "Run Button", "달리기: 꺼짐",
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(12f, 44f),
            new Vector2(-24f, 80f), new Color(0.22f, 0.25f, 0.28f, 0.96f), out runButtonText);
        runButton.onClick.AddListener(() => player?.ToggleMobileRun());

        chargeText = CreateText(actionPanel, "", 18, FontStyle.Normal, TextAnchor.MiddleCenter,
            new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(10f, 126f),
            new Vector2(-20f, 20f), new Color(0.68f, 0.84f, 0.84f, 1f));
        chargeFill = CreateBar(actionPanel, "Charge Bar",
            new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(12f, 104f),
            new Vector2(-24f, 7f), new Color(0.35f, 0.75f, 0.8f, 1f));

        if (!Application.isMobilePlatform)
        {
            runButton.gameObject.SetActive(false);
            sensorButton.gameObject.SetActive(false);
            actionPanel.gameObject.SetActive(false);
        }

        statusText = CreateText(safeAreaRoot, "Status Message", 22, FontStyle.Bold, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f),
            new Vector2(740f, 54f), new Color(0.92f, 0.94f, 0.9f, 1f));
    }



    private void BuildInteractionButton()
    {
        interactionButton = CreateButton(safeAreaRoot, "Interaction Button", "상호작용",
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, 0f),
            new Vector2(220f, 80f), new Color(0.16f, 0.38f, 0.4f, 0.97f), out interactionButtonText);
        interactionButton.onClick.AddListener(() => interaction?.Interact());
        interactionButton.gameObject.SetActive(false);
        interactionButtonRect = interactionButton.GetComponent<RectTransform>();
        interactionButtonRect.pivot = new Vector2(1f, 0.5f);

        interactionPromptText = CreateText(safeAreaRoot, "Interaction Prompt", 20,
            FontStyle.Bold, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f),
            new Vector2(440f, 44f), new Color(0.9f, 0.96f, 0.94f, 1f));
        interactionPromptText.gameObject.SetActive(false);
    }

    private void BuildStartPausePanels()
    {
        startPanel = CreatePanel(safeAreaRoot, "Start Screen",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(760f, 430f), Vector2.zero,
            new Color(0.008f, 0.018f, 0.025f, 0.97f));
        CreateText(startPanel, "Start Title", 58, FontStyle.Bold, TextAnchor.MiddleCenter,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -76f),
            new Vector2(-60f, 90f), new Color(0.9f, 0.95f, 0.93f, 1f)).text = "SILENCE";
        CreateText(startPanel, "Start Subtitle", 21, FontStyle.Bold, TextAnchor.MiddleCenter,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -142f),
            new Vector2(-80f, 38f), new Color(0.52f, 0.78f, 0.8f, 1f)).text = "THE FACILITY IS LISTENING";
        CreateText(startPanel, "Start Instructions", 20, FontStyle.Normal, TextAnchor.MiddleCenter,
            new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -8f),
            new Vector2(-90f, 100f), new Color(0.76f, 0.83f, 0.84f, 1f)).text =
            Application.isMobilePlatform
                ? "왼쪽 화면을 드래그해 이동하고 오른쪽을 드래그해 시점을 조절하세요.\n오른쪽 아래에서 감지기와 달리기를 사용하고, 상호작용 버튼이 나타나면 누르세요."
                : "WASD 이동 · 마우스 이동 시점(포인터 잠금) · 우클릭 드래그 대체\nShift 달리기 · E 감지기 · F 상호작용 · Esc 일시정지\n출입 카드를 찾고 전력을 복구한 뒤 B3 출구로 이동하세요.";

        // This hidden legacy overlay must never start gameplay independently.
        // The title menu owns the single validated startup path.

        pausePanel = CreatePanel(safeAreaRoot, "Pause Screen",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(600f, 300f), Vector2.zero,
            new Color(0.008f, 0.018f, 0.025f, 0.97f));
        CreateText(pausePanel, "Pause Title", 42, FontStyle.Bold, TextAnchor.MiddleCenter,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -58f),
            new Vector2(-50f, 70f), new Color(0.9f, 0.95f, 0.93f, 1f)).text = "일시정지";
        var resumeButton = CreateButton(pausePanel, "Resume Button", "계속하기",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-145f, 62f),
            new Vector2(240f, 80f), new Color(0.12f, 0.36f, 0.39f, 1f), out _);
        resumeButton.onClick.AddListener(SilencePrototypeGameState.ResumeGame);
        var pauseRestartButton = CreateButton(pausePanel, "Pause Restart Button", "처음부터",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(145f, 62f),
            new Vector2(240f, 80f), new Color(0.25f, 0.28f, 0.3f, 1f), out _);
        pauseRestartButton.onClick.AddListener(RestartScene);

        startPanel.gameObject.SetActive(true);
        pausePanel.gameObject.SetActive(false);
    }

    private void RestartScene()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void BuildEndPanel()
    {
        endPanel = CreatePanel(safeAreaRoot, "End Panel",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(640f, 240f), Vector2.zero,
            new Color(0.01f, 0.02f, 0.028f, 0.96f));
        endText = CreateText(endPanel, "End Message", 34, FontStyle.Bold, TextAnchor.MiddleCenter,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -72f),
            new Vector2(-48f, 80f), new Color(0.92f, 0.95f, 0.92f, 1f));
        var endRestartButton = CreateButton(endPanel, "End Restart Button", "다시 시작",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 48f),
            new Vector2(250f, 80f), new Color(0.12f, 0.36f, 0.39f, 1f), out _);
        endRestartButton.onClick.AddListener(RestartScene);
        endPanel.gameObject.SetActive(false);
    }

    private void UpdateTouchSafeMargins()
    {
        float scale = canvas != null ? canvas.scaleFactor : 1f;
        float bottomHeight = Mathf.Max(
            survivalPanelRect != null ? survivalPanelRect.rect.height : 0f,
            actionPanel != null ? actionPanel.rect.height : 0f);
        float topHeight = Mathf.Max(
            statusPanelRect != null ? statusPanelRect.rect.height : 0f,
            mapPanelRect != null ? mapPanelRect.rect.height : 0f);

        TouchSafeBottom = bottomHeight * scale + 18f;
        TouchSafeTop = topHeight * scale + 18f;
    }

    private void ApplySafeArea()
    {
        if (safeAreaRoot == null || Screen.width <= 0 || Screen.height <= 0) return;

        Rect safe = Application.isMobilePlatform ? Screen.safeArea :
            new Rect(0f, 0f, Screen.width, Screen.height);
        safeAreaRoot.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
        safeAreaRoot.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        safeAreaRoot.offsetMin = Vector2.zero;
        safeAreaRoot.offsetMax = Vector2.zero;
        lastSafeArea = safe;
        UpdateTouchSafeMargins();
    }

    private void Update()
    {
        if (!built || player == null || sensor == null) return;
        if (Application.isMobilePlatform && Screen.safeArea != lastSafeArea)
            ApplySafeArea();
        if (Application.isMobilePlatform)
            UpdateTouchSafeMargins();
        if (Input.GetKeyDown(KeyCode.Escape) && SilencePrototypeGameState.HasStarted && !SilencePrototypeGameState.IsOver)
            SilencePrototypeGameState.TogglePause();

        // Gameplay is entered by the title menu after the runtime world is
        // fully constructed. Keep the obsolete in-HUD start overlay disabled.
        if (startPanel.gameObject.activeSelf)
            startPanel.gameObject.SetActive(false);
        bool gameplayActive = SilencePrototypeGameState.HasStarted &&
                              !SilencePrototypeGameState.IsOver;
        pausePanel.gameObject.SetActive(SilencePrototypeGameState.IsPaused);
        actionPanel.gameObject.SetActive(gameplayActive &&
            (Application.isMobilePlatform || sensor.IsCharging));
        pauseButton.gameObject.SetActive(Application.isMobilePlatform &&
            gameplayActive && !SilencePrototypeGameState.IsPaused);
        pauseButton.interactable = SilencePrototypeGameState.IsPlaying;
        objectiveText.text = SilencePrototypeObjectives.CurrentObjective;

        bool canInteract = interaction != null && interaction.CanInteract;
        interactionButton.gameObject.SetActive(Application.isMobilePlatform && canInteract);
        interactionPromptText.gameObject.SetActive(!Application.isMobilePlatform && canInteract);
        if (canInteract)
        {
            interactionButtonText.text = interaction.ActivePrompt;
            interactionPromptText.text = "F  ·  " + interaction.ActivePrompt;
        }

        int floor = Mathf.Clamp(player.CurrentFloorIndex, 0, FloorNames.Length - 1);
        floorText.text = FloorNames[floor];
        batteryText.text = "감지기  " + sensor.Charges + " / 5";
        staminaText.text = "스태미나  " + Mathf.RoundToInt(player.Stamina * 100f) + "%";
        staminaFill.fillAmount = player.Stamina;

        var monster = SilencePrototypeMonsterAI.Instance;
        if (monster != null)
        {
            excitementFill.fillAmount = monster.Excitement / 100f;
            monsterText.text = "괴물 흥분도  " + Mathf.RoundToInt(monster.Excitement) + "%  ·  " + StateLabel(monster.State);
        }

        bool active = sensor.IsActive;
        sensorButton.interactable = sensor.CanUseSensor;
        runButton.interactable = SilencePrototypeGameState.IsPlaying;
        sensorButtonText.text = active ? "탐지 중..." : sensor.Charges <= 0 ? "배터리 부족" : floor == 4 ? "B3 사용 불가" : "감지기 사용";
        runButtonText.text = player.MobileRunEnabled ? "달리기: 켜짐" : "달리기: 꺼짐";

        bool charging = sensor.IsCharging;
        chargeText.text = charging ? "충전 중  " + Mathf.RoundToInt(sensor.RechargeProgress * 100f) + "%" : "";
        chargeFill.fillAmount = charging ? sensor.RechargeProgress : 0f;
        chargeFill.transform.parent.gameObject.SetActive(charging);

        statusText.text = !string.IsNullOrEmpty(sensor.CurrentStatusMessage)
            ? sensor.CurrentStatusMessage
            : SilencePrototypeObjectives.StatusMessage;
        statusText.gameObject.SetActive(!string.IsNullOrEmpty(statusText.text));

        UpdateMapDot(playerDot.rectTransform, player.transform.position);
        monsterDot.gameObject.SetActive(active && monster != null &&
            Mathf.Abs(monster.WorldPosition.y - player.transform.position.y) < 2.2f);
        if (monsterDot.gameObject.activeSelf)
            UpdateMapDot(monsterDot.rectTransform, monster.WorldPosition);
        bool showCardObjective = !SilencePrototypeObjectives.HasAccessCard && floor == 3;
        bool showPowerObjective = SilencePrototypeObjectives.HasAccessCard &&
                                  !SilencePrototypeObjectives.PowerRestored && floor == 2;
        objectiveDot.gameObject.SetActive(showCardObjective || showPowerObjective);
        if (showCardObjective)
            UpdateMapDot(objectiveDot.rectTransform, new Vector3(0f, 12.6f, -9.5f));
        else if (showPowerObjective)
            UpdateMapDot(objectiveDot.rectTransform, new Vector3(0f, 8.4f, -8.5f));

        bool showExit = SilencePrototypeObjectives.CanEscape && floor == 4;
        exitDot.gameObject.SetActive(showExit);
        if (showExit)
            UpdateMapDot(exitDot.rectTransform, new Vector3(0f, 16.8f, -8.5f));

        endPanel.gameObject.SetActive(SilencePrototypeGameState.IsOver);
        if (SilencePrototypeGameState.IsOver)
            endText.text = SilencePrototypeGameState.HasEscaped ? "탈출 성공" : "괴물에게 붙잡혔습니다";
    }

    private void UpdateMapDot(RectTransform dot, Vector3 worldPosition)
    {
        float x = Mathf.Clamp(worldPosition.x / 24f, -1f, 1f) * 66f;
        float y = Mathf.Clamp(worldPosition.z / 24f, -1f, 1f) * 66f;
        dot.anchoredPosition = new Vector2(x, y);
    }

    private static string StateLabel(SilencePrototypeMonsterAI.MonsterState state)
    {
        switch (state)
        {
            case SilencePrototypeMonsterAI.MonsterState.Investigate: return "소리 조사";
            case SilencePrototypeMonsterAI.MonsterState.Chase: return "추격";
            case SilencePrototypeMonsterAI.MonsterState.Search: return "수색";
            default: return "배회";
        }
    }

    private static RectTransform CreatePanel(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size, Vector2 position, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        go.GetComponent<Image>().color = color;
        return rect;
    }

    private static Text CreateText(Transform parent, string name, int size, FontStyle style,
        TextAnchor alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 position,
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
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static Image CreateBar(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Color fillColor)
    {
        var background = CreatePanel(parent, name + " Background",
            anchorMin, anchorMax, new Vector2(0.5f, 0.5f), size, position,
            new Color(0.07f, 0.1f, 0.11f, 0.96f));
        var fill = CreatePanel(background, name + " Fill",
            new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0f), Vector2.zero, fillColor).GetComponent<Image>();
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 1f;
        return fill;
    }

    private static Image CreateDot(Transform parent, string name, Color color, float size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(size, size);
        go.GetComponent<Image>().color = color;
        go.GetComponent<Image>().raycastTarget = false;
        return go.GetComponent<Image>();
    }

    private static Button CreateButton(Transform parent, string name, string label,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Color color, out Text labelText)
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
        image.color = color;
        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;

        labelText = CreateText(rect, name + " Label", 20, FontStyle.Bold, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-18f, -8f),
            new Color(0.92f, 0.96f, 0.94f, 1f));
        labelText.text = label;
        return button;
    }

    private void OnDestroy()
    {
        if (IsActive) IsActive = false;
        if (interactionButtonRect != null &&
            interactionButtonRect.GetComponentInParent<SilencePrototypeHUD>() == this)
            interactionButtonRect = null;
        TouchSafeBottom = 0f;
        TouchSafeTop = 0f;
    }
}
