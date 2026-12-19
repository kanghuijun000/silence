using UnityEngine;

/// <summary>
/// Shared first-person movement. Left-side touch controls move; right-side touch drag looks.
/// Keyboard and mouse remain available in the Windows Editor/build.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class SilencePrototypePlayerController : MonoBehaviour
{
    [SerializeField] private float walkSpeed = 3.2f;
    [SerializeField] private float runSpeed = 5.1f;
    [SerializeField] private float lookSensitivity = 0.12f;
    [SerializeField] private float gravity = -18f;

    private CharacterController controller;
    private Transform view;
    private float pitch;
    private float verticalVelocity;
    private Vector2 touchMove;
    private float nextFootstepNoise;
    private bool mobileRunEnabled;

    public bool IsMoving { get; private set; }
    public bool IsRunning { get; private set; }

    public void SetMobileRun(bool enabled) => mobileRunEnabled = enabled;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        var camera = GetComponentInChildren<Camera>();
        if (camera != null) view = camera.transform;
        if (Application.isEditor || Application.platform == RuntimePlatform.WindowsPlayer)
            Cursor.lockState = CursorLockMode.Locked;
    }

    private void Update()
    {
        Vector2 move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        move += ReadTouchMove();
        move = Vector2.ClampMagnitude(move, 1f);

        IsMoving = move.sqrMagnitude > 0.04f;
        IsRunning = IsMoving && (Input.GetKey(KeyCode.LeftShift) || mobileRunEnabled);
        float speed = IsRunning ? runSpeed : walkSpeed;
        Vector3 horizontal = transform.right * move.x + transform.forward * move.y;

        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;
        controller.Move((horizontal * speed + Vector3.up * verticalVelocity) * Time.deltaTime);

        EmitFootstepNoise();
        ApplyLook();
    }

    private void EmitFootstepNoise()
    {
        if (!IsMoving || !controller.isGrounded || Time.time < nextFootstepNoise) return;
        nextFootstepNoise = Time.time + (IsRunning ? 0.48f : 0.82f);
        SilencePrototypeNoise.Emit(transform.position, IsRunning ? 13f : 6f);
    }

    private Vector2 ReadTouchMove()
    {
        touchMove = Vector2.zero;
        if (Input.touchCount == 0) return touchMove;

        foreach (Touch touch in Input.touches)
        {
            if (touch.position.x < Screen.width * 0.48f && touch.position.y > 150f && touch.position.y < Screen.height - 150f)
            {
                Vector2 normalized = new Vector2(
                    (touch.position.x - Screen.width * 0.22f) / (Screen.width * 0.18f),
                    (touch.position.y - Screen.height * 0.22f) / (Screen.height * 0.18f));
                touchMove = Vector2.ClampMagnitude(normalized, 1f);
            }
        }
        return touchMove;
    }

    private void ApplyLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * 2.2f;
        float mouseY = Input.GetAxis("Mouse Y") * 2.2f;
        float touchX = 0f;
        float touchY = 0f;

        foreach (Touch touch in Input.touches)
        {
            if (touch.position.x >= Screen.width * 0.48f && touch.phase == TouchPhase.Moved)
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
