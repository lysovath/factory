using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.UI
{
    // Controls the right-side Machine Inspector drawer: status, live progress/buffers, upgrade, move, rotate, delete.
    public class UIInspectorPanel
    {
        private static readonly string[] FacingLabels = { "NORTH", "EAST", "SOUTH", "WEST" };

        private VisualElement _drawer;
        private VisualElement _sprite;
        private Label _nameLabel;
        private Label _metaLabel;
        private VisualElement _statusDot;
        private Label _statusLabel;
        private Label _facingLabel;
        private Label _roleLabel;

        private VisualElement _inputRow;
        private Label _inputValue;
        private VisualElement _inputFill;
        private VisualElement _progressRow;
        private Label _progressValue;
        private VisualElement _progressFill;
        private VisualElement _outputRow;
        private Label _outputValue;
        private VisualElement _outputFill;

        private Button _btnUpgrade;
        private Button _btnDelete;

        private Building _building;
        private BuildingDefinition _def;
        private long _fallbackCost;
        private float _refreshTimer;

        public Building CurrentBuilding => _building;
        public bool IsOpen => _drawer != null && !_drawer.ClassListContains("hidden");

        public void Bind(VisualElement root)
        {
            _drawer        = root.Q<VisualElement>("inspector-drawer");
            _sprite        = root.Q<VisualElement>("inspector-sprite");
            _nameLabel     = root.Q<Label>("inspector-name");
            _metaLabel     = root.Q<Label>("inspector-meta");
            _statusDot     = root.Q<VisualElement>("inspector-status-dot");
            _statusLabel   = root.Q<Label>("inspector-status-label");
            _facingLabel   = root.Q<Label>("inspector-facing-label");
            _roleLabel     = root.Q<Label>("inspector-role-label");
            _inputRow      = root.Q<VisualElement>("inspector-input-row");
            _inputValue    = root.Q<Label>("inspector-input-value");
            _inputFill     = root.Q<VisualElement>("inspector-input-fill");
            _progressRow   = root.Q<VisualElement>("inspector-progress-row");
            _progressValue = root.Q<Label>("inspector-progress-value");
            _progressFill  = root.Q<VisualElement>("inspector-progress-fill");
            _outputRow     = root.Q<VisualElement>("inspector-output-row");
            _outputValue   = root.Q<Label>("inspector-output-value");
            _outputFill    = root.Q<VisualElement>("inspector-output-fill");
            _btnUpgrade    = root.Q<Button>("btn-inspector-upgrade");
            _btnDelete     = root.Q<Button>("btn-inspector-delete");

            root.Q<Button>("btn-close-inspector")?.RegisterCallback<ClickEvent>(_ => UIGameplayBridge.Instance?.ClearInspection());
            _btnUpgrade?.RegisterCallback<ClickEvent>(_ => { if (_building != null) UIGameplayBridge.Instance?.TryUpgradeBuilding(_building); });
            root.Q<Button>("btn-inspector-move")?.RegisterCallback<ClickEvent>(_ => { if (_building != null) UIGameplayBridge.Instance?.StartMovingBuilding(_building); });
            root.Q<Button>("btn-inspector-rotate")?.RegisterCallback<ClickEvent>(_ => { if (_building != null) UIGameplayBridge.Instance?.RotateBuildingInPlace(_building); });
            _btnDelete?.RegisterCallback<ClickEvent>(_ => { if (_building != null) UIGameplayBridge.Instance?.RequestDeleteBuilding(_building); });
        }

        public void Show(Building building, BuildingDefinition def, long costRiel)
        {
            if (building == null) { Hide(); return; }
            _building = building;
            _def = def;
            _fallbackCost = costRiel;
            _refreshTimer = 0f;
            Refresh();
            _drawer?.RemoveFromClassList("hidden");
        }

        public void Hide()
        {
            _building = null;
            _def = null;
            _fallbackCost = 0;
            _drawer?.AddToClassList("hidden");
        }

        public void Tick(float deltaTime)
        {
            if (_building == null || !IsOpen) return;
            _refreshTimer += deltaTime;
            if (_refreshTimer >= 0.1f)
            {
                _refreshTimer = 0f;
                Refresh();
            }
        }

        public void Refresh()
        {
            if (_building == null) { Hide(); return; }

            UIPlaceholderBuilding sim = _building as UIPlaceholderBuilding;
            ProcessBuilding proc = _building as ProcessBuilding;
            string baseName = _def != null ? _def.displayName : _building.gameObject.name;
            string category = _def != null ? _def.category.ToString() : "Machine";
            Vector2Int pos = _building.GridPosition;
            int dir = Mathf.Abs((int)_building.FacingDirection) % 4;

            bool upgradableMachine = sim != null && !sim.IsDepot;
            string stars = upgradableMachine ? (sim.UpgradeLevel >= 3 ? " ★★" : (sim.UpgradeLevel == 2 ? " ★" : "")) : "";

            if (_nameLabel != null) _nameLabel.text = baseName + stars;
            if (_metaLabel != null)
                _metaLabel.text = upgradableMachine
                    ? $"{category} • LV.{sim.UpgradeLevel} ({sim.SpeedMultiplier:0.##}x) • ({pos.x}, {pos.y})"
                    : $"{category} • ({pos.x}, {pos.y})";
            if (_facingLabel != null) _facingLabel.text = $"FACING: {FacingLabels[dir]}";

            if (_sprite != null && _def != null)
            {
                Sprite icon = _def.LoadIcon();
                _sprite.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None;
            }

            UpdateRoleAndStatus(sim, proc);
            UpdateBars(sim, proc);
            UpdateButtons(sim);
        }

        private void UpdateRoleAndStatus(UIPlaceholderBuilding sim, ProcessBuilding proc)
        {
            if (_roleLabel != null)
            {
                if (sim != null && sim.IsDrill)
                    _roleLabel.text = sim.IsOnOreDeposit
                        ? "RICH ORE DEPOSIT (2x Speed) — Extracts Raw Iron Ore."
                        : "Extracts Raw Iron Ore (place on blue ore veins for 2x speed).";
                else if (sim != null && sim.IsDepot)
                    _roleLabel.text = $"Sells Ore (+50 ៛) & Iron Plates (+160 ៛).\nSold: {sim.TotalSoldCount}  •  Earned: {EconomyState.FormatRiel(sim.TotalEarnedRiel)}";
                else
                    _roleLabel.text = _def != null ? _def.description : "Active factory machine.";
            }

            bool full = sim != null ? sim.IsStalledOutputFull : _building.IsOutputFull;
            bool noIn = (sim != null && sim.IsStalledNoInput) || (sim == null && proc != null && !proc.HasInput);

            if (_statusLabel != null) _statusLabel.text = full ? "OUTPUT FULL" : (noIn ? "NO INPUT" : "RUNNING");
            if (_statusDot != null)
            {
                _statusDot.EnableInClassList("status-dot-running", !full && !noIn);
                _statusDot.EnableInClassList("status-dot-warn", !full && noIn);
                _statusDot.EnableInClassList("status-dot-error", full);
            }
        }

        private void UpdateBars(UIPlaceholderBuilding sim, ProcessBuilding proc)
        {
            bool showInput = sim != null ? sim.IsFurnace : proc != null;
            _inputRow?.EnableInClassList("hidden", !showInput);
            if (showInput)
            {
                if (sim != null) SetBar(_inputValue, _inputFill, $"{sim.InputCount} / {sim.InputCapacity}", sim.InputCapacity > 0 ? sim.InputCount * 100f / sim.InputCapacity : 0f);
                else if (proc != null) SetBar(_inputValue, _inputFill, proc.IsInputFull ? "FULL" : (proc.HasInput ? "ACTIVE" : "EMPTY"), proc.IsInputFull ? 100f : (proc.HasInput ? 50f : 0f));
            }

            bool showProgress = sim != null && !sim.IsDepot;
            _progressRow?.EnableInClassList("hidden", !showProgress);
            if (showProgress)
            {
                float pct = Mathf.Clamp01(sim.ProgressNormalized) * 100f;
                SetBar(_progressValue, _progressFill, $"{Mathf.RoundToInt(pct)}%", pct);
            }

            bool showOutput = sim == null || sim.OutputCapacity > 0;
            _outputRow?.EnableInClassList("hidden", !showOutput);
            if (showOutput)
            {
                bool full = sim != null ? sim.IsStalledOutputFull : _building.IsOutputFull;
                if (sim != null) SetBar(_outputValue, _outputFill, $"{sim.OutputCount} / {sim.OutputCapacity}", sim.OutputCapacity > 0 ? sim.OutputCount * 100f / sim.OutputCapacity : 0f);
                else SetBar(_outputValue, _outputFill, full ? "FULL" : (_building.HasOutput ? "READY" : "EMPTY"), full ? 100f : (_building.HasOutput ? 50f : 0f));
                _outputFill?.EnableInClassList("buffer-fill-full", full);
                _outputFill?.EnableInClassList("buffer-fill-moss", !full);
            }
        }

        private void UpdateButtons(UIPlaceholderBuilding sim)
        {
            bool showUpgrade = sim != null && !sim.IsDepot;
            _btnUpgrade?.EnableInClassList("hidden", !showUpgrade);
            if (showUpgrade && _btnUpgrade != null)
            {
                if (sim.CanUpgrade)
                {
                    long cost = sim.GetNextUpgradeCostRiel(_def != null ? _def.costRiel : _building.BuildCost);
                    bool canAfford = EconomyState.CanAfford(cost);
                    _btnUpgrade.text = $"UPGRADE LV.{sim.UpgradeLevel + 1}  ({EconomyState.FormatRiel(cost)})";
                    _btnUpgrade.SetEnabled(canAfford);
                    _btnUpgrade.EnableInClassList("px-btn-copper", canAfford);
                    _btnUpgrade.EnableInClassList("px-btn-disabled", !canAfford);
                }
                else
                {
                    _btnUpgrade.text = $"MAX LEVEL (LV.{UIPlaceholderBuilding.MaxUpgradeLevel})";
                    _btnUpgrade.SetEnabled(false);
                    _btnUpgrade.EnableInClassList("px-btn-copper", false);
                    _btnUpgrade.EnableInClassList("px-btn-disabled", true);
                }
            }

            PlacedBuildingMeta meta = _building.GetComponent<PlacedBuildingMeta>();
            long invested = (meta != null && meta.costRiel > 0) ? meta.costRiel : _fallbackCost;
            if (_btnDelete != null)
                _btnDelete.text = $"DELETE  (+{EconomyState.FormatRiel(EconomyState.CalculateDeleteRefund(invested))})";
        }

        private static void SetBar(Label label, VisualElement fill, string text, float percent)
        {
            if (label != null) label.text = text;
            if (fill != null) fill.style.width = Length.Percent(percent);
        }
    }
}
