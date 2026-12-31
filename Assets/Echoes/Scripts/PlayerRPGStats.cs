using System;
using Echoes.UI;
using UnityEngine;

namespace Echoes
{
    public class PlayerRPGStats : MonoBehaviour
    {
        [Header("Shared ScriptableObject State")]
        public PlayerStatsSO statsSO;

        [Header("Fallback Local Fields (when statsSO unassigned)")]
        public int level = 1;
        public int currentXP;
        public int xpToNextLevel = 100;
        public int unspentSkillPoints = 1;
        public int chassisIntegrity = 1;
        public int coreCapacity = 1;
        public int servoOutput = 1;
        public int targetingCalibration = 1;
        public float maxHP = 100f;
        public float currentHP = 65f;
        public float maxBattery = 100f;
        public float currentBattery = 35f;
        public int scrapCount = 15;
        public int ammoCount = 24;
        public float fuelBuffTimer;
        public float fuelDamageMult = 1f;

        public float Defense => statsSO != null ? statsSO.Defense : chassisIntegrity * 3f;
        public float BatteryRegenPerSec => statsSO != null ? statsSO.BatteryRegenPerSec : 1.5f + coreCapacity * 1.2f;
        public float MeleeDamage => statsSO != null ? statsSO.MeleeDamage : 22f * (1f + (servoOutput - 1) * 0.15f) * fuelDamageMult;
        public float RangedDamage => statsSO != null ? statsSO.RangedDamage : 18f * (1f + (targetingCalibration - 1) * 0.15f) * fuelDamageMult;

        public event Action<string> OnNotification;
        public event Action OnStatsChanged;

        private void Awake()
        {
            if (statsSO != null)
            {
                statsSO.ResetToNewGameDefaults();
                statsSO.OnToast += ForwardToast;
                statsSO.OnChanged += ForwardChanged;
            }
        }

        private void OnDestroy()
        {
            if (statsSO != null)
            {
                statsSO.OnToast -= ForwardToast;
                statsSO.OnChanged -= ForwardChanged;
            }
        }

        private void ForwardToast(string msg) => OnNotification?.Invoke(msg);
        private void ForwardChanged() => OnStatsChanged?.Invoke();

        private void Update()
        {
            if (statsSO != null)
            {
                if (statsSO.currentBattery < statsSO.maxBattery)
                    statsSO.currentBattery = Mathf.Min(statsSO.maxBattery, statsSO.currentBattery + statsSO.BatteryRegenPerSec * Time.deltaTime);

                if (statsSO.fuelBuffTimer > 0f)
                {
                    statsSO.fuelBuffTimer -= Time.deltaTime;
                    if (statsSO.fuelBuffTimer <= 0f)
                    {
                        statsSO.fuelBuffTimer = 0f;
                        statsSO.fuelDamageMult = 1f;
                        statsSO.Notify("Energy Fuel boost expired.");
                        statsSO.RaiseChanged();
                    }
                }
            }
        }

        public void AddXP(int amount) { if (statsSO != null) statsSO.AddXP(amount); }
        public bool UpgradeStat(int idx) => statsSO != null && statsSO.UpgradeStat(idx);
        public void RestoreHP(float amt) { if (statsSO != null) statsSO.RestoreHP(amt); }
        public void RestoreBattery(float amt) { if (statsSO != null) statsSO.RestoreBattery(amt); }
        public void ApplyFuelBoost(float d, float m) { if (statsSO != null) statsSO.ApplyFuelBoost(d, m); }
        public bool ConsumeAmmo(int count) => statsSO == null || statsSO.ConsumeAmmo(count);
        public void AddAmmo(int count) { if (statsSO != null) statsSO.AddAmmo(count); }
        public void AddScrap(int count) { if (statsSO != null) statsSO.AddScrap(count); }
        public void Notify(string msg) { if (statsSO != null) statsSO.Notify(msg); else OnNotification?.Invoke(msg); }
    }
}
