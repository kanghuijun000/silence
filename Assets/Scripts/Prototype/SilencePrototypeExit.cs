using UnityEngine;

public static class SilencePrototypeGameState
{
    public static bool HasStarted { get; private set; }
    public static bool IsPaused { get; private set; }
    public static bool HasEscaped { get; private set; }
    public static bool HasBeenCaught { get; private set; }
    public static bool IsOver => HasEscaped || HasBeenCaught;
    public static bool IsPlaying => HasStarted && !IsPaused && !IsOver;

    public static void Reset()
    {
        HasStarted = false;
        IsPaused = false;
        HasEscaped = false;
        HasBeenCaught = false;
        Time.timeScale = 1f;
        SetCursor(false);
    }

    public static void RequestCursorLockFromUserGesture()
    {
        // Must be called synchronously from the WebGL Start button click.
        SetCursor(true);
    }

    public static void ReleaseCursor()
    {
        SetCursor(false);
    }

    public static void StartGame()
    {
        if (IsOver) return;
        HasStarted = true;
        IsPaused = false;
        Time.timeScale = 1f;
        // WebGL pointer lock must be requested by the original user gesture in
        // BeginGame. Do not issue a second asynchronous request after loading.
        if (Application.platform != RuntimePlatform.WebGLPlayer)
            SetCursor(true);
        SilencePrototypeAudio.SetPaused(false);
    }

    public static void PauseGame()
    {
        if (!HasStarted || IsPaused || IsOver) return;
        IsPaused = true;
        Time.timeScale = 0f;
        SetCursor(false);
        SilencePrototypeAudio.SetPaused(true);
    }

    public static void ResumeGame()
    {
        if (!HasStarted || !IsPaused || IsOver) return;
        IsPaused = false;
        Time.timeScale = 1f;
        SetCursor(true);
        SilencePrototypeAudio.SetPaused(false);
    }

    public static void TogglePause()
    {
        if (IsPaused) ResumeGame();
        else PauseGame();
    }

    public static void MarkEscaped()
    {
        if (HasBeenCaught || !SilencePrototypeObjectives.CanEscape) return;
        HasEscaped = true;
        IsPaused = false;
        Time.timeScale = 1f;
        SetCursor(false);
        SilencePrototypeAudio.SetPaused(true);
    }

    public static void MarkCaught()
    {
        if (HasEscaped) return;
        HasBeenCaught = true;
        IsPaused = false;
        Time.timeScale = 1f;
        SetCursor(false);
        SilencePrototypeAudio.SetPaused(true);
    }

    private static void SetCursor(bool locked)
    {
        if (Application.isMobilePlatform) return;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}

[RequireComponent(typeof(BoxCollider))]
public sealed class SilencePrototypeExit : MonoBehaviour
{
    public static bool HasEscaped => SilencePrototypeGameState.HasEscaped;
    public static bool HasBeenCaught => SilencePrototypeGameState.HasBeenCaught;

    private Transform doorPanel;
    private Renderer statusLightRenderer;
    private bool statusLightChanged;
    private Vector3 doorClosedPosition;
    private bool doorOpening;
    private bool playerInsideExit;
    private float doorOpenStartedAt;

    public void SetDoorPanel(Transform panel)
    {
        doorPanel = panel;
        if (doorPanel != null)
            doorClosedPosition = doorPanel.localPosition;
    }

    public void SetStatusLight(Renderer lightRenderer)
    {
        statusLightRenderer = lightRenderer;
    }

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        var body = GetComponent<Rigidbody>();
        if (body == null) body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
    }

    private void Update()
    {
        if (!SilencePrototypeObjectives.CanEscape ||
            SilencePrototypeGameState.HasBeenCaught || doorPanel == null) return;

        if (!statusLightChanged && statusLightRenderer != null)
        {
            var unlockedColor = new Color(0.12f, 0.82f, 0.38f, 1f);
            var statusMaterial = statusLightRenderer.sharedMaterial;
            statusMaterial.color = unlockedColor;
            if (statusMaterial.HasProperty("_EmissionColor"))
                statusMaterial.SetColor("_EmissionColor", unlockedColor * 1.5f);
            statusLightChanged = true;
        }

        if (!doorOpening)
        {
            doorOpening = true;
            doorOpenStartedAt = Time.time;
        }

        float progress = Mathf.Clamp01((Time.time - doorOpenStartedAt) / 1.6f);
        float eased = Mathf.SmoothStep(0f, 1f, progress);
        doorPanel.localPosition = doorClosedPosition + Vector3.up * (3.2f * eased);
        if (playerInsideExit && progress >= 0.9f)
            SilencePrototypeGameState.MarkEscaped();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<CharacterController>() == null) return;
        playerInsideExit = true;

        if (!SilencePrototypeObjectives.CanEscape)
            SilencePrototypeObjectives.SetMessage("출입 카드와 전력을 확보해야 합니다.");
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponent<CharacterController>() != null)
            playerInsideExit = false;
    }
}
