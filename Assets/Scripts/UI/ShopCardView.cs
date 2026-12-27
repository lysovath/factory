using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Factory.UI
{
    /// <summary>
    /// Binds a <see cref="Building"/> prefab's metadata to a shop card UI object.
    /// Automatically resolves child elements matching the existing card hierarchy
    /// (Tag, Stage/Icon, Name, Desc, Price, PlaceBtn) if left unassigned.
    /// </summary>
    public class ShopCardView : MonoBehaviour
    {
        [SerializeField] private TMP_Text tagText;
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text descText;
        [SerializeField] private TMP_Text priceText;
        [SerializeField] private Button cardButton;
        [SerializeField] private Button placeButton;

        [Header("Affordability Colors")]
        [SerializeField] private Color affordablePriceColor = new Color(1f, 0.85f, 0.35f, 1f);
        [SerializeField] private Color unaffordablePriceColor = new Color(1f, 0.35f, 0.35f, 1f);

        private Building _building;
        private bool _defaultPriceColorCaptured;

        private void Awake()
        {
            AutoResolveReferences();
        }

        public void Bind(Building buildingPrefab, Action<Building> onSelect)
        {
            AutoResolveReferences();
            _building = buildingPrefab;
            if (_building == null) return;

            gameObject.name = $"Card_{_building.name}";

            if (tagText != null)
                tagText.text = _building.CategoryTag.ToUpperInvariant();

            if (iconImage != null)
            {
                Sprite sprite = _building.Icon;
                iconImage.sprite = sprite;
                iconImage.preserveAspect = true;
                iconImage.enabled = sprite != null;
            }

            if (nameText != null)
                nameText.text = _building.BuildingName;

            if (descText != null)
                descText.text = _building.Description;

            if (priceText != null)
            {
                if (!_defaultPriceColorCaptured)
                {
                    affordablePriceColor = priceText.color;
                    _defaultPriceColorCaptured = true;
                }
                priceText.text = EconomyState.FormatRiel(_building.BuildCost);
            }

            BindButton(cardButton, onSelect);
            if (placeButton != null && placeButton != cardButton)
                BindButton(placeButton, onSelect);

            RefreshAffordability();
        }

        public void RefreshAffordability()
        {
            if (_building == null || priceText == null) return;

            bool canAfford = EconomyState.CanAfford(_building.BuildCost);
            priceText.color = canAfford ? affordablePriceColor : unaffordablePriceColor;
        }

        private void BindButton(Button button, Action<Building> onSelect)
        {
            if (button == null) return;

            // Reset button event so cloned template cards don't keep old persistent Inspector calls.
            button.onClick = new Button.ButtonClickedEvent();
            if (onSelect != null)
            {
                Building target = _building;
                button.onClick.AddListener(() => onSelect(target));
            }
        }

        private void AutoResolveReferences()
        {
            if (tagText == null) tagText = FindChildComponent<TMP_Text>("Tag");
            if (iconImage == null) iconImage = FindChildComponent<Image>("Stage/Icon");
            if (nameText == null) nameText = FindChildComponent<TMP_Text>("Name");
            if (descText == null)
            {
                descText = FindChildComponent<TMP_Text>("Desc");
                if (descText == null) descText = FindChildComponent<TMP_Text>("Description");
            }
            if (priceText == null) priceText = FindChildComponent<TMP_Text>("Price");
            if (cardButton == null) cardButton = GetComponent<Button>();
            if (placeButton == null) placeButton = FindChildComponent<Button>("PlaceBtn");
        }

        private T FindChildComponent<T>(string path) where T : Component
        {
            Transform child = transform.Find(path);
            return child != null ? child.GetComponent<T>() : null;
        }
    }
}
