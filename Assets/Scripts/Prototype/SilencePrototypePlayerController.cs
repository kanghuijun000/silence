using UnityEngine;

/// <summary>
/// Shared first-person movement. Left-side touch controls move; right-side touch drag looks.
/// Keyboard and mouse remain available in the Windows Editor/build.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class SilencePrototypePlayerController : MonoBehaviour
{
    [SerializeField] private float walkSpeed = 2.35f;
    [SerializeField] private float runSpeed = 5.0f;
    [SerializeField] private float floodedWalkSpeed = 1.72f;
    [SerializeField] private float floodedRunSpeed = 3.75f;
    [SerializeField] private float staminaRunSeconds = 3f;
    [SerializeField] private float staminaRecoverySeconds = 10f;
    [SerializeField] private float lookSensitivity = 0.12f;
    [SerializeField] private float gravity = -18f;

    private CharacterController controller;
    private Transform view;
    private float pitch;
    private float verticalVelocity;
    private Vector2 touchMove;
    private int moveFingerId = -1;
    private Vector2 moveTouchOrigin;
    private float nextFootstepNoise;
    private bool mobileRunEnabled;
    private float stamina = 1f;
    private bool sprintExhausted;
    private int lastReportedFloor = -1;

    public bool IsMoving { get; private set; }
    public bool IsRunning { get; private set; }
    public float Stamina => stamina;
    public bool IsSprintExhausted => sprintExhausted;
    public bool MobileRunEnabled => mobileRunEnabled;
    public int CurrentFloorIndex => Mathf.Clamp(Mathf.RoundToInt(transform.position.y / 4.2f), 0, 4);

    public void SetMobileRun(bool enabled)
    {
        if (enabled && !SilencePrototypeGameState.IsPlaying) return;
        mobileRunEnabled = enabled;
    }

    public void ToggleMobileRun()
    {
        if (!SilencePrototypeGameState.IsPlaying) return;
        mobileRunEnabled = !mobileRunEnabled;
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        var camera = GetComponentInChildren<Camera>();
        if (camera != null) view = camera.transform;
    }

    private void Update()
    {
        if (!SilencePrototypeGameState.IsPlaying) return;
        Vector2 move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        move += ReadTouchMove();
        move = Vector2.ClampMagnitude(move, 1f);

        bool hasMovementInput = move.sqrMagnitude > 0.04f;
        float staminaBeforeMove = stamina;
        bool exhaustedBeforeMove = sprintExhausted;
        if (CurrentFloorIndex != lastReportedFloor)
        {
            lastReportedFloor = CurrentFloorIndex;
            SilencePrototypeAudio.SetFloor(lastReportedFloor);
        }
        bool runHeld = Input.GetKey(KeyCode.LeftShift) || mobileRunEnabled;
        bool wantsRun = hasMovementInput && runHeld && !sprintExhausted && stamina > 0.001f;

        if (wantsRun)
        {
            stamina = Mathf.Max(0f, stamina - Time.deltaTime / staminaRunSeconds);
            if (stamina <= 0f) sprintExhausted = true;
        }
        else
        {
            stamina = Mathf.Min(1f, stamina + Time.deltaTime / staminaRecoverySeconds);
            if (!runHeld && stamina >= 0.999f) sprintExhausted = false;
        }

        bool flooded = CurrentFloorIndex == 3;
        // Use this frame's sprint decision. IsRunning is updated only after
        // CharacterController.Move, so reading it here caused a one-frame
        // walk-speed delay whenever sprint was pressed or released.
        float speed = flooded
            ? (wantsRun ? floodedRunSpeed : floodedWalkSpeed)
            : (wantsRun ? runSpeed : walkSpeed);
        Vector3 horizontal = transform.right * move.x + transform.forward * move.y;

        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;
        controller.Move((horizontal * speed + Vector3.up * verticalVelocity) * Time.deltaTime);

        Vector3 actualVelocity = controller.velocity;
        float actualHorizontalSpeed = new Vector2(actualVelocity.x, actualVelocity.z).magnitude;
        IsMoving = actualHorizontalSpeed > 0.12f;
        IsRunning = IsMoving && wantsRun;

        // Do not consume stamina or emit footstep noise when the player is
        // only pushing against a wall or another solid obstacle.
        if (wantsRun && !IsMoving)
        {
            stamina = staminaBeforeMove;
            sprintExhausted = exhaustedBeforeMove;
        }

        EmitFootstepNoise();
        ApplyLook();
    }

    private void EmitFootstepNoise()
    {
        if (!IsMoving || !controller.isGrounded || Time.time < nextFootstepNoise) return;
        bool flooded = CurrentFloorIndex == 3;
        nextFootstepNoise = Time.time + (flooded
            ? (IsRunning ? 0.46f : 0.9f)
            : (IsRunning ? 0.34f : 0.72f));
        float noiseRadius = flooded
            ? (IsRunning ? 15f : 8f)
            : (IsRunning ? 13f : 6f);
        SilencePrototypeNoise.Emit(transform.position, noiseRadius);
        SilencePrototypeAudio.PlayFootstep(IsRunning, flooded);
    }

    private Vector2 ReadTouchMove()
    {
        touchMove = Vector2.zero;
        // Reserve only the actual HUD bands; leave enough vertical room for
        // comfortable thumb movement on short landscape phone screens.
        float safeBottom = SilencePrototypeHUD.TouchSafeBottom > 0f
            ? SilencePrototypeHUD.TouchSafeBottom
            : Mathf.Clamp(Screen.height * 0.22f, 72f, 180f);
        float safeTop = SilencePrototypeHUD.TouchSafeTop > 0f
            ? SilencePrototypeHUD.TouchSafeTop
            : Mathf.Clamp(Screen.height * 0.20f, 72f, 170f);

        if (Input.touchCount == 0)
        {
            moveFingerId = -1;
            return touchMove;
        }

        if (moveFingerId < 0)
        {
            foreach (Touch touch in Input.touches)
            {
                bool inMoveArea = touch.position.x < Screen.width * 0.48f &&
                                  touch.position.y > safeBottom &&
                                  touch.position.y < Screen.height - safeTop;
                if (inMoveArea && touch.phase == TouchPhase.Began)
                {
                    moveFingerId = touch.fingerId;
                    moveTouchOrigin = touch.position;
                    break;
                }
            }
        }

        if (moveFingerId < 0) return touchMove;

        foreach (Touch touch in Input.touches)
        {
            if (touch.fingerId != moveFingerId) continue;
            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
            {
                moveFingerId = -1;
                return Vector2.zero;
            }

            Vector2 delta = touch.position - moveTouchOrigin;
            touchMove = Vector2.ClampMagnitude(delta / 90f, 1f);
            return touchMove;
        }

        moveFingerId = -1;
        return touchMove;
    }

    private void ApplyLook()
    {
        // Normal FPS look uses a locked/hidden cursor. If the browser or
        // operating system refuses pointer lock, allow right-button drag look
        // so the player is never left unable to turn the camera.
        bool cursorCaptured = Cursor.lockState == CursorLockMode.Locked;
        bool dragLook = !cursorCaptured && Input.GetMouseButton(1);
        float mouseX = cursorCaptured || dragLook ? Input.GetAxisRaw("Mouse X") * 2.2f : 0f;
        float mouseY = cursorCaptured || dragLook ? Input.GetAxisRaw("Mouse Y") * 2.2f : 0f;
        float touchX = 0f;
        float touchY = 0f;

        foreach (Touch touch in Input.touches)
        {
            float safeBottom = SilencePrototypeHUD.TouchSafeBottom > 0f
                ? SilencePrototypeHUD.TouchSafeBottom
                : Mathf.Clamp(Screen.height * 0.22f, 72f, 180f);
            float safeTop = SilencePrototypeHUD.TouchSafeTop > 0f
                ? SilencePrototypeHUD.TouchSafeTop
                : Mathf.Clamp(Screen.height * 0.20f, 72f, 170f);
            bool outsideHud = touch.position.y > safeBottom && touch.position.y < Screen.height - safeTop;
            if (SilencePrototypeHUD.IsTouchOnInteractionButton(touch.position))
                continue;
            if (touch.position.x >= Screen.width * 0.48f && outsideHud && touch.phase == TouchPhase.Moved)
            {
                touchX += touch.deltaPosition.x * lookSensitivity;
                touchY += touch.deltaPosition.y * lookSensitivity;
            }
        }

        transform.Rotate(Vector3.up * (mouseX + touchX));
        pitch = Mathf.Clamp(pitch - mouseY - touchY, -82f, 82f);
        if (view != null) view.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }
}
