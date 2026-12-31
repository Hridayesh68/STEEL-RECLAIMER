using System;
using System.Collections.Generic;
using System.Linq;
using Echoes.UI;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Echoes
{
    [RequireComponent(typeof(PlayerRPGStats))]
    public class PlayerInventory : MonoBehaviour
    {
        public List<InventoryItem> items = new List<InventoryItem>();
        public List<ItemDataSO> itemCatalog = new List<ItemDataSO>();
        public string equippedWeaponId;
        public bool inputBlocked;

        public event Action OnInventoryChanged;

        private PlayerRPGStats _stats;
        private FemaleRobotRifleController _rifle;

        private void Awake()
        {
            _stats = GetComponent<PlayerRPGStats>();
            _rifle = GetComponent<FemaleRobotRifleController>();
            SeedStarterItems();
        }

        private void SeedStarterItems()
        {
            if (items.Count > 0) return;

            items.Add(new InventoryItem
            {
                id = "cell_lithium_ion",
                displayName = "Lithium-Ion Cell",
                description = "Restores +50 Core Battery energy.",
                category = ItemCategory.BatteryCell,
                quantity = 3,
                batteryRestore = 50f
            });
            items.Add(new InventoryItem
            {
                id = "fuel_plasma",
                displayName = "Plasma Fuel",
                description = "Overclock +35% DMG boost for 20s.",
                category = ItemCategory.EnergyFuel,
                quantity = 1,
                fuelDuration = 20f,
                fuelDamageBonus = 1.35f
            });
            items.Add(new InventoryItem
            {
                id = "fuel_bio_diesel",
                displayName = "Bio-Fuel",
                description = "+20% Melee & Ranged impact for 25s.",
                category = ItemCategory.EnergyFuel,
                quantity = 2,
                fuelDuration = 25f,
                fuelDamageBonus = 1.20f
            });
            items.Add(new InventoryItem
            {
                id = "kit_nanite_repair",
                displayName = "Nanite Repair Kit",
                description = "Repairs +45 Chassis HP.",
                category = ItemCategory.RepairKit,
                quantity = 1,
                hpRestore = 45f
            });
            items.Add(new InventoryItem
            {
                id = "core_salvage_01",
                displayName = "Salvage Core",
                description = "Pre-war AI memory shard. Use for +120 XP.",
                category = ItemCategory.SalvageCore,
                quantity = 1,
                xpValue = 120
            });
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (inputBlocked) return;
            if ((Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame))
            {
                UseFirstOfCategory(ItemCategory.BatteryCell);
            }
            if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
                UseFirstOfCategory(ItemCategory.RepairKit);
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
                UseFirstOfCategory(ItemCategory.EnergyFuel);
#endif
        }

        public void AddItem(InventoryItem incoming)
        {
            if (incoming == null) return;

            if (incoming.category == ItemCategory.Ammo && incoming.ammoAmount > 0)
            {
                _stats.AddAmmo(incoming.ammoAmount);
                return;
            }
            if (incoming.category == ItemCategory.Scrap && incoming.scrapAmount > 0)
            {
                _stats.AddScrap(incoming.scrapAmount);
                return;
            }

            var existing = items.FirstOrDefault(i => i.id == incoming.id);
            if (existing != null && incoming.category != ItemCategory.Weapon)
                existing.quantity += Mathf.Max(1, incoming.quantity);
            else if (existing == null)
                items.Add(incoming.Clone());

            _stats.Notify($"Picked up: {incoming.displayName}");
            if (incoming.category == ItemCategory.Weapon && _rifle != null)
            {
                equippedWeaponId = incoming.id;
                _rifle.EquipWeapon(incoming);
                if (_stats.statsSO != null)
                {
                    _stats.statsSO.hasRangedUnlocked = true;
                    _stats.statsSO.equippedRangedId = incoming.id;
                    _stats.statsSO.RaiseChanged();
                }
            }
            OnInventoryChanged?.Invoke();
        }

        public bool UseOrEquipItem(string id)
        {
            var item = items.FirstOrDefault(i => i.id == id);
            if (item == null) return false;

            switch (item.category)
            {
                case ItemCategory.Weapon:
                    if (_rifle != null)
                    {
                        equippedWeaponId = item.id;
                        _rifle.EquipWeapon(item);
                        if (_stats.statsSO != null)
                        {
                            _stats.statsSO.hasRangedUnlocked = true;
                            _stats.statsSO.equippedRangedId = item.id;
                            _stats.statsSO.RaiseChanged();
                        }
                        _stats.Notify($"Equipped: {item.displayName}");
                        OnInventoryChanged?.Invoke();
                        return true;
                    }
                    return false;

                case ItemCategory.BatteryCell:
                    _stats.RestoreBattery(item.batteryRestore > 0f ? item.batteryRestore : 50f);
                    break;
                case ItemCategory.RepairKit:
                    _stats.RestoreHP(item.hpRestore > 0f ? item.hpRestore : 45f);
                    break;
                case ItemCategory.EnergyFuel:
                    _stats.ApplyFuelBoost(item.fuelDuration > 0f ? item.fuelDuration : 20f,
                        item.fuelDamageBonus > 1f ? item.fuelDamageBonus : 1.25f);
                    break;
                case ItemCategory.SalvageCore:
                    _stats.AddXP(item.xpValue > 0 ? item.xpValue : 120);
                    break;
                case ItemCategory.Ammo:
                    _stats.AddAmmo(item.ammoAmount > 0 ? item.ammoAmount : 24);
                    break;
                case ItemCategory.Scrap:
                    _stats.AddScrap(item.scrapAmount > 0 ? item.scrapAmount : 15);
                    break;
                default:
                    return false;
            }

            item.quantity--;
            if (item.quantity <= 0)
                items.Remove(item);
            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool UseFirstOfCategory(ItemCategory cat)
        {
            var item = items.FirstOrDefault(i => i.category == cat);
            return item != null && UseOrEquipItem(item.id);
        }

        public int GetCount(ItemCategory cat) => items.Where(i => i.category == cat).Sum(i => i.quantity);
    }
}
