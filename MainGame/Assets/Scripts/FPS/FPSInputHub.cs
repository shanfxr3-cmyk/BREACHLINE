using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using GyroSensor = UnityEngine.InputSystem.Gyroscope;

namespace TacticalFPS
{
    /// <summary>
    /// Unified Input System hub for mobile touch controls, optional gyroscope aiming,
    /// desktop keyboard/mouse, gamepad, and deterministic benchmark sweep input.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class FPSInputHub : MonoBehaviour
    {
        public static FPSInputHub Instance { get; private set; }

        [Header("Sensitivity")]
        [SerializeField] private float touchLookSensitivity = 0.22f;
        [SerializeField] private float mouseLookSensitivity = 0.14f;
        [SerializeField] private float gyroSensitivity = 32f;
        [SerializeField] private bool invertY = false;

        public Vector2 MoveInput { get; private set; }
        public Vector2 LookDelta { get; private set; }
        public float LeanInput { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsAiming { get; private set; }
        public bool IsFiring { get; private set; }
        public bool GyroEnabled { get; private set; }

        public event Action OnFirePressed;
        public event Action OnReloadPressed;
        public event Action OnSwapWeaponPressed;
        public event Action OnToggleSuppressorPressed;
        public event Action OnInteractPressed;
        public event Action OnJumpPressed;

        private Vector2 _touchMove;
        private Vector2 _touchLookBuffer;
        private bool _touchSprint;
        private bool _touchCrouch;
        private bool _touchAim;
        private bool _touchFire;
        private float _touchLean;

        private bool _benchmarkActive;
        private Vector2 _benchmarkMove;
        private Vector2 _benchmarkLook;
        private bool _benchmarkAim;

        private const string PrefGyro = "TacticalFPS_GyroEnabled";

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            GyroEnabled = PlayerPrefs.GetInt(PrefGyro, 0) == 1;
            ApplyGyroDeviceState();
            EnsureUIInputModuleReady();
        }

        private void OnDisable()
        {
            ResetTransientTouch();
            if (GyroSensor.current != null && GyroSensor.current.enabled)
                InputSystem.DisableDevice(GyroSensor.current);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetTransientTouch();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) ResetTransientTouch();
        }

        private void ResetTransientTouch()
        {
            _touchMove = Vector2.zero;
            _touchLookBuffer = Vector2.zero;
            _touchFire = false;
            _touchLean = 0f;
            _touchSprint = false;
        }

        private void EnsureUIInputModuleReady()
        {
            var uiModule = FindFirstObjectByType<InputSystemUIInputModule>();
            if (uiModule == null || uiModule.actionsAsset != null) return;

            var asset = Resources.Load<InputActionAsset>("TacticalUI");
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<InputActionAsset>();
                var map = asset.AddActionMap("UI");
                var pt = map.AddAction("Point", InputActionType.PassThrough);
                pt.expectedControlType = "Vector2";
                pt.AddBinding("<Pointer>/position");
                pt.AddBinding("<Touchscreen>/touch*/position");

                var clk = map.AddAction("Click", InputActionType.PassThrough);
                clk.expectedControlType = "Button";
                clk.AddBinding("<Pointer>/press");
                clk.AddBinding("<Touchscreen>/touch*/press");

                var scr = map.AddAction("ScrollWheel", InputActionType.PassThrough, "<Mouse>/scroll");
                scr.expectedControlType = "Vector2";
                map.AddAction("MiddleClick", InputActionType.PassThrough, "<Mouse>/middleButton").expectedControlType = "Button";
                map.AddAction("RightClick", InputActionType.PassThrough, "<Mouse>/rightButton").expectedControlType = "Button";
                map.AddAction("Navigate", InputActionType.PassThrough, "<Gamepad>/dpad").expectedControlType = "Vector2";
                map.AddAction("Submit", InputActionType.Button, "*/{Submit}");
                map.AddAction("Cancel", InputActionType.Button, "*/{Cancel}");
            }

