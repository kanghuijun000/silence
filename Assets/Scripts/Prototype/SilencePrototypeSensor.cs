using UnityEngine;

/// <summary>
/// Temporary sensor, battery, minimap and status HUD for the playable test slice.
/// Five charges; each pulse lasts five seconds. Recharge at the marked station.
/// </summary>
public sealed class SilencePrototypeSensor : MonoBehaviour
{
    private const int MaxCharges = 5;
    private const float PulseDuration = 5f;

    private int charges = MaxCharges;
    private float pulseEndsAt;
    private bool wasDetected;
    private bool mobileRunEnabled;
    private SilencePrototypePlayerController playerController;
    private float rechargeMessageUntil;

    private bool IsActive => Time.time < pulseEndsAt;

    private void Awake()
    {
        playerController = GetComponent<SilencePrototypePlayerController>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.E)) ActivateSensor();

        bool detected = IsActive;
        if (detected != wasDetected)
        {
            SilencePrototypeMonsterAI.Instance?.SetDetected(detected);
            wasDetected = detected;
        }
    }

    private void ActivateSensor()
    {
        if (charges <= 0 || IsActive) return;
        charges--;
        pulseEndsAt = Time.time + PulseDuration;
        SilencePrototypeMonsterAI.Instance?.SetDetected(true);
        wasDetected = true;
        SilencePrototypeNoise.Emit(transform.position, 18f);
    }

    public void Recharge()
    {
        charges = MaxCharges;
        rechargeMessageUntil = Time.time + 2.2f;
    }

    private void OnGUI()
    {
        float margin = Mathf.Clamp(Screen.width * 0.025f, 12f, 28f);
        float buttonWidth = Mathf.Clamp(Screen.width * 0.34f, 150f, 230f);
        float buttonHeight = Mathf.Clamp(Screen.height * 0.075f, 48f, 66f);

        int currentFloor = Mathf.Clamp(Mathf.RoundToInt(transform.position.y / 4.2f) + 1, 1, 3);
        GUI.Box(new Rect(margin, margin, 205f, 58f),
            "SILENCE  |  " + currentFloor + "층  |  감지기 " + charges + "/" + MaxCharges);
        if (Time.time < rechargeMessageUntil)
            GUI.Label(new Rect(margin, margin + 126f, 200f, 24f), "감지기 충전 완료");

        string sensorLabel = IsActive ? "탐지 중..." : "감지기 사용 (E)";
        if (GUI.Button(new Rect(margin, margin + 66f, buttonWidth, buttonHeight), sensorLabel))
            ActivateSensor();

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
        DrawMinimap(margin);

        if (SilencePrototypeExit.HasEscaped)
        {
            Rect banner = new Rect(Screen.width * 0.2f, Screen.height * 0.42f, Screen.width * 0.6f, 70f);
            GUI.Box(banner, "탈출 성공!  프로토타입 테스트 완료");
        }
    }

    private void DrawExcitementMeter(float margin)
    {
        var monster = SilencePrototypeMonsterAI.Instance;
        if (monster == null) return;

        Rect meter = new Rect(margin, margin + 142f, Mathf.Clamp(Screen.width * 0.42f, 170f, 270f), 22f);
        GUI.Box(meter, GUIContent.none);
        Rect fill = new Rect(meter.x + 3f, meter.y + 3f, (meter.width - 6f) * monster.Excitement / 100f, meter.height - 6f);
        Color previous = GUI.color;
        GUI.color = monster.Excitement > 70f ? new Color(0.85f, 0.16f, 0.1f) : new Color(0.9f, 0.62f, 0.15f);
        GUI.DrawTexture(fill, Texture2D.whiteTexture);
        GUI.color = previous;

        GUI.Label(new Rect(meter.x, meter.y + 24f, meter.width + 40f, 24f),
            "괴물 흥분도 " + Mathf.RoundToInt(monster.Excitement) + "  |  " + StateLabel(monster.State));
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

        if (IsActive && SilencePrototypeMonsterAI.Instance != null)
            DrawMapDot(map, SilencePrototypeMonsterAI.Instance.WorldPosition, Color.red);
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
