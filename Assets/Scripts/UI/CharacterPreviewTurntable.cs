using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Echoes.UI
{
    public class CharacterPreviewTurntable : MonoBehaviour, IDragHandler
    {
        public Transform previewTarget;
        public float dragSensitivity = 0.45f;
        public float stickRotateSpeed = 120f;

        public void OnDrag(PointerEventData eventData)
        {
            if (previewTarget == null) return;
            previewTarget.Rotate(0f, -eventData.delta.x * dragSensitivity, 0f, Space.World);
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (previewTarget == null || Gamepad.current == null) return;
            float rx = Gamepad.current.rightStick.x.ReadValue();
            if (Mathf.Abs(rx) > 0.15f)
                previewTarget.Rotate(0f, -rx * stickRotateSpeed * Time.unscaledDeltaTime, 0f, Space.World);
#endif
        }
    }
}
