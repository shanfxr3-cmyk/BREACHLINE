using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace GTA.Mobile
{
    /// <summary>
    /// Unified input hub bridging GTA mobile touch HUD controls and desktop/gamepad InputSystem fallback.
    /// Executes first (-100) so character, camera, and weapon consume fresh per-frame input cleanly.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GTAInputManager : MonoBehaviour
    {
        public static GTAInputManager Instance { get; private set; }

        [Header("Sensitivity")]
        [SerializeField] private float touchLookSensitivity = 0.22f;
        [SerializeField] private float mouseLookSensitivity = 0.14f;
        [SerializeField] private bool invertY = false;

        public Vector2 MoveInput { get; private set; }
        public Vector2 LookDelta { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsAiming { get; private set; }
        public bool IsFiring { get; private set; }

        public event Action OnJumpPressed;
        public event Action OnFirePressed;

        private Vector2 _touchMove;
        private Vector2 _touchLookBuffer;
        private bool _touchSprint;
        private bool _touchAim;
        private bool _touchFire;
        private bool _benchmarkActive;
        private Vector2 _benchmarkMove;
        private Vector2 _benchmarkLook;
        private bool _benchmarkAim;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            EnsureUIInputModuleReady();
        }

        private void Start()
        {
            EnsureUIInputModuleReady();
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
                    Debug.LogWarning($"[GTAInputManager] UI action reference binding fallback: {ex.Message}");
                }
            }
            asset.Enable();
        }

        private void Update()
        {
            Vector2 keyboardMove = Vector2.zero;
            bool keySprint = false;
            bool keyAim = false;
            bool keyFireHeld = false;
            Vector2 mouseLook = Vector2.zero;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) keyboardMove.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) keyboardMove.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) keyboardMove.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) keyboardMove.x -= 1f;

                if (keyboardMove.sqrMagnitude > 1f)
                    keyboardMove.Normalize();

                keySprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                if (kb.spaceKey.wasPressedThisFrame)
                    OnJumpPressed?.Invoke();
            }

            // Guard desktop mouse polling so mobile touchscreens do not spoof mouse fire/aim events
            bool allowMouseInput = !Application.isMobilePlatform || Cursor.lockState == CursorLockMode.Locked;
            var mouse = Mouse.current;
            if (allowMouseInput && mouse != null)
            {
                keyAim = mouse.rightButton.isPressed;
                keyFireHeld = mouse.leftButton.isPressed;
                if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked)
                    OnFirePressed?.Invoke();

                if (Cursor.lockState == CursorLockMode.Locked || mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    mouseLook = new Vector2(delta.x * mouseLookSensitivity, delta.y * mouseLookSensitivity);
                }
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 ls = gp.leftStick.ReadValue();
                if (ls.sqrMagnitude > keyboardMove.sqrMagnitude)
                    keyboardMove = ls;

                Vector2 rs = gp.rightStick.ReadValue();
                if (rs.sqrMagnitude > 0.01f)
                    mouseLook += rs * (140f * Time.deltaTime);

                if (gp.buttonSouth.wasPressedThisFrame)
                    OnJumpPressed?.Invoke();
                if (gp.leftTrigger.ReadValue() > 0.35f)
                    keyAim = true;
                if (gp.rightTrigger.ReadValue() > 0.35f)
                    keyFireHeld = true;
                if (gp.rightTrigger.wasPressedThisFrame)
                    OnFirePressed?.Invoke();
                if (gp.leftStickButton.isPressed)
                    keySprint = true;
            }

            if (_benchmarkActive)
            {
                MoveInput = _benchmarkMove;
                IsAiming = _benchmarkAim;
                IsFiring = false;
                IsSprinting = false;
                LookDelta = _benchmarkLook;
                _touchLookBuffer = Vector2.zero;
                return;
            }

            MoveInput = _touchMove.sqrMagnitude > 0.001f ? _touchMove : keyboardMove;
            IsAiming = _touchAim || keyAim;
            IsFiring = _touchFire || keyFireHeld;
            IsSprinting = (_touchSprint || keySprint) && MoveInput.sqrMagnitude > 0.05f && !IsAiming && !IsFiring;

            Vector2 rawLook = (_touchLookBuffer * touchLookSensitivity) + mouseLook;
            if (invertY) rawLook.y = -rawLook.y;
            LookDelta = rawLook;
            _touchLookBuffer = Vector2.zero;
        }

        public void SetBenchmarkInput(bool active, Vector2 move, Vector2 lookDelta, bool aiming)
        {
            _benchmarkActive = active;
            _benchmarkMove = Vector2.ClampMagnitude(move, 1f);
            _benchmarkLook = lookDelta;
            _benchmarkAim = aiming;
        }

        public void SetJoystickMove(Vector2 value)
        {
            _touchMove = Vector2.ClampMagnitude(value, 1f);
        }

        public void AddTouchLookDelta(Vector2 pixelDelta)
        {
            _touchLookBuffer += pixelDelta;
        }

        public void TriggerJump()
        {
            OnJumpPressed?.Invoke();
        }

        public void SetSprint(bool sprinting)
        {
            _touchSprint = sprinting;
        }

        public void ToggleSprint()
        {
            _touchSprint = !_touchSprint;
        }

        public void SetAim(bool aiming)
        {
            _touchAim = aiming;
        }

        public void ToggleAim()
        {
            _touchAim = !_touchAim;
        }

        public void SetFire(bool firing)
        {
            if (firing && !_touchFire)
                OnFirePressed?.Invoke();
            _touchFire = firing;
        }
    }
}
