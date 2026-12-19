using UnityEngine;

/// <summary>
/// Temporary sensor and minimap UI for the first playable test slice.
/// Five charges; each pulse lasts five seconds.
/// </summary>
public sealed class SilencePrototypeSensor : MonoBehaviour
{
    private const int MaxCharges = 5;
    private const float PulseDuration = 5f;

    private int charges = MaxCharges;
    private float pulseEndsAt;
    private bool wasDetected;

    private bool IsActive => Time.time < pulseEndsAt;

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
    }

    private void OnGUI()
    {
        float margin = Mathf.Clamp(Screen.width * 0.025f, 12f, 28f);
        float buttonWidth = Mathf.Clamp(Screen.width * 0.34f, 150f, 230f);
        float buttonHeight = Mathf.Clamp(Screen.height * 0.075f, 48f, 66f);

        GUI.Box(new Rect(margin, margin, 190f, 58f),
            "SILENCE  |  감지기 배터리 " + charges + "/" + MaxCharges);

        string sensorLabel = IsActive ? "탐지 중..." : "감지기 사용 (E)";
        if (GUI.Button(new Rect(margin, margin + 66f, buttonWidth, buttonHeight), sensorLabel))
            ActivateSensor();

        float mapSize = Mathf.Clamp(Screen.width * 0.22f, 112f, 168f);
        Rect map = new Rect(Screen.width - mapSize - margin, margin, mapSize, mapSize);
        GUI.Box(map, "MINIMAP");

        DrawMapDot(map, transform.position, Color.green);
        if (IsActive && SilencePrototypeMonsterAI.Instance != null)
            DrawMapDot(map, SilencePrototypeMonsterAI.Instance.WorldPosition, Color.red);

        if (SilencePrototypeExit.HasEscaped)
        {
            Rect banner = new Rect(Screen.width * 0.2f, Screen.height * 0.42f, Screen.width * 0.6f, 70f);
            GUI.Box(banner, "탈출 성공!  프로토타입 테스트 완료");
        }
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