            uiModule.actionsAsset = asset;
            var uiMap = asset.FindActionMap("UI");
            if (uiMap != null)
            {
                try
                {
                    uiModule.point = InputActionReference.Create(uiMap.FindAction("Point"));
                    uiModule.leftClick = InputActionReference.Create(uiMap.FindAction("Click"));
                    uiModule.scrollWheel = InputActionReference.Create(uiMap.FindAction("ScrollWheel"));
                    uiModule.middleClick = InputActionReference.Create(uiMap.FindAction("MiddleClick"));
                    uiModule.rightClick = InputActionReference.Create(uiMap.FindAction("RightClick"));
                    uiModule.move = InputActionReference.Create(uiMap.FindAction("Navigate"));
                    uiModule.submit = InputActionReference.Create(uiMap.FindAction("Submit"));
                    uiModule.cancel = InputActionReference.Create(uiMap.FindAction("Cancel"));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[FPSInputHub] UI action reference binding fallback: {ex.Message}");
                }
            }
            asset.Enable();
        }

        private void Update()
        {
            if (_benchmarkActive)
            {
                MoveInput = _benchmarkMove;
                IsAiming = _benchmarkAim;
                IsFiring = false;
                IsSprinting = false;
                LeanInput = 0f;
                LookDelta = _benchmarkLook;
                _touchLookBuffer = Vector2.zero;
                return;
            }

            Vector2 kbMove = Vector2.zero;
            bool keySprint = false;
            bool keyAim = false;
            bool keyFireHeld = false;
            float keyLean = 0f;
            Vector2 mouseLook = Vector2.zero;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) kbMove.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) kbMove.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kbMove.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kbMove.x -= 1f;
                if (kbMove.sqrMagnitude > 1f) kbMove.Normalize();

                keySprint = kb.leftShiftKey.isPressed;
                if (kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame)
                    ToggleCrouch();
                if (kb.qKey.isPressed) keyLean -= 1f;
                if (kb.eKey.isPressed) keyLean += 1f;
                if (kb.rKey.wasPressedThisFrame) OnReloadPressed?.Invoke();
                if (kb.digit1Key.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame) OnSwapWeaponPressed?.Invoke();
                if (kb.tKey.wasPressedThisFrame) OnToggleSuppressorPressed?.Invoke();
                if (kb.fKey.wasPressedThisFrame) OnInteractPressed?.Invoke();
                if (kb.spaceKey.wasPressedThisFrame) OnJumpPressed?.Invoke();
            }

            bool allowMouse = !Application.isMobilePlatform || Cursor.lockState == CursorLockMode.Locked;
            var mouse = Mouse.current;
            if (allowMouse && mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                keyAim = mouse.rightButton.isPressed;
                keyFireHeld = mouse.leftButton.isPressed;
                if (mouse.leftButton.wasPressedThisFrame)
                    OnFirePressed?.Invoke();

                Vector2 d = mouse.delta.ReadValue();
                mouseLook = new Vector2(d.x * mouseLookSensitivity, d.y * mouseLookSensitivity);
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 ls = gp.leftStick.ReadValue();
                if (ls.sqrMagnitude > kbMove.sqrMagnitude) kbMove = ls;
                Vector2 rs = gp.rightStick.ReadValue();
                if (rs.sqrMagnitude > 0.01f) mouseLook += rs * (140f * Time.deltaTime);

                if (gp.leftTrigger.ReadValue() > 0.35f) keyAim = true;
                if (gp.rightTrigger.ReadValue() > 0.35f) keyFireHeld = true;
                if (gp.rightTrigger.wasPressedThisFrame) OnFirePressed?.Invoke();
                if (gp.buttonWest.wasPressedThisFrame) OnReloadPressed?.Invoke();
                if (gp.buttonNorth.wasPressedThisFrame) OnSwapWeaponPressed?.Invoke();
                if (gp.buttonEast.wasPressedThisFrame) ToggleCrouch();
                if (gp.buttonSouth.wasPressedThisFrame) OnJumpPressed?.Invoke();
                if (gp.leftShoulder.isPressed) keyLean -= 1f;
                if (gp.rightShoulder.isPressed) keyLean += 1f;
                if (gp.leftStickButton.isPressed) keySprint = true;
            }

            Vector2 gyroLook = Vector2.zero;
            if (GyroEnabled && GyroSensor.current != null && GyroSensor.current.enabled)
            {
                Vector3 angVel = GyroSensor.current.angularVelocity.ReadValue();
                // Phone held landscape: device Y angular velocity steers yaw, X steers pitch
                gyroLook.x = -angVel.y * gyroSensitivity * Time.deltaTime;
                gyroLook.y = angVel.x * gyroSensitivity * Time.deltaTime;
            }

            MoveInput = _touchMove.sqrMagnitude > 0.001f ? _touchMove : kbMove;
            IsAiming = _touchAim || keyAim;
            IsFiring = _touchFire || keyFireHeld;
            IsCrouching = _touchCrouch;
            if (IsCrouching) keySprint = false;
            IsSprinting = (_touchSprint || keySprint) && MoveInput.sqrMagnitude > 0.05f && !IsAiming && !IsFiring && !IsCrouching;
            LeanInput = Mathf.Abs(_touchLean) > 0.05f ? _touchLean : keyLean;

            Vector2 rawLook = (_touchLookBuffer * touchLookSensitivity) + mouseLook + gyroLook;
            if (invertY) rawLook.y = -rawLook.y;
            LookDelta = rawLook;
            _touchLookBuffer = Vector2.zero;
        }

        public void SetJoystickMove(Vector2 value) => _touchMove = Vector2.ClampMagnitude(value, 1f);
        public void AddTouchLookDelta(Vector2 pixelDelta) => _touchLookBuffer += pixelDelta;
        public void SetSprint(bool active) => _touchSprint = active;
        public void ToggleSprint() => _touchSprint = !_touchSprint;
        public void SetAim(bool active) => _touchAim = active;
        public void ToggleAim() => _touchAim = !_touchAim;
        public void SetCrouch(bool active) => _touchCrouch = active;
        public void ToggleCrouch() => _touchCrouch = !_touchCrouch;
        public void SetLean(float lean) => _touchLean = Mathf.Clamp(lean, -1f, 1f);
        public void TriggerReload() => OnReloadPressed?.Invoke();
        public void TriggerSwapWeapon() => OnSwapWeaponPressed?.Invoke();
        public void TriggerSuppressor() => OnToggleSuppressorPressed?.Invoke();
        public void TriggerInteract() => OnInteractPressed?.Invoke();
        public void TriggerJump() => OnJumpPressed?.Invoke();

        public void SetFire(bool firing)
        {
            if (firing && !_touchFire)
                OnFirePressed?.Invoke();
            _touchFire = firing;
        }

        public bool ToggleGyro()
        {
            GyroEnabled = !GyroEnabled;
            PlayerPrefs.SetInt(PrefGyro, GyroEnabled ? 1 : 0);
            PlayerPrefs.Save();
            ApplyGyroDeviceState();
            return GyroEnabled;
        }

        private void ApplyGyroDeviceState()
        {
            if (GyroSensor.current == null) return;
            if (GyroEnabled)
            {
                InputSystem.EnableDevice(GyroSensor.current);
                GyroSensor.current.samplingFrequency = 60f;
            }
            else if (GyroSensor.current.enabled)
            {
                InputSystem.DisableDevice(GyroSensor.current);
            }
        }

        public void SetBenchmarkInput(bool active, Vector2 move, Vector2 lookDelta, bool aiming)
        {
            _benchmarkActive = active;
            _benchmarkMove = Vector2.ClampMagnitude(move, 1f);
            _benchmarkLook = lookDelta;
            _benchmarkAim = aiming;
        }
    }
}
