using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Echoes.UI
{
    [Serializable]
    public class MapPinData
    {
        public string pinName;
        public string statusLabel;
        [TextArea(2, 3)] public string description;
        public Vector3 worldPosition;
        public bool isLocked;
        public Button button;
    }

    public class MapUI : MonoBehaviour
    {
        [Header("Interactive Map Viewport")]
        public RectTransform mapContent;
        public Button btnZoomIn;
        public Button btnZoomOut;
        public float minZoom = 0.85f;
        public float maxZoom = 2.2f;
        public float zoomStep = 0.2f;

        [Header("Map Pins & Info Card")]
        public MapPinData[] pins;
        public GameObject pinInfoRoot;
        public TMP_Text pinTitleText;
        public TMP_Text pinStatusText;
        public TMP_Text pinDescText;
        public Button pinTrackButton;

        [Header("Quest Integration")]
        public GameplayHUD gameplayHUD;
        public TMP_Text mainQuestSummary;
        public TMP_Text sideQuestSummary;
        public TMP_Text questsTabMainText;
        public TMP_Text questsTabSideText;

        private float _zoom = 1f;
        private MapPinData _selectedPin;

        private void Start()
        {
            if (btnZoomIn != null) btnZoomIn.onClick.AddListener(() => AdjustZoom(zoomStep));
            if (btnZoomOut != null) btnZoomOut.onClick.AddListener(() => AdjustZoom(-zoomStep));
            if (pinTrackButton != null) pinTrackButton.onClick.AddListener(TrackSelectedPin);

            if (pins != null)
            {
                foreach (var p in pins)
                {
                    if (p == null || p.button == null) continue;
                    var captured = p;
                    p.button.onClick.AddListener(() => SelectPin(captured));
                }
            }

            if (pinInfoRoot != null) pinInfoRoot.SetActive(false);
            RefreshAll();
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (!gameObject.activeInHierarchy || Mouse.current == null) return;
            float scroll = Mouse.current.scroll.y.ReadValue();
            if (Mathf.Abs(scroll) > 0.1f)
                AdjustZoom(scroll > 0f ? zoomStep * 0.6f : -zoomStep * 0.6f);
#endif
        }

        public void AdjustZoom(float delta)
        {
            _zoom = Mathf.Clamp(_zoom + delta, minZoom, maxZoom);
            if (mapContent != null)
                mapContent.localScale = new Vector3(_zoom, _zoom, 1f);
        }

        public void SelectPin(MapPinData pin)
        {
            if (pin == null) return;
            _selectedPin = pin;
            if (pinInfoRoot != null) pinInfoRoot.SetActive(true);
            if (pinTitleText != null) pinTitleText.text = pin.pinName;
            if (pinStatusText != null)
                pinStatusText.text = pin.isLocked ? "<color=#C44434>LOCKED</color>" : $"<color=#E09F3E>{pin.statusLabel}</color>";
            if (pinDescText != null) pinDescText.text = pin.description;
            if (pinTrackButton != null) pinTrackButton.interactable = !pin.isLocked;
        }

        public void TrackSelectedPin()
        {
            if (_selectedPin == null || _selectedPin.isLocked) return;
            if (gameplayHUD != null)
            {
                gameplayHUD.objectiveWorldPos = _selectedPin.worldPosition;
                gameplayHUD.ShowToast($"Waypoint set: {_selectedPin.pinName}");
            }
        }

        public void RefreshAll()
        {
            string main =
                "<b>MAIN QUEST: ECHOES OF MIRA</b>\n" +
                "<color=#8E9AA4>Track Mira's encrypted biometric signal north.</color>\n\n" +
                "☑  Wake inside Stasis Bay\n" +
                "☐  Recover Service Carbine & exit Blast Door\n" +
                "☐  Defeat Unit-09 Cavern Gatekeeper\n" +
                "☐  Reach Nomad Camp & Death Valley Pass\n\n" +
                "<color=#E09F3E>Rewards: +800 XP  |  +200 Scrap  |  Core Cell</color>";

            string side =
                "<b>SIDE QUEST: SALVAGE REACTOR PARTS</b>\n" +
                "<color=#8E9AA4>Nomad Street Vendor — Biome 2</color>\n" +
                "Recover 3 pre-war fuel coils from ruined canyon vehicles.\n" +
                "<color=#43B8D8>Reward: +250 Scrap  |  Plasma Fuel x1</color>";

            if (mainQuestSummary != null) mainQuestSummary.text = main;
            if (sideQuestSummary != null) sideQuestSummary.text = side;
            if (questsTabMainText != null) questsTabMainText.text = main;
            if (questsTabSideText != null) questsTabSideText.text = side;
        }
    }
}
