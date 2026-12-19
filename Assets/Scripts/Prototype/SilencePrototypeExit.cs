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

    public static void StartGame()
    {
        if (IsOver) return;
        HasStarted = true;
        IsPaused = false;
        Time.timeScale = 1f;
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
        if (HasBeenCaught) return;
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

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        var body = GetComponent<Rigidbody>();
        if (body == null) body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<CharacterController>() != null)
            SilencePrototypeGameState.MarkEscaped();
    }
}
