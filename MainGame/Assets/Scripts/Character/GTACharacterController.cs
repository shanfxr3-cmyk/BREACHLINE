using UnityEngine;

namespace GTA.Mobile
{
    /// <summary>
    /// Console-grade GTA third-person character controller driving blend-tree locomotion,
    /// camera-relative traversal, jump/landing physics, audio, weapon hand-socket attachment,
    /// and upper-body aim IK (relayed cleanly to the child Animator).
    /// </summary>
    [DefaultExecutionOrder(20)]
    [RequireComponent(typeof(CharacterController))]
    public class GTACharacterController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GTAInputManager inputManager;
        [SerializeField] private GTACameraController cameraController;
        [SerializeField] private Animator animator;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Transform weaponHoldPivot;
        [SerializeField] private Transform equippedWeapon;

        [Header("Locomotion Speeds")]
        [SerializeField] private float walkSpeed = 2.6f;
        [SerializeField] private float runSpeed = 5.4f;
        [SerializeField] private float sprintSpeed = 7.8f;
        [SerializeField] private float aimWalkSpeed = 2.4f;
        [SerializeField] private float rotationSpeed = 12f;
        [SerializeField] private float aimRotationSpeed = 18f;

        [Header("Jump & Gravity")]
        [SerializeField] private float jumpHeight = 1.35f;
        [SerializeField] private float gravity = -22f;
        [SerializeField] private float groundedStickForce = -2.5f;

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip[] footstepClips;
        [SerializeField] private AudioClip jumpClip;
        [SerializeField] private AudioClip landClip;
        [SerializeField] private float walkStepInterval = 0.48f;
        [SerializeField] private float sprintStepInterval = 0.30f;

        private CharacterController _controller;
        private Transform _rightHandSocket;
        private float _verticalVelocity;
        private bool _wasGrounded = true;
        private float _stepTimer;
        private float _aimIkWeight;
        private float _smoothedForward;
        private float _smoothedTurn;

        private static readonly int HashForward = Animator.StringToHash("Forward");
        private static readonly int HashTurn = Animator.StringToHash("Turn");
        private static readonly int HashOnGround = Animator.StringToHash("OnGround");
        private static readonly int HashJump = Animator.StringToHash("Jump");
        private static readonly int HashCarrying = Animator.StringToHash("Carrying");

        public float NormalizedSpeed { get; private set; }
        public bool IsGrounded => _controller != null && _controller.isGrounded;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (cameraController == null) cameraController = FindFirstObjectByType<GTACameraController>();
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;

