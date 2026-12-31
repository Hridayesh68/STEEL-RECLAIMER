using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Echoes.UI
{
    public class InventoryUI : MonoBehaviour
    {
        [Header("Data")]
        public PlayerStatsSO statsSO;
        public PlayerInventory playerInventory;
        public FemaleRobotRifleController rifleCtrl;
        public List<ItemDataSO> itemCatalog = new List<ItemDataSO>();

        [Header("Left Column — Progression & Stats")]
        public TMP_Text levelXpText;
        public Image xpFill;
        public Button levelUpButton;
        public TMP_Text levelUpButtonLabel;
        public TMP_Text chassisValText;
        public TMP_Text coreValText;
        public TMP_Text servoValText;
        public TMP_Text targetingValText;
        public Button btnPlusChassis;
        public Button btnPlusCore;
        public Button btnPlusServo;
        public Button btnPlusTargeting;

        [Header("Left Column — 4x3 Inventory Grid & Tooltip")]
        public Button[] slotButtons;          // 12 slots
        public Image[] slotIcons;
        public TMP_Text[] slotQtyTexts;
        public Image[] slotSelectBorders;
        public TMP_Text tooltipTitle;
        public TMP_Text tooltipDesc;
        public Button tooltipUseButton;
        public TMP_Text tooltipUseLabel;

        [Header("Right Column — Equipped Weapons")]
        public Image meleeIcon;
        public TMP_Text meleeTitle;
        public TMP_Text meleeStats;
        public Image rangedIcon;
        public TMP_Text rangedTitle;
        public TMP_Text rangedStats;

        [Header("Right Column — 3 Quick-Use Consumables")]
        public Image[] quickIcons;
        public TMP_Text[] quickTitles;
        public TMP_Text[] quickCounts;
        public Button[] quickUseButtons;
        public string[] quickItemIds = { "cell_lithium_ion", "fuel_plasma", "fuel_bio_diesel" };

        private int _selectedSlot = 0;
        private readonly Color _colAmber = new Color(0.878f, 0.624f, 0.243f, 1f);
        private readonly Color _colBorder = new Color(0.18f, 0.227f, 0.267f, 1f);

        private void Start()
        {
            if (statsSO != null) statsSO.OnChanged += RefreshAll;
            if (playerInventory != null) playerInventory.OnInventoryChanged += RefreshAll;

            if (btnPlusChassis != null) btnPlusChassis.onClick.AddListener(() => statsSO?.UpgradeStat(0));
            if (btnPlusCore != null) btnPlusCore.onClick.AddListener(() => statsSO?.UpgradeStat(1));
            if (btnPlusServo != null) btnPlusServo.onClick.AddListener(() => statsSO?.UpgradeStat(2));
            if (btnPlusTargeting != null) btnPlusTargeting.onClick.AddListener(() => statsSO?.UpgradeStat(3));
            if (levelUpButton != null) levelUpButton.onClick.AddListener(() => statsSO?.UpgradeStat(0));
            if (tooltipUseButton != null) tooltipUseButton.onClick.AddListener(UseSelectedSlot);

            if (slotButtons != null)
            {
                for (int i = 0; i < slotButtons.Length; i++)
                {
                    int idx = i;
                    if (slotButtons[i] != null)
                        slotButtons[i].onClick.AddListener(() => SelectSlot(idx));
                }
            }

            if (quickUseButtons != null)
            {
                for (int i = 0; i < quickUseButtons.Length && i < quickItemIds.Length; i++)
                {
                    string id = quickItemIds[i];
                    if (quickUseButtons[i] != null)
                        quickUseButtons[i].onClick.AddListener(() => playerInventory?.UseOrEquipItem(id));
                }
            }

            RefreshAll();
        }

        private void OnDestroy()
        {
            if (statsSO != null) statsSO.OnChanged -= RefreshAll;
            if (playerInventory != null) playerInventory.OnInventoryChanged -= RefreshAll;
        }

        public ItemDataSO LookupItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return itemCatalog.FirstOrDefault(x => x != null && x.id == id);
        }

        public void SelectSlot(int index)
        {
            _selectedSlot = index;
            RefreshGridAndTooltip();
        }

        public void UseSelectedSlot()
        {
            if (playerInventory == null || _selectedSlot < 0 || _selectedSlot >= playerInventory.items.Count)
                return;
            var item = playerInventory.items[_selectedSlot];
            playerInventory.UseOrEquipItem(item.id);
        }

        public void RefreshAll()
        {
            RefreshProgression();
            RefreshGridAndTooltip();
            RefreshEquippedAndQuickSlots();
        }

        private void RefreshProgression()
        {
            if (statsSO == null) return;
            if (levelXpText != null)
                levelXpText.text = $"LEVEL {statsSO.level:D2} CYBORG  //  XP: {statsSO.currentXP} / {statsSO.xpToNextLevel}";
            if (xpFill != null)
                xpFill.fillAmount = statsSO.xpToNextLevel > 0 ? (float)statsSO.currentXP / statsSO.xpToNextLevel : 0f;

            bool hasPts = statsSO.corePoints > 0;
            if (levelUpButton != null) levelUpButton.gameObject.SetActive(hasPts);
            if (levelUpButtonLabel != null)
                levelUpButtonLabel.text = $"{statsSO.corePoints} CORE POINT{(statsSO.corePoints == 1 ? "" : "S")}  //  LEVEL UP";

            if (chassisValText != null)
                chassisValText.text = $"Chassis Integrity (HP):  {Mathf.RoundToInt(statsSO.currentHP)} / {Mathf.RoundToInt(statsSO.maxHP)}  <color=#8E9AA4>[Lv.{statsSO.chassisIntegrity}]</color>";
            if (coreValText != null)
                coreValText.text = $"Core Capacity (Battery):  {Mathf.RoundToInt(statsSO.currentBattery)} / {Mathf.RoundToInt(statsSO.maxBattery)}  <color=#8E9AA4>[Lv.{statsSO.coreCapacity}]</color>";
            if (servoValText != null)
                servoValText.text = $"Servo Output (Melee):  {Mathf.RoundToInt(statsSO.MeleeDamage)} DMG  <color=#8E9AA4>[Lv.{statsSO.servoOutput}]</color>";
            if (targetingValText != null)
                targetingValText.text = $"Targeting Cal. (Ranged):  {Mathf.RoundToInt(statsSO.RangedDamage)} DMG  <color=#8E9AA4>[Lv.{statsSO.targetingCalibration}]</color>";

            if (btnPlusChassis != null) btnPlusChassis.interactable = hasPts;
            if (btnPlusCore != null) btnPlusCore.interactable = hasPts;
            if (btnPlusServo != null) btnPlusServo.interactable = hasPts;
            if (btnPlusTargeting != null) btnPlusTargeting.interactable = hasPts;
        }

        private void RefreshGridAndTooltip()
        {
            if (slotButtons == null) return;
            var list = playerInventory != null ? playerInventory.items : new List<InventoryItem>();
            if (_selectedSlot >= list.Count && list.Count > 0) _selectedSlot = list.Count - 1;

            for (int i = 0; i < slotButtons.Length; i++)
            {
                bool hasItem = i < list.Count;
                if (slotIcons != null && i < slotIcons.Length && slotIcons[i] != null)
                {
                    if (hasItem)
                    {
                        var meta = LookupItem(list[i].id);
                        slotIcons[i].sprite = meta != null ? meta.icon : null;
                        slotIcons[i].enabled = slotIcons[i].sprite != null;
                        slotIcons[i].color = Color.white;
                    }
                    else
                    {
                        slotIcons[i].sprite = null;
                        slotIcons[i].enabled = false;
                    }
                }
                if (slotQtyTexts != null && i < slotQtyTexts.Length && slotQtyTexts[i] != null)
                    slotQtyTexts[i].text = hasItem ? (list[i].category == ItemCategory.Weapon ? "EQ" : $"x{list[i].quantity}") : "";
                if (slotSelectBorders != null && i < slotSelectBorders.Length && slotSelectBorders[i] != null)
                    slotSelectBorders[i].color = (hasItem && i == _selectedSlot) ? _colAmber : _colBorder;
            }

            if (_selectedSlot >= 0 && _selectedSlot < list.Count)
            {
                var item = list[_selectedSlot];
                var meta = LookupItem(item.id);
                string rar = meta != null ? meta.rarity.ToString().ToUpperInvariant() : item.category.ToString().ToUpperInvariant();
                if (tooltipTitle != null) tooltipTitle.text = $"{item.displayName}  <color=#E09F3E>({rar})</color>";
                if (tooltipDesc != null) tooltipDesc.text = meta != null && !string.IsNullOrEmpty(meta.description) ? meta.description : item.description;
                if (tooltipUseButton != null) tooltipUseButton.interactable = true;
                if (tooltipUseLabel != null) tooltipUseLabel.text = item.category == ItemCategory.Weapon ? "EQUIP" : "USE ITEM";
            }
            else
            {
                if (tooltipTitle != null) tooltipTitle.text = "EMPTY SLOT";
                if (tooltipDesc != null) tooltipDesc.text = "Scavenge crates, robots, and wreckage to expand your bag.";
                if (tooltipUseButton != null) tooltipUseButton.interactable = false;
                if (tooltipUseLabel != null) tooltipUseLabel.text = "—";
            }
        }

        private void RefreshEquippedAndQuickSlots()
        {
            var sword = LookupItem("weapon_steel_sword");
            if (meleeIcon != null && sword != null && sword.icon != null) meleeIcon.sprite = sword.icon;
            if (meleeTitle != null) meleeTitle.text = "ORDINARY STEEL SWORD";
            if (meleeStats != null && statsSO != null)
                meleeStats.text = $"DMG: {Mathf.RoundToInt(statsSO.MeleeDamage)}   |   SPEED: FAST\nSpecial: Dash Thrust (Breaks Shields)";

            var carbine = LookupItem("weapon_m4_rifle");
            bool owned = rifleCtrl != null && rifleCtrl.hasWeaponOwned;
            if (rangedIcon != null && carbine != null && carbine.icon != null)
            {
                rangedIcon.sprite = carbine.icon;
                rangedIcon.color = owned ? Color.white : new Color(0.5f, 0.5f, 0.5f, 0.55f);
            }
            if (rangedTitle != null)
                rangedTitle.text = owned ? "SERVICE CARBINE (M4)" : "SERVICE CARBINE  <color=#8E9AA4>[UNARMED]</color>";
            if (rangedStats != null && statsSO != null)
                rangedStats.text = owned
                    ? $"DMG: {Mathf.RoundToInt(statsSO.RangedDamage)}   |   AMMO: {statsSO.ammoCount} / {statsSO.maxMagAmmo}"
                    : "Pick up the rifle inside the Stasis Bay.";

            for (int i = 0; i < quickItemIds.Length; i++)
            {
                var meta = LookupItem(quickItemIds[i]);
                int qty = 0;
                if (playerInventory != null)
                    qty = playerInventory.items.Where(it => it.id == quickItemIds[i]).Sum(it => it.quantity);

                if (quickIcons != null && i < quickIcons.Length && quickIcons[i] != null && meta != null)
                    quickIcons[i].sprite = meta.icon;
                if (quickTitles != null && i < quickTitles.Length && quickTitles[i] != null && meta != null)
                    quickTitles[i].text = meta.itemName;
                if (quickCounts != null && i < quickCounts.Length && quickCounts[i] != null)
                    quickCounts[i].text = $"x{qty}";
                if (quickUseButtons != null && i < quickUseButtons.Length && quickUseButtons[i] != null)
                    quickUseButtons[i].interactable = qty > 0;
            }
        }
    }
}
