using UnityEngine;

namespace Echoes
{
    public class WorldPickupItem : MonoBehaviour
    {
        public InventoryItem item;
        public bool gentlySpin;
        public string customPrompt;

        private void Update()
        {
            if (gentlySpin)
                transform.Rotate(0f, 38f * Time.deltaTime, 0f, Space.World);
        }

        public string GetPromptText()
        {
            if (!string.IsNullOrEmpty(customPrompt))
                return customPrompt;
            string nm = item != null && !string.IsNullOrEmpty(item.displayName) ? item.displayName : name;
            return $"[E] Pick Up {nm}";
        }
    }
}
