using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Echoes
{
    [RequireComponent(typeof(PlayerInventory))]
    public class PlayerInteractor : MonoBehaviour
    {
        public float interactRange = 2.6f;
        public bool inputBlocked;
        public WorldPickupItem NearestPickup { get; private set; }

        private PlayerInventory _inventory;

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
        }

        private void Update()
        {
            FindNearest();

#if ENABLE_INPUT_SYSTEM
            if (inputBlocked || NearestPickup == null) return;
            bool pressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                           || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
            if (pressed)
                Collect(NearestPickup);
#endif
        }

        public void Collect(WorldPickupItem pickup)
        {
            if (pickup == null) return;
            if (pickup.item != null)
                _inventory.AddItem(pickup.item);
            if (NearestPickup == pickup)
                NearestPickup = null;
            Destroy(pickup.gameObject);
        }

        private void FindNearest()
        {
            WorldPickupItem best = null;
            float bestDist = interactRange;
            var all = FindObjectsByType<WorldPickupItem>(FindObjectsSortMode.None);
            Vector3 pPos = transform.position + Vector3.up * 0.8f;
            for (int i = 0; i < all.Length; i++)
            {
                var p = all[i];
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(pPos, p.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = p;
                }
            }
            NearestPickup = best;
        }
    }
}
