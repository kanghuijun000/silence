using UnityEngine;

/// <summary>
/// Detector battery, timed recharge stations, minimap and prototype HUD.
/// Preserves the original five-charge / five-second detector rules.
/// </summary>
public sealed class SilencePrototypeSensor : MonoBehaviour
{
    private const int MaxCharges = 5;
    private const float PulseDuration = 5f;
    private const float DetectorCooldown = 5f;
    private static readonly string[] FloorLabels = { "2F", "1F", "B1", "B2", "B3" };

    private int charges = MaxCharges;
    private float pulseEndsAt;
    private float nextActivationAt;
    private bool wasDetected;
    private bool mobileRunEnabled;
    private SilencePrototypePlayerController playerController;
    private SilencePrototypeRechargeStation activeStation;
    private float stationProgress;
    private float messageUntil;
    private string statusMessage = "";

    public bool IsActive => Time.time < pulseEndsAt;
    public int Charges => charges;
    public bool IsCharging => activeStation != null;
    public float RechargeProgress => Mathf.Clamp01(stationProgress);
    public string CurrentStatusMessage => Time.time < messageUntil ? statusMessage : "";
    public bool CanUseSensor => SilencePrototypeGameState.IsPlaying && CurrentFloor != 4 &&
                                charges > 0 && activeStation == null &&
                                !IsActive && Time.time >= nextActivationAt;
    private int CurrentFloor => playerController != null ? playerController.CurrentFloorIndex : 1;

    private void Awake()
    {
        playerController = GetComponent<SilencePrototypePlayerController>();
    }

    private void Update()
    {
        if (!SilencePrototypeGameState.IsPlaying) return;
        if (Input.GetKeyDown(KeyCode.E)) ActivateSensor();

        if (activeStation != null && charges < MaxCharges)
        {
            stationProgress += Time.deltaTime;
            if (stationProgress >= 1f)
            {
                stationProgress -= 1f;
                charges++;
                ShowMessage("감지기 충전 중 · " + charges + "/" + MaxCharges, 1.1f);
                SilencePrototypeNoise.Emit(transform.position, 4.5f);
                SilencePrototypeAudio.PlayCharge();
            }

            if (charges >= MaxCharges)
            {
                var completed = activeStation;
                activeStation = null;
                stationProgress = 0f;
                completed.Consume();
                ShowMessage("감지기 완충 완료", 2f);
            }
        }

        bool detected = IsActive;
        if (detected != wasDetected)
        {
            SilencePrototypeMonsterAI.Instance?.SetDetected(detected);
            wasDetected = detected;
        }
    }

    public void EnterRechargeStation(SilencePrototypeRechargeStation station)
    {
        if (!SilencePrototypeGameState.IsPlaying || station == null ||
            charges >= MaxCharges || activeStation != null) return;
        activeStation = station;
        stationProgress = 0f;
        ShowMessage("충전 구역 진입 · 머무르면 1초마다 1칸 충전", 2.5f);
    }

    public void ExitRechargeStation(SilencePrototypeRechargeStation station)
    {
        if (station == null || activeStation != station) return;
        activeStation = null;
        stationProgress = 0f;
        station.Consume();
        ShowMessage("충전 중단 · 장치가 소모되었습니다", 2.2f);
    }

    public void UseSensor() => ActivateSensor();

    private void ActivateSensor()
    {
        if (!SilencePrototypeGameState.IsPlaying) return;
        if (CurrentFloor == 4)
        {
            ShowMessage("전파가 차단된 지하 설비구역에서는 감지기를 사용할 수 없습니다.", 2.5f);
            return;
        }
        if (activeStation != null || Time.time < nextActivationAt || IsActive) return;
        if (charges <= 0)
        {
            ShowMessage("감지기 배터리가 부족합니다.", 2f);
            return;
        }

        charges--;
        pulseEndsAt = Time.time + PulseDuration;
        nextActivationAt = Time.time + DetectorCooldown;
        SilencePrototypeMonsterAI.Instance?.SetDetected(true);
        wasDetected = true;
        SilencePrototypeNoise.Emit(transform.position, 18f);
        SilencePrototypeAudio.PlayDetector();
    }

    private void ShowMessage(string message, float duration)
    {
        statusMessage = message;
        messageUntil = Time.time + duration;
    }

