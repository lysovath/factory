using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Factory.UI
{
    // Attach to your Canvas in Unity Editor and drag your HUD Text / Panel objects into the Inspector.
    public class HUDManager : MonoBehaviour
    {
        [Header("HUD Texts")]
        [SerializeField] private Text balanceText;
        [SerializeField] private Text incomeRateText;
        [SerializeField] private Text zoomText;

        [Header("Placement Banner")]
        [SerializeField] private GameObject placementBanner;
        [SerializeField] private Text placementNameText;

        [Header("Connected Scripts")]
        [SerializeField] private ShopUI shopUI;
        [SerializeField] private PauseSettingsUI pauseSettingsUI;
        [SerializeField] private BuildingPlacementController placementController;

        public bool IsAnyMenuOpen =>
            (shopUI != null && shopUI.IsOpen) ||
            (pauseSettingsUI != null && pauseSettingsUI.IsAnyMenuOpen);

        private const float BalanceFlashDuration = 0.45f;
        private static readonly Color InsufficientColor = new Color(1f, 0.35f, 0.35f, 1f);

        private float baseOrthoSize = 5f;
        private float zoomPercent = 100f;
        private string lastBannerLabel;
        private Color balanceDefaultColor = Color.white;
        private float balanceFlashTimer;

        private void Awake()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            if (placementController == null)
                placementController = FindFirstObjectByType<BuildingPlacementController>();
        }

        private void Start()
        {
            if (Camera.main != null && Camera.main.orthographic)
                baseOrthoSize = Camera.main.orthographicSize;

            if (balanceText != null)
                balanceDefaultColor = balanceText.color;

            RefreshTexts();
            UpdateZoomText();
        }

        private void OnEnable()
        {
            EconomyState.OnChanged += RefreshTexts;
            if (placementController != null)
                placementController.OnCannotAfford += HandleCannotAfford;
        }

        private void OnDisable()
        {
            EconomyState.OnChanged -= RefreshTexts;
            if (placementController != null)
                placementController.OnCannotAfford -= HandleCannotAfford;
        }

        private void HandleCannotAfford(Building prefab)
        {
            balanceFlashTimer = BalanceFlashDuration;
            if (prefab != null)
                SetPlacementLabel($"Not enough ៛ (need {EconomyState.FormatRiel(prefab.BuildCost)})");
        }

        private void Update()
        {
            if (placementBanner != null && placementController != null)
            {
                bool active = placementController.IsPlacing || placementController.IsSelling;
                placementBanner.SetActive(active);

                if (placementController.IsSelling)
                {
                    SetPlacementLabel("Sell Mode (50% refund)");
                }
                else if (placementController.IsPlacing && placementController.SelectedPrefab != null)
                {
                    Building prefab = placementController.SelectedPrefab;
                    string label = placementController.CanAffordSelected
                        ? $"{prefab.name} ({EconomyState.FormatRiel(prefab.BuildCost)})"
                        : $"Not enough ៛ (need {EconomyState.FormatRiel(prefab.BuildCost)})";
                    SetPlacementLabel(label);
                }
            }

            if (balanceFlashTimer > 0f && balanceText != null)
            {
                balanceFlashTimer = Mathf.Max(0f, balanceFlashTimer - Time.unscaledDeltaTime);
                float t = 1f - (balanceFlashTimer / BalanceFlashDuration);
                balanceText.color = Color.Lerp(InsufficientColor, balanceDefaultColor, t);
            }

            HandleHotkeys();
        }

        private void HandleHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (shopUI != null && shopUI.IsOpen) shopUI.CloseShop();
                else if (pauseSettingsUI != null && pauseSettingsUI.IsSettingsOpen) pauseSettingsUI.CloseSettings();
                else if (pauseSettingsUI != null && pauseSettingsUI.IsPauseOpen) pauseSettingsUI.ResumeGame();
                else if (placementController != null && placementController.IsPlacing) placementController.CancelPlacement();
                else if (placementController != null && placementController.IsSelling) placementController.ExitSellMode();
                else pauseSettingsUI?.OpenPause();
            }
            else if (kb.bKey.wasPressedThisFrame)
            {
                if (pauseSettingsUI == null || !pauseSettingsUI.IsAnyMenuOpen)
                    shopUI?.ToggleShop();
            }
            else if (kb.xKey.wasPressedThisFrame)
            {
                if (!IsAnyMenuOpen)
                    placementController?.ToggleSellMode();
            }
        }

        public void RefreshTexts()
        {
            if (balanceText != null)
                balanceText.text = EconomyState.FormatRiel(EconomyState.BalanceRiel);

            if (incomeRateText != null)
                incomeRateText.text = $"+{EconomyState.FormatRiel(EconomyState.IncomePerSecond)}/s";
        }

        // Hook these methods directly to your Unity Button OnClick() events in the Inspector!
        public void OpenShop()        => shopUI?.OpenShop();
        public void OpenPause()       => pauseSettingsUI?.OpenPause();
        public void OpenSettings()    => pauseSettingsUI?.OpenSettings(fromPause: false);
        public void RotateBuilding()  => placementController?.RotateClockwise();
        public void CancelPlacement()
        {
            placementController?.CancelPlacement();
            placementController?.ExitSellMode();
        }
        public void ToggleSellMode()  => placementController?.ToggleSellMode();
        public void ZoomIn()          => SetZoom(zoomPercent + 10f);
        public void ZoomOut()         => SetZoom(zoomPercent - 10f);

        public void SetPlacementLabel(string buildingName)
        {
            if (placementNameText == null || buildingName == lastBannerLabel) return;
            lastBannerLabel = buildingName;
            placementNameText.text = buildingName;
        }

        private void SetZoom(float newPercent)
        {
            zoomPercent = Mathf.Clamp(newPercent, 50f, 200f);
            if (Camera.main != null && Camera.main.orthographic)
                Camera.main.orthographicSize = baseOrthoSize * (100f / zoomPercent);
            UpdateZoomText();
        }

        private void UpdateZoomText()
        {
            if (zoomText != null)
                zoomText.text = $"{Mathf.RoundToInt(zoomPercent)}%";
        }
    }
}
