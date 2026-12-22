using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.UI
{
    // Manages Pause ([ESC]), Settings & Controls, Delete 50% Refund, Account Switcher, and Factory Ledger ([P]).
    public class UIModals
    {
        private const string PrefMaster = "UI_VolMaster", PrefBgm = "UI_VolBgm", PrefSfx = "UI_VolSfx", PrefGrid = "UI_GridMode";

        private UIController _ui;

        // Pause
        private VisualElement _pauseBg;
        private Label _pauseAccount, _pauseMachines, _pauseBalance, _pauseTime;

        // Settings
        private VisualElement _settingsBg;
        private Slider _sliderMaster, _sliderBgm, _sliderSfx;
        private Label _lblMaster, _lblBgm, _lblSfx;
        private Button _btnFullscreen, _btnGrid;
        private GridOverlayMode _gridMode = GridOverlayMode.OnBuild;
        private bool _settingsFromPause;

        // Delete confirmation
        private VisualElement _deleteBg, _deleteSprite;
        private Label _deleteName, _deleteCoords, _deleteRefund;
        private Building _pendingDelete;

        // Account switcher
        private VisualElement _accountBg, _accountList;
        private TextField _inputAccount;

        // Factory ledger
        private VisualElement _ledgerBg;
        private Label _ledgerRate, _ledgerEarned, _ledgerSold, _ledgerOre, _ledgerPlates, _ledgerProd, _ledgerLogi;
        private float _ledgerTimer;

        public bool IsPauseOpen    => IsVisible(_pauseBg);
        public bool IsAccountOpen  => IsVisible(_accountBg);
        public bool IsLedgerOpen   => IsVisible(_ledgerBg);
        public bool IsAnyOpen      => IsVisible(_pauseBg) || IsVisible(_settingsBg) || IsVisible(_deleteBg) || IsVisible(_accountBg) || IsVisible(_ledgerBg);

        public void Bind(VisualElement root, UIController ui)
        {
            _ui = ui;

            // Pause
            _pauseBg       = root.Q<VisualElement>("pause-modal-backdrop");
            _pauseAccount  = root.Q<Label>("pause-account-name");
            _pauseMachines = root.Q<Label>("pause-stat-machines");
            _pauseBalance  = root.Q<Label>("pause-stat-balance");
            _pauseTime     = root.Q<Label>("pause-stat-time");
            root.Q<Button>("btn-pause-resume")?.RegisterCallback<ClickEvent>(_ => ClosePause());
            root.Q<Button>("btn-pause-settings")?.RegisterCallback<ClickEvent>(_ => OpenSettings(fromPause: true));
            root.Q<Button>("btn-pause-account")?.RegisterCallback<ClickEvent>(_ => OpenAccounts());
            root.Q<Button>("btn-pause-quit")?.RegisterCallback<ClickEvent>(_ => QuitGame());

            // Settings
            _settingsBg    = root.Q<VisualElement>("settings-modal-backdrop");
            _sliderMaster  = root.Q<Slider>("slider-vol-master");
            _sliderBgm     = root.Q<Slider>("slider-vol-bgm");
            _sliderSfx     = root.Q<Slider>("slider-vol-sfx");
            _lblMaster     = root.Q<Label>("lbl-vol-master");
            _lblBgm        = root.Q<Label>("lbl-vol-bgm");
            _lblSfx        = root.Q<Label>("lbl-vol-sfx");
            _btnFullscreen = root.Q<Button>("btn-toggle-fullscreen");
            _btnGrid       = root.Q<Button>("btn-toggle-grid");
            _sliderMaster?.RegisterValueChangedCallback(_ => ApplyAudio());
            _sliderBgm?.RegisterValueChangedCallback(_ => ApplyAudio());
            _sliderSfx?.RegisterValueChangedCallback(_ => ApplyAudio());
            _btnFullscreen?.RegisterCallback<ClickEvent>(_ => { Screen.fullScreen = !Screen.fullScreen; RefreshDisplayButtons(); });
            _btnGrid?.RegisterCallback<ClickEvent>(_ => { _gridMode = (GridOverlayMode)(((int)_gridMode + 1) % 3); RefreshDisplayButtons(); UIEvents.RaiseGridOverlayModeChanged(_gridMode); });
            root.Q<Button>("btn-close-settings")?.RegisterCallback<ClickEvent>(_ => CloseSettings());
            root.Q<Button>("btn-settings-reset")?.RegisterCallback<ClickEvent>(_ => ResetSettings());
            root.Q<Button>("btn-settings-save")?.RegisterCallback<ClickEvent>(_ => SaveSettings());

            // Delete confirmation
            _deleteBg     = root.Q<VisualElement>("delete-modal-backdrop");
            _deleteSprite = root.Q<VisualElement>("delete-sprite");
            _deleteName   = root.Q<Label>("delete-name");
            _deleteCoords = root.Q<Label>("delete-coords");
            _deleteRefund = root.Q<Label>("delete-refund-label");
            root.Q<Button>("btn-close-delete")?.RegisterCallback<ClickEvent>(_ => CloseDelete());
            root.Q<Button>("btn-delete-cancel")?.RegisterCallback<ClickEvent>(_ => CloseDelete());
            root.Q<Button>("btn-delete-confirm")?.RegisterCallback<ClickEvent>(_ => ConfirmDelete());

            // Accounts
            _accountBg    = root.Q<VisualElement>("account-modal-backdrop");
            _accountList  = root.Q<VisualElement>("account-list-container");
            _inputAccount = root.Q<TextField>("input-new-account");
            root.Q<Button>("btn-close-account")?.RegisterCallback<ClickEvent>(_ => CloseAccounts());
            root.Q<Button>("btn-create-account")?.RegisterCallback<ClickEvent>(_ => CreateAccount());

            // Factory Ledger
            _ledgerBg     = root.Q<VisualElement>("ledger-modal-backdrop");
            _ledgerRate   = root.Q<Label>("ledger-stat-rate");
            _ledgerEarned = root.Q<Label>("ledger-stat-earned");
            _ledgerSold   = root.Q<Label>("ledger-stat-sold");
            _ledgerOre    = root.Q<Label>("ledger-ore-sold");
            _ledgerPlates = root.Q<Label>("ledger-plates-sold");
            _ledgerProd   = root.Q<Label>("ledger-machines-prod");
            _ledgerLogi   = root.Q<Label>("ledger-machines-logi");
            root.Q<Button>("btn-close-ledger")?.RegisterCallback<ClickEvent>(_ => CloseLedger());
        }

        public void Tick(float deltaTime, float playtimeSeconds)
        {
            if (IsVisible(_pauseBg) && _pauseTime != null)
            {
                TimeSpan ts = TimeSpan.FromSeconds(Mathf.Max(0f, playtimeSeconds));
                _pauseTime.text = $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}";
            }

            if (IsVisible(_ledgerBg))
            {
                _ledgerTimer += deltaTime;
                if (_ledgerTimer >= 0.25f) { _ledgerTimer = 0f; RefreshLedger(); }
            }
        }

        public void CloseAll()
        {
            _pendingDelete = null;
            SetVisible(_pauseBg, false);
            SetVisible(_settingsBg, false);
            SetVisible(_deleteBg, false);
            SetVisible(_accountBg, false);
            SetVisible(_ledgerBg, false);
        }

        public bool TryHandleEscape()
        {
            if (IsVisible(_deleteBg))   { CloseDelete(); return true; }
            if (IsVisible(_accountBg))  { CloseAccounts(); return true; }
            if (IsVisible(_settingsBg)) { CloseSettings(); return true; }
            if (IsVisible(_ledgerBg))   { CloseLedger(); return true; }
            if (IsVisible(_pauseBg))    { ClosePause(); return true; }
            return false;
        }

        public bool TryHandleEnter()
        {
            if (IsVisible(_deleteBg)) { ConfirmDelete(); return true; }
            if (IsVisible(_accountBg) && _inputAccount != null && !string.IsNullOrWhiteSpace(_inputAccount.value))
            {
                CreateAccount();
                return true;
            }
            return false;
        }

        // ==================== OPEN / CLOSE MODALS ====================

        public void OpenPause()
        {
            UIAudioManager.Instance?.PlaySfx(UISfxType.OpenModal);
            UIGameplayBridge.Instance?.SaveActiveAccount();
            _ui.CloseAllModals();
            RefreshEconomy();
            RefreshAccountName();
            SetVisible(_pauseBg, true);
        }

        public void ClosePause() { UIAudioManager.Instance?.PlaySfx(UISfxType.Click); SetVisible(_pauseBg, false); }

        public void OpenSettings(bool fromPause)
        {
            UIAudioManager.Instance?.PlaySfx(UISfxType.OpenModal);
            _settingsFromPause = fromPause;
            _ui.CloseAllModals();
            SetVisible(_settingsBg, true);
        }

        public void CloseSettings()
        {
            SetVisible(_settingsBg, false);
            if (_settingsFromPause) OpenPause();
        }

        public void OpenDelete(Building b, BuildingDefinition def, long costRiel)
        {
            if (b == null) return;
            _pendingDelete = b;
            long refund = EconomyState.CalculateDeleteRefund(costRiel);
            if (_deleteName != null) _deleteName.text = def != null ? def.displayName : b.gameObject.name;
            if (_deleteCoords != null) _deleteCoords.text = $"Grid ({b.GridPosition.x}, {b.GridPosition.y}) • Cost: {EconomyState.FormatRiel(costRiel)}";
            if (_deleteRefund != null) _deleteRefund.text = $"+{EconomyState.FormatRiel(refund)}";
            if (_deleteSprite != null)
            {
                Sprite icon = def != null ? def.LoadIcon() : null;
                _deleteSprite.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None;
            }
            SetVisible(_deleteBg, true);
        }

        private void CloseDelete() { _pendingDelete = null; SetVisible(_deleteBg, false); }

        private void ConfirmDelete()
        {
            Building target = _pendingDelete;
            CloseDelete();
            if (target != null) UIGameplayBridge.Instance?.ExecuteDeleteBuilding(target);
        }

        public void OpenAccounts()
        {
            UIGameplayBridge.Instance?.SaveActiveAccount();
            _ui.CloseAllModals();
            RebuildAccountList();
            if (_inputAccount != null) _inputAccount.value = "";
            SetVisible(_accountBg, true);
            UIEvents.RaiseSwitchAccountRequested();
        }

        private void CloseAccounts() { SetVisible(_accountBg, false); OpenPause(); }

        public void OpenLedger()
        {
            UIAudioManager.Instance?.PlaySfx(UISfxType.OpenModal);
            _ui.CloseAllModals();
            _ledgerTimer = 0f;
            RefreshLedger();
            SetVisible(_ledgerBg, true);
        }

        public void CloseLedger() { UIAudioManager.Instance?.PlaySfx(UISfxType.Click); SetVisible(_ledgerBg, false); }

        // ==================== SETTINGS, ACCOUNTS & LEDGER DATA ====================

        public void LoadSavedSettings()
        {
            _sliderMaster?.SetValueWithoutNotify(PlayerPrefs.GetFloat(PrefMaster, 85f));
            _sliderBgm?.SetValueWithoutNotify(PlayerPrefs.GetFloat(PrefBgm, 70f));
            _sliderSfx?.SetValueWithoutNotify(PlayerPrefs.GetFloat(PrefSfx, 80f));
            _gridMode = (GridOverlayMode)Mathf.Clamp(PlayerPrefs.GetInt(PrefGrid, (int)GridOverlayMode.OnBuild), 0, 2);
            ApplyAudio();
            RefreshDisplayButtons();
            UIEvents.RaiseGridOverlayModeChanged(_gridMode);
        }

        public void ApplyAudio()
        {
            float m = _sliderMaster != null ? _sliderMaster.value : 85f;
            float b = _sliderBgm != null ? _sliderBgm.value : 70f;
            float s = _sliderSfx != null ? _sliderSfx.value : 80f;
            if (_lblMaster != null) _lblMaster.text = $"{Mathf.RoundToInt(m)}%";
            if (_lblBgm != null) _lblBgm.text = $"{Mathf.RoundToInt(b)}%";
            if (_lblSfx != null) _lblSfx.text = $"{Mathf.RoundToInt(s)}%";
            AudioListener.volume = _ui.IsMuted ? 0f : (m / 100f);
            UIEvents.RaiseAudioSettingsChanged(m / 100f, b / 100f, s / 100f);
        }

        private void RefreshDisplayButtons()
        {
            if (_btnFullscreen != null) _btnFullscreen.text = Screen.fullScreen ? "Borderless" : "Windowed";
            if (_btnGrid != null)
            {
                _btnGrid.text = _gridMode == GridOverlayMode.OnBuild ? "ON BUILD" : (_gridMode == GridOverlayMode.AlwaysOn ? "ALWAYS ON" : "OFF");
                _btnGrid.EnableInClassList("px-btn-moss", _gridMode == GridOverlayMode.OnBuild);
                _btnGrid.EnableInClassList("px-btn-copper", _gridMode == GridOverlayMode.AlwaysOn);
                _btnGrid.EnableInClassList("px-btn-iron", _gridMode == GridOverlayMode.Off);
            }
        }

        private void ResetSettings()
        {
            _sliderMaster?.SetValueWithoutNotify(85f);
            _sliderBgm?.SetValueWithoutNotify(70f);
            _sliderSfx?.SetValueWithoutNotify(80f);
            _gridMode = GridOverlayMode.OnBuild;
            ApplyAudio();
            RefreshDisplayButtons();
            UIEvents.RaiseGridOverlayModeChanged(_gridMode);
        }

        private void SaveSettings()
        {
            if (_sliderMaster != null) PlayerPrefs.SetFloat(PrefMaster, _sliderMaster.value);
            if (_sliderBgm != null) PlayerPrefs.SetFloat(PrefBgm, _sliderBgm.value);
            if (_sliderSfx != null) PlayerPrefs.SetFloat(PrefSfx, _sliderSfx.value);
            PlayerPrefs.SetInt(PrefGrid, (int)_gridMode);
            PlayerPrefs.Save();
            CloseSettings();
        }

        private void RebuildAccountList()
        {
            if (_accountList == null) return;
            _accountList.Clear();
            string activeId = UIAccountSaveManager.ActiveAccountId;

            foreach (AccountSummary acc in UIAccountSaveManager.GetAllAccounts())
            {
                bool active = acc.accountId == activeId;
                var row = new VisualElement();
                row.AddToClassList("account-row");
                if (active) row.AddToClassList("account-row-active");

                var info = new VisualElement();
                info.AddToClassList("account-row-info");
                var nameLbl = new Label(acc.displayName); nameLbl.AddToClassList("account-row-name");
                var statsLbl = new Label($"{EconomyState.FormatRiel(acc.balanceRiel)}  •  {acc.machineCount} Machines"); statsLbl.AddToClassList("account-row-stats");
                info.Add(nameLbl); info.Add(statsLbl); row.Add(info);

                if (active)
                {
                    var tag = new Label("ACTIVE"); tag.AddToClassList("account-active-tag"); row.Add(tag);
                }
                else
                {
                    string id = acc.accountId;
                    var btn = new Button { text = "SWITCH" };
                    btn.AddToClassList("px-btn"); btn.AddToClassList("px-btn-copper"); btn.AddToClassList("px-btn-xs");
                    btn.RegisterCallback<ClickEvent>(_ => { UIGameplayBridge.Instance?.SwitchToAccount(id); SetVisible(_accountBg, false); RefreshAccountName(); });
                    row.Add(btn);
                }
                _accountList.Add(row);
            }
        }

        private void CreateAccount()
        {
            UIGameplayBridge.Instance?.CreateAndSwitchAccount(_inputAccount != null ? _inputAccount.value : "");
            SetVisible(_accountBg, false);
            RefreshAccountName();
        }

        public void RefreshEconomy()
        {
            if (_pauseBalance != null) _pauseBalance.text = EconomyState.FormatRiel(EconomyState.BalanceRiel);
            if (_pauseMachines != null) _pauseMachines.text = EconomyState.ActiveMachineCount.ToString();
        }

        public void RefreshAccountName()
        {
            if (_pauseAccount != null) _pauseAccount.text = $"Account: {UIAccountSaveManager.ActiveAccountName}";
        }

        private void RefreshLedger()
        {
            if (_ledgerRate != null)   _ledgerRate.text   = $"+{EconomyState.FormatRiel(EconomyState.IncomePerSecondRiel)}/s";
            if (_ledgerEarned != null) _ledgerEarned.text = EconomyState.FormatRiel(FactoryIncomeTracker.TotalEarnedRiel);
            if (_ledgerSold != null)   _ledgerSold.text   = FactoryIncomeTracker.TotalItemsSold.ToString("N0");
            if (_ledgerOre != null)    _ledgerOre.text    = FactoryIncomeTracker.TotalOreSold.ToString("N0");
            if (_ledgerPlates != null) _ledgerPlates.text = FactoryIncomeTracker.TotalPlatesSold.ToString("N0");

            UIGameplayBridge b = UIGameplayBridge.Instance;
            if (_ledgerProd != null)
                _ledgerProd.text = $"{(b != null ? b.GetMachineCountById("burner_drill") : 0)} / {(b != null ? b.GetMachineCountById("stone_furnace") : 0)}";
            if (_ledgerLogi != null)
                _ledgerLogi.text = $"{(b != null ? b.GetMachineCountById("conveyor_belt") : 0)} / {(b != null ? b.GetMachineCountById("inserter") : 0)} / {(b != null ? b.GetMachineCountById("selling_depot") : 0)}";
        }

        private static void QuitGame()
        {
            UIGameplayBridge.Instance?.SaveActiveAccount();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static bool IsVisible(VisualElement el) => el != null && !el.ClassListContains("hidden");
        private static void SetVisible(VisualElement el, bool show) => el?.EnableInClassList("hidden", !show);
    }
}
