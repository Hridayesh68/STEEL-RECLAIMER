using System;
using System.Collections.Generic;
using System.Linq;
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
                id = "cell_lead_acid",
                displayName = "Lead-Acid Power Cell",
                description = "Restores +40 Core Battery power.",
                category = ItemCategory.BatteryCell,
                quantity = 2,
                batteryRestore = 40f
            });
            items.Add(new InventoryItem
            {
                id = "fuel_bio_diesel",
                displayName = "Industrial Bio-Fuel",
                description = "+25% Weapon & Melee DMG for 20s.",
                category = ItemCategory.EnergyFuel,
                quantity = 1,
                fuelDuration = 20f,
                fuelDamageBonus = 1.25f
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
            {
                existing.quantity += Mathf.Max(1, incoming.quantity);
            }
            else if (existing == null)
            {
                items.Add(incoming.Clone());
            }

            _stats.Notify($"Picked up: {incoming.displayName}");
            if (incoming.category == ItemCategory.Weapon && _rifle != null)
            {
                equippedWeaponId = incoming.id;
                _rifle.EquipWeapon(incoming);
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
                        _stats.Notify($"Equipped: {item.displayName}");
                        OnInventoryChanged?.Invoke();
                        return true;
                    }
                    return false;

                case ItemCategory.BatteryCell:
                    _stats.RestoreBattery(item.batteryRestore > 0f ? item.batteryRestore : 40f);
                    break;
                case ItemCategory.RepairKit:
                    _stats.RestoreHP(item.hpRestore > 0f ? item.hpRestore : 45f);
                    break;
                case ItemCategory.EnergyFuel:
                    _stats.ApplyFuelBoost(item.fuelDuration > 0f ? item.fuelDuration : 20f,
                        item.fuelDamageBonus > 1f ? item.fuelDamageBonus : 1.25f);
                    break;
                case ItemCategory.SalvageCore:
                    _stats.AddXP(item.xpValue > 0 ? item.xpValue : 100);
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

        public int GetCount(ItemCategory cat)
        {
            return items.Where(i => i.category == cat).Sum(i => i.quantity);
        }
    }
}
