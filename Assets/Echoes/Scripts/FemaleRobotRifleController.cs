using StarterAssets;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Echoes
{
    [RequireComponent(typeof(Animator))]
    [RequireComponent(typeof(ThirdPersonController))]
    public class FemaleRobotRifleController : MonoBehaviour
    {
        public bool hasRifle;
        public bool isAiming;
        public Transform weaponSocket;
        public GameObject equippedRifle;
        public float layerBlendSpeed = 10f;
        public int upperBodyLayerIndex = 1;

        private Animator _animator;
        private ThirdPersonController _tpc;
        private float _layerWeight;

        private static readonly int HashHasRifle = Animator.StringToHash("HasRifle");
        private static readonly int HashIsAiming = Animator.StringToHash("IsAiming");
        private static readonly int HashFire = Animator.StringToHash("Fire");

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _tpc = GetComponent<ThirdPersonController>();
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            bool togglePressed = (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                                 || (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);
            if (togglePressed)
                hasRifle = !hasRifle;

            bool aimHeld = (Mouse.current != null && Mouse.current.rightButton.isPressed)
                           || (Gamepad.current != null && Gamepad.current.leftTrigger.ReadValue() > 0.35f);
            isAiming = aimHeld;

            bool firePressed = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                               || (Gamepad.current != null && Gamepad.current.rightTrigger.wasPressedThisFrame);
            if (firePressed && (hasRifle || isAiming))
                _animator.SetTrigger(HashFire);
#endif
            bool rifleActive = hasRifle || isAiming;
            _tpc.strafe = isAiming;
            _animator.SetBool(HashHasRifle, rifleActive);
            _animator.SetBool(HashIsAiming, isAiming);

            if (upperBodyLayerIndex >= 0 && upperBodyLayerIndex < _animator.layerCount)
            {
                float target = rifleActive ? 1f : 0f;
                _layerWeight = Mathf.Lerp(_layerWeight, target, Time.deltaTime * layerBlendSpeed);
                _animator.SetLayerWeight(upperBodyLayerIndex, _layerWeight);
            }

            if (equippedRifle != null && equippedRifle.activeSelf != rifleActive)
                equippedRifle.SetActive(rifleActive);
        }
    }
}
