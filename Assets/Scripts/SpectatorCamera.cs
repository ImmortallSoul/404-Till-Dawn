using UnityEngine;

/// <summary>
/// Вільна камера спостерігача: політ WASD + мишка/правий стік, режим
/// обертання навколо гравця (F9) і необов'язкове світло камери (F6).
/// </summary>
public sealed class SpectatorCamera : MonoBehaviour
{
    [SerializeField] float baseSpeed = 12f;
    [SerializeField] float boostMultiplier = 3.5f;
    [SerializeField] float mouseSensitivity = 2.4f;
    [SerializeField] float gamepadSensitivity = 130f;
    [SerializeField] float followDistance = 7f;

    Transform _player;
    bool _following;
    bool _snapFollow;
    float _yaw = 18f;
    float _pitch = 9f;
    bool _cursorLocked = true;
    bool _invertY;

    bool _gamepadChecked;
    bool _gamepadLook;

    Light _cameraLight;
    bool _lightEnabled;

    public bool Following { get { return _following; } }
    public bool LightEnabled { get { return _lightEnabled; } }
    public bool CursorLocked { get { return _cursorLocked; } }

    public void Initialize()
    {
        _invertY = PrototypeSettings.Get(PrototypeSettings.InvertY, false);
        ResetView();
        ApplyCursor(true);

        var lightObject = new GameObject("SpectatorCameraLight");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = new Vector3(0f, 0f, 0.15f);
        _cameraLight = lightObject.AddComponent<Light>();
        _cameraLight.type = LightType.Spot;
        _cameraLight.spotAngle = 58f;
        _cameraLight.innerSpotAngle = 22f;
        _cameraLight.color = new Color(1f, 0.9f, 0.76f);
        _cameraLight.range = 38f;
        _cameraLight.intensity = 2.4f;
        _cameraLight.shadows = LightShadows.None;
        _cameraLight.enabled = false;
    }

    public void SetPlayer(Transform player)
    {
        _player = player;
        if (player == null)
            _following = false;
    }

    public void ResetView()
    {
        _following = false;
        _yaw = 18f;
        _pitch = 9f;
        transform.position = new Vector3(0f, 14f, -34f);
        transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
    }

    void Update()
    {
        HandleCursor();
        float dt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);

        if (Input.GetKeyDown(KeyCode.F9) || Input.GetKeyDown(KeyCode.JoystickButton0))
            ToggleFollow();
        if (Input.GetKeyDown(KeyCode.F6))
            ToggleLight();
        if (Input.GetKeyDown(KeyCode.F8))
            ResetView();

        if (_cursorLocked)
            Look(dt);

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.001f && _following)
            followDistance = Mathf.Clamp(followDistance - scroll * 8f, 2.5f, 26f);

        if (_following && _player != null)
            UpdateFollow(dt);
        else
            UpdateFree(dt);

        ClampPosition();
    }

    void Look(float dt)
    {
        float lookX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float lookY = Input.GetAxis("Mouse Y") * mouseSensitivity;
        if (_invertY)
            lookY = -lookY;

        float padX, padY;
        if (TryGamepadLook(out padX, out padY))
        {
            lookX += padX * gamepadSensitivity * dt;
            lookY += padY * gamepadSensitivity * dt;
        }

        _yaw += lookX;
        _pitch = Mathf.Clamp(_pitch - lookY, -82f, 82f);
    }

    void UpdateFree(float dt)
    {
        transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);

        float x = Input.GetAxisRaw("Horizontal");
        float z = Input.GetAxisRaw("Vertical");
        float y = 0f;
        if (Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.JoystickButton4))
            y += 1f;
        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.JoystickButton5))
            y -= 1f;

        Vector3 input = new Vector3(x, 0f, z);
        if (input.sqrMagnitude > 1f)
            input.Normalize();

        Vector3 move = transform.right * input.x + transform.forward * input.z + Vector3.up * y;
        if (move.sqrMagnitude > 1f)
            move.Normalize();

        bool boost = Input.GetKey(KeyCode.LeftShift);
        transform.position += move * (baseSpeed * (boost ? boostMultiplier : 1f) * dt);
    }

    void UpdateFollow(float dt)
    {
        Vector3 focus = _player.position + Vector3.up * 1.15f;
        Quaternion orbit = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 desired = focus - orbit * Vector3.forward * followDistance;
        desired.y = Mathf.Max(0.7f, desired.y);

        float moveBlend = _snapFollow ? 1f : 1f - Mathf.Exp(-8f * dt);
        transform.position = Vector3.Lerp(transform.position, desired, moveBlend);

        Vector3 direction = focus - transform.position;
        if (direction.sqrMagnitude < 0.0001f)
            direction = orbit * Vector3.forward;
        transform.rotation = Quaternion.Slerp(transform.rotation,
            Quaternion.LookRotation(direction, Vector3.up), 1f - Mathf.Exp(-12f * dt));

        _snapFollow = false;
    }

    void ToggleFollow()
    {
        if (_player == null)
        {
            _following = false;
            return;
        }

        _following = !_following;
        if (_following)
        {
            followDistance = Mathf.Clamp(followDistance, 3f, 16f);
            _snapFollow = true;
        }
    }

    void ToggleLight()
    {
        _lightEnabled = !_lightEnabled;
        if (_cameraLight != null)
            _cameraLight.enabled = _lightEnabled;
    }

    void ClampPosition()
    {
        float limit = ArenaBuilder.WalkLimit + 8f;
        Vector3 p = transform.position;
        p.x = Mathf.Clamp(p.x, -limit, limit);
        p.z = Mathf.Clamp(p.z, -limit, limit);
        p.y = Mathf.Clamp(p.y, 0.5f, 120f);
        transform.position = p;
    }

    bool TryGamepadLook(out float x, out float y)
    {
        x = 0f;
        y = 0f;
        if (_gamepadChecked && !_gamepadLook)
            return false;

        try
        {
            x = Input.GetAxisRaw("Look X");
            y = Input.GetAxisRaw("Look Y");
            _gamepadChecked = true;
            _gamepadLook = true;
            return true;
        }
        catch (System.ArgumentException)
        {
            _gamepadChecked = true;
            _gamepadLook = false;
            return false;
        }
    }

    void HandleCursor()
    {
        if (Input.GetKeyDown(KeyCode.Escape) && !EscapeModifierHeld())
        {
            _cursorLocked = !_cursorLocked;
            ApplyCursor(_cursorLocked);
        }

        if (!_cursorLocked && Input.GetMouseButtonDown(0))
        {
            _cursorLocked = true;
            ApplyCursor(true);
        }
    }

    static bool EscapeModifierHeld()
    {
        return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
               Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
    }

    static void ApplyCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
