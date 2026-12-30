using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Echoes
{
    public class BlastDoorInteract : MonoBehaviour
    {
        public Transform leftDoor;
        public Transform rightDoor;
        public Vector3 openOffsetLeft = new Vector3(-1.6f, 0f, 0f);
        public Vector3 openOffsetRight = new Vector3(1.6f, 0f, 0f);
        public float slideSpeed = 2.2f;
        public bool isOpen;

        private Vector3 _closedLeft;
        private Vector3 _closedRight;
        private bool _playerInside;

        private void Start()
        {
            if (leftDoor != null) _closedLeft = leftDoor.localPosition;
            if (rightDoor != null) _closedRight = rightDoor.localPosition;
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            bool pressed = false;
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                pressed = true;
            if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame)
                pressed = true;
            if (pressed && _playerInside)
                isOpen = !isOpen;
#endif
            if (leftDoor != null)
            {
                Vector3 target = isOpen ? _closedLeft + openOffsetLeft : _closedLeft;
                leftDoor.localPosition = Vector3.Lerp(leftDoor.localPosition, target, Time.deltaTime * slideSpeed);
            }
            if (rightDoor != null)
            {
                Vector3 target = isOpen ? _closedRight + openOffsetRight : _closedRight;
                rightDoor.localPosition = Vector3.Lerp(rightDoor.localPosition, target, Time.deltaTime * slideSpeed);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                _playerInside = true;
                isOpen = true;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                _playerInside = false;
            }
        }
    }
}
