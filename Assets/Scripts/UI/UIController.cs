using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory.UI
{
    /// <summary>
    /// Phase 1 UI Controller (Sage-Works Pixel-Craft Theme).
    /// Launches straight into live gameplay (continuous-play flow — no Title Screen / no New Sandbox Map).
    /// Manages: Riel Ledger HUD, Direct Quick-Build Hotbar ([1-5]), Contextual Hover Tooltip,
    /// Placement Strip, Build Catalog ([B]), Pause Menu ([ESC]), and Settings &amp; Controls.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class UIController : MonoBehaviour
    {
        private const string PrefMasterVol = "UI_VolMaster";
        private const string PrefBgmVol = "UI_VolBgm";
        private const string PrefSfxVol = "UI_VolSfx";
        private const string PrefGridLines = "UI_GridLines";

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

        // Placement bar elements
        private VisualElement _placementBar;
        private VisualElement _placementIcon;
        private Label _placementTitle;
        private Label _placementSub;

        // Shop modal elements
        private VisualElement _shopBackdrop;
        private Label _shopBalanceLabel;
        private VisualElement _shopCardsContainer;
        private readonly Dictionary<BuildingCategory, Button> _tabButtons = new Dictionary<BuildingCategory, Button>();

        // Pause / Account modal elements
        private VisualElement _pauseBackdrop;
        private Label _pauseStatMachines;
        private Label _pauseStatBalance;
        private Label _pauseStatTime;
        private VisualElement _accountNoticeBox;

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
        private ToolMode _activeTool = ToolMode.Select;
        private int _facingIndex = 1; // East
        private float _zoomPercent = 100f;
        private bool _isMuted;
        private bool _showGridLines = true;
        private float _elapsedPlaySeconds;
        private bool _openedSettingsFromPause;

        public bool IsAnyModalOpen =>
            IsVisible(_shopBackdrop) || IsVisible(_pauseBackdrop) || IsVisible(_settingsBackdrop);

        public ToolMode ActiveTool => _activeTool;
        public BuildingDefinition SelectedBuilding => _selectedBuilding;

        /// <summary>
        /// Teammates can check this in GameManager.Update() before handling grid clicks
        /// so clicking UI buttons does not also click through to the isometric tilemap.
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
            if (!IsVisible(_pauseBackdrop))
            {
                _elapsedPlaySeconds += Time.unscaledDeltaTime;
            }

            if (IsVisible(_pauseBackdrop) && _pauseStatTime != null)
            {
                _pauseStatTime.text = FormatPlaytime(_elapsedPlaySeconds);
            }

            HandleShortcuts();
        }

        private void BindVisualTree()
        {
            _root = _uiDocument.rootVisualElement;
            if (_root == null) return;

            // Ensure UIDocument's root TemplateContainer always fills the viewport.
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
            BindToolHover(_btnToolMove, "Move Building", "[M]", "Reposition an existing machine on the grid.");
            BindToolHover(_btnToolRotate, "Rotate 90°", "[R]", "Cycle building facing direction (N / E / S / W).");
            BindToolHover(_btnToolDelete, "Demolish", "[DEL]", "Remove a placed building for a 50% Riel refund.");

            // Placement Bar
            _placementBar = _root.Q<VisualElement>("placement-bar");
            _placementIcon = _root.Q<VisualElement>("placement-icon");
            _placementTitle = _root.Q<Label>("placement-title");
            _placementSub = _root.Q<Label>("placement-sub");
            _root.Q<Button>("btn-cancel-placement")?.RegisterCallback<ClickEvent>(_ => CancelPlacement());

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

            // Pause / Account Modal
            _pauseBackdrop = _root.Q<VisualElement>("pause-modal-backdrop");
            _pauseStatMachines = _root.Q<Label>("pause-stat-machines");
            _pauseStatBalance = _root.Q<Label>("pause-stat-balance");
            _pauseStatTime = _root.Q<Label>("pause-stat-time");
            _accountNoticeBox = _root.Q<VisualElement>("account-notice-box");

            _root.Q<Button>("btn-pause-resume")?.RegisterCallback<ClickEvent>(_ => ClosePause());
            _root.Q<Button>("btn-pause-settings")?.RegisterCallback<ClickEvent>(_ => OpenSettings(fromPause: true));
            _root.Q<Button>("btn-pause-account")?.RegisterCallback<ClickEvent>(_ => HandleSwitchAccountClick());
            _root.Q<Button>("btn-pause-quit")?.RegisterCallback<ClickEvent>(_ => QuitGame());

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
                    if (IsVisible(_settingsBackdrop)) CloseSettings();
                    else if (IsVisible(_shopBackdrop)) CloseShop();
                    else if (IsVisible(_pauseBackdrop)) ClosePause();
                    else if (_activeTool == ToolMode.Place) CancelPlacement();
                    else if (_activeTool != ToolMode.Select) SetToolMode(ToolMode.Select);
                    else OpenPause();
                    return;
                }

                if (kb.bKey.wasPressedThisFrame && !IsVisible(_pauseBackdrop) && !IsVisible(_settingsBackdrop))
                {
                    if (IsVisible(_shopBackdrop)) CloseShop();
                    else OpenShop();
                    return;
                }

                if (!IsAnyModalOpen)
                {
                    if (kb.digit1Key.wasPressedThisFrame) ToggleHotbarSlot(0);
                    else if (kb.digit2Key.wasPressedThisFrame) ToggleHotbarSlot(1);
                    else if (kb.digit3Key.wasPressedThisFrame) ToggleHotbarSlot(2);
                    else if (kb.digit4Key.wasPressedThisFrame) ToggleHotbarSlot(3);
                    else if (kb.digit5Key.wasPressedThisFrame) ToggleHotbarSlot(4);

                    if (kb.rKey.wasPressedThisFrame) RotateSelection();
                    if (kb.mKey.wasPressedThisFrame) ToggleTool(ToolMode.Move);
                    if (kb.deleteKey.wasPressedThisFrame) ToggleTool(ToolMode.Delete);
                }
            }

            // GDD Rule: Right click cancels building placement
            if (mouse != null && mouse.rightButton.wasPressedThisFrame && !IsAnyModalOpen)
            {
                if (_activeTool == ToolMode.Place)
                {
                    CancelPlacement();
                }
                else if (_activeTool != ToolMode.Select)
                {
                    SetToolMode(ToolMode.Select);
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
            _selectedBuilding = def;
            CloseShop();
            SetToolMode(ToolMode.Place);
            UpdatePlacementBar();
            UIEvents.RaiseBuildingSelected(def);
        }

        public void CancelPlacement()
        {
            _selectedBuilding = null;
            SetToolMode(ToolMode.Select);
            UIEvents.RaisePlacementCancelled();
        }

        private void UpdatePlacementBar()
        {
            if (_selectedBuilding == null) return;
            if (_placementTitle != null)
                _placementTitle.text = _selectedBuilding.displayName.ToUpperInvariant();
            if (_placementSub != null)
                _placementSub.text = $"{EconomyState.FormatRiel(_selectedBuilding.costRiel)}  •  Facing: {FacingLabels[_facingIndex]}";
            if (_placementIcon != null)
            {
                Sprite icon = _selectedBuilding.LoadIcon();
                _placementIcon.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None;
            }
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

            bool isPlacing = mode == ToolMode.Place && _selectedBuilding != null;
            SetVisible(_placementBar, isPlacing);

            _btnToolMove?.EnableInClassList("tool-slot-active", mode == ToolMode.Move);
            _btnToolDelete?.EnableInClassList("tool-slot-danger", mode == ToolMode.Delete);

            RebuildHotbarSlots();
            UIEvents.RaiseToolModeChanged(mode);
        }

        private void RotateSelection()
        {
            _facingIndex = (_facingIndex + 1) % FacingLabels.Length;
            if (_activeTool == ToolMode.Place)
            {
                UpdatePlacementBar();
            }
            UIEvents.RaiseRotateRequested(_facingIndex);
        }

        private void AdjustZoom(float deltaPercent)
        {
            _zoomPercent = Mathf.Clamp(_zoomPercent + deltaPercent, 50f, 200f);
            if (_hudZoomLabel != null)
                _hudZoomLabel.text = $"{Mathf.RoundToInt(_zoomPercent)}%";
            UIEvents.RaiseZoomPercentChanged(_zoomPercent);
        }

        // ==================== PAUSE / ACCOUNT & SETTINGS ====================

        public void OpenPause()
        {
            HideTooltip();
            SetVisible(_shopBackdrop, false);
            SetVisible(_settingsBackdrop, false);
            SetVisible(_accountNoticeBox, false);
            RefreshEconomyLabels();
            if (_pauseStatTime != null) _pauseStatTime.text = FormatPlaytime(_elapsedPlaySeconds);
            SetVisible(_pauseBackdrop, true);
        }

        public void ClosePause()
        {
            SetVisible(_pauseBackdrop, false);
        }

        private void HandleSwitchAccountClick()
        {
            if (_accountNoticeBox != null)
            {
                bool show = !IsVisible(_accountNoticeBox);
                SetVisible(_accountNoticeBox, show);
            }
            UIEvents.RaiseSwitchAccountRequested();
        }

        public void OpenSettings(bool fromPause)
        {
            HideTooltip();
            _openedSettingsFromPause = fromPause;
            SetVisible(_shopBackdrop, false);
            SetVisible(_pauseBackdrop, false);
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
            _showGridLines = PlayerPrefs.GetInt(PrefGridLines, 1) == 1;

            _sliderMaster?.SetValueWithoutNotify(master);
            _sliderBgm?.SetValueWithoutNotify(bgm);
            _sliderSfx?.SetValueWithoutNotify(sfx);

            UpdateAudioLabelsAndApply();
            UpdateDisplayButtons();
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
            _showGridLines = !_showGridLines;
            UpdateDisplayButtons();
            UIEvents.RaiseGridOverlayToggled(_showGridLines);
        }

        private void UpdateDisplayButtons()
        {
            if (_btnToggleFullscreen != null)
            {
                _btnToggleFullscreen.text = Screen.fullScreen ? "Borderless" : "Windowed";
            }
            if (_btnToggleGrid != null)
            {
                _btnToggleGrid.text = _showGridLines ? "ON" : "OFF";
                _btnToggleGrid.EnableInClassList("px-btn-moss", _showGridLines);
                _btnToggleGrid.EnableInClassList("px-btn-iron", !_showGridLines);
            }
        }

        private void ResetSettingsToDefaults()
        {
            _sliderMaster?.SetValueWithoutNotify(85f);
            _sliderBgm?.SetValueWithoutNotify(70f);
            _sliderSfx?.SetValueWithoutNotify(80f);
            _showGridLines = true;
            UpdateAudioLabelsAndApply();
            UpdateDisplayButtons();
        }

        private void SaveAndCloseSettings()
        {
            if (_sliderMaster != null) PlayerPrefs.SetFloat(PrefMasterVol, _sliderMaster.value);
            if (_sliderBgm != null) PlayerPrefs.SetFloat(PrefBgmVol, _sliderBgm.value);
            if (_sliderSfx != null) PlayerPrefs.SetFloat(PrefSfxVol, _sliderSfx.value);
            PlayerPrefs.SetInt(PrefGridLines, _showGridLines ? 1 : 0);
            PlayerPrefs.Save();
            CloseSettings();
        }

        private void QuitGame()
        {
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
