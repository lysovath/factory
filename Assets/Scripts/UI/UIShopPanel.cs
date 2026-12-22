using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.UI
{
    // Controls the Build Catalog modal ([B]) and category filter tabs.
    public class UIShopPanel
    {
        private UIController _ui;
        private VisualElement _backdrop;
        private Label _balanceLabel;
        private VisualElement _cardsContainer;
        private readonly Dictionary<BuildingCategory, Button> _tabs = new Dictionary<BuildingCategory, Button>();
        private BuildingCategory _selectedCategory = BuildingCategory.All;

        public bool IsOpen => _backdrop != null && !_backdrop.ClassListContains("hidden");

        public void Bind(VisualElement root, UIController ui)
        {
            _ui = ui;
            _backdrop = root.Q<VisualElement>("shop-modal-backdrop");
            _balanceLabel = root.Q<Label>("shop-balance-label");
            _cardsContainer = root.Q<VisualElement>("shop-cards-container");
            root.Q<Button>("btn-close-shop")?.RegisterCallback<ClickEvent>(_ => Close());

            _tabs.Clear();
            BindTab(root, "tab-all", BuildingCategory.All);
            BindTab(root, "tab-extraction", BuildingCategory.Extraction);
            BindTab(root, "tab-transport", BuildingCategory.Transport);
            BindTab(root, "tab-processing", BuildingCategory.Processing);
            BindTab(root, "tab-selling", BuildingCategory.Selling);
        }

        private void BindTab(VisualElement root, string id, BuildingCategory category)
        {
            Button btn = root.Q<Button>(id);
            if (btn == null) return;
            _tabs[category] = btn;
            btn.RegisterCallback<ClickEvent>(_ =>
            {
                UIAudioManager.Instance?.PlaySfx(UISfxType.Click);
                _selectedCategory = category;
                UpdateTabs();
                RebuildCards();
            });
        }

        public void Open()
        {
            UIAudioManager.Instance?.PlaySfx(UISfxType.OpenModal);
            RefreshBalance();
            UpdateTabs();
            RebuildCards();
            _backdrop?.RemoveFromClassList("hidden");
        }

        public void Close() => _backdrop?.AddToClassList("hidden");

        public void RefreshBalance()
        {
            if (_balanceLabel != null)
                _balanceLabel.text = EconomyState.FormatRiel(EconomyState.BalanceRiel);
        }

        public void RebuildCards()
        {
            if (_cardsContainer == null || _ui == null) return;
            _cardsContainer.Clear();

            foreach (BuildingDefinition def in _ui.Catalog)
            {
                if (_selectedCategory != BuildingCategory.All && def.category != _selectedCategory)
                    continue;

                bool canAfford = EconomyState.CanAfford(def.costRiel);
                bool selected = _ui.ActiveTool == ToolMode.Place && _ui.SelectedBuilding != null && _ui.SelectedBuilding.id == def.id;

                var card = new VisualElement();
                card.AddToClassList("shop-card");
                if (selected) card.AddToClassList("shop-card-selected");
                if (!canAfford) card.AddToClassList("shop-card-locked");

                card.Add(MakeLabel(def.category.ToString().ToUpperInvariant(), "card-tag"));

                var stage = new VisualElement { pickingMode = PickingMode.Ignore };
                stage.AddToClassList("card-sprite-stage");
                var img = new VisualElement { pickingMode = PickingMode.Ignore };
                img.AddToClassList("card-sprite-img");
                Sprite icon = def.LoadIcon();
                if (icon != null) img.style.backgroundImage = new StyleBackground(icon);
                stage.Add(img);
                card.Add(stage);

                card.Add(MakeLabel(def.displayName, "card-name"));
                card.Add(MakeLabel(def.description, "card-desc"));

                Label price = MakeLabel(EconomyState.FormatRiel(def.costRiel), "card-price");
                if (!canAfford) price.AddToClassList("card-price-unaffordable");
                card.Add(price);

                var buyBtn = new Button { text = canAfford ? "PLACE" : "LOCKED" };
                buyBtn.AddToClassList("px-btn");
                buyBtn.AddToClassList("px-btn-xs");
                buyBtn.AddToClassList("px-btn-full");
                buyBtn.AddToClassList("px-btn-last");
                buyBtn.AddToClassList(canAfford ? "px-btn-moss" : "px-btn-disabled");
                buyBtn.SetEnabled(canAfford);

                BuildingDefinition picked = def;
                buyBtn.RegisterCallback<ClickEvent>(evt => { evt.StopPropagation(); _ui.SelectBuildingForPlacement(picked); });
                card.Add(buyBtn);

                if (canAfford)
                    card.RegisterCallback<ClickEvent>(_ => _ui.SelectBuildingForPlacement(picked));

                _cardsContainer.Add(card);
            }
        }

        private void UpdateTabs()
        {
            foreach (var kv in _tabs)
                kv.Value.EnableInClassList("tab-btn-active", kv.Key == _selectedCategory);
        }

        private static Label MakeLabel(string text, string className)
        {
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList(className);
            return lbl;
        }
    }
}
