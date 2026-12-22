using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.UI
{
    // Tracks the starter build checklist, 4 progressive factory milestones, Riel rewards, and toast banner.
    public class UIMilestoneTracker
    {
        private VisualElement _panel;
        private Label _titleLabel;
        private VisualElement _starterSteps;
        private VisualElement _goalBox;
        private Label _goalLabel;
        private VisualElement _progressFill;

        private VisualElement _toast;
        private Label _toastTitle;
        private Label _toastSub;

        private Button _btnDrill, _btnBelt, _btnFurnace, _btnDepot;
        private Label _chkDrill, _chkBelt, _chkFurnace, _chkDepot;

        private readonly HashSet<string> _builtIds = new HashSet<string>();
        private int _tier;
        private bool _dismissed;
        private bool _suppressChecks;
        private float _toastTimer;

        public int CurrentTier => _tier;

        public void Bind(VisualElement root, UIController ui)
        {
            _panel        = root.Q<VisualElement>("starter-guide");
            _titleLabel   = root.Q<Label>("guide-title-label");
            _starterSteps = root.Q<VisualElement>("guide-steps-starter");
            _goalBox      = root.Q<VisualElement>("guide-milestone-box");
            _goalLabel    = root.Q<Label>("milestone-goal-label");
            _progressFill = root.Q<VisualElement>("milestone-progress-fill");
            _toast        = root.Q<VisualElement>("milestone-toast");
            _toastTitle   = root.Q<Label>("milestone-toast-title");
            _toastSub     = root.Q<Label>("milestone-toast-sub");

            _chkDrill   = root.Q<Label>("guide-chk-drill");
            _chkBelt    = root.Q<Label>("guide-chk-belt");
            _chkFurnace = root.Q<Label>("guide-chk-furnace");
            _chkDepot   = root.Q<Label>("guide-chk-depot");
            _btnDrill   = root.Q<Button>("guide-step-drill");
            _btnBelt    = root.Q<Button>("guide-step-belt");
            _btnFurnace = root.Q<Button>("guide-step-furnace");
            _btnDepot   = root.Q<Button>("guide-step-depot");

            root.Q<Button>("btn-close-guide")?.RegisterCallback<ClickEvent>(_ =>
            {
                _dismissed = true;
                _panel?.AddToClassList("hidden");
                UIAudioManager.Instance?.PlaySfx(UISfxType.Click);
            });

            _btnDrill?.RegisterCallback<ClickEvent>(_ => ui.SelectBuildingById("burner_drill"));
            _btnBelt?.RegisterCallback<ClickEvent>(_ => ui.SelectBuildingById("conveyor_belt"));
            _btnFurnace?.RegisterCallback<ClickEvent>(_ => ui.SelectBuildingById("stone_furnace"));
            _btnDepot?.RegisterCallback<ClickEvent>(_ => ui.SelectBuildingById("selling_depot"));
            Refresh();
        }

        public void Tick(float deltaTime)
        {
            if (_toastTimer <= 0f) return;
            _toastTimer -= deltaTime;
            if (_toastTimer <= 0f) _toast?.AddToClassList("hidden");
        }

        public void BeginAccountLoad() => _suppressChecks = true;

        public void SyncFromAccount(int savedTier, IReadOnlyList<Building> placed)
        {
            _tier = Mathf.Clamp(savedTier, 0, 4);
            _builtIds.Clear();
            if (placed != null)
            {
                foreach (Building b in placed)
                {
                    PlacedBuildingMeta meta = b != null ? b.GetComponent<PlacedBuildingMeta>() : null;
                    if (meta != null && !string.IsNullOrEmpty(meta.definitionId)) _builtIds.Add(meta.definitionId);
                }
            }

            _toastTimer = 0f;
            _toast?.AddToClassList("hidden");
            _dismissed = _tier >= 4;
            _panel?.EnableInClassList("hidden", _dismissed);
            _suppressChecks = false;
            Refresh();
        }

        public void OnBuildingPlaced(BuildingDefinition def)
        {
            if (def == null) return;
            _builtIds.Add(def.id);
            EvaluateAndRefresh();
        }

        public void EvaluateAndRefresh()
        {
            if (!_suppressChecks) EvaluateMilestones();
            Refresh();
        }

        private void EvaluateMilestones()
        {
            bool changed = false;
            while (_tier < 4)
            {
                if (_tier == 0 && HasAllStarterBuildings())
                    Grant(1, 1000, "MILESTONE 1 COMPLETE!", "First Factory Line  •  +1,000 ៛", ref changed);
                else if (_tier == 1 && FactoryIncomeTracker.TotalPlatesSold >= 10)
                    Grant(2, 2500, "MILESTONE 2 COMPLETE!", "10 Iron Plates Sold  •  +2,500 ៛", ref changed);
                else if (_tier == 2 && EconomyState.IncomePerSecondRiel >= 100)
                    Grant(3, 5000, "MILESTONE 3 COMPLETE!", "100 ៛/s Income Rate  •  +5,000 ៛", ref changed);
                else if (_tier == 3 && EconomyState.ActiveMachineCount >= 15)
                {
                    Grant(4, 10000, "ALL MILESTONES COMPLETE!", "Master Factory  •  +10,000 ៛", ref changed);
                    _dismissed = true;
                    _panel?.AddToClassList("hidden");
                }
                else break;
            }

            if (changed) UIGameplayBridge.Instance?.SaveActiveAccount();
        }

        private void Grant(int nextTier, long reward, string title, string sub, ref bool changed)
        {
            _tier = nextTier;
            changed = true;
            EconomyState.AddRiel(reward);
            UIAudioManager.Instance?.PlaySfx(UISfxType.Coin, 0.02f);

            if (_toastTitle != null) _toastTitle.text = title;
            if (_toastSub != null) _toastSub.text = sub;
            _toast?.RemoveFromClassList("hidden");
            _toastTimer = 3.8f;
        }

        private bool HasAllStarterBuildings() =>
            _builtIds.Contains("burner_drill") && _builtIds.Contains("conveyor_belt") &&
            _builtIds.Contains("stone_furnace") && _builtIds.Contains("selling_depot");

        public void Refresh()
        {
            if (_tier >= 4) { _panel?.AddToClassList("hidden"); return; }
            if (!_dismissed) _panel?.RemoveFromClassList("hidden");

            bool isStarter = _tier == 0;
            _starterSteps?.EnableInClassList("hidden", !isStarter);
            _goalBox?.EnableInClassList("hidden", isStarter);

            if (isStarter)
            {
                if (_titleLabel != null) _titleLabel.text = "MILESTONE 1 • +1,000 ៛";
                SetStep(_btnDrill, _chkDrill, _builtIds.Contains("burner_drill"));
                SetStep(_btnBelt, _chkBelt, _builtIds.Contains("conveyor_belt"));
                SetStep(_btnFurnace, _chkFurnace, _builtIds.Contains("stone_furnace"));
                SetStep(_btnDepot, _chkDepot, _builtIds.Contains("selling_depot"));
            }
            else if (_tier == 1)
                SetProgress("MILESTONE 2 • +2,500 ៛", "Sell 10 Iron Plates", FactoryIncomeTracker.TotalPlatesSold, 10);
            else if (_tier == 2)
                SetProgress("MILESTONE 3 • +5,000 ៛", "Reach 100 ៛/s Income", (int)EconomyState.IncomePerSecondRiel, 100);
            else if (_tier == 3)
                SetProgress("MILESTONE 4 • +10,000 ៛", "Run 15 Machines", EconomyState.ActiveMachineCount, 15);
        }

        private void SetProgress(string header, string goal, int current, int target)
        {
            if (_titleLabel != null) _titleLabel.text = header;
            if (_goalLabel != null) _goalLabel.text = $"{goal} ({Mathf.Min(current, target)} / {target})";
            if (_progressFill != null) _progressFill.style.width = Length.Percent(Mathf.Clamp01((float)current / target) * 100f);
        }

        private static void SetStep(Button row, Label chk, bool done)
        {
            if (chk != null) { chk.text = done ? "[✓]" : "[ ]"; chk.EnableInClassList("guide-chk-done", done); }
            row?.EnableInClassList("guide-step-done", done);
        }
    }
}
