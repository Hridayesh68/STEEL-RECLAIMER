using System;
using UnityEngine;

namespace Echoes.UI
{
    [CreateAssetMenu(menuName = "Echoes/Player Stats", fileName = "PlayerStats")]
    public class PlayerStatsSO : ScriptableObject
    {
        [Header("Progression")]
        public int level = 1;
        public int currentXP;
        public int xpToNextLevel = 100;
        public int corePoints = 1;

        [Header("Economy")]
        public int scrap = 15;
        public int coreData = 50;

        [Header("Core Upgradable Stats")]
        public int chassisIntegrity = 1;
        public int coreCapacity = 1;
        public int servoOutput = 1;
        public int targetingCalibration = 1;

        [Header("Live Vitals & Ammo")]
        public float maxHP = 100f;
        public float currentHP = 65f;
        public float maxBattery = 100f;
        public float currentBattery = 35f;
        public int ammoCount = 24;
        public int maxMagAmmo = 24;

        [Header("Active Buff")]
        public float fuelBuffTimer;
        public float fuelDamageMult = 1f;

        [Header("Equipment IDs")]
        public string equippedMeleeId = "weapon_steel_sword";
        public string equippedRangedId = "";
        public bool hasRangedUnlocked;

        public event Action OnChanged;
        public event Action<string> OnToast;

        public float Defense => chassisIntegrity * 3f;
        public float BatteryRegenPerSec => 1.5f + coreCapacity * 1.2f;
        public float MeleeDamage => 22f * (1f + (servoOutput - 1) * 0.15f) * fuelDamageMult;
        public float RangedDamage => 18f * (1f + (targetingCalibration - 1) * 0.15f) * fuelDamageMult;
        public float BatteryPercent => maxBattery > 0f ? (currentBattery / maxBattery) * 100f : 0f;

        public void ResetToNewGameDefaults()
        {
            level = 1;
            currentXP = 0;
            xpToNextLevel = 100;
            corePoints = 1;
            scrap = 15;
            coreData = 50;
            chassisIntegrity = 1;
            coreCapacity = 1;
            servoOutput = 1;
            targetingCalibration = 1;
            maxHP = 100f;
            currentHP = 65f;
            maxBattery = 100f;
            currentBattery = 35f;
            ammoCount = 24;
            fuelBuffTimer = 0f;
            fuelDamageMult = 1f;
            equippedMeleeId = "weapon_steel_sword";
            equippedRangedId = "";
            hasRangedUnlocked = false;
            OnChanged?.Invoke();
        }

        public void RecalculateMaxes(bool fillDelta)
        {
            float oldHP = maxHP;
            float oldBat = maxBattery;
            maxHP = 80f + chassisIntegrity * 20f;
            maxBattery = 82f + coreCapacity * 18f;
            if (fillDelta)
            {
                currentHP = Mathf.Min(maxHP, currentHP + Mathf.Max(0f, maxHP - oldHP));
                currentBattery = Mathf.Min(maxBattery, currentBattery + Mathf.Max(0f, maxBattery - oldBat));
            }
            else
            {
                currentHP = Mathf.Clamp(currentHP, 0f, maxHP);
                currentBattery = Mathf.Clamp(currentBattery, 0f, maxBattery);
            }
        }

        public void AddXP(int amount)
        {
            if (amount <= 0) return;
            currentXP += amount;
            bool leveled = false;
            while (currentXP >= xpToNextLevel)
            {
                currentXP -= xpToNextLevel;
                level++;
                corePoints++;
                xpToNextLevel = Mathf.RoundToInt(xpToNextLevel * 1.35f);
                currentHP = Mathf.Min(maxHP, currentHP + 35f);
                currentBattery = Mathf.Min(maxBattery, currentBattery + 35f);
                leveled = true;
            }
            OnToast?.Invoke(leveled ? $"LEVEL UP! Chassis Lv. {level} (+1 Core Point)" : $"+{amount} XP");
            OnChanged?.Invoke();
        }

        public bool UpgradeStat(int statIndex)
        {
            if (corePoints <= 0)
            {
                OnToast?.Invoke("No Core Points available.");
                return false;
            }
            corePoints--;
            switch (statIndex)
            {
                case 0:
                    chassisIntegrity++;
                    RecalculateMaxes(true);
                    OnToast?.Invoke($"Chassis Integrity -> Lv. {chassisIntegrity}");
                    break;
                case 1:
                    coreCapacity++;
                    RecalculateMaxes(true);
                    OnToast?.Invoke($"Core Capacity -> Lv. {coreCapacity}");
                    break;
                case 2:
                    servoOutput++;
                    OnToast?.Invoke($"Servo Output -> Lv. {servoOutput}");
                    break;
                case 3:
                    targetingCalibration++;
                    OnToast?.Invoke($"Targeting Calibration -> Lv. {targetingCalibration}");
                    break;
                default:
                    corePoints++;
                    return false;
            }
            OnChanged?.Invoke();
            return true;
        }

        public void RestoreHP(float amt)
        {
            currentHP = Mathf.Min(maxHP, currentHP + amt);
            OnToast?.Invoke($"+{Mathf.RoundToInt(amt)} HP Restored");
            OnChanged?.Invoke();
        }

        public void RestoreBattery(float amt)
        {
            currentBattery = Mathf.Min(maxBattery, currentBattery + amt);
            OnToast?.Invoke($"+{Mathf.RoundToInt(amt)} Battery Charged");
            OnChanged?.Invoke();
        }

        public void ApplyFuelBoost(float duration, float bonusMult)
        {
            fuelBuffTimer = Mathf.Max(fuelBuffTimer, duration);
            fuelDamageMult = Mathf.Max(fuelDamageMult, bonusMult > 1f ? bonusMult : 1.25f);
            OnToast?.Invoke($"Fuel Boost Active (+{Mathf.RoundToInt((fuelDamageMult - 1f) * 100f)}% DMG)");
            OnChanged?.Invoke();
        }

        public bool ConsumeAmmo(int count)
        {
            if (ammoCount < count)
            {
                OnToast?.Invoke("Out of Ammo!");
                return false;
            }
            ammoCount -= count;
            OnChanged?.Invoke();
            return true;
        }

        public void AddAmmo(int count)
        {
            ammoCount += count;
            OnToast?.Invoke($"+{count} Ammo");
            OnChanged?.Invoke();
        }

        public void AddScrap(int count)
        {
            scrap += count;
            OnToast?.Invoke($"+{count} Scrap");
            OnChanged?.Invoke();
        }

        public void AddCoreData(int count)
        {
            coreData += count;
            OnToast?.Invoke($"+{count} Core Data");
            OnChanged?.Invoke();
        }

        public void Notify(string msg) => OnToast?.Invoke(msg);
        public void RaiseChanged() => OnChanged?.Invoke();
    }
}
