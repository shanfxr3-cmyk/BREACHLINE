using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using GyroSensor = UnityEngine.InputSystem.Gyroscope;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace TacticalFPS
{
    public enum ActiveInputMode { Touch = 0, Gamepad = 1, KeyboardMouse = 2 }

    public enum ControllerProtocol
    {
        None,
        XInputXbox,
        PlayStationDualSense,
        PlayStationDualShock,
        NintendoSwitch,
        LegacyHID
    }

    /// <summary>
    /// Event-driven Adaptive Multi-Input & Hardware Device Bridge:
    /// Priority: 1. Keyboard & Mouse (USB OTG / BT / Desktop) -> 2. Gamepad / Legacy HID -> 3. Touch Screen.
    /// Zero-latency physical input detection with 3.0s touch return and instant disconnect fallback.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class FPSInputHub : MonoBehaviour
    {
        public static FPSInputHub Instance { get; private set; }

        private const string PrefGyro = "TacticalFPS_GyroEnabled";
        private const float TouchReturnIdleSeconds = 3.0f;

        [Header("Sensitivity")]
        [SerializeField] private float touchLookSensitivity = 0.22f;
        [SerializeField] private float mouseLookSensitivity = 0.14f;
        [SerializeField] private float gamepadLookSpeedDeg = 165f;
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

        public ActiveInputMode CurrentMode { get; private set; } = ActiveInputMode.Touch;
        public ControllerProtocol ActiveProtocol { get; private set; } = ControllerProtocol.None;
        public bool HasKeyboardMouseConnected { get; private set; }
        public bool HasControllerConnected { get; private set; }
        public bool HasTouchscreenConnected { get; private set; }
        public string ActiveTransportBadge { get; private set; } = "MOBILE TOUCH";

        public event Action OnFirePressed;
        public event Action OnReloadPressed;
        public event Action OnSwapWeaponPressed;
        public event Action<int> OnSelectWeaponIndex;
        public event Action OnToggleSuppressorPressed;
        public event Action OnInteractPressed;
        public event Action OnJumpPressed;
        public event Action OnInspectPressed;
        public event Action OnGrenadePressed;
        public event Action OnPausePressed;
        public event Action<ActiveInputMode> OnInputModeChanged;
        public event Action OnHardwareTopologyChanged;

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

        private float _lastPhysicalInputTime = -10f;
        private float _lastTouchEventTime = -10f;
        private float _nextScrollSwapTime;
        private bool _cursorUnlockedForUI;
        private bool _prevGpFire;
        private bool _prevLegacyFire;
        private bool _autoSprint;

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
            RefreshConnectedDevices(initial: true);
        }

        private void OnEnable()
        {
            InputSystem.onDeviceChange += HandleDeviceChange;
            RefreshConnectedDevices(initial: false);
        }

        private void OnDisable()
        {
            InputSystem.onDeviceChange -= HandleDeviceChange;
            ResetTransientTouch();
            if (GyroSensor.current != null && GyroSensor.current.enabled)
                InputSystem.DisableDevice(GyroSensor.current);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetTransientTouch();
            else SyncCursorLock();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) ResetTransientTouch();
        }

        private void HandleDeviceChange(InputDevice device, InputDeviceChange change)
        {
            switch (change)
            {
                case InputDeviceChange.Added:
                case InputDeviceChange.Removed:
                case InputDeviceChange.Disconnected:
                case InputDeviceChange.Reconnected:
                case InputDeviceChange.Enabled:
                case InputDeviceChange.Disabled:
                    RefreshConnectedDevices(initial: false);
                    break;
            }
        }

        private void RefreshConnectedDevices(bool initial)
        {
            bool kb = false, mouse = false, pad = false, joy = false, touch = false;
            ControllerProtocol proto = ControllerProtocol.None;
            bool likelyBt = false, likelyUsb = false;

            var devs = InputSystem.devices;
            for (int i = 0; i < devs.Count; i++)
            {
                InputDevice d = devs[i];
                if (d == null || !d.enabled) continue;

                string prodDesc = ((d.description.interfaceName ?? "") + " " + (d.description.product ?? "") + " " + (d.description.manufacturer ?? "")).ToLowerInvariant();
                string fullDesc = ((d.layout ?? "") + " " + prodDesc).ToLowerInvariant();
                if (fullDesc.Contains("bluetooth") || fullDesc.Contains("wireless")) likelyBt = true;
                if (fullDesc.Contains("usb") || fullDesc.Contains("rawinput")) likelyUsb = true;

                bool blockedMobileKernelDev = Application.isMobilePlatform &&
                    (prodDesc.Contains("gpio") || prodDesc.Contains("sec_") || prodDesc.Contains("pmic") ||
                     prodDesc.Contains("qpnp") || prodDesc.Contains("virtual") || prodDesc.Contains("pwrkey") ||
                     prodDesc.Contains("touch") || prodDesc.Contains("stylus") || prodDesc.Contains("e-pen") ||
                     prodDesc.Contains("haptic") || prodDesc.Contains("sensor") || prodDesc.Contains("uinput") ||
                     prodDesc.Contains("android"));
                bool explicitExternalTransport = prodDesc.Contains("usb") || prodDesc.Contains("bluetooth") ||
                    prodDesc.Contains("logitech") || prodDesc.Contains("razer") || prodDesc.Contains("corsair") ||
                    prodDesc.Contains("keychron") || prodDesc.Contains("steelseries");

                if (d is Keyboard)
                {
                    if (!Application.isMobilePlatform || (!blockedMobileKernelDev && explicitExternalTransport))
                        kb = true;
                }
                else if (d is Mouse)
                {
                    // Never check d.layout ("Mouse") on mobile; Android exposes virtual pointer devices
                    if (!Application.isMobilePlatform || (!blockedMobileKernelDev && explicitExternalTransport))
                        mouse = true;
                }
                else if (d is Gamepad gp)
                {
                    pad = true;
                    proto = ClassifyController(gp);
                }
                else if (d is Joystick)
                {
                    joy = true;
                    if (proto == ControllerProtocol.None) proto = ControllerProtocol.LegacyHID;
                }
                else if (d is Touchscreen)
                {
                    touch = true;
                }
            }

            HasKeyboardMouseConnected = kb || mouse;
            HasControllerConnected = pad || joy;
            HasTouchscreenConnected = touch || Touchscreen.current != null || Application.isMobilePlatform;
            ActiveProtocol = proto;

            if (HasKeyboardMouseConnected && HasControllerConnected)
                ActiveTransportBadge = likelyBt ? "USB-C OTG + BLUETOOTH" : "USB-C OTG / HUB";
            else if (HasKeyboardMouseConnected)
                ActiveTransportBadge = likelyBt ? "BLUETOOTH KBM" : "USB OTG KBM";
            else if (HasControllerConnected)
                ActiveTransportBadge = likelyBt ? "BLUETOOTH GAMEPAD" : (likelyUsb ? "USB / DONGLE GAMEPAD" : "GAMEPAD");
            else
                ActiveTransportBadge = "MOBILE TOUCH";

            // Immediate disconnect recovery: fall back down the priority chain cleanly
            if (CurrentMode == ActiveInputMode.KeyboardMouse && !HasKeyboardMouseConnected)
            {
                ResetPhysicalTransientStates();
                SetActiveMode(HasControllerConnected ? ActiveInputMode.Gamepad : ActiveInputMode.Touch);
            }
            else if (CurrentMode == ActiveInputMode.Gamepad && !HasControllerConnected)
            {
                ResetPhysicalTransientStates();
                SetActiveMode(HasKeyboardMouseConnected && !Application.isMobilePlatform ? ActiveInputMode.KeyboardMouse : ActiveInputMode.Touch);
            }
            else if (initial && !HasTouchscreenConnected)
            {
                SetActiveMode(HasKeyboardMouseConnected ? ActiveInputMode.KeyboardMouse : (HasControllerConnected ? ActiveInputMode.Gamepad : ActiveInputMode.Touch));
            }

            OnHardwareTopologyChanged?.Invoke();
        }

        private static ControllerProtocol ClassifyController(Gamepad gp)
        {
            string desc = ((gp.layout ?? "") + " " + (gp.description.interfaceName ?? "") + " " + (gp.description.product ?? "") + " " + (gp.description.manufacturer ?? "")).ToLowerInvariant();
            if (desc.Contains("dualsense") || desc.Contains("ps5")) return ControllerProtocol.PlayStationDualSense;
            if (desc.Contains("dualshock") || desc.Contains("ps4") || desc.Contains("sony")) return ControllerProtocol.PlayStationDualShock;
            if (desc.Contains("switch") || desc.Contains("nintendo") || desc.Contains("pro controller") || desc.Contains("joy-con")) return ControllerProtocol.NintendoSwitch;
            if (desc.Contains("xinput") || desc.Contains("xbox")) return ControllerProtocol.XInputXbox;
            return ControllerProtocol.LegacyHID;
        }

        private void ResetPhysicalTransientStates()
        {
            _prevGpFire = false;
            _prevLegacyFire = false;
            IsFiring = _touchFire;
            IsAiming = _touchAim;
            LeanInput = _touchLean;
        }

        private void ResetTransientTouch()
        {
            _touchMove = Vector2.zero;
            _touchLookBuffer = Vector2.zero;
            _touchFire = false;
            _touchLean = 0f;
            _touchSprint = false;
        }

        public void NotifyTouchActivity()
        {
            _lastTouchEventTime = Time.unscaledTime;
            if (CurrentMode != ActiveInputMode.Touch && (Time.unscaledTime - _lastPhysicalInputTime) >= TouchReturnIdleSeconds)
                SetActiveMode(ActiveInputMode.Touch);
        }

        public void SetCursorUnlockedForUI(bool unlocked)
        {
            _cursorUnlockedForUI = unlocked;
            SyncCursorLock();
        }

        private void SetActiveMode(ActiveInputMode mode)
        {
            if (CurrentMode == mode) return;
            CurrentMode = mode;
            SyncCursorLock();
            OnInputModeChanged?.Invoke(mode);
        }

        private void SyncCursorLock()
        {
            bool lockKbm = CurrentMode == ActiveInputMode.KeyboardMouse && !_cursorUnlockedForUI;
            Cursor.lockState = lockKbm ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockKbm;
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

            bool kbmEventThisFrame = false;
            bool padEventThisFrame = false;

            Vector2 kbMove = Vector2.zero;
            bool keySprint = false;
            bool keyAim = false;
            bool keyFireHeld = false;
            float keyLean = 0f;
            Vector2 mouseLook = Vector2.zero;

            var kb = Keyboard.current;
            if (kb != null)
            {
                // Do not treat kb.anyKey on Android as KBM (volume/power/back keys trigger anyKey)
                if (!Application.isMobilePlatform && kb.anyKey.wasPressedThisFrame)
                    kbmEventThisFrame = true;

                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) kbMove.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) kbMove.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kbMove.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kbMove.x -= 1f;
                if (kbMove.sqrMagnitude > 0.01f)
                {
                    if (kbMove.sqrMagnitude > 1f) kbMove.Normalize();
                    kbmEventThisFrame = true;
                }

                keySprint = kb.leftShiftKey.isPressed;
                if (keySprint) kbmEventThisFrame = true;
                if (kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame) { ToggleCrouch(); kbmEventThisFrame = true; }
                if (kb.qKey.isPressed) { keyLean -= 1f; kbmEventThisFrame = true; }
                if (kb.eKey.isPressed) { keyLean += 1f; kbmEventThisFrame = true; }
                if (kb.rKey.wasPressedThisFrame) { OnReloadPressed?.Invoke(); kbmEventThisFrame = true; }
                if (kb.tabKey.wasPressedThisFrame) { OnSwapWeaponPressed?.Invoke(); kbmEventThisFrame = true; }
                if (kb.digit1Key.wasPressedThisFrame) { OnSelectWeaponIndex?.Invoke(0); kbmEventThisFrame = true; }
                if (kb.digit2Key.wasPressedThisFrame) { OnSelectWeaponIndex?.Invoke(1); kbmEventThisFrame = true; }
                if (kb.digit3Key.wasPressedThisFrame) { OnSelectWeaponIndex?.Invoke(2); kbmEventThisFrame = true; }
                if (kb.digit4Key.wasPressedThisFrame) { OnSelectWeaponIndex?.Invoke(3); kbmEventThisFrame = true; }
                if (kb.digit5Key.wasPressedThisFrame) { OnSelectWeaponIndex?.Invoke(4); kbmEventThisFrame = true; }
                if (kb.tKey.wasPressedThisFrame) { OnToggleSuppressorPressed?.Invoke(); kbmEventThisFrame = true; }
                if (kb.vKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame) { OnInspectPressed?.Invoke(); kbmEventThisFrame = true; }
                if (kb.gKey.wasPressedThisFrame) { OnGrenadePressed?.Invoke(); kbmEventThisFrame = true; }
                if (kb.fKey.wasPressedThisFrame) { OnInteractPressed?.Invoke(); kbmEventThisFrame = true; }
                if (kb.spaceKey.wasPressedThisFrame) { OnJumpPressed?.Invoke(); kbmEventThisFrame = true; }
                if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)
                {
                    OnPausePressed?.Invoke();
                    if (!Application.isMobilePlatform) kbmEventThisFrame = true;
                }
            }

            bool touchActiveRecently = HasActiveTouchNow() || (Time.unscaledTime - _lastTouchEventTime) < 0.35f;
            var mouse = Mouse.current;
            if (mouse != null && (!Application.isMobilePlatform || !touchActiveRecently))
            {
                Vector2 md = mouse.delta.ReadValue();
                float scrollY = mouse.scroll.ReadValue().y;
                bool mouseClicked = mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame;
                if (md.sqrMagnitude > 2.2f || mouseClicked || Mathf.Abs(scrollY) > 0.5f)
                    kbmEventThisFrame = true;

                bool allowLook = !_cursorUnlockedForUI && (!Application.isMobilePlatform || Cursor.lockState == CursorLockMode.Locked || CurrentMode == ActiveInputMode.KeyboardMouse);
                if (allowLook)
                {
                    keyAim = mouse.rightButton.isPressed;
                    keyFireHeld = mouse.leftButton.isPressed;
                    if (mouse.leftButton.wasPressedThisFrame) OnFirePressed?.Invoke();
                    mouseLook = new Vector2(md.x * mouseLookSensitivity, md.y * mouseLookSensitivity);

                    if (Mathf.Abs(scrollY) > 0.5f && Time.unscaledTime >= _nextScrollSwapTime)
                    {
                        _nextScrollSwapTime = Time.unscaledTime + 0.14f;
                        OnSwapWeaponPressed?.Invoke();
                    }
                }
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 ls = gp.leftStick.ReadValue();
                Vector2 rs = gp.rightStick.ReadValue();
                float lt = gp.leftTrigger.ReadValue();
                float rt = gp.rightTrigger.ReadValue();

                if (ls.sqrMagnitude > 0.03f || rs.sqrMagnitude > 0.03f || lt > 0.2f || rt > 0.2f ||
                    gp.aButton.wasPressedThisFrame || gp.bButton.wasPressedThisFrame ||
                    gp.xButton.wasPressedThisFrame || gp.yButton.wasPressedThisFrame ||
                    gp.leftShoulder.wasPressedThisFrame || gp.rightShoulder.wasPressedThisFrame ||
                    gp.dpad.up.wasPressedThisFrame || gp.dpad.down.wasPressedThisFrame)
                {
                    padEventThisFrame = true;
                }

                if (ls.magnitude > 0.12f && ls.sqrMagnitude > kbMove.sqrMagnitude)
                    kbMove = ls;
                if (rs.magnitude > 0.12f)
                {
                    Vector2 curved = rs.normalized * Mathf.Pow(rs.magnitude, 1.35f);
                    mouseLook += curved * (gamepadLookSpeedDeg * Time.deltaTime);
                }

                if (lt > 0.35f) keyAim = true;
                bool gpFireNow = rt > 0.35f;
                if (gpFireNow) keyFireHeld = true;
                if (gpFireNow && !_prevGpFire) OnFirePressed?.Invoke();
                _prevGpFire = gpFireNow;

                if (gp.buttonWest.wasPressedThisFrame) OnReloadPressed?.Invoke();
                if (gp.buttonNorth.wasPressedThisFrame) OnInteractPressed?.Invoke();
                if (gp.dpad.up.wasPressedThisFrame) OnSwapWeaponPressed?.Invoke();
                if (gp.dpad.down.wasPressedThisFrame) OnToggleSuppressorPressed?.Invoke();
                if (gp.dpad.right.wasPressedThisFrame) OnGrenadePressed?.Invoke();
                if (gp.buttonEast.wasPressedThisFrame) ToggleCrouch();
                if (gp.buttonSouth.wasPressedThisFrame) OnJumpPressed?.Invoke();
                if (gp.leftShoulder.isPressed) keyLean -= 1f;
                if (gp.rightShoulder.isPressed) keyLean += 1f;
                if (gp.leftStickButton.isPressed) keySprint = true;
                if (gp.startButton.wasPressedThisFrame) { OnPausePressed?.Invoke(); padEventThisFrame = true; }
            }
            else if (Joystick.current != null)
            {
                var joy = Joystick.current;
                Vector2 ls = joy.stick != null ? joy.stick.ReadValue() : Vector2.zero;
                bool trig = joy.trigger != null && joy.trigger.isPressed;
                if (ls.sqrMagnitude > 0.04f || trig) padEventThisFrame = true;
                if (ls.magnitude > 0.14f && ls.sqrMagnitude > kbMove.sqrMagnitude) kbMove = ls;
                if (trig) keyFireHeld = true;
                if (trig && !_prevLegacyFire) OnFirePressed?.Invoke();
                _prevLegacyFire = trig;
            }

            // Priority 1: KBM -> Priority 2: Gamepad -> Priority 3: Touch (on 3.0s physical idle + touch activity)
            if (kbmEventThisFrame)
            {
                _lastPhysicalInputTime = Time.unscaledTime;
                if (!HasKeyboardMouseConnected)
                {
                    HasKeyboardMouseConnected = true;
                    ActiveTransportBadge = HasControllerConnected ? "USB-C OTG / HUB" : "USB OTG KBM";
                    OnHardwareTopologyChanged?.Invoke();
                }
                SetActiveMode(ActiveInputMode.KeyboardMouse);
            }
            else if (padEventThisFrame)
            {
                _lastPhysicalInputTime = Time.unscaledTime;
                if (CurrentMode != ActiveInputMode.KeyboardMouse)
                    SetActiveMode(ActiveInputMode.Gamepad);
            }
            else if (CurrentMode != ActiveInputMode.Touch)
            {
                bool activeTouchNow = HasActiveTouchNow();
                if (activeTouchNow) _lastTouchEventTime = Time.unscaledTime;
                if ((Time.unscaledTime - _lastPhysicalInputTime) >= TouchReturnIdleSeconds &&
                    (activeTouchNow || (_lastTouchEventTime > _lastPhysicalInputTime)))
                {
                    SetActiveMode(ActiveInputMode.Touch);
                }
            }

            Vector2 gyroLook = Vector2.zero;
            if (GyroEnabled && CurrentMode == ActiveInputMode.Touch && GyroSensor.current != null && GyroSensor.current.enabled)
            {
                Vector3 angVel = GyroSensor.current.angularVelocity.ReadValue();
                gyroLook.x = -angVel.y * gyroSensitivity * Time.deltaTime;
                gyroLook.y = angVel.x * gyroSensitivity * Time.deltaTime;
            }

            MoveInput = _touchMove.sqrMagnitude > 0.001f ? _touchMove : kbMove;
            IsAiming = _touchAim || keyAim;
            IsFiring = _touchFire || keyFireHeld;
            IsCrouching = _touchCrouch;
            if (IsCrouching) keySprint = false;
            bool autoSprinting = _autoSprint && MoveInput.y > 0.88f && Mathf.Abs(MoveInput.x) < 0.45f;
            IsSprinting = (_touchSprint || keySprint || autoSprinting) && MoveInput.sqrMagnitude > 0.05f && !IsAiming && !IsFiring && !IsCrouching;
            LeanInput = Mathf.Abs(_touchLean) > 0.05f ? _touchLean : keyLean;

            Vector2 rawLook = (_touchLookBuffer * touchLookSensitivity) + mouseLook + gyroLook;
            if (invertY) rawLook.y = -rawLook.y;
            LookDelta = rawLook;
            _touchLookBuffer = Vector2.zero;
        }

        private static bool HasActiveTouchNow()
        {
            Touchscreen ts = Touchscreen.current;
            if (ts == null) return false;
            var touches = ts.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                TouchPhase p = touches[i].phase.ReadValue();
                if (p != TouchPhase.None && p != TouchPhase.Ended && p != TouchPhase.Canceled)
                    return true;
            }
            return false;
        }

        public string GetPromptTag(string action)
        {
            if (CurrentMode == ActiveInputMode.KeyboardMouse)
            {
                switch (action)
                {
                    case "fire": return "[L-CLICK] FIRE";
                    case "reload": return "[R] RELOAD";
                    case "interact": return "[F] INTERACT";
                    case "ads": return "[R-CLICK] ADS";
                    default: return "";
                }
            }

            if (CurrentMode == ActiveInputMode.Gamepad)
            {
                bool ps = ActiveProtocol == ControllerProtocol.PlayStationDualSense || ActiveProtocol == ControllerProtocol.PlayStationDualShock;
                switch (action)
                {
                    case "fire": return ps ? "[R2] FIRE" : "[RT] FIRE";
                    case "reload": return ps ? "(□) RELOAD" : "(X) RELOAD";
                    case "interact": return ps ? "(△) INTERACT" : "(Y) INTERACT";
                    case "ads": return ps ? "[L2] ADS" : "[LT] ADS";
                    default: return "";
                }
            }

            return "";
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
        public void TriggerInspect() => OnInspectPressed?.Invoke();
        public void TriggerGrenade() => OnGrenadePressed?.Invoke();

        public void SetFire(bool firing)
        {
            if (firing && !_touchFire)
                OnFirePressed?.Invoke();
            _touchFire = firing;
        }

        public void ApplyControlSettings(
            float touchSens,
            float mouseSens,
            float gamepadSpeed,
            bool gyroEnabled,
            float gyroSens,
            bool invertLookY,
            bool autoSprint)
        {
            touchLookSensitivity = Mathf.Clamp(touchSens, 0.08f, 0.65f);
            mouseLookSensitivity = Mathf.Clamp(mouseSens, 0.04f, 0.50f);
            gamepadLookSpeedDeg = Mathf.Clamp(gamepadSpeed, 60f, 340f);
            gyroSensitivity = Mathf.Clamp(gyroSens, 8f, 70f);
            invertY = invertLookY;
            _autoSprint = autoSprint;
            if (GyroEnabled != gyroEnabled)
            {
                GyroEnabled = gyroEnabled;
                PlayerPrefs.SetInt(PrefGyro, GyroEnabled ? 1 : 0);
                ApplyGyroDeviceState();
            }
        }

        public bool ToggleGyro()
        {
            GyroEnabled = !GyroEnabled;
            PlayerPrefs.SetInt(PrefGyro, GyroEnabled ? 1 : 0);
            PlayerPrefs.Save();
            ApplyGyroDeviceState();
            if (GameSettingsManager.Instance != null && GameSettingsManager.Instance.GyroEnabled != GyroEnabled)
                GameSettingsManager.Instance.SetGyroEnabled(GyroEnabled);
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
