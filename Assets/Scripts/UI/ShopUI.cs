using UnityEngine;
using UnityEngine.UI;

namespace Factory.UI
{
    // Attach to your Canvas or ShopPanel in Unity Editor.
    // Wire each Shop/Hotbar button's OnClick() to SelectBuilding(buildingPrefab) in the Inspector!
    public class ShopUI : MonoBehaviour
    {
        [Header("Shop Panel")]
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private Text shopBalanceText;

        [Header("Optional Category Tabs (Drag your card group GameObjects here)")]
        [SerializeField] private GameObject[] categoryGroups;

        [Header("Connected Scripts")]
        [SerializeField] private BuildingPlacementController placementController;
        [SerializeField] private HUDManager hudManager;

        public bool IsOpen => shopPanel != null && shopPanel.activeSelf;

        private void Start()
        {
            if (placementController == null)
                placementController = FindFirstObjectByType<BuildingPlacementController>();
            if (shopPanel != null) shopPanel.SetActive(false);
            RefreshBalance();
        }

        private void OnEnable()  => EconomyState.OnChanged += RefreshBalance;
        private void OnDisable() => EconomyState.OnChanged -= RefreshBalance;

        public void OpenShop()
        {
            RefreshBalance();
            if (shopPanel != null) shopPanel.SetActive(true);
        }

        public void CloseShop()
        {
            if (shopPanel != null) shopPanel.SetActive(false);
        }

        public void ToggleShop()
        {
            if (IsOpen) CloseShop();
            else OpenShop();
        }

        // Hook this to Category Tab buttons (pass 0 = All, 1 = Mining, 2 = Belts, etc.)
        public void ShowCategory(int tabIndex)
        {
            if (categoryGroups == null) return;
            for (int i = 0; i < categoryGroups.Length; i++)
            {
                if (categoryGroups[i] != null)
                    categoryGroups[i].SetActive(i == tabIndex);
            }
        }

        // Hook this to any Building Card or Hotbar Button OnClick() and drag the Building prefab into the slot!
        public void SelectBuilding(Building buildingPrefab)
        {
            if (buildingPrefab == null) return;

            if (!EconomyState.CanAfford(buildingPrefab.BuildCost))
            {
                Debug.Log($"Not enough Riel for {buildingPrefab.name} (cost: {EconomyState.FormatRiel(buildingPrefab.BuildCost)})");
                return;
            }

            CloseShop();
            hudManager?.SetPlacementLabel(buildingPrefab.name);
            placementController?.OnSelectBuilding(buildingPrefab);
        }

        private void RefreshBalance()
        {
            if (shopBalanceText != null)
                shopBalanceText.text = EconomyState.FormatRiel(EconomyState.BalanceRiel);
        }
    }
}
