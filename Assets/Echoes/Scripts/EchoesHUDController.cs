using System.Collections.Generic;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Echoes
{
    public class EchoesHUDController : MonoBehaviour
    {
        [Header("Player Systems")]
        public PlayerRPGStats stats;
        public PlayerInventory inventory;
        public PlayerInteractor interactor;
        public FemaleRobotRifleController rifleCtrl;
        public StarterAssetsInputs starterInputs;

        [Header("HUD Bars & Labels")]
        public TMP_Text levelText;
        public TMP_Text skillPointBadge;
        public Image hpFill;
        public TMP_Text hpText;
        public Image batteryFill;
        public TMP_Text batteryText;
        public Image xpFill;
        public TMP_Text xpText;
        public TMP_Text scrapFuelText;
        public TMP_Text weaponAmmoText;
        public TMP_Text quickSlotText;

        [Header("Dynamic Prompts & Feedback")]
        public GameObject promptRoot;
        public TMP_Text promptText;
        public GameObject crosshairObj;
        public TMP_Text toastText;

        [Header("Inventory & RPG Panel")]
        public GameObject inventoryPanel;
        public Transform itemListContainer;
        public GameObject itemRowTemplate;
        public TMP_Text statSummaryText;
        public TMP_Text skillPointsText;
        public Button btnChassis;
        public Button btnCore;
        public Button btnServo;
        public Button btnTargeting;
        public Button btnCloseInventory;

        public bool IsInventoryOpen { get; private set; }

        private readonly List<GameObject> _spawnedRows = new List<GameObject>();
        private float _toastTimer;

        private void Start()
        {
            if (stats != null)
            {
                stats.OnNotification += ShowToast;
                stats.OnStatsChanged += RefreshAll;
            }
            if (inventory != null)
                inventory.OnInventoryChanged += RebuildInventoryList;

            if (btnChassis != null) btnChassis.onClick.AddListener(() => stats?.UpgradeStat(0));
            if (btnCore != null) btnCore.onClick.AddListener(() => stats?.UpgradeStat(1));
            if (btnServo != null) btnServo.onClick.AddListener(() => stats?.UpgradeStat(2));
            if (btnTargeting != null) btnTargeting.onClick.AddListener(() => stats?.UpgradeStat(3));
            if (btnCloseInventory != null) btnCloseInventory.onClick.AddListener(() => SetInventoryOpen(false));

            if (itemRowTemplate != null) itemRowTemplate.SetActive(false);
            if (toastText != null) toastText.text = "";
            SetInventoryOpen(false);
            RefreshAll();
            RebuildInventoryList();
        }

        private void OnDestroy()
        {
            if (stats != null)
            {
                stats.OnNotification -= ShowToast;
                stats.OnStatsChanged -= RefreshAll;
            }
            if (inventory != null)
                inventory.OnInventoryChanged -= RebuildInventoryList;
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            bool toggle = (Keyboard.current != null && (Keyboard.current.iKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame))
                          || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
            if (toggle)
                SetInventoryOpen(!IsInventoryOpen);
#endif
            RefreshHUDDynamic();

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.deltaTime;
                if (_toastTimer <= 0f && toastText != null)
                    toastText.text = "";
            }
        }

        public void SetInventoryOpen(bool open)
        {
            IsInventoryOpen = open;
            if (inventoryPanel != null)
                inventoryPanel.SetActive(open);

            if (rifleCtrl != null) rifleCtrl.inputBlocked = open;
            if (inventory != null) inventory.inputBlocked = open;
            if (interactor != null) interactor.inputBlocked = open;

            if (starterInputs != null)
            {
                starterInputs.cursorLocked = !open;
                starterInputs.cursorInputForLook = !open;
                if (open) starterInputs.look = Vector2.zero;
            }
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;

            if (open)
            {
                RefreshAll();
                RebuildInventoryList();
            }
        }

        public void ShowToast(string msg)
        {
            if (toastText != null)
                toastText.text = msg;
            _toastTimer = 3.0f;
        }

        private void RefreshHUDDynamic()
        {
            if (stats != null)
            {
                if (hpFill != null) hpFill.fillAmount = stats.maxHP > 0 ? stats.currentHP / stats.maxHP : 0f;
                if (hpText != null) hpText.text = $"{Mathf.RoundToInt(stats.currentHP)} / {Mathf.RoundToInt(stats.maxHP)}";
                if (batteryFill != null) batteryFill.fillAmount = stats.maxBattery > 0 ? stats.currentBattery / stats.maxBattery : 0f;
                if (batteryText != null) batteryText.text = $"{Mathf.RoundToInt(stats.currentBattery)} / {Mathf.RoundToInt(stats.maxBattery)}";
                if (xpFill != null) xpFill.fillAmount = stats.xpToNextLevel > 0 ? (float)stats.currentXP / stats.xpToNextLevel : 0f;
                if (xpText != null) xpText.text = $"XP {stats.currentXP} / {stats.xpToNextLevel}";
                if (scrapFuelText != null)
                {
                    string buff = stats.fuelBuffTimer > 0f ? $"  |  BOOST {Mathf.CeilToInt(stats.fuelBuffTimer)}s" : "";
                    scrapFuelText.text = $"SCRAP: {stats.scrapCount}{buff}";
                }
            }

            if (weaponAmmoText != null && rifleCtrl != null && stats != null)
            {
                string state = !rifleCtrl.hasWeaponOwned ? "UNARMED" : (rifleCtrl.hasRifle || rifleCtrl.isAiming ? rifleCtrl.equippedWeaponName : $"{rifleCtrl.equippedWeaponName} (HOLSTERED)");
                weaponAmmoText.text = rifleCtrl.hasWeaponOwned ? $"{state}   |   AMMO {stats.ammoCount}" : "UNARMED   |   PICK UP RIFLE";
            }

            if (quickSlotText != null && inventory != null)
            {
                quickSlotText.text = $"[Q] CELL x{inventory.GetCount(ItemCategory.BatteryCell)}   [H] NANITE x{inventory.GetCount(ItemCategory.RepairKit)}   [F] FUEL x{inventory.GetCount(ItemCategory.EnergyFuel)}";
            }

            if (promptRoot != null && promptText != null && interactor != null)
            {
                var p = interactor.NearestPickup;
                bool show = !IsInventoryOpen && p != null;
                if (promptRoot.activeSelf != show) promptRoot.SetActive(show);
                if (show) promptText.text = p.GetPromptText();
            }

            if (crosshairObj != null && rifleCtrl != null)
            {
                bool showCross = !IsInventoryOpen && rifleCtrl.hasWeaponOwned && rifleCtrl.isAiming;
                if (crosshairObj.activeSelf != showCross) crosshairObj.SetActive(showCross);
            }
        }

        public void RefreshAll()
        {
            if (stats == null) return;
            if (levelText != null) levelText.text = $"LV. {stats.level}";
            if (skillPointBadge != null)
            {
                skillPointBadge.text = stats.unspentSkillPoints > 0 ? $"+{stats.unspentSkillPoints} PT" : "";
                skillPointBadge.gameObject.SetActive(stats.unspentSkillPoints > 0);
            }
            if (skillPointsText != null)
                skillPointsText.text = $"UNSPENT SKILL POINTS: {stats.unspentSkillPoints}";

            if (statSummaryText != null)
            {
                statSummaryText.text =
                    $"<b>CHASSIS INTEGRITY</b>  Lv.{stats.chassisIntegrity}   (HP {Mathf.RoundToInt(stats.maxHP)}  |  DEF {Mathf.RoundToInt(stats.Defense)})\n" +
                    $"<b>CORE CAPACITY</b>      Lv.{stats.coreCapacity}   (BAT {Mathf.RoundToInt(stats.maxBattery)}  |  +{stats.BatteryRegenPerSec:F1}/s)\n" +
                    $"<b>SERVO OUTPUT</b>       Lv.{stats.servoOutput}   (MELEE {Mathf.RoundToInt(stats.MeleeDamage)})\n" +
                    $"<b>TARGETING CAL.</b>     Lv.{stats.targetingCalibration}   (RANGED {Mathf.RoundToInt(stats.RangedDamage)})";
            }

            bool canSpend = stats.unspentSkillPoints > 0;
            if (btnChassis != null) btnChassis.interactable = canSpend;
            if (btnCore != null) btnCore.interactable = canSpend;
            if (btnServo != null) btnServo.interactable = canSpend;
            if (btnTargeting != null) btnTargeting.interactable = canSpend;

            RefreshHUDDynamic();
        }

        public void RebuildInventoryList()
        {
            if (itemListContainer == null || itemRowTemplate == null || inventory == null) return;
            for (int i = 0; i < _spawnedRows.Count; i++)
                if (_spawnedRows[i] != null) Destroy(_spawnedRows[i]);
            _spawnedRows.Clear();

            foreach (var item in inventory.items)
            {
                var row = Instantiate(itemRowTemplate, itemListContainer);
                row.SetActive(true);
                _spawnedRows.Add(row);

                var nameT = row.transform.Find("ItemName")?.GetComponent<TMP_Text>();
                var descT = row.transform.Find("DescText")?.GetComponent<TMP_Text>();
                var qtyT = row.transform.Find("QtyText")?.GetComponent<TMP_Text>();
                var btn = row.transform.Find("ActionButton")?.GetComponent<Button>();
                var btnLbl = btn != null ? btn.GetComponentInChildren<TMP_Text>() : null;

                bool isEquipped = item.category == ItemCategory.Weapon && item.id == inventory.equippedWeaponId;
                if (nameT != null) nameT.text = $"{item.displayName}  <color=#8FA0AD>[{item.category}]</color>";
                if (descT != null) descT.text = item.description;
                if (qtyT != null) qtyT.text = item.category == ItemCategory.Weapon ? (isEquipped ? "EQUIPPED" : "ARMORY") : $"x{item.quantity}";

                if (btn != null)
                {
                    string capturedId = item.id;
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => inventory.UseOrEquipItem(capturedId));
                    btn.interactable = !isEquipped;
                    if (btnLbl != null) btnLbl.text = item.category == ItemCategory.Weapon ? (isEquipped ? "ACTIVE" : "EQUIP") : "USE";
                }
            }
        }
    }
}