            SetupAnimatorBindings();
        }

        private void OnEnable()
        {
            SubscribeInput();
        }

        private void OnDisable()
        {
            if (inputManager != null)
                inputManager.OnJumpPressed -= HandleJump;
        }

        private void Start()
        {
            SubscribeInput();
            if (cameraController == null) cameraController = FindFirstObjectByType<GTACameraController>();
            if (cameraTransform == null && Camera.main != null)
                cameraTransform = Camera.main.transform;
            SetupAnimatorBindings();
        }

        private void SubscribeInput()
        {
            if (inputManager == null)
                inputManager = GTAInputManager.Instance;
            if (inputManager != null)
            {
                inputManager.OnJumpPressed -= HandleJump;
                inputManager.OnJumpPressed += HandleJump;
            }
        }

        private void SetupAnimatorBindings()
        {
            if (animator == null) return;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;

            if (_rightHandSocket == null)
            {
                _rightHandSocket = FindDeepChild(animator.transform, "challenger_RightHandProp");
                if (_rightHandSocket == null)
                    _rightHandSocket = animator.GetBoneTransform(HumanBodyBones.RightHand);
            }

            if (animator.gameObject != gameObject)
            {
                var relay = animator.GetComponent<GTAAnimatorIKRelay>();
                if (relay == null)
                    relay = animator.gameObject.AddComponent<GTAAnimatorIKRelay>();
                relay.Bind(this);
            }
        }

        private static Transform FindDeepChild(Transform root, string targetName)
        {
            if (root == null) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeepChild(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private void Update()
        {
            if (inputManager == null) SubscribeInput();
            if (inputManager == null) return;
            if (cameraTransform == null && Camera.main != null)
                cameraTransform = Camera.main.transform;

            UpdateMovement();
            UpdateAnimator();
            UpdateFootsteps();
        }

        private void LateUpdate()
        {
            if (equippedWeapon == null) return;

            Transform socket = _rightHandSocket != null ? _rightHandSocket : weaponHoldPivot;
            if (socket != null)
            {
                Vector3 handPos = socket.position;
                Quaternion handRot = socket.rotation;

                if (socket != weaponHoldPivot)
                {
                    handPos += socket.rotation * new Vector3(0.015f, 0.03f, 0.04f);
                    handRot *= Quaternion.Euler(78f, 0f, -8f);
                }

                if (_aimIkWeight > 0.05f && cameraTransform != null)
                {
                    Vector3 aimPos = weaponHoldPivot != null
                        ? Vector3.Lerp(handPos, weaponHoldPivot.position, _aimIkWeight)
                        : handPos;
                    Quaternion aimRot = Quaternion.LookRotation(cameraTransform.forward, Vector3.up);
                    handPos = aimPos;
                    handRot = Quaternion.Slerp(handRot, aimRot, _aimIkWeight);
                }

                equippedWeapon.position = handPos;
                equippedWeapon.rotation = handRot;
            }
        }

        private void HandleJump()
        {
            if (_controller != null && _controller.isGrounded)
            {
                _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                if (jumpClip != null && audioSource != null)
                    audioSource.PlayOneShot(jumpClip, 0.7f);
            }
        }

        private void UpdateMovement()
        {
            bool grounded = _controller.isGrounded;
            if (grounded && !_wasGrounded)
            {
                if (landClip != null && audioSource != null)
                    audioSource.PlayOneShot(landClip, 0.75f);
                if (cameraController != null && _verticalVelocity < -8f)
                    cameraController.TriggerShake(0.32f, Vector3.down);
            }
            _wasGrounded = grounded;

            if (grounded && _verticalVelocity < 0f)
                _verticalVelocity = groundedStickForce;
            else
                _verticalVelocity += gravity * Time.deltaTime;

            Vector2 moveInput = inputManager.MoveInput;
            float inputMag = Mathf.Clamp01(moveInput.magnitude);

            Vector3 camForward = cameraTransform != null ? cameraTransform.forward : transform.forward;
            Vector3 camRight = cameraTransform != null ? cameraTransform.right : transform.right;
            camForward.y = 0f;
            camRight.y = 0f;
            camForward = camForward.sqrMagnitude > 0.0001f ? camForward.normalized : transform.forward;
            camRight = camRight.sqrMagnitude > 0.0001f ? camRight.normalized : transform.right;

            Vector3 desiredMoveDir = (camForward * moveInput.y) + (camRight * moveInput.x);
            if (desiredMoveDir.sqrMagnitude > 0.001f)
                desiredMoveDir.Normalize();

            bool aiming = inputManager.IsAiming || inputManager.IsFiring;
            bool sprinting = inputManager.IsSprinting && !aiming;

            float targetSpeed = 0f;
            if (inputMag > 0.05f)
            {
                if (aiming) targetSpeed = aimWalkSpeed * inputMag;
                else if (sprinting) targetSpeed = sprintSpeed;
                else targetSpeed = Mathf.Lerp(walkSpeed, runSpeed, Mathf.InverseLerp(0.1f, 1f, inputMag));
            }

            if (aiming)
            {
                if (camForward.sqrMagnitude > 0.001f)
                {
                    Quaternion aimRot = Quaternion.LookRotation(camForward);
                    transform.rotation = Quaternion.Slerp(transform.rotation, aimRot, aimRotationSpeed * Time.deltaTime);
                }
            }
            else if (desiredMoveDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(desiredMoveDir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
            }

            Vector3 horizontalVel = desiredMoveDir * targetSpeed;
            Vector3 finalVel = new Vector3(horizontalVel.x, _verticalVelocity, horizontalVel.z);
            _controller.Move(finalVel * Time.deltaTime);

            NormalizedSpeed = targetSpeed / sprintSpeed;

            float targetForward = 0f;
            if (inputMag > 0.05f)
                targetForward = sprinting ? 1f : (aiming ? 0.45f : Mathf.Lerp(0.4f, 0.78f, inputMag));

            Vector3 localDir = transform.InverseTransformDirection(desiredMoveDir);
            float targetTurn = desiredMoveDir.sqrMagnitude > 0.01f
                ? Mathf.Clamp(Mathf.Atan2(localDir.x, Mathf.Max(0.1f, localDir.z)), -1f, 1f)
                : 0f;

            _smoothedForward = Mathf.Lerp(_smoothedForward, targetForward, 10f * Time.deltaTime);
            _smoothedTurn = Mathf.Lerp(_smoothedTurn, targetTurn, 10f * Time.deltaTime);

            float targetIk = aiming ? 1f : 0f;
            _aimIkWeight = Mathf.MoveTowards(_aimIkWeight, targetIk, 8f * Time.deltaTime);
        }

        private void UpdateAnimator()
        {
            if (animator == null) return;
            animator.applyRootMotion = false;
            animator.SetFloat(HashForward, _smoothedForward);
            animator.SetFloat(HashTurn, _smoothedTurn);
            animator.SetBool(HashOnGround, _controller.isGrounded);
            animator.SetFloat(HashJump, _controller.isGrounded ? 0f : Mathf.Clamp(_verticalVelocity * 0.1f, -9f, 5f));
            animator.SetBool(HashCarrying, inputManager.IsAiming || inputManager.IsFiring);
        }

        private void UpdateFootsteps()
        {
            if (!_controller.isGrounded || NormalizedSpeed < 0.1f || footstepClips == null || footstepClips.Length == 0)
            {
                _stepTimer = 0.1f;
                return;
            }

            float interval = inputManager.IsSprinting ? sprintStepInterval : walkStepInterval;
            _stepTimer -= Time.deltaTime;
            if (_stepTimer <= 0f)
            {
                _stepTimer = interval;
                AudioClip clip = footstepClips[Random.Range(0, footstepClips.Length)];
                if (clip != null && audioSource != null)
                {
                    audioSource.pitch = Random.Range(0.93f, 1.07f);
                    audioSource.PlayOneShot(clip, inputManager.IsSprinting ? 0.65f : 0.45f);
                }
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            HandleAnimatorIK(layerIndex);
        }

        internal void HandleAnimatorIK(int layerIndex)
        {
            if (animator == null) return;

            if (_aimIkWeight <= 0.01f || cameraTransform == null)
            {
                animator.SetLookAtWeight(0f);
                animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                return;
            }

            Vector3 aimTarget = cameraTransform.position + cameraTransform.forward * 25f;
            animator.SetLookAtWeight(_aimIkWeight, 0.35f, 0.75f, 0.9f, 0.5f);
            animator.SetLookAtPosition(aimTarget);

            if (weaponHoldPivot != null)
            {
                animator.SetIKPositionWeight(AvatarIKGoal.RightHand, _aimIkWeight * 0.85f);
                animator.SetIKRotationWeight(AvatarIKGoal.RightHand, _aimIkWeight * 0.85f);
                animator.SetIKPosition(AvatarIKGoal.RightHand, weaponHoldPivot.position);
                animator.SetIKRotation(AvatarIKGoal.RightHand, weaponHoldPivot.rotation);
            }
        }
    }

    /// <summary>
    /// Forwards Unity's Animator OnAnimatorIK callback from the child rig GO up to GTACharacterController.
    /// </summary>
    public sealed class GTAAnimatorIKRelay : MonoBehaviour
    {
        private GTACharacterController _owner;

        public void Bind(GTACharacterController owner)
        {
            _owner = owner;
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (_owner != null)
                _owner.HandleAnimatorIK(layerIndex);
        }
    }
}
