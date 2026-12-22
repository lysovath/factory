using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory.UI
{
    /// <summary>
    /// Phase 1 + Phase 2 UI Controller (Sage-Works Pixel-Craft Theme).
    /// Launches straight into live gameplay (continuous-play flow — no Title Screen / no New Sandbox Map).
    /// Manages: Riel Ledger HUD, Direct Quick-Build Hotbar ([1-5]), Hover Tooltip, Placement/Move Banner,
    /// Build Catalog ([B]), Machine Inspector Drawer, Delete 50% Refund Modal, Account Switcher, Pause ([ESC]), &amp; Settings.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class UIController : MonoBehaviour
    {
        private const string PrefMasterVol = "UI_VolMaster";
        private const string PrefBgmVol = "UI_VolBgm";
        private const string PrefSfxVol = "UI_VolSfx";
        private const string PrefGridMode = "UI_GridMode";

        private static readonly string[] FacingLabels = { "North", "East", "South", "West" };

        public static UIController Instance { get; private set; }

        [Header("Catalog (Optional Override)")]
        [SerializeField] private List<BuildingDefinition> customCatalog = new List<BuildingDefinition>();

        private UIDocument _uiDocument;
        private VisualElement _root;

        // Main HUD elements
        private Label _hudBalanceLabel;
        private Label _hudRateLabel;
        private Label _hudZoomLabel;
        private Button _btnHudAudio;
        private VisualElement _iconHudAudio;
        private VisualElement _hotbarSlotsContainer;
        private Button _btnOpenShop;
        private Button _btnToolMove;
        private Button _btnToolRotate;
        private Button _btnToolDelete;

        // Contextual hover tooltip elements
        private VisualElement _hotbarTooltip;
        private Label _tooltipTitle;
        private Label _tooltipCost;
        private Label _tooltipDesc;

        // Placement / Move bar elements
        private VisualElement _placementBar;
        private VisualElement _placementIcon;
        private Label _placementTitle;
        private Label _placementSub;

        // Phase 2: Machine Inspector Drawer
        private VisualElement _inspectorDrawer;
        private VisualElement _inspectorSprite;
        private Label _inspectorName;
        private Label _inspectorMeta;
        private VisualElement _inspectorStatusDot;
        private Label _inspectorStatusLabel;
        private Label _inspectorFacingLabel;
        private Label _inspectorRoleLabel;
        private VisualElement _inspectorInputRow;
        private Label _inspectorInputValue;
        private VisualElement _inspectorInputFill;
        private Label _inspectorOutputValue;
        private VisualElement _inspectorOutputFill;
        private Button _btnInspectorDelete;

        // Shop modal elements
        private VisualElement _shopBackdrop;
        private Label _shopBalanceLabel;
        private VisualElement _shopCardsContainer;
        private readonly Dictionary<BuildingCategory, Button> _tabButtons = new Dictionary<BuildingCategory, Button>();

        // Pause modal elements
        private VisualElement _pauseBackdrop;
        private Label _pauseAccountName;
        private Label _pauseStatMachines;
        private Label _pauseStatBalance;
        private Label _pauseStatTime;

        // Phase 2: Delete & 50% Refund Modal
        private VisualElement _deleteBackdrop;
        private VisualElement _deleteSprite;
        private Label _deleteName;
        private Label _deleteCoords;
        private Label _deleteRefundLabel;

        // Phase 2: Account Switcher Modal
        private VisualElement _accountBackdrop;
        private VisualElement _accountListContainer;
        private TextField _inputNewAccount;

        // Settings modal elements
        private VisualElement _settingsBackdrop;
        private Slider _sliderMaster;
        private Slider _sliderBgm;
        private Slider _sliderSfx;
        private Label _lblMaster;
        private Label _lblBgm;
        private Label _lblSfx;
        private Button _btnToggleFullscreen;
        private Button _btnToggleGrid;

        // Runtime state
        private List<BuildingDefinition> _catalog;
        private BuildingCategory _selectedCategory = BuildingCategory.All;
        private BuildingDefinition _selectedBuilding;
        private BuildingDefinition _movingBannerDef;
        private ToolMode _activeTool = ToolMode.Select;
        private int _facingIndex = 1; // East
        private float _zoomPercent = 100f;
        private bool _isMuted;
        private GridOverlayMode _gridOverlayMode = GridOverlayMode.OnBuild;
        private float _elapsedPlaySeconds;
        private bool _openedSettingsFromPause;

        // Inspector & Delete modal live references
        private Building _inspectedBuilding;
        private BuildingDefinition _inspectedDef;
        private long _inspectedCostRiel;
        private float _inspectorRefreshTimer;

        private Building _pendingDeleteBuilding;

        public bool IsAnyModalOpen =>
            IsVisible(_shopBackdrop) ||
            IsVisible(_pauseBackdrop) ||
            IsVisible(_settingsBackdrop) ||
            IsVisible(_deleteBackdrop) ||
            IsVisible(_accountBackdrop);

        public ToolMode ActiveTool => _activeTool;
        public BuildingDefinition SelectedBuilding => _selectedBuilding;
        public IReadOnlyList<BuildingDefinition> Catalog => _catalog;
        public int FacingIndex => _facingIndex;
        public float ElapsedPlaySeconds => _elapsedPlaySeconds;

        /// <summary>
        /// Teammates &amp; UIGameplayBridge check this before handling grid clicks
        /// so clicking UI buttons, hotbar slots, or the inspector never clicks through onto the map.
        /// </summary>
        public bool IsPointerOverUI
        {
            get
            {
                if (IsAnyModalOpen) return true;
                if (_root == null || _root.panel == null || Mouse.current == null) return false;
                Vector2 screenPos = Mouse.current.position.ReadValue();
                Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
                VisualElement picked = _root.panel.Pick(panelPos);
                return picked != null && picked != _root;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _uiDocument = GetComponent<UIDocument>();
            _catalog = (customCatalog != null && customCatalog.Count > 0)
                ? customCatalog
                : BuildingCatalog.CreateDefaultCatalog();
        }

        private void OnEnable()
        {
            BindVisualTree();
            LoadSavedSettings();
            SubscribeEconomy();
            RefreshEconomyLabels();
            RefreshAccountLabels();
            RebuildHotbarSlots();
            RebuildShopCards();
            SetToolMode(ToolMode.Select);
        }

        private void OnDisable()
        {
            UnsubscribeEconomy();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!IsVisible(_pauseBackdrop) && !IsVisible(_accountBackdrop))
            {
                _elapsedPlaySeconds += Time.unscaledDeltaTime;
            }

            if (IsVisible(_pauseBackdrop) && _pauseStatTime != null)
            {
                _pauseStatTime.text = FormatPlaytime(_elapsedPlaySeconds);
            }

            if (_inspectedBuilding != null && IsVisible(_inspectorDrawer))
            {
                _inspectorRefreshTimer += Time.unscaledDeltaTime;
                if (_inspectorRefreshTimer >= 0.25f)
                {
                    _inspectorRefreshTimer = 0f;
                    RefreshInspector();
                }
            }

            HandleShortcuts();
        }

        private void BindVisualTree()
        {
            _root = _uiDocument.rootVisualElement;
            if (_root == null) return;

            _root.pickingMode = PickingMode.Ignore;
            _root.style.flexGrow = 1f;
            _root.style.flexShrink = 0f;
            _root.style.width = Length.Percent(100);
            _root.style.height = Length.Percent(100);

            // HUD
            _hudBalanceLabel = _root.Q<Label>("hud-balance-label");
            _hudRateLabel = _root.Q<Label>("hud-rate-label");
            _hudZoomLabel = _root.Q<Label>("hud-zoom-label");
            _btnHudAudio = _root.Q<Button>("btn-hud-audio");
            _iconHudAudio = _root.Q<VisualElement>("icon-hud-audio");
            _hotbarSlotsContainer = _root.Q<VisualElement>("hotbar-slots");
            _btnOpenShop = _root.Q<Button>("btn-open-shop");
            _btnToolMove = _root.Q<Button>("btn-tool-move");
            _btnToolRotate = _root.Q<Button>("btn-tool-rotate");
            _btnToolDelete = _root.Q<Button>("btn-tool-delete");

            _btnHudAudio?.RegisterCallback<ClickEvent>(_ => ToggleMute());
            _root.Q<Button>("btn-hud-help")?.RegisterCallback<ClickEvent>(_ => OpenSettings(fromPause: false));
            _root.Q<Button>("btn-hud-pause")?.RegisterCallback<ClickEvent>(_ => OpenPause());
            _btnOpenShop?.RegisterCallback<ClickEvent>(_ => OpenShop());

            _btnToolMove?.RegisterCallback<ClickEvent>(_ => ToggleTool(ToolMode.Move));
            _btnToolRotate?.RegisterCallback<ClickEvent>(_ => RotateSelection());
            _btnToolDelete?.RegisterCallback<ClickEvent>(_ => ToggleTool(ToolMode.Delete));

            _root.Q<Button>("btn-zoom-out")?.RegisterCallback<ClickEvent>(_ => AdjustZoom(-10f));
            _root.Q<Button>("btn-zoom-in")?.RegisterCallback<ClickEvent>(_ => AdjustZoom(10f));

            // Contextual Hotbar Tooltip
            _hotbarTooltip = _root.Q<VisualElement>("hotbar-tooltip");
            _tooltipTitle = _root.Q<Label>("tooltip-title");
            _tooltipCost = _root.Q<Label>("tooltip-cost");
            _tooltipDesc = _root.Q<Label>("tooltip-desc");

            BindToolHover(_btnOpenShop, "Build Catalog", "[B]", "Browse all machines by category.");
            BindToolHover(_btnToolMove, "Move Building", "[M]", "Click a placed building to reposition it for free.");
            BindToolHover(_btnToolRotate, "Rotate 90°", "[R]", "Cycle facing direction (N / E / S / W).");
            BindToolHover(_btnToolDelete, "Demolish", "[DEL]", "Click a building to demolish for a 50% Riel refund.");

            // Placement / Move Bar
            _placementBar = _root.Q<VisualElement>("placement-bar");
            _placementIcon = _root.Q<VisualElement>("placement-icon");
            _placementTitle = _root.Q<Label>("placement-title");
            _placementSub = _root.Q<Label>("placement-sub");
            _root.Q<Button>("btn-cancel-placement")?.RegisterCallback<ClickEvent>(_ => CancelPlacement());

            // Machine Inspector Drawer
            _inspectorDrawer = _root.Q<VisualElement>("inspector-drawer");
            _inspectorSprite = _root.Q<VisualElement>("inspector-sprite");
            _inspectorName = _root.Q<Label>("inspector-name");
            _inspectorMeta = _root.Q<Label>("inspector-meta");
            _inspectorStatusDot = _root.Q<VisualElement>("inspector-status-dot");
            _inspectorStatusLabel = _root.Q<Label>("inspector-status-label");
            _inspectorFacingLabel = _root.Q<Label>("inspector-facing-label");
            _inspectorRoleLabel = _root.Q<Label>("inspector-role-label");
            _inspectorInputRow = _root.Q<VisualElement>("inspector-input-row");
            _inspectorInputValue = _root.Q<Label>("inspector-input-value");
            _inspectorInputFill = _root.Q<VisualElement>("inspector-input-fill");
            _inspectorOutputValue = _root.Q<Label>("inspector-output-value");
            _inspectorOutputFill = _root.Q<VisualElement>("inspector-output-fill");
            _btnInspectorDelete = _root.Q<Button>("btn-inspector-delete");

            _root.Q<Button>("btn-close-inspector")?.RegisterCallback<ClickEvent>(_ => UIGameplayBridge.Instance?.ClearInspection());
            _root.Q<Button>("btn-inspector-move")?.RegisterCallback<ClickEvent>(_ =>
            {
                if (_inspectedBuilding != null) UIGameplayBridge.Instance?.StartMovingBuilding(_inspectedBuilding);
            });
            _root.Q<Button>("btn-inspector-rotate")?.RegisterCallback<ClickEvent>(_ =>
            {
                if (_inspectedBuilding != null) UIGameplayBridge.Instance?.RotateBuildingInPlace(_inspectedBuilding);
            });
            _btnInspectorDelete?.RegisterCallback<ClickEvent>(_ =>
            {
                if (_inspectedBuilding != null) UIGameplayBridge.Instance?.RequestDeleteBuilding(_inspectedBuilding);
            });

            // Shop Modal
            _shopBackdrop = _root.Q<VisualElement>("shop-modal-backdrop");
            _shopBalanceLabel = _root.Q<Label>("shop-balance-label");
            _shopCardsContainer = _root.Q<VisualElement>("shop-cards-container");
            _root.Q<Button>("btn-close-shop")?.RegisterCallback<ClickEvent>(_ => CloseShop());

            _tabButtons.Clear();
            BindCategoryTab("tab-all", BuildingCategory.All);
            BindCategoryTab("tab-extraction", BuildingCategory.Extraction);
            BindCategoryTab("tab-transport", BuildingCategory.Transport);
            BindCategoryTab("tab-processing", BuildingCategory.Processing);
            BindCategoryTab("tab-selling", BuildingCategory.Selling);

            // Pause Modal
            _pauseBackdrop = _root.Q<VisualElement>("pause-modal-backdrop");
            _pauseAccountName = _root.Q<Label>("pause-account-name");
            _pauseStatMachines = _root.Q<Label>("pause-stat-machines");
            _pauseStatBalance = _root.Q<Label>("pause-stat-balance");
            _pauseStatTime = _root.Q<Label>("pause-stat-time");

            _root.Q<Button>("btn-pause-resume")?.RegisterCallback<ClickEvent>(_ => ClosePause());
            _root.Q<Button>("btn-pause-settings")?.RegisterCallback<ClickEvent>(_ => OpenSettings(fromPause: true));
            _root.Q<Button>("btn-pause-account")?.RegisterCallback<ClickEvent>(_ => OpenAccountModal());
            _root.Q<Button>("btn-pause-quit")?.RegisterCallback<ClickEvent>(_ => QuitGame());

            // Delete & 50% Refund Modal
            _deleteBackdrop = _root.Q<VisualElement>("delete-modal-backdrop");
            _deleteSprite = _root.Q<VisualElement>("delete-sprite");
            _deleteName = _root.Q<Label>("delete-name");
            _deleteCoords = _root.Q<Label>("delete-coords");
            _deleteRefundLabel = _root.Q<Label>("delete-refund-label");
            _root.Q<Button>("btn-close-delete")?.RegisterCallback<ClickEvent>(_ => CloseDeleteConfirmation());
            _root.Q<Button>("btn-delete-cancel")?.RegisterCallback<ClickEvent>(_ => CloseDeleteConfirmation());
            _root.Q<Button>("btn-delete-confirm")?.RegisterCallback<ClickEvent>(_ => ConfirmDeleteBuilding());

            // Account Switcher Modal
            _accountBackdrop = _root.Q<VisualElement>("account-modal-backdrop");
            _accountListContainer = _root.Q<VisualElement>("account-list-container");
            _inputNewAccount = _root.Q<TextField>("input-new-account");
            _root.Q<Button>("btn-close-account")?.RegisterCallback<ClickEvent>(_ => CloseAccountModal());
            _root.Q<Button>("btn-create-account")?.RegisterCallback<ClickEvent>(_ => CreateAccountFromInput());

            // Settings Modal
            _settingsBackdrop = _root.Q<VisualElement>("settings-modal-backdrop");
            _sliderMaster = _root.Q<Slider>("slider-vol-master");
            _sliderBgm = _root.Q<Slider>("slider-vol-bgm");
            _sliderSfx = _root.Q<Slider>("slider-vol-sfx");
            _lblMaster = _root.Q<Label>("lbl-vol-master");
            _lblBgm = _root.Q<Label>("lbl-vol-bgm");
            _lblSfx = _root.Q<Label>("lbl-vol-sfx");
            _btnToggleFullscreen = _root.Q<Button>("btn-toggle-fullscreen");
            _btnToggleGrid = _root.Q<Button>("btn-toggle-grid");

            _sliderMaster?.RegisterValueChangedCallback(_ => UpdateAudioLabelsAndApply());
            _sliderBgm?.RegisterValueChangedCallback(_ => UpdateAudioLabelsAndApply());
            _sliderSfx?.RegisterValueChangedCallback(_ => UpdateAudioLabelsAndApply());
            _btnToggleFullscreen?.RegisterCallback<ClickEvent>(_ => ToggleDisplayMode());
            _btnToggleGrid?.RegisterCallback<ClickEvent>(_ => ToggleGridLines());

            _root.Q<Button>("btn-close-settings")?.RegisterCallback<ClickEvent>(_ => CloseSettings());
            _root.Q<Button>("btn-settings-reset")?.RegisterCallback<ClickEvent>(_ => ResetSettingsToDefaults());
            _root.Q<Button>("btn-settings-save")?.RegisterCallback<ClickEvent>(_ => SaveAndCloseSettings());
        }

        private void BindToolHover(VisualElement el, string title, string badge, string desc)
        {
            if (el == null) return;
            el.RegisterCallback<PointerEnterEvent>(_ => ShowTooltip(title, badge, desc));
            el.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());
        }

        private void BindCategoryTab(string buttonName, BuildingCategory category)
        {
            Button btn = _root.Q<Button>(buttonName);
            if (btn == null) return;
            _tabButtons[category] = btn;
            btn.RegisterCallback<ClickEvent>(_ =>
            {
                _selectedCategory = category;
                UpdateTabVisuals();
                RebuildShopCards();
            });
        }

        private void HandleShortcuts()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (IsVisible(_deleteBackdrop)) CloseDeleteConfirmation();
                    else if (IsVisible(_accountBackdrop)) CloseAccountModal();
                    else if (IsVisible(_settingsBackdrop)) CloseSettings();
                    else if (IsVisible(_shopBackdrop)) CloseShop();
                    else if (IsVisible(_pauseBackdrop)) ClosePause();
                    else if (_activeTool == ToolMode.Place || (UIGameplayBridge.Instance != null && UIGameplayBridge.Instance.IsMovingExisting))
                        CancelPlacement();
                    else if (_activeTool != ToolMode.Select) SetToolMode(ToolMode.Select);
                    else if (_inspectedBuilding != null) UIGameplayBridge.Instance?.ClearInspection();
                    else OpenPause();
                    return;
                }

                // Allow Enter to confirm in Delete modal or Create Account modal
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    if (IsVisible(_deleteBackdrop))
                    {
                        ConfirmDeleteBuilding();
                        return;
                    }
                    if (IsVisible(_accountBackdrop) && _inputNewAccount != null && !string.IsNullOrWhiteSpace(_inputNewAccount.value))
                    {
                        CreateAccountFromInput();
                        return;
                    }
                }

                if (IsAnyModalOpen)
                {
                    if (kb.bKey.wasPressedThisFrame && IsVisible(_shopBackdrop)) CloseShop();
                    return;
                }

                if (kb.bKey.wasPressedThisFrame)
                {
                    OpenShop();
                    return;
                }

                if (kb.digit1Key.wasPressedThisFrame) ToggleHotbarSlot(0);
                else if (kb.digit2Key.wasPressedThisFrame) ToggleHotbarSlot(1);
                else if (kb.digit3Key.wasPressedThisFrame) ToggleHotbarSlot(2);
                else if (kb.digit4Key.wasPressedThisFrame) ToggleHotbarSlot(3);
                else if (kb.digit5Key.wasPressedThisFrame) ToggleHotbarSlot(4);

                if (kb.rKey.wasPressedThisFrame) RotateSelection();
                if (kb.mKey.wasPressedThisFrame)
                {
                    if (_inspectedBuilding != null && _activeTool == ToolMode.Select)
                        UIGameplayBridge.Instance?.StartMovingBuilding(_inspectedBuilding);
                    else
                        ToggleTool(ToolMode.Move);
                }
                if (kb.deleteKey.wasPressedThisFrame)
                {
                    if (_inspectedBuilding != null && _activeTool == ToolMode.Select)
                        UIGameplayBridge.Instance?.RequestDeleteBuilding(_inspectedBuilding);
                    else
                        ToggleTool(ToolMode.Delete);
                }
            }

            // GDD Rule: Right click cancels building placement / move / tool
            if (mouse != null && mouse.rightButton.wasPressedThisFrame && !IsAnyModalOpen)
            {
                if (_activeTool == ToolMode.Place || (UIGameplayBridge.Instance != null && UIGameplayBridge.Instance.IsMovingExisting))
                {
                    CancelPlacement();
                }
                else if (_activeTool != ToolMode.Select)
                {
                    SetToolMode(ToolMode.Select);
                }
                else if (_inspectedBuilding != null)
                {
                    UIGameplayBridge.Instance?.ClearInspection();
                }
            }
        }

        // ==================== QUICK-BUILD HOTBAR & TOOLTIP ====================

        private void RebuildHotbarSlots()
        {
            if (_hotbarSlotsContainer == null) return;
            _hotbarSlotsContainer.Clear();

            int count = Mathf.Min(_catalog.Count, 5);
            for (int i = 0; i < count; i++)
            {
                BuildingDefinition def = _catalog[i];
                bool canAfford = EconomyState.CanAfford(def.costRiel);
                bool isSelected = _activeTool == ToolMode.Place && _selectedBuilding != null && _selectedBuilding.id == def.id;

                var slot = new Button();
                slot.AddToClassList("hotbar-slot");
                if (isSelected) slot.AddToClassList("hotbar-slot-selected");
                if (!canAfford) slot.AddToClassList("hotbar-slot-locked");

                var hotkey = new Label((i + 1).ToString());
                hotkey.AddToClassList("slot-hotkey");
                hotkey.pickingMode = PickingMode.Ignore;
                slot.Add(hotkey);

                var spriteEl = new VisualElement();
                spriteEl.AddToClassList("hotbar-slot-sprite");
                spriteEl.pickingMode = PickingMode.Ignore;
                Sprite icon = def.LoadIcon();
                if (icon != null)
                {
                    spriteEl.style.backgroundImage = new StyleBackground(icon);
                }
                slot.Add(spriteEl);

                var price = new Label(EconomyState.FormatRiel(def.costRiel));
                price.AddToClassList("hotbar-slot-price");
                if (!canAfford) price.AddToClassList("hotbar-slot-price-locked");
                price.pickingMode = PickingMode.Ignore;
                slot.Add(price);

                int slotIndex = i;
                BuildingDefinition captured = def;
                slot.RegisterCallback<ClickEvent>(_ => ToggleHotbarSlot(slotIndex));
                slot.RegisterCallback<PointerEnterEvent>(_ =>
                    ShowTooltip(captured.displayName, EconomyState.FormatRiel(captured.costRiel), captured.description));
                slot.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());

                _hotbarSlotsContainer.Add(slot);
            }
        }

        private void ToggleHotbarSlot(int index)
        {
            if (index < 0 || index >= _catalog.Count) return;
            HideTooltip();
            BuildingDefinition def = _catalog[index];

            if (_activeTool == ToolMode.Place && _selectedBuilding != null && _selectedBuilding.id == def.id)
            {
                CancelPlacement();
                return;
            }

            SelectBuildingForPlacement(def);
        }

        private void ShowTooltip(string title, string rightTag, string desc)
        {
            if (_hotbarTooltip == null || IsAnyModalOpen) return;
            if (_tooltipTitle != null) _tooltipTitle.text = title;
            if (_tooltipCost != null) _tooltipCost.text = rightTag;
            if (_tooltipDesc != null) _tooltipDesc.text = desc;
            SetVisible(_hotbarTooltip, true);
        }

        private void HideTooltip()
        {
            SetVisible(_hotbarTooltip, false);
        }

        // ==================== SHOP & PLACEMENT ====================

        public void OpenShop()
        {
            HideTooltip();
            SetVisible(_pauseBackdrop, false);
            SetVisible(_settingsBackdrop, false);
            SetVisible(_accountBackdrop, false);
            SetVisible(_deleteBackdrop, false);
            RefreshEconomyLabels();
            UpdateTabVisuals();
            RebuildShopCards();
            SetVisible(_shopBackdrop, true);
        }

        public void CloseShop()
        {
            SetVisible(_shopBackdrop, false);
        }

        private void UpdateTabVisuals()
        {
            foreach (var kv in _tabButtons)
            {
                kv.Value.EnableInClassList("tab-btn-active", kv.Key == _selectedCategory);
            }
        }

        private void RebuildShopCards()
        {
            if (_shopCardsContainer == null) return;
            _shopCardsContainer.Clear();

            foreach (BuildingDefinition def in _catalog)
            {
                if (_selectedCategory != BuildingCategory.All && def.category != _selectedCategory)
                    continue;

                bool canAfford = EconomyState.CanAfford(def.costRiel);
                bool isSelected = _activeTool == ToolMode.Place && _selectedBuilding != null && _selectedBuilding.id == def.id;

                var card = new VisualElement();
                card.AddToClassList("shop-card");
                if (isSelected) card.AddToClassList("shop-card-selected");
                if (!canAfford) card.AddToClassList("shop-card-locked");

                var tag = new Label(def.category.ToString().ToUpperInvariant());
                tag.AddToClassList("card-tag");
                tag.pickingMode = PickingMode.Ignore;
                card.Add(tag);

                var stage = new VisualElement();
                stage.AddToClassList("card-sprite-stage");
                stage.pickingMode = PickingMode.Ignore;
                var img = new VisualElement();
                img.AddToClassList("card-sprite-img");
                img.pickingMode = PickingMode.Ignore;
                Sprite icon = def.LoadIcon();
                if (icon != null)
                {
                    img.style.backgroundImage = new StyleBackground(icon);
                }
                stage.Add(img);
                card.Add(stage);

                var title = new Label(def.displayName);
                title.AddToClassList("card-name");
                title.pickingMode = PickingMode.Ignore;
                card.Add(title);

                var desc = new Label(def.description);
                desc.AddToClassList("card-desc");
                desc.pickingMode = PickingMode.Ignore;
                card.Add(desc);

                var priceLbl = new Label(EconomyState.FormatRiel(def.costRiel));
                priceLbl.AddToClassList("card-price");
                if (!canAfford) priceLbl.AddToClassList("card-price-unaffordable");
                priceLbl.pickingMode = PickingMode.Ignore;
                card.Add(priceLbl);

                var buyBtn = new Button { text = canAfford ? "PLACE" : "LOCKED" };
                buyBtn.AddToClassList("px-btn");
                buyBtn.AddToClassList("px-btn-xs");
                buyBtn.AddToClassList("px-btn-full");
                buyBtn.AddToClassList("px-btn-last");
                buyBtn.AddToClassList(canAfford ? "px-btn-moss" : "px-btn-disabled");
                buyBtn.SetEnabled(canAfford);

                BuildingDefinition captured = def;
                buyBtn.RegisterCallback<ClickEvent>(evt =>
                {
                    evt.StopPropagation();
                    SelectBuildingForPlacement(captured);
                });
                card.Add(buyBtn);

                if (canAfford)
                {
                    card.RegisterCallback<ClickEvent>(_ => SelectBuildingForPlacement(captured));
                }

                _shopCardsContainer.Add(card);
            }
        }

        public void SelectBuildingForPlacement(BuildingDefinition def)
        {
            if (def == null || !EconomyState.CanAfford(def.costRiel)) return;
            _movingBannerDef = null;
            _selectedBuilding = def;
            CloseShop();
            SetToolMode(ToolMode.Place);
            UpdatePlacementBar();
            UIEvents.RaiseBuildingSelected(def);
        }

        public void CancelPlacement()
        {
            _selectedBuilding = null;
            _movingBannerDef = null;
            SetToolMode(ToolMode.Select);
            UIEvents.RaisePlacementCancelled();
        }

        public void ShowMoveBanner(BuildingDefinition def)
        {
            _movingBannerDef = def;
            UpdatePlacementBar();
            SetVisible(_placementBar, def != null);
        }

        public void HideMoveBanner()
        {
            _movingBannerDef = null;
            if (_activeTool != ToolMode.Place)
                SetVisible(_placementBar, false);
        }

        private void UpdatePlacementBar()
        {
            BuildingDefinition activeDef = _movingBannerDef ?? _selectedBuilding;
            if (activeDef == null) return;

            bool isMove = _movingBannerDef != null;
            if (_placementTitle != null)
                _placementTitle.text = isMove ? $"MOVING: {activeDef.displayName.ToUpperInvariant()}" : activeDef.displayName.ToUpperInvariant();
            if (_placementSub != null)
                _placementSub.text = isMove
                    ? $"Free Reposition  •  Facing: {FacingLabels[_facingIndex]}"
                    : $"{EconomyState.FormatRiel(activeDef.costRiel)}  •  Facing: {FacingLabels[_facingIndex]}";
            if (_placementIcon != null)
            {
                Sprite icon = activeDef.LoadIcon();
                _placementIcon.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None;
            }
        }

        // ==================== MACHINE INSPECTOR DRAWER ====================

        public void ShowInspector(Building building, BuildingDefinition def, long costRiel)
        {
            if (building == null)
            {
                HideInspector();
                return;
            }

            _inspectedBuilding = building;
            _inspectedDef = def;
            _inspectedCostRiel = costRiel;
            _inspectorRefreshTimer = 0f;

            RefreshInspector();
            SetVisible(_inspectorDrawer, true);
        }

        public void HideInspector()
        {
            _inspectedBuilding = null;
            _inspectedDef = null;
            _inspectedCostRiel = 0;
            SetVisible(_inspectorDrawer, false);
        }

        public void RefreshInspector()
        {
            if (_inspectedBuilding == null)
            {
                HideInspector();
                return;
            }

            string displayName = _inspectedDef != null ? _inspectedDef.displayName : _inspectedBuilding.gameObject.name;
            string categoryText = _inspectedDef != null ? _inspectedDef.category.ToString() : "Machine";
            Vector2Int pos = _inspectedBuilding.GridPosition;
            int dirIdx = Mathf.Abs((int)_inspectedBuilding.FacingDirection) % FacingLabels.Length;

            if (_inspectorName != null) _inspectorName.text = displayName;
            if (_inspectorMeta != null) _inspectorMeta.text = $"{categoryText} • ({pos.x}, {pos.y})";
            if (_inspectorFacingLabel != null) _inspectorFacingLabel.text = $"FACING: {FacingLabels[dirIdx].ToUpperInvariant()}";

            if (_inspectorSprite != null && _inspectedDef != null)
            {
                Sprite icon = _inspectedDef.LoadIcon();
                _inspectorSprite.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None;
            }

            if (_inspectorRoleLabel != null)
            {
                _inspectorRoleLabel.text = _inspectedDef != null
                    ? _inspectedDef.description
                    : "Active factory machine.";
            }

            // Live Status & Buffers
            bool isOutputFull = _inspectedBuilding.IsOutputFull;
            bool hasOutput = _inspectedBuilding.HasOutput;
            bool isProcessor = _inspectedBuilding is ProcessBuilding;
            ProcessBuilding proc = _inspectedBuilding as ProcessBuilding;

            string statusText = "RUNNING";
            string dotClass = "status-dot-running";
            if (isOutputFull)
            {
                statusText = "OUTPUT FULL";
                dotClass = "status-dot-error";
            }
            else if (isProcessor && !proc.HasInput)
            {
                statusText = "NO INPUT";
                dotClass = "status-dot-warn";
            }

            if (_inspectorStatusLabel != null) _inspectorStatusLabel.text = statusText;
            if (_inspectorStatusDot != null)
            {
                _inspectorStatusDot.EnableInClassList("status-dot-running", dotClass == "status-dot-running");
                _inspectorStatusDot.EnableInClassList("status-dot-warn", dotClass == "status-dot-warn");
                _inspectorStatusDot.EnableInClassList("status-dot-error", dotClass == "status-dot-error");
            }

            // Input buffer row (shown for Processing machines)
            SetVisible(_inspectorInputRow, isProcessor);
            if (isProcessor && proc != null)
            {
                float inPct = proc.IsInputFull ? 100f : (proc.HasInput ? 50f : 0f);
                if (_inspectorInputValue != null)
                    _inspectorInputValue.text = proc.IsInputFull ? "FULL" : (proc.HasInput ? "ACTIVE" : "EMPTY");
                if (_inspectorInputFill != null)
                    _inspectorInputFill.style.width = Length.Percent(inPct);
            }

            // Output buffer row
            float outPct = isOutputFull ? 100f : (hasOutput ? 50f : 0f);
            if (_inspectorOutputValue != null)
                _inspectorOutputValue.text = isOutputFull ? "FULL" : (hasOutput ? "READY" : "EMPTY");
            if (_inspectorOutputFill != null)
            {
                _inspectorOutputFill.style.width = Length.Percent(outPct);
                _inspectorOutputFill.EnableInClassList("buffer-fill-full", isOutputFull);
                _inspectorOutputFill.EnableInClassList("buffer-fill-moss", !isOutputFull);
            }

            long refund = EconomyState.CalculateDeleteRefund(_inspectedCostRiel);
            if (_btnInspectorDelete != null)
                _btnInspectorDelete.text = $"DELETE  (+{EconomyState.FormatRiel(refund)})";
        }

        // ==================== DELETE & 50% REFUND MODAL ====================

        public void OpenDeleteConfirmation(Building building, BuildingDefinition def, long originalCostRiel)
        {
            if (building == null) return;
            HideTooltip();
            _pendingDeleteBuilding = building;

            string name = def != null ? def.displayName : building.gameObject.name;
            Vector2Int pos = building.GridPosition;
            long refund = EconomyState.CalculateDeleteRefund(originalCostRiel);

            if (_deleteName != null) _deleteName.text = name;
            if (_deleteCoords != null) _deleteCoords.text = $"Grid ({pos.x}, {pos.y}) • Cost: {EconomyState.FormatRiel(originalCostRiel)}";
            if (_deleteRefundLabel != null) _deleteRefundLabel.text = $"+{EconomyState.FormatRiel(refund)}";
            if (_deleteSprite != null)
            {
                Sprite icon = def != null ? def.LoadIcon() : null;
                _deleteSprite.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None;
            }

            SetVisible(_deleteBackdrop, true);
        }

        public void CloseDeleteConfirmation()
        {
            _pendingDeleteBuilding = null;
            SetVisible(_deleteBackdrop, false);
        }

        private void ConfirmDeleteBuilding()
        {
            Building target = _pendingDeleteBuilding;
            CloseDeleteConfirmation();
            if (target != null)
            {
                UIGameplayBridge.Instance?.ExecuteDeleteBuilding(target);
            }
        }

        // ==================== ACCOUNT SWITCHER MODAL ====================

        public void OpenAccountModal()
        {
            HideTooltip();
            UIGameplayBridge.Instance?.SaveActiveAccount();
            SetVisible(_pauseBackdrop, false);
            SetVisible(_shopBackdrop, false);
            SetVisible(_settingsBackdrop, false);
            RebuildAccountList();
            if (_inputNewAccount != null) _inputNewAccount.value = "";
            SetVisible(_accountBackdrop, true);
            UIEvents.RaiseSwitchAccountRequested();
        }

        public void CloseAccountModal()
        {
            SetVisible(_accountBackdrop, false);
            OpenPause();
        }

        public void RefreshAccountLabels()
        {
            if (_pauseAccountName != null)
                _pauseAccountName.text = $"Account: {UIAccountSaveManager.ActiveAccountName}";
        }

        private void RebuildAccountList()
        {
            if (_accountListContainer == null) return;
            _accountListContainer.Clear();

            List<AccountSummary> accounts = UIAccountSaveManager.GetAllAccounts();
            string activeId = UIAccountSaveManager.ActiveAccountId;

            for (int i = 0; i < accounts.Count; i++)
            {
                AccountSummary acc = accounts[i];
                bool isActive = acc.accountId == activeId;

                var row = new VisualElement();
                row.AddToClassList("account-row");
                if (isActive) row.AddToClassList("account-row-active");

                var info = new VisualElement();
                info.AddToClassList("account-row-info");
                var nameLbl = new Label(acc.displayName);
                nameLbl.AddToClassList("account-row-name");
                var statsLbl = new Label($"{EconomyState.FormatRiel(acc.balanceRiel)}  •  {acc.machineCount} Machines");
                statsLbl.AddToClassList("account-row-stats");
                info.Add(nameLbl);
                info.Add(statsLbl);
                row.Add(info);

                if (isActive)
                {
                    var tag = new Label("ACTIVE");
                    tag.AddToClassList("account-active-tag");
                    row.Add(tag);
                }
                else
                {
                    string capturedId = acc.accountId;
                    var switchBtn = new Button { text = "SWITCH" };
                    switchBtn.AddToClassList("px-btn");
                    switchBtn.AddToClassList("px-btn-copper");
                    switchBtn.AddToClassList("px-btn-xs");
                    switchBtn.RegisterCallback<ClickEvent>(_ =>
                    {
                        UIGameplayBridge.Instance?.SwitchToAccount(capturedId);
                        SetVisible(_accountBackdrop, false);
                        RefreshAccountLabels();
                    });
                    row.Add(switchBtn);
                }

                _accountListContainer.Add(row);
            }
        }

        private void CreateAccountFromInput()
        {
            string rawName = _inputNewAccount != null ? _inputNewAccount.value : "";
            UIGameplayBridge.Instance?.CreateAndSwitchAccount(rawName);
            SetVisible(_accountBackdrop, false);
            RefreshAccountLabels();
        }

        // ==================== TOOLS, ROTATE & ZOOM ====================

        private void ToggleTool(ToolMode mode)
        {
            if (_activeTool == mode)
            {
                SetToolMode(ToolMode.Select);
            }
            else
            {
                if (mode != ToolMode.Place) _selectedBuilding = null;
                SetToolMode(mode);
            }
        }

        public void SetToolMode(ToolMode mode)
        {
            _activeTool = mode;
            if (mode != ToolMode.Place) _selectedBuilding = null;

            bool showBanner = (mode == ToolMode.Place && _selectedBuilding != null) ||
                              (mode == ToolMode.Move && _movingBannerDef != null);
            SetVisible(_placementBar, showBanner);

            _btnToolMove?.EnableInClassList("tool-slot-active", mode == ToolMode.Move);
            _btnToolDelete?.EnableInClassList("tool-slot-danger", mode == ToolMode.Delete);

            RebuildHotbarSlots();
            UIEvents.RaiseToolModeChanged(mode);
        }

        public void SetFacingIndex(int facingIndex)
        {
            _facingIndex = Mathf.Abs(facingIndex) % FacingLabels.Length;
            if (_activeTool == ToolMode.Place || _movingBannerDef != null)
            {
                UpdatePlacementBar();
            }
        }

        private void RotateSelection()
        {
            _facingIndex = (_facingIndex + 1) % FacingLabels.Length;
            if (_activeTool == ToolMode.Place || _movingBannerDef != null)
            {
                UpdatePlacementBar();
            }
            UIEvents.RaiseRotateRequested(_facingIndex);
        }

        public void SetZoomPercent(float zoomPercent)
        {
            _zoomPercent = Mathf.Clamp(zoomPercent, 50f, 200f);
            if (_hudZoomLabel != null)
                _hudZoomLabel.text = $"{Mathf.RoundToInt(_zoomPercent)}%";
            UIEvents.RaiseZoomPercentChanged(_zoomPercent);
        }

        private void AdjustZoom(float deltaPercent)
        {
            SetZoomPercent(_zoomPercent + deltaPercent);
        }

        public void SetPlaytimeSeconds(float seconds)
        {
            _elapsedPlaySeconds = Mathf.Max(0f, seconds);
        }

        // ==================== PAUSE & SETTINGS ====================

        public void OpenPause()
        {
            HideTooltip();
            UIGameplayBridge.Instance?.SaveActiveAccount();
            SetVisible(_shopBackdrop, false);
            SetVisible(_settingsBackdrop, false);
            SetVisible(_accountBackdrop, false);
            SetVisible(_deleteBackdrop, false);
            RefreshEconomyLabels();
            RefreshAccountLabels();
            if (_pauseStatTime != null) _pauseStatTime.text = FormatPlaytime(_elapsedPlaySeconds);
            SetVisible(_pauseBackdrop, true);
        }

        public void ClosePause()
        {
            SetVisible(_pauseBackdrop, false);
        }

        public void OpenSettings(bool fromPause)
        {
            HideTooltip();
            _openedSettingsFromPause = fromPause;
            SetVisible(_shopBackdrop, false);
            SetVisible(_pauseBackdrop, false);
            SetVisible(_accountBackdrop, false);
            SetVisible(_deleteBackdrop, false);
            SetVisible(_settingsBackdrop, true);
        }

        public void CloseSettings()
        {
            SetVisible(_settingsBackdrop, false);
            if (_openedSettingsFromPause)
            {
                OpenPause();
            }
        }

        private void LoadSavedSettings()
        {
            float master = PlayerPrefs.GetFloat(PrefMasterVol, 85f);
            float bgm = PlayerPrefs.GetFloat(PrefBgmVol, 70f);
            float sfx = PlayerPrefs.GetFloat(PrefSfxVol, 80f);
            _gridOverlayMode = (GridOverlayMode)Mathf.Clamp(PlayerPrefs.GetInt(PrefGridMode, (int)GridOverlayMode.OnBuild), 0, 2);

            _sliderMaster?.SetValueWithoutNotify(master);
            _sliderBgm?.SetValueWithoutNotify(bgm);
            _sliderSfx?.SetValueWithoutNotify(sfx);

            UpdateAudioLabelsAndApply();
            UpdateDisplayButtons();
            UIEvents.RaiseGridOverlayModeChanged(_gridOverlayMode);
        }

        private void UpdateAudioLabelsAndApply()
        {
            float m = _sliderMaster != null ? _sliderMaster.value : 85f;
            float b = _sliderBgm != null ? _sliderBgm.value : 70f;
            float s = _sliderSfx != null ? _sliderSfx.value : 80f;

            if (_lblMaster != null) _lblMaster.text = $"{Mathf.RoundToInt(m)}%";
            if (_lblBgm != null) _lblBgm.text = $"{Mathf.RoundToInt(b)}%";
            if (_lblSfx != null) _lblSfx.text = $"{Mathf.RoundToInt(s)}%";

            AudioListener.volume = _isMuted ? 0f : (m / 100f);
            UIEvents.RaiseAudioSettingsChanged(m / 100f, b / 100f, s / 100f);
        }

        private void ToggleMute()
        {
            _isMuted = !_isMuted;
            _btnHudAudio?.EnableInClassList("hud-icon-btn-muted", _isMuted);
            if (_iconHudAudio != null)
            {
                _iconHudAudio.EnableInClassList("icon-sound-on", !_isMuted);
                _iconHudAudio.EnableInClassList("icon-sound-off", _isMuted);
            }
            UpdateAudioLabelsAndApply();
        }

        private void ToggleDisplayMode()
        {
            Screen.fullScreen = !Screen.fullScreen;
            UpdateDisplayButtons();
        }

        private void ToggleGridLines()
        {
            _gridOverlayMode = (GridOverlayMode)(((int)_gridOverlayMode + 1) % 3);
            UpdateDisplayButtons();
            UIEvents.RaiseGridOverlayModeChanged(_gridOverlayMode);
        }

        private void UpdateDisplayButtons()
        {
            if (_btnToggleFullscreen != null)
            {
                _btnToggleFullscreen.text = Screen.fullScreen ? "Borderless" : "Windowed";
            }
            if (_btnToggleGrid != null)
            {
                _btnToggleGrid.text = _gridOverlayMode switch
                {
                    GridOverlayMode.OnBuild => "ON BUILD",
                    GridOverlayMode.AlwaysOn => "ALWAYS ON",
                    _ => "OFF"
                };
                _btnToggleGrid.EnableInClassList("px-btn-moss", _gridOverlayMode == GridOverlayMode.OnBuild);
                _btnToggleGrid.EnableInClassList("px-btn-copper", _gridOverlayMode == GridOverlayMode.AlwaysOn);
                _btnToggleGrid.EnableInClassList("px-btn-iron", _gridOverlayMode == GridOverlayMode.Off);
            }
        }

        private void ResetSettingsToDefaults()
        {
            _sliderMaster?.SetValueWithoutNotify(85f);
            _sliderBgm?.SetValueWithoutNotify(70f);
            _sliderSfx?.SetValueWithoutNotify(80f);
            _gridOverlayMode = GridOverlayMode.OnBuild;
            UpdateAudioLabelsAndApply();
            UpdateDisplayButtons();
            UIEvents.RaiseGridOverlayModeChanged(_gridOverlayMode);
        }

        private void SaveAndCloseSettings()
        {
            if (_sliderMaster != null) PlayerPrefs.SetFloat(PrefMasterVol, _sliderMaster.value);
            if (_sliderBgm != null) PlayerPrefs.SetFloat(PrefBgmVol, _sliderBgm.value);
            if (_sliderSfx != null) PlayerPrefs.SetFloat(PrefSfxVol, _sliderSfx.value);
            PlayerPrefs.SetInt(PrefGridMode, (int)_gridOverlayMode);
            PlayerPrefs.Save();
            CloseSettings();
        }

        private void QuitGame()
        {
            UIGameplayBridge.Instance?.SaveActiveAccount();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ==================== ECONOMY SYNC ====================

        private void SubscribeEconomy()
        {
            EconomyState.OnBalanceChanged += HandleBalanceChanged;
            EconomyState.OnIncomeRateChanged += HandleIncomeRateChanged;
            EconomyState.OnMachineCountChanged += HandleMachineCountChanged;
        }

        private void UnsubscribeEconomy()
        {
            EconomyState.OnBalanceChanged -= HandleBalanceChanged;
            EconomyState.OnIncomeRateChanged -= HandleIncomeRateChanged;
            EconomyState.OnMachineCountChanged -= HandleMachineCountChanged;
        }

        private void HandleBalanceChanged(long _)
        {
            RefreshEconomyLabels();
            RebuildHotbarSlots();
            if (IsVisible(_shopBackdrop)) RebuildShopCards();
        }

        private void HandleIncomeRateChanged(long _) => RefreshEconomyLabels();
        private void HandleMachineCountChanged(int _) => RefreshEconomyLabels();

        private void RefreshEconomyLabels()
        {
            string formatted = EconomyState.FormatRiel(EconomyState.BalanceRiel);
            if (_hudBalanceLabel != null) _hudBalanceLabel.text = formatted;
            if (_shopBalanceLabel != null) _shopBalanceLabel.text = formatted;
            if (_pauseStatBalance != null) _pauseStatBalance.text = formatted;

            if (_hudRateLabel != null)
                _hudRateLabel.text = $"+{EconomyState.FormatRiel(EconomyState.IncomePerSecondRiel)}/s";

            if (_pauseStatMachines != null)
                _pauseStatMachines.text = EconomyState.ActiveMachineCount.ToString();
        }

        // ==================== HELPERS ====================

        private static bool IsVisible(VisualElement el) => el != null && !el.ClassListContains("hidden");

        private static void SetVisible(VisualElement el, bool visible)
        {
            if (el == null) return;
            el.EnableInClassList("hidden", !visible);
        }

        private static string FormatPlaytime(float totalSeconds)
        {
            TimeSpan ts = TimeSpan.FromSeconds(Mathf.Max(0f, totalSeconds));
            return $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}";
        }
    }
}
