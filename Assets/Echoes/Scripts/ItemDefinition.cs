using System;
using UnityEngine;

namespace Echoes
{
    public enum ItemCategory
    {
        Weapon,
        BatteryCell,
        EnergyFuel,
        RepairKit,
        Ammo,
        SalvageCore,
        Scrap
    }

    [Serializable]
    public class InventoryItem
    {
        public string id;
        public string displayName;
        public string description;
        public ItemCategory category;
        public int quantity = 1;

        [Header("Weapon (Optional)")]
        public GameObject weaponPrefab;

        [Header("Consumable / Pickup Values")]
        public float hpRestore;
        public float batteryRestore;
        public int xpValue;
        public int ammoAmount;
        public int scrapAmount;
        public float fuelDuration;
        public float fuelDamageBonus;

        public InventoryItem Clone(int qtyOverride = -1)
        {
            return new InventoryItem
            {
                id = id,
                displayName = displayName,
                description = description,
                category = category,
                quantity = qtyOverride > 0 ? qtyOverride : quantity,
                weaponPrefab = weaponPrefab,
                hpRestore = hpRestore,
                batteryRestore = batteryRestore,
                xpValue = xpValue,
                ammoAmount = ammoAmount,
                scrapAmount = scrapAmount,
                fuelDuration = fuelDuration,
                fuelDamageBonus = fuelDamageBonus
            };
        }
    }
}