    private void OnGUI()
    {
        if (SilencePrototypeHUD.IsActive) return;

        float margin = Mathf.Clamp(Screen.width * 0.025f, 12f, 28f);
        float buttonWidth = Mathf.Clamp(Screen.width * 0.34f, 150f, 230f);
        float buttonHeight = Mathf.Clamp(Screen.height * 0.075f, 48f, 66f);
        string floorLabel = FloorLabels[Mathf.Clamp(CurrentFloor, 0, FloorLabels.Length - 1)];

        GUI.Box(new Rect(margin, margin, 220f, 58f),
            "SILENCE  |  " + floorLabel + "  |  감지기 " + charges + "/" + MaxCharges);

        bool canUse = SilencePrototypeGameState.IsPlaying && CurrentFloor != 4 &&
                      charges > 0 && activeStation == null &&
                      !IsActive && Time.time >= nextActivationAt;
        GUI.enabled = canUse;
        string sensorLabel = IsActive ? "탐지 중..." : CurrentFloor == 4 ? "감지기 사용 불가" : "감지기 사용 (E)";
        if (GUI.Button(new Rect(margin, margin + 66f, buttonWidth, buttonHeight), sensorLabel))
            ActivateSensor();
        GUI.enabled = true;

        if (Application.isMobilePlatform)
        {
            Rect stickRect = new Rect(Screen.width * 0.22f - 58f, Screen.height * 0.78f - 58f, 116f, 116f);
            GUI.Box(stickRect, "이동");
            GUI.Label(new Rect(Screen.width * 0.56f, Screen.height * 0.74f, Screen.width * 0.36f, 28f), "화면 오른쪽을 드래그해 시점 조절");

            Rect runRect = new Rect(margin, Screen.height - buttonHeight - margin, buttonWidth, buttonHeight);
            if (GUI.Button(runRect, mobileRunEnabled ? "달리기: 켜짐" : "달리기: 꺼짐"))
            {
                mobileRunEnabled = !mobileRunEnabled;
                playerController?.SetMobileRun(mobileRunEnabled);
            }
        }

        DrawExcitementMeter(margin);
        DrawStaminaMeter(margin);
        DrawMinimap(margin);

        if (activeStation != null)
        {
            Rect chargeRect = new Rect(margin, margin + 270f, 240f, 24f);
            GUI.Box(chargeRect, "충전 진행 " + Mathf.Clamp01(stationProgress).ToString("P0"));
        }

        if (Time.time < messageUntil)
            GUI.Label(new Rect(margin, margin + 304f, Mathf.Min(Screen.width - margin * 2f, 420f), 42f), statusMessage);

        if (SilencePrototypeGameState.IsOver)
        {
            Rect banner = new Rect(Screen.width * 0.15f, Screen.height * 0.42f, Screen.width * 0.7f, 76f);
            GUI.Box(banner, SilencePrototypeGameState.HasEscaped ? "탈출 성공!" : "괴물에게 붙잡혔습니다.");
        }
    }

    private void DrawExcitementMeter(float margin)
    {
        var monster = SilencePrototypeMonsterAI.Instance;
        if (monster == null) return;

        Rect meter = new Rect(margin, margin + 164f, Mathf.Clamp(Screen.width * 0.42f, 170f, 270f), 22f);
        GUI.Box(meter, GUIContent.none);
        Rect fill = new Rect(meter.x + 3f, meter.y + 3f,
            (meter.width - 6f) * monster.Excitement / 100f, meter.height - 6f);
        Color previous = GUI.color;
        GUI.color = monster.Excitement > 70f ? new Color(0.85f, 0.16f, 0.1f) : new Color(0.9f, 0.62f, 0.15f);
        GUI.DrawTexture(fill, Texture2D.whiteTexture);
        GUI.color = previous;

        GUI.Label(new Rect(meter.x, meter.y + 26f, meter.width + 40f, 24f),
            "괴물 흥분도 " + Mathf.RoundToInt(monster.Excitement) + "  |  " + StateLabel(monster.State));
    }

    private void DrawStaminaMeter(float margin)
    {
        if (playerController == null) return;
        Rect meter = new Rect(margin, margin + 216f, Mathf.Clamp(Screen.width * 0.42f, 170f, 270f), 18f);
        GUI.Box(meter, GUIContent.none);
        Rect fill = new Rect(meter.x + 3f, meter.y + 3f,
            (meter.width - 6f) * playerController.Stamina, meter.height - 6f);
        Color previous = GUI.color;
        GUI.color = playerController.IsSprintExhausted ? new Color(0.55f, 0.55f, 0.55f) : new Color(0.25f, 0.72f, 0.52f);
        GUI.DrawTexture(fill, Texture2D.whiteTexture);
        GUI.color = previous;
        GUI.Label(new Rect(meter.x, meter.y + 20f, meter.width + 40f, 22f),
            "스태미나 " + Mathf.RoundToInt(playerController.Stamina * 100f) + "%");
    }

    private string StateLabel(SilencePrototypeMonsterAI.MonsterState state)
    {
        switch (state)
        {
            case SilencePrototypeMonsterAI.MonsterState.Investigate: return "소리 조사";
            case SilencePrototypeMonsterAI.MonsterState.Chase: return "추격";
            case SilencePrototypeMonsterAI.MonsterState.Search: return "수색";
            default: return "배회";
        }
    }

    private void DrawMinimap(float margin)
    {
        float mapSize = Mathf.Clamp(Screen.width * 0.22f, 112f, 168f);
        Rect map = new Rect(Screen.width - mapSize - margin, margin, mapSize, mapSize);
        GUI.Box(map, "MINIMAP");
        DrawMapDot(map, transform.position, Color.green);

        var monster = SilencePrototypeMonsterAI.Instance;
        if (IsActive && monster != null &&
            Mathf.Abs(monster.WorldPosition.y - transform.position.y) < 2.2f)
            DrawMapDot(map, monster.WorldPosition, Color.red);
    }

    private void DrawMapDot(Rect map, Vector3 worldPosition, Color color)
    {
        float half = map.width * 0.38f;
        float x = map.x + map.width * 0.5f + Mathf.Clamp(worldPosition.x / 24f, -1f, 1f) * half;
        float y = map.y + map.height * 0.58f - Mathf.Clamp(worldPosition.z / 24f, -1f, 1f) * half;
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(x - 5f, y - 5f, 10f, 10f), Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
