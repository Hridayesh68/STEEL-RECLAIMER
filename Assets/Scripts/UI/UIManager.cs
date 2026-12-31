using System.Collections;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Echoes.UI
{
    public class UIManager : MonoBehaviour
    {
        [Header("Shared Shell")]
        public GameObject menuRoot;
        public CanvasGroup menuRootGroup;
        public CanvasGroup[] tabGroups;       // 0 = Inventory, 1 = Map, 2 = Quests
        public Button[] tabButtons;
        public Image[] tabUnderlines;
        public TMP_Text topScrapText;
        public TMP_Text topCoreDataText;
        public TMP_Text topBatteryText;
        public TMP_Text bottomPromptText;

        [Header("HUD & Preview Studio")]
        public CanvasGroup hudGameplayGroup;
        public GameObject previewStudioRoot;

        [Header("Controllers & Data")]
        public PlayerStatsSO statsSO;
        public InventoryUI inventoryUI;
        public MapUI mapUI;
        public StarterAssetsInputs starterInputs;
        public FemaleRobotRifleController rifleCtrl;
        public PlayerInventory playerInventory;
        public PlayerInteractor playerInteractor;

        [Header("Style & Motion")]
        public Color accentAmber = new Color(0.878f, 0.624f, 0.243f, 1f);
        public Color mutedUnderline = new Color(0.18f, 0.227f, 0.267f, 0f);
        public float transitionDuration = 0.15f;

        public bool IsMenuOpen { get; private set; }
        public int ActiveTabIndex { get; private set; }

        private Coroutine _menuAnim;
        private Coroutine _tabAnim;

        private void Start()
        {
            if (statsSO != null)
                statsSO.OnChanged += RefreshTopBar;

            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    int idx = i;
                    if (tabButtons[i] != null)
                        tabButtons[i].onClick.AddListener(() => SwitchTab(idx));
                }
            }

            if (menuRoot != null) menuRoot.SetActive(false);
            if (menuRootGroup != null)
            {
                menuRootGroup.alpha = 0f;
                menuRootGroup.interactable = false;
                menuRootGroup.blocksRaycasts = false;
            }
            if (previewStudioRoot != null) previewStudioRoot.SetActive(false);
            SetHudVisible(true);
            RefreshTopBar();
            ApplyTabVisualsImmediate(0);
        }

        private void OnDestroy()
        {
            if (statsSO != null)
                statsSO.OnChanged -= RefreshTopBar;
            Time.timeScale = 1f;
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            bool toggleMenu = (Keyboard.current != null && (Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.iKey.wasPressedThisFrame))
                              || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
            if (toggleMenu)
            {
                SetMenuOpen(!IsMenuOpen);
                return;
            }

            if (!IsMenuOpen) return;

            bool closeMenu = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                             || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
            if (closeMenu)
            {
                SetMenuOpen(false);
                return;
            }

            int tabCount = tabGroups != null ? tabGroups.Length : 0;
            if (tabCount > 1)
            {
                bool prevTab = (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame)
                               || (Gamepad.current != null && Gamepad.current.leftShoulder.wasPressedThisFrame);
                bool nextTab = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                               || (Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame);
                if (prevTab) SwitchTab((ActiveTabIndex - 1 + tabCount) % tabCount);
                if (nextTab) SwitchTab((ActiveTabIndex + 1) % tabCount);
            }
#endif
        }

        public void SetMenuOpen(bool open)
        {
            if (IsMenuOpen == open && menuRoot != null && menuRoot.activeSelf == open)
                return;

            IsMenuOpen = open;
            Time.timeScale = open ? 0f : 1f;
            SetHudVisible(!open);

            if (rifleCtrl != null) rifleCtrl.inputBlocked = open;
            if (playerInventory != null) playerInventory.inputBlocked = open;
            if (playerInteractor != null) playerInteractor.inputBlocked = open;

            if (starterInputs != null)
            {
                starterInputs.cursorLocked = !open;
                starterInputs.cursorInputForLook = !open;
                if (open) starterInputs.look = Vector2.zero;
            }
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;

            if (previewStudioRoot != null)
                previewStudioRoot.SetActive(open && ActiveTabIndex == 0);

            if (open)
            {
                RefreshTopBar();
                if (inventoryUI != null) inventoryUI.RefreshAll();
                if (mapUI != null) mapUI.RefreshAll();
            }

            if (_menuAnim != null) StopCoroutine(_menuAnim);
            _menuAnim = StartCoroutine(AnimateMenu(open));
        }

        public void SwitchTab(int index)
        {
            if (tabGroups == null || tabGroups.Length == 0) return;
            index = Mathf.Clamp(index, 0, tabGroups.Length - 1);
            if (index == ActiveTabIndex && tabGroups[index].alpha > 0.9f) return;

            int prev = ActiveTabIndex;
            ActiveTabIndex = index;
            if (previewStudioRoot != null)
                previewStudioRoot.SetActive(IsMenuOpen && ActiveTabIndex == 0);

            if (bottomPromptText != null)
            {
                bottomPromptText.text = index switch
                {
                    0 => "[A / Enter] Equip / Upgrade     [X] Use Slot     [Q / E] Switch Tab     [B / Esc] Close",
                    1 => "[Click Pin] Details     [Scroll / +-] Zoom     [Q / E] Switch Tab     [B / Esc] Close",
                    _ => "[A / Enter] Track Quest     [Q / E] Switch Tab     [B / Esc] Close"
                };
            }

            if (index == 0 && inventoryUI != null) inventoryUI.RefreshAll();
            if (index >= 1 && mapUI != null) mapUI.RefreshAll();

            if (_tabAnim != null) StopCoroutine(_tabAnim);
            _tabAnim = StartCoroutine(AnimateTabSwitch(prev, index));
        }

        public void RefreshTopBar()
        {
            if (statsSO == null) return;
            if (topScrapText != null) topScrapText.text = $"SCRAP  <color=#EAECEF>{statsSO.scrap}</color>";
            if (topCoreDataText != null) topCoreDataText.text = $"CORE DATA  <color=#EAECEF>{statsSO.coreData}</color>";
            if (topBatteryText != null) topBatteryText.text = $"BATTERY  <color=#43B8D8>{Mathf.RoundToInt(statsSO.BatteryPercent)}%</color>";
        }

        private void SetHudVisible(bool visible)
        {
            if (hudGameplayGroup == null) return;
            hudGameplayGroup.alpha = visible ? 1f : 0f;
            hudGameplayGroup.interactable = visible;
            hudGameplayGroup.blocksRaycasts = visible;
        }

        private void ApplyTabVisualsImmediate(int active)
        {
            if (tabGroups == null) return;
            for (int i = 0; i < tabGroups.Length; i++)
            {
                bool on = i == active;
                if (tabGroups[i] != null)
                {
                    tabGroups[i].alpha = on ? 1f : 0f;
                    tabGroups[i].interactable = on;
                    tabGroups[i].blocksRaycasts = on;
                    tabGroups[i].gameObject.SetActive(on);
                }
                UpdateTabButtonVisual(i, on);
            }
        }

        private void UpdateTabButtonVisual(int i, bool active)
        {
            if (tabUnderlines != null && i < tabUnderlines.Length && tabUnderlines[i] != null)
                tabUnderlines[i].color = active ? accentAmber : mutedUnderline;
            if (tabButtons != null && i < tabButtons.Length && tabButtons[i] != null)
            {
                var lbl = tabButtons[i].GetComponentInChildren<TMP_Text>();
                if (lbl != null) lbl.color = active ? accentAmber : new Color(0.75f, 0.79f, 0.82f, 1f);
            }
        }

        private IEnumerator AnimateMenu(bool open)
        {
            if (menuRoot == null || menuRootGroup == null) yield break;
            if (open) menuRoot.SetActive(true);

            menuRootGroup.interactable = open;
            menuRootGroup.blocksRaycasts = open;

            float startA = menuRootGroup.alpha;
            float endA = open ? 1f : 0f;
            Vector3 startS = open ? new Vector3(0.97f, 0.97f, 1f) : Vector3.one;
            Vector3 endS = open ? Vector3.one : new Vector3(0.97f, 0.97f, 1f);

            float t = 0f;
            while (t < transitionDuration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / transitionDuration));
                menuRootGroup.alpha = Mathf.Lerp(startA, endA, u);
                menuRoot.transform.localScale = Vector3.Lerp(startS, endS, u);
                yield return null;
            }
            menuRootGroup.alpha = endA;
            menuRoot.transform.localScale = endS;
            if (!open) menuRoot.SetActive(false);
        }

        private IEnumerator AnimateTabSwitch(int prev, int next)
        {
            for (int i = 0; i < tabGroups.Length; i++)
                UpdateTabButtonVisual(i, i == next);

            var gPrev = prev >= 0 && prev < tabGroups.Length ? tabGroups[prev] : null;
            var gNext = tabGroups[next];
            if (gNext != null)
            {
                gNext.gameObject.SetActive(true);
                gNext.alpha = 0f;
                gNext.interactable = true;
                gNext.blocksRaycasts = true;
                gNext.transform.localScale = new Vector3(0.985f, 0.985f, 1f);
            }
            if (gPrev != null && gPrev != gNext)
            {
                gPrev.interactable = false;
                gPrev.blocksRaycasts = false;
            }

            float t = 0f;
            while (t < transitionDuration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / transitionDuration));
                if (gPrev != null && gPrev != gNext) gPrev.alpha = 1f - u;
                if (gNext != null)
                {
                    gNext.alpha = u;
                    gNext.transform.localScale = Vector3.Lerp(new Vector3(0.985f, 0.985f, 1f), Vector3.one, u);
                }
                yield return null;
            }
            if (gPrev != null && gPrev != gNext)
            {
                gPrev.alpha = 0f;
                gPrev.gameObject.SetActive(false);
            }
            if (gNext != null)
            {
                gNext.alpha = 1f;
                gNext.transform.localScale = Vector3.one;
            }
        }
    }
}
