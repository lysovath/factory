using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory.UI
{
    // Main UI controller: binds the HUD, Quick-Build Hotbar [1-5], Tooltip, Placement Bar,
    // Keyboard Shortcuts, and coordinates UIShopPanel, UIInspectorPanel, UIMilestoneTracker, and UIModals.
    [RequireComponent(typeof(UIDocument))]
    public class UIController : MonoBehaviour
    {
        private static readonly string[] FacingLabels = { "North", "East", "South", "West" };

        public static UIController Instance { get; private set; }

        [SerializeField] private List<BuildingDefinition> customCatalog = new List<BuildingDefinition>();

        private UIDocument _doc;
        private VisualElement _root;

        // Modular UI panels
        private readonly UIShopPanel _shop = new UIShopPanel();
        private readonly UIInspectorPanel _inspector = new UIInspectorPanel();
        private readonly UIMilestoneTracker _milestones = new UIMilestoneTracker();
        private readonly UIModals _modals = new UIModals();

        // Main HUD elements
        private Label _hudBalance, _hudRate, _hudZoom;
        private Button _btnAudio, _btnShop, _btnMove, _btnRotate, _btnDelete;
        private VisualElement _iconAudio, _hotbarSlots;
        private VisualElement _tooltip, _placementBar, _placementIcon;
        private Label _tooltipTitle, _tooltipCost, _tooltipDesc, _placementTitle, _placementSub;

        // Runtime state
        private List<BuildingDefinition> _catalog;
        private BuildingDefinition _selectedBuilding;
        private BuildingDefinition _movingBannerDef;
        private ToolMode _activeTool = ToolMode.Select;
        private int _facingIndex = 1;
        private float _zoomPercent = 100f;
        private float _playtimeSeconds;
        private double _displayedBalance = 10000;
        private float _flashTimer;

        public bool IsMuted { get; private set; }
        public bool IsAnyModalOpen => _shop.IsOpen || _modals.IsAnyOpen;
        public ToolMode ActiveTool => _activeTool;
        public BuildingDefinition SelectedBuilding => _selectedBuilding;
        public IReadOnlyList<BuildingDefinition> Catalog => _catalog;
        public int FacingIndex => _facingIndex;
        public float ElapsedPlaySeconds => _playtimeSeconds;
        public int CurrentMilestoneTier => _milestones.CurrentTier;

        public bool IsPointerOverUI
        {
            get
            {
                if (IsAnyModalOpen) return true;
                if (_root == null || _root.panel == null || Mouse.current == null) return false;
                Vector2 sp = Mouse.current.position.ReadValue();
                VisualElement picked = _root.panel.Pick(RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(sp.x, Screen.height - sp.y)));
                return picked != null && picked != _root;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _doc = GetComponent<UIDocument>();
            _catalog = (customCatalog != null && customCatalog.Count > 0) ? customCatalog : BuildingCatalog.CreateDefaultCatalog();
        }

        private void OnEnable()
        {
            BindHUD();
            _modals.LoadSavedSettings();
            EconomyState.OnBalanceChanged += OnBalanceChanged;
            EconomyState.OnIncomeRateChanged += OnEconomyOrMachineChanged;
            EconomyState.OnMachineCountChanged += OnMachineCountChanged;
            UIEvents.OnBuildingPlaced += OnBuildingPlaced;
            FactoryIncomeTracker.OnItemSold += OnItemSold;

            _displayedBalance = EconomyState.BalanceRiel;
            RefreshHudEconomy();
            _modals.RefreshAccountName();
            RebuildHotbar();
            _shop.RebuildCards();
            SetToolMode(ToolMode.Select);
        }

        private void OnDisable()
        {
            EconomyState.OnBalanceChanged -= OnBalanceChanged;
            EconomyState.OnIncomeRateChanged -= OnEconomyOrMachineChanged;
            EconomyState.OnMachineCountChanged -= OnMachineCountChanged;
            UIEvents.OnBuildingPlaced -= OnBuildingPlaced;
            FactoryIncomeTracker.OnItemSold -= OnItemSold;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (!_modals.IsPauseOpen && !_modals.IsAccountOpen) _playtimeSeconds += dt;

            _inspector.Tick(dt);
            _milestones.Tick(dt);
            _modals.Tick(dt, _playtimeSeconds);
            UpdateRollingBalance(dt);
            HandleShortcuts();
        }

        private void BindHUD()
        {
            _root = _doc.rootVisualElement;
            if (_root == null) return;

            _root.pickingMode = PickingMode.Ignore;
            _root.style.flexGrow = 1f;
            _root.style.flexShrink = 0f;
            _root.style.width = Length.Percent(100);
            _root.style.height = Length.Percent(100);

            _hudBalance  = _root.Q<Label>("hud-balance-label");
            _hudRate     = _root.Q<Label>("hud-rate-label");
            _hudZoom     = _root.Q<Label>("hud-zoom-label");
            _btnAudio    = _root.Q<Button>("btn-hud-audio");
            _iconAudio   = _root.Q<VisualElement>("icon-hud-audio");
            _hotbarSlots = _root.Q<VisualElement>("hotbar-slots");
            _btnShop     = _root.Q<Button>("btn-open-shop");
            _btnMove     = _root.Q<Button>("btn-tool-move");
            _btnRotate   = _root.Q<Button>("btn-tool-rotate");
            _btnDelete   = _root.Q<Button>("btn-tool-delete");

            _root.Q<Button>("currency-pill")?.RegisterCallback<ClickEvent>(_ => OpenLedger());
            _btnAudio?.RegisterCallback<ClickEvent>(_ => ToggleMute());
            _root.Q<Button>("btn-hud-help")?.RegisterCallback<ClickEvent>(_ => { HideTooltip(); _modals.OpenSettings(false); });
            _root.Q<Button>("btn-hud-pause")?.RegisterCallback<ClickEvent>(_ => { HideTooltip(); _modals.OpenPause(); });
            _btnShop?.RegisterCallback<ClickEvent>(_ => OpenShop());
            _btnMove?.RegisterCallback<ClickEvent>(_ => ToggleTool(ToolMode.Move));
            _btnRotate?.RegisterCallback<ClickEvent>(_ => RotateSelection());
            _btnDelete?.RegisterCallback<ClickEvent>(_ => ToggleTool(ToolMode.Delete));
            _root.Q<Button>("btn-zoom-out")?.RegisterCallback<ClickEvent>(_ => SetZoomPercent(_zoomPercent - 10f));
            _root.Q<Button>("btn-zoom-in")?.RegisterCallback<ClickEvent>(_ => SetZoomPercent(_zoomPercent + 10f));

            _tooltip      = _root.Q<VisualElement>("hotbar-tooltip");
            _tooltipTitle = _root.Q<Label>("tooltip-title");
            _tooltipCost  = _root.Q<Label>("tooltip-cost");
            _tooltipDesc  = _root.Q<Label>("tooltip-desc");

            BindHover(_btnShop, "Build Catalog", "[B]", "Browse all machines by category.");
            BindHover(_btnMove, "Move Building", "[M]", "Click a placed building to reposition it for free.");
            BindHover(_btnRotate, "Rotate 90°", "[R]", "Cycle facing direction (N / E / S / W).");
            BindHover(_btnDelete, "Demolish", "[DEL]", "Click a building to demolish for a 50% Riel refund.");

            _placementBar   = _root.Q<VisualElement>("placement-bar");
            _placementIcon  = _root.Q<VisualElement>("placement-icon");
            _placementTitle = _root.Q<Label>("placement-title");
            _placementSub   = _root.Q<Label>("placement-sub");
            _root.Q<Button>("btn-cancel-placement")?.RegisterCallback<ClickEvent>(_ => CancelPlacement());

            _shop.Bind(_root, this);
            _inspector.Bind(_root);
            _milestones.Bind(_root, this);
            _modals.Bind(_root, this);
        }

        private void HandleShortcuts()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (_modals.TryHandleEscape()) return;
                    if (_shop.IsOpen) { _shop.Close(); return; }
                    if (_activeTool == ToolMode.Place || (UIGameplayBridge.Instance != null && UIGameplayBridge.Instance.IsMovingExisting)) CancelPlacement();
                    else if (_activeTool != ToolMode.Select) SetToolMode(ToolMode.Select);
                    else if (_inspector.CurrentBuilding != null) UIGameplayBridge.Instance?.ClearInspection();
                    else { HideTooltip(); _modals.OpenPause(); }
                    return;
                }

                if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && _modals.TryHandleEnter())
                    return;

                if (IsAnyModalOpen)
                {
                    if (kb.bKey.wasPressedThisFrame && _shop.IsOpen) _shop.Close();
                    else if (kb.pKey.wasPressedThisFrame && _modals.IsLedgerOpen) _modals.CloseLedger();
                    return;
                }

                if (kb.bKey.wasPressedThisFrame) { OpenShop(); return; }
                if (kb.pKey.wasPressedThisFrame) { OpenLedger(); return; }
                if (kb.digit1Key.wasPressedThisFrame) ToggleHotbarSlot(0);
                else if (kb.digit2Key.wasPressedThisFrame) ToggleHotbarSlot(1);
                else if (kb.digit3Key.wasPressedThisFrame) ToggleHotbarSlot(2);
                else if (kb.digit4Key.wasPressedThisFrame) ToggleHotbarSlot(3);
                else if (kb.digit5Key.wasPressedThisFrame) ToggleHotbarSlot(4);

                if (kb.rKey.wasPressedThisFrame) RotateSelection();
                if (kb.mKey.wasPressedThisFrame)
                {
                    if (_inspector.CurrentBuilding != null && _activeTool == ToolMode.Select) UIGameplayBridge.Instance?.StartMovingBuilding(_inspector.CurrentBuilding);
                    else ToggleTool(ToolMode.Move);
                }
                if (kb.deleteKey.wasPressedThisFrame)
                {
                    if (_inspector.CurrentBuilding != null && _activeTool == ToolMode.Select) UIGameplayBridge.Instance?.RequestDeleteBuilding(_inspector.CurrentBuilding);
                    else ToggleTool(ToolMode.Delete);
                }
            }

            if (mouse != null && mouse.rightButton.wasPressedThisFrame && !IsAnyModalOpen)
            {
                if (_activeTool == ToolMode.Place || (UIGameplayBridge.Instance != null && UIGameplayBridge.Instance.IsMovingExisting)) CancelPlacement();
                else if (_activeTool != ToolMode.Select) SetToolMode(ToolMode.Select);
                else if (_inspector.CurrentBuilding != null) UIGameplayBridge.Instance?.ClearInspection();
            }
        }

        // ==================== HOTBAR, TOOLTIP & PLACEMENT ====================

        private void RebuildHotbar()
        {
            if (_hotbarSlots == null) return;
            _hotbarSlots.Clear();

            int count = Mathf.Min(_catalog.Count, 5);
            for (int i = 0; i < count; i++)
            {
                BuildingDefinition def = _catalog[i];
                bool canAfford = EconomyState.CanAfford(def.costRiel);
                bool selected = _activeTool == ToolMode.Place && _selectedBuilding != null && _selectedBuilding.id == def.id;

                var slot = new Button();
                slot.AddToClassList("hotbar-slot");
                if (selected) slot.AddToClassList("hotbar-slot-selected");
                if (!canAfford) slot.AddToClassList("hotbar-slot-locked");

                var key = new Label((i + 1).ToString()) { pickingMode = PickingMode.Ignore };
                key.AddToClassList("slot-hotkey");
                slot.Add(key);

                var spriteEl = new VisualElement { pickingMode = PickingMode.Ignore };
                spriteEl.AddToClassList("hotbar-slot-sprite");
                Sprite icon = def.LoadIcon();
                if (icon != null) spriteEl.style.backgroundImage = new StyleBackground(icon);
                slot.Add(spriteEl);

                var price = new Label(EconomyState.FormatRiel(def.costRiel)) { pickingMode = PickingMode.Ignore };
                price.AddToClassList("hotbar-slot-price");
                if (!canAfford) price.AddToClassList("hotbar-slot-price-locked");
                slot.Add(price);

                int idx = i;
                slot.RegisterCallback<ClickEvent>(_ => ToggleHotbarSlot(idx));
                BindHover(slot, def.displayName, EconomyState.FormatRiel(def.costRiel), def.description);
                _hotbarSlots.Add(slot);
            }
        }

        private void ToggleHotbarSlot(int index)
        {
            if (index < 0 || index >= _catalog.Count) return;
            HideTooltip();
            BuildingDefinition def = _catalog[index];
            if (_activeTool == ToolMode.Place && _selectedBuilding != null && _selectedBuilding.id == def.id) CancelPlacement();
            else SelectBuildingForPlacement(def);
        }

        public void SelectBuildingById(string id)
        {
            foreach (BuildingDefinition def in _catalog)
                if (def.id == id) { SelectBuildingForPlacement(def); return; }
        }

        public void SelectBuildingForPlacement(BuildingDefinition def)
        {
            if (def == null) return;
            if (!EconomyState.CanAfford(def.costRiel)) { UIAudioManager.Instance?.PlaySfx(UISfxType.Error); return; }

            UIAudioManager.Instance?.PlaySfx(UISfxType.Click);
            _movingBannerDef = null;
            _selectedBuilding = def;
            _shop.Close();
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

        public void ShowMoveBanner(BuildingDefinition def) { _movingBannerDef = def; UpdatePlacementBar(); _placementBar?.EnableInClassList("hidden", def == null); }
        public void HideMoveBanner() { _movingBannerDef = null; if (_activeTool != ToolMode.Place) _placementBar?.AddToClassList("hidden"); }

        private void UpdatePlacementBar()
        {
            BuildingDefinition def = _movingBannerDef ?? _selectedBuilding;
            if (def == null) return;
            bool isMove = _movingBannerDef != null;
            if (_placementTitle != null) _placementTitle.text = isMove ? $"MOVING: {def.displayName.ToUpperInvariant()}" : def.displayName.ToUpperInvariant();
            if (_placementSub != null) _placementSub.text = isMove ? $"Free Reposition  •  Facing: {FacingLabels[_facingIndex]}" : $"{EconomyState.FormatRiel(def.costRiel)}  •  Facing: {FacingLabels[_facingIndex]}";
            if (_placementIcon != null) { Sprite icon = def.LoadIcon(); _placementIcon.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None; }
        }

        // ==================== PUBLIC BRIDGE & MODAL FACADE ====================

        public void CloseAllModals() { HideTooltip(); _shop.Close(); _modals.CloseAll(); }
        public void OpenShop() { CloseAllModals(); _shop.Open(); }
        public void OpenLedger() { CloseAllModals(); _modals.OpenLedger(); }
        public void ShowInspector(Building b, BuildingDefinition def, long cost) => _inspector.Show(b, def, cost);
        public void HideInspector() => _inspector.Hide();
        public void RefreshInspector() => _inspector.Refresh();
        public void OpenDeleteConfirmation(Building b, BuildingDefinition def, long cost) { HideTooltip(); _modals.OpenDelete(b, def, cost); }
        public void RefreshAccountLabels() => _modals.RefreshAccountName();
        public void SetPlaytimeSeconds(float sec) => _playtimeSeconds = Mathf.Max(0f, sec);
        public void BeginAccountLoad() => _milestones.BeginAccountLoad();

        public void SyncMilestonesFromAccount(int savedTier, IReadOnlyList<Building> placed)
        {
            _displayedBalance = EconomyState.BalanceRiel;
            _flashTimer = 0f;
            _hudBalance?.RemoveFromClassList("ledger-value-flash");
            _milestones.SyncFromAccount(savedTier, placed);
            RefreshHudEconomy();
        }

        private void ToggleTool(ToolMode mode) => SetToolMode(_activeTool == mode ? ToolMode.Select : mode);

        public void SetToolMode(ToolMode mode)
        {
            _activeTool = mode;
            if (mode != ToolMode.Place) _selectedBuilding = null;
            bool showBar = (mode == ToolMode.Place && _selectedBuilding != null) || (mode == ToolMode.Move && _movingBannerDef != null);
            _placementBar?.EnableInClassList("hidden", !showBar);
            _btnMove?.EnableInClassList("tool-slot-active", mode == ToolMode.Move);
            _btnDelete?.EnableInClassList("tool-slot-danger", mode == ToolMode.Delete);
            RebuildHotbar();
            UIEvents.RaiseToolModeChanged(mode);
        }

        public void SetFacingIndex(int index) { _facingIndex = Mathf.Abs(index) % 4; if (_activeTool == ToolMode.Place || _movingBannerDef != null) UpdatePlacementBar(); }

        private void RotateSelection()
        {
            _facingIndex = (_facingIndex + 1) % 4;
            if (_activeTool == ToolMode.Place || _movingBannerDef != null) UpdatePlacementBar();
            UIEvents.RaiseRotateRequested(_facingIndex);
        }

        public void SetZoomPercent(float percent)
        {
            _zoomPercent = Mathf.Clamp(percent, 50f, 200f);
            if (_hudZoom != null) _hudZoom.text = $"{Mathf.RoundToInt(_zoomPercent)}%";
            UIEvents.RaiseZoomPercentChanged(_zoomPercent);
        }

        private void ToggleMute()
        {
            IsMuted = !IsMuted;
            _btnAudio?.EnableInClassList("hud-icon-btn-muted", IsMuted);
            _iconAudio?.EnableInClassList("icon-sound-on", !IsMuted);
            _iconAudio?.EnableInClassList("icon-sound-off", IsMuted);
            _modals.ApplyAudio();
        }

        // ==================== ECONOMY & TOOLTIP HELPERS ====================

        private void OnBalanceChanged(long _)
        {
            _flashTimer = 0.35f;
            _hudBalance?.AddToClassList("ledger-value-flash");
            RefreshHudEconomy();
            RebuildHotbar();
            if (_shop.IsOpen) _shop.RebuildCards();
            if (_inspector.IsOpen) _inspector.Refresh();
        }

        private void OnEconomyOrMachineChanged(long _) { RefreshHudEconomy(); _milestones.EvaluateAndRefresh(); }
        private void OnMachineCountChanged(int _)      { RefreshHudEconomy(); _milestones.EvaluateAndRefresh(); }
        private void OnBuildingPlaced(Building _, Vector2Int __, BuildingDefinition def) => _milestones.OnBuildingPlaced(def);
        private void OnItemSold(SimItemKind _, long __) => _milestones.EvaluateAndRefresh();

        private void RefreshHudEconomy()
        {
            if (_hudBalance != null && Math.Abs(_displayedBalance - EconomyState.BalanceRiel) < 1.5)
                _hudBalance.text = EconomyState.FormatRiel(EconomyState.BalanceRiel);
            if (_hudRate != null)
                _hudRate.text = $"+{EconomyState.FormatRiel(EconomyState.IncomePerSecondRiel)}/s";
            _shop.RefreshBalance();
            _modals.RefreshEconomy();
        }

        private void UpdateRollingBalance(float dt)
        {
            long target = EconomyState.BalanceRiel;
            if (Math.Abs(_displayedBalance - target) > 0.5)
            {
                double diff = target - _displayedBalance;
                double step = diff * Math.Min(1.0, dt * 14.0);
                if (Math.Abs(step) < 1.0) step = Math.Sign(diff);
                _displayedBalance = Math.Abs(target - (_displayedBalance + step)) < 1.5 ? target : _displayedBalance + step;
                if (_hudBalance != null) _hudBalance.text = EconomyState.FormatRiel((long)Math.Round(_displayedBalance));
            }
            if (_flashTimer > 0f && (_flashTimer -= dt) <= 0f) _hudBalance?.RemoveFromClassList("ledger-value-flash");
        }

        private void BindHover(VisualElement el, string title, string rightTag, string desc)
        {
            if (el == null) return;
            el.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (_tooltip == null || IsAnyModalOpen) return;
                if (_tooltipTitle != null) _tooltipTitle.text = title;
                if (_tooltipCost != null) _tooltipCost.text = rightTag;
                if (_tooltipDesc != null) _tooltipDesc.text = desc;
                _tooltip.RemoveFromClassList("hidden");
            });
            el.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());
        }

        private void HideTooltip() => _tooltip?.AddToClassList("hidden");
    }
}
