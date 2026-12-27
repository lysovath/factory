using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Factory.UI
{
    /// <summary>
    /// Dynamically populates shop building cards from a list of <see cref="Building"/> prefabs.
    /// Attach to ShopPanel or UI_Canvas, assign CardsRow, a card template (e.g. Card_StoneFurnace),
    /// and your building prefabs.
    /// </summary>
    public class ShopCardGenerator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ShopUI shopUI;
        [SerializeField] private BuildingPlacementController placementController;
        [SerializeField] private Transform cardsContainer;
        [SerializeField] private GameObject cardTemplate;

        [Header("Shop Buildings")]
        [SerializeField] private List<Building> buildings = new List<Building>();

        [Header("Options")]
        [SerializeField] private bool generateOnStart = true;
        [SerializeField] private bool clearExistingChildren = true;
        [SerializeField] private bool autoFitPanelToCards = true;
        [SerializeField] private RectTransform shopWindowPanel;

        private readonly List<ShopCardView> _spawnedCards = new List<ShopCardView>();

        private void Awake()
        {
            if (shopUI == null)
                shopUI = GetComponentInParent<ShopUI>();
            if (shopUI == null)
                shopUI = FindFirstObjectByType<ShopUI>();
            if (placementController == null)
                placementController = FindFirstObjectByType<BuildingPlacementController>();
        }

        private void Start()
        {
            if (generateOnStart)
                GenerateCards();
        }

        private void OnEnable()
        {
            EconomyState.OnChanged += RefreshAffordability;
            RefreshAffordability();
        }

        private void OnDisable()
        {
            EconomyState.OnChanged -= RefreshAffordability;
        }

        public void SetBuildings(List<Building> newBuildings)
        {
            buildings = newBuildings ?? new List<Building>();
            GenerateCards();
        }

        [ContextMenu("Generate Cards")]
        public void GenerateCards()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("ShopCardGenerator: GenerateCards runs in Play Mode to avoid modifying scene cards.", this);
                return;
            }

            if (cardsContainer == null || cardTemplate == null)
            {
                Debug.LogWarning("ShopCardGenerator: assign both cardsContainer and cardTemplate in the Inspector.", this);
                return;
            }

            ClearSpawnedCards();

            bool templateIsChildOfContainer = cardTemplate.transform.IsChildOf(cardsContainer);
            if (templateIsChildOfContainer)
                cardTemplate.SetActive(false);

            if (clearExistingChildren)
            {
                for (int i = cardsContainer.childCount - 1; i >= 0; i--)
                {
                    Transform child = cardsContainer.GetChild(i);
                    if (child.gameObject == cardTemplate) continue;
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
            }

            foreach (Building prefab in buildings)
            {
                if (prefab == null) continue;

                GameObject cardObj = Instantiate(cardTemplate, cardsContainer);
                cardObj.SetActive(true);

                ShopCardView view = cardObj.GetComponent<ShopCardView>();
                if (view == null)
                    view = cardObj.AddComponent<ShopCardView>();

                view.Bind(prefab, OnCardSelected);
                _spawnedCards.Add(view);
            }

            if (autoFitPanelToCards)
                RebuildPanelLayout();
        }

        private void RebuildPanelLayout()
        {
            // Release fixed row height so wrapped descriptions can grow cards vertically.
            LayoutElement rowLayout = cardsContainer.GetComponent<LayoutElement>();
            if (rowLayout != null)
            {
                rowLayout.minHeight = -1f;
                rowLayout.preferredHeight = -1f;
            }

            RectTransform panelRect = shopWindowPanel != null
                ? shopWindowPanel
                : cardsContainer.parent as RectTransform;

            if (panelRect != null)
            {
                ContentSizeFitter fitter = panelRect.GetComponent<ContentSizeFitter>();
                if (fitter == null)
                    fitter = panelRect.gameObject.AddComponent<ContentSizeFitter>();

                fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            Canvas.ForceUpdateCanvases();

            for (int i = 0; i < _spawnedCards.Count; i++)
            {
                if (_spawnedCards[i] != null && _spawnedCards[i].transform is RectTransform cardRect)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(cardRect);
            }

            if (cardsContainer is RectTransform cardsRect)
                LayoutRebuilder.ForceRebuildLayoutImmediate(cardsRect);

            if (panelRect != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(panelRect);
        }

        public void RefreshAffordability()
        {
            for (int i = 0; i < _spawnedCards.Count; i++)
            {
                if (_spawnedCards[i] != null)
                    _spawnedCards[i].RefreshAffordability();
            }
        }

        private void ClearSpawnedCards()
        {
            for (int i = 0; i < _spawnedCards.Count; i++)
            {
                if (_spawnedCards[i] != null)
                    Destroy(_spawnedCards[i].gameObject);
            }
            _spawnedCards.Clear();
        }

        private void OnCardSelected(Building buildingPrefab)
        {
            if (buildingPrefab == null) return;

            shopUI?.CloseShop();

            if (placementController != null)
                placementController.OnSelectBuilding(buildingPrefab);
            else
                shopUI?.SelectBuilding(buildingPrefab);
        }
    }
}
