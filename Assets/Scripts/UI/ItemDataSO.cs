using Echoes;
using UnityEngine;

namespace Echoes.UI
{
    public enum ItemRarity
    {
        Common,
        Uncommon,
        Rare
    }

    [CreateAssetMenu(menuName = "Echoes/Item Data", fileName = "Item_")]
    public class ItemDataSO : ScriptableObject
    {
        public string id;
        public string itemName;
        public ItemCategory category;
        public ItemRarity rarity = ItemRarity.Common;
        [TextArea(2, 4)] public string description;
        public Sprite icon;

        [Header("Weapon Stats (optional)")]
        public GameObject weaponPrefab;
        public int damage;
        public string attackSpeedLabel;
        public string specialMoveName;

        [Header("Consumable / Resource Values")]
        public float hpRestore;
        public float batteryRestore;
        public int xpValue;
        public int ammoAmount;
        public int scrapAmount;
        public float fuelDuration;
        public float fuelDamageMult = 1.25f;
    }
}
