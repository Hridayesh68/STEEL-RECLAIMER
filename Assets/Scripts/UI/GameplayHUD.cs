using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Echoes.UI
{
    public class GameplayHUD : MonoBehaviour
    {
        [Header("Data & Systems")]
        public PlayerStatsSO statsSO;
        public PlayerInventory playerInventory;
        public PlayerInteractor interactor;
        public FemaleRobotRifleController rifleCtrl;
        public Sprite swordSprite;
        public Sprite carbineSprite;

        [Header("Top-Left Vitals")]
        public Image hpFill;
        public TMP_Text hpText;
        public Image batteryFill;
        public TMP_Text batteryText;
        public GameObject fuelBoostBadge;
        public TMP_Text fuelBoostText;

        [Header("Top-Center Compass")]
        public RectTransform compassMarker;
        public TMP_Text compassHeadingText;
        public Vector3 objectiveWorldPos = new Vector3(256f, 12f, 158f);

        [Header("Bottom-Right Combat & Quick Slots")]
        public Image activeWeaponIcon;
        public TMP_Text activeWeaponText;
        public TMP_Text ammoText;
        public TMP_Text quickCellCount;
        public TMP_Text quickFuelCount;

        [Header("Dynamic Prompts & Crosshair")]
        public GameObject promptRoot;
        public TMP_Text promptText;
        public TMP_Text toastText;
        public GameObject crosshairObj;

        private float _toastTimer;

        private void Start()
        {
            if (statsSO != null) statsSO.OnToast += ShowToast;
            if (toastText != null) toastText.text = "";
            if (promptRoot != null) promptRoot.SetActive(false);
            if (crosshairObj != null) crosshairObj.SetActive(false);
        }

        private void OnDestroy()
        {
            if (statsSO != null) statsSO.OnToast -= ShowToast;
        }

        public void ShowToast(string msg)
        {
            if (toastText != null) toastText.text = msg;
            _toastTimer = 3.0f;
        }

        private void Update()
        {
            if (statsSO != null)
            {
                if (hpFill != null) hpFill.fillAmount = statsSO.maxHP > 0 ? statsSO.currentHP / statsSO.maxHP : 0f;
                if (hpText != null) hpText.text = $"{Mathf.RoundToInt(statsSO.currentHP)} / {Mathf.RoundToInt(statsSO.maxHP)}";
                if (batteryFill != null) batteryFill.fillAmount = statsSO.maxBattery > 0 ? statsSO.currentBattery / statsSO.maxBattery : 0f;
                if (batteryText != null) batteryText.text = $"{Mathf.RoundToInt(statsSO.BatteryPercent)}%";

                bool buffActive = statsSO.fuelBuffTimer > 0.05f;
                if (fuelBoostBadge != null && fuelBoostBadge.activeSelf != buffActive)
                    fuelBoostBadge.SetActive(buffActive);
                if (buffActive && fuelBoostText != null)
                    fuelBoostText.text = $"{Mathf.CeilToInt(statsSO.fuelBuffTimer)}s";
            }

            if (activeWeaponIcon != null && activeWeaponText != null && ammoText != null && rifleCtrl != null && statsSO != null)
            {
                if (rifleCtrl.IsWeaponDrawn)
                {
                    activeWeaponIcon.sprite = carbineSprite;
                    activeWeaponText.text = rifleCtrl.equippedWeaponName.ToUpperInvariant();
                    ammoText.text = $"{statsSO.ammoCount} / {statsSO.maxMagAmmo}";
                }
                else
                {
                    activeWeaponIcon.sprite = swordSprite;
                    activeWeaponText.text = rifleCtrl.hasWeaponOwned ? "STEEL SWORD" : "UNARMED";
                    ammoText.text = rifleCtrl.hasWeaponOwned ? $"AMMO {statsSO.ammoCount}" : "FIND RIFLE";
                }
            }

            if (playerInventory != null)
            {
                if (quickCellCount != null) quickCellCount.text = $"x{playerInventory.GetCount(ItemCategory.BatteryCell)}";
                if (quickFuelCount != null) quickFuelCount.text = $"x{playerInventory.GetCount(ItemCategory.EnergyFuel)}";
            }

            if (promptRoot != null && promptText != null && interactor != null)
            {
                var p = interactor.NearestPickup;
                bool show = p != null;
                if (promptRoot.activeSelf != show) promptRoot.SetActive(show);
                if (show) promptText.text = p.GetPromptText();
            }

            if (crosshairObj != null && rifleCtrl != null)
            {
                bool showCross = rifleCtrl.hasWeaponOwned && rifleCtrl.isAiming;
                if (crosshairObj.activeSelf != showCross) crosshairObj.SetActive(showCross);
            }

            UpdateCompass();

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f && toastText != null)
                    toastText.text = "";
            }
        }

        private void UpdateCompass()
        {
            if (Camera.main == null || interactor == null) return;
            Vector3 toObj = objectiveWorldPos - interactor.transform.position;
            float dist = new Vector2(toObj.x, toObj.z).magnitude;
            float objYaw = Mathf.Atan2(toObj.x, toObj.z) * Mathf.Rad2Deg;
            float camYaw = Camera.main.transform.eulerAngles.y;
            float delta = Mathf.DeltaAngle(camYaw, objYaw);

            if (compassMarker != null)
            {
                float x = Mathf.Clamp(delta / 90f, -1f, 1f) * 190f;
                compassMarker.anchoredPosition = new Vector2(x, 0f);
            }
            if (compassHeadingText != null)
            {
                string dir = GetCardinal(camYaw);
                compassHeadingText.text = $"{dir}   |   OBJECTIVE {Mathf.RoundToInt(dist)}m";
            }
        }

        private static string GetCardinal(float yaw)
        {
            float y = ((yaw % 360f) + 360f) % 360f;
            if (y < 22.5f || y >= 337.5f) return "N";
            if (y < 67.5f) return "NE";
            if (y < 112.5f) return "E";
            if (y < 157.5f) return "SE";
            if (y < 202.5f) return "S";
            if (y < 247.5f) return "SW";
            if (y < 292.5f) return "W";
            return "NW";
        }
    }
}
