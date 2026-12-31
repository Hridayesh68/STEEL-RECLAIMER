using System;
using UnityEngine;

namespace Echoes
{
    public class PlayerRPGStats : MonoBehaviour
    {
        [Header("Leveling")]
        public int level = 1;
        public int currentXP;
        public int xpToNextLevel = 100;
        public int unspentSkillPoints = 1;

        [Header("Core Chassis Stats")]
        public int chassisIntegrity = 1;      // +20 MaxHP, +3 Defense
        public int coreCapacity = 1;          // +18 MaxBattery, +1.2 regen/s
        public int servoOutput = 1;           // +15% melee dmg
        public int targetingCalibration = 1;  // +15% ranged dmg

        [Header("Live Resources")]
        public float maxHP = 100f;
        public float currentHP = 65f;
        public float maxBattery = 100f;
        public float currentBattery = 35f;
        public int scrapCount = 15;
        public int ammoCount = 24;

        [Header("Temporary Energy Fuel Buff")]
        public float fuelBuffTimer;
        public float fuelDamageMult = 1f;

        public event Action<string> OnNotification;
        public event Action OnStatsChanged;

        public float Defense => chassisIntegrity * 3f;
        public float BatteryRegenPerSec => 1.5f + coreCapacity * 1.2f;
        public float MeleeDamage => 20f * (1f + (servoOutput - 1) * 0.15f) * fuelDamageMult;
        public float RangedDamage => 18f * (1f + (targetingCalibration - 1) * 0.15f) * fuelDamageMult;

        private void Awake()
        {
            RecalculateMaxes(false);
        }

        private void Update()
        {
            if (currentBattery < maxBattery)
                currentBattery = Mathf.Min(maxBattery, currentBattery + BatteryRegenPerSec * Time.deltaTime);

            if (fuelBuffTimer > 0f)
            {
                fuelBuffTimer -= Time.deltaTime;
                if (fuelBuffTimer <= 0f)
                {
                    fuelBuffTimer = 0f;
                    fuelDamageMult = 1f;
                    Notify("Energy Fuel boost expired.");
                    OnStatsChanged?.Invoke();
                }
            }
        }

        private void RecalculateMaxes(bool fillDelta)
        {
            float oldMaxHP = maxHP;
            float oldMaxBat = maxBattery;
            maxHP = 80f + chassisIntegrity * 20f;
            maxBattery = 82f + coreCapacity * 18f;
            if (fillDelta)
            {
                currentHP = Mathf.Min(maxHP, currentHP + Mathf.Max(0f, maxHP - oldMaxHP));
                currentBattery = Mathf.Min(maxBattery, currentBattery + Mathf.Max(0f, maxBattery - oldMaxBat));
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
                unspentSkillPoints++;
                xpToNextLevel = Mathf.RoundToInt(xpToNextLevel * 1.35f);
                currentHP = Mathf.Min(maxHP, currentHP + 35f);
                currentBattery = Mathf.Min(maxBattery, currentBattery + 35f);
                leveled = true;
            }
            if (leveled)
                Notify($"LEVEL UP! Chassis Lv. {level} (+1 Skill Point)");
            else
                Notify($"+{amount} XP");
            OnStatsChanged?.Invoke();
        }

        public bool UpgradeStat(int statIndex)
        {
            if (unspentSkillPoints <= 0)
            {
                Notify("No unspent Skill Points.");
                return false;
            }

            unspentSkillPoints--;
            switch (statIndex)
            {
                case 0:
                    chassisIntegrity++;
                    RecalculateMaxes(true);
                    Notify($"Chassis Integrity -> Lv. {chassisIntegrity}");
                    break;
                case 1:
                    coreCapacity++;
                    RecalculateMaxes(true);
                    Notify($"Core Capacity -> Lv. {coreCapacity}");
                    break;
                case 2:
                    servoOutput++;
                    Notify($"Servo Output -> Lv. {servoOutput}");
                    break;
                case 3:
                    targetingCalibration++;
                    Notify($"Targeting Calibration -> Lv. {targetingCalibration}");
                    break;
                default:
                    unspentSkillPoints++;
                    return false;
            }
            OnStatsChanged?.Invoke();
            return true;
        }

        public void RestoreHP(float amount)
        {
            currentHP = Mathf.Min(maxHP, currentHP + amount);
            Notify($"+{Mathf.RoundToInt(amount)} HP Restored");
            OnStatsChanged?.Invoke();
        }

        public void RestoreBattery(float amount)
        {
            currentBattery = Mathf.Min(maxBattery, currentBattery + amount);
            Notify($"+{Mathf.RoundToInt(amount)} Battery Charged");
            OnStatsChanged?.Invoke();
        }

        public void ApplyFuelBoost(float duration, float bonusMult)
        {
            fuelBuffTimer = Mathf.Max(fuelBuffTimer, duration);
            fuelDamageMult = Mathf.Max(fuelDamageMult, bonusMult > 1f ? bonusMult : 1.25f);
            Notify($"Fuel Boost active (+{Mathf.RoundToInt((fuelDamageMult - 1f) * 100f)}% DMG, {Mathf.RoundToInt(duration)}s)");
            OnStatsChanged?.Invoke();
        }

        public bool ConsumeAmmo(int count)
        {
            if (ammoCount < count)
            {
                Notify("Out of Ammo!");
                return false;
            }
            ammoCount -= count;
            OnStatsChanged?.Invoke();
            return true;
        }

        public void AddAmmo(int count)
        {
            ammoCount += count;
            Notify($"+{count} Ammo");
            OnStatsChanged?.Invoke();
        }

        public void AddScrap(int count)
        {
            scrapCount += count;
            Notify($"+{count} Scrap");
            OnStatsChanged?.Invoke();
        }

        public void Notify(string message) => OnNotification?.Invoke(message);
    }
}
