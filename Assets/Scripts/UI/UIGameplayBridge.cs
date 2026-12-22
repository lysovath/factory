using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Factory.UI
{
    // Connects the UI to GameManager: ghost placement, belt drag-painting, move, delete (50% refund),
    // machine upgrades, building inspection, and per-account save/load.
    public class UIGameplayBridge : MonoBehaviour
    {
        public static UIGameplayBridge Instance { get; private set; }

        private static readonly Color ValidGhostTint   = new Color(0.45f, 1f, 0.45f, 0.74f);
        private static readonly Color InvalidGhostTint = new Color(1f, 0.35f, 0.35f, 0.74f);
        private static readonly Color ShadowGhostTint  = new Color(1f, 1f, 1f, 0.32f);

        private readonly Dictionary<string, Building> _templates = new Dictionary<string, Building>();
        private readonly List<Building> _placed = new List<Building>();

        private Transform _templateHolder;
        private UIGridVisuals _visuals;

        // Ghost placement state
        private BuildingDefinition _activeDef;
        private Building _activeTemplate;
        private GameObject _ghostObj;
        private SpriteRenderer[] _ghostRenderers;
        private Vector2Int _ghostCell;
        private Direction _ghostDir = Direction.E;
        private bool _followMouse;
        private Vector2 _startMousePos;
        private int _spawnFrame;
        private bool _paintingBelts;
        private Vector2Int _lastBeltCell = new Vector2Int(int.MinValue, int.MinValue);

        // Move state (restores building if cancelled)
        private bool _isMoving;
        private Vector2Int _moveOriginCell;
        private Direction _moveOriginDir;
        private BuildingDefinition _moveDef;
        private long _moveCostRiel;
        private int _moveLevel = 1;

        private Building _inspected;

        public IReadOnlyList<Building> PlacedBuildings => _placed;
        public Building InspectedBuilding => _inspected;
        public bool IsMovingExisting => _isMoving;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;

            var holder = new GameObject("UI_BuildingTemplates");
            holder.transform.SetParent(transform, false);
            holder.SetActive(false);
            _templateHolder = holder.transform;
            _visuals = GetComponent<UIGridVisuals>();
        }

        private void OnEnable()
        {
            UIEvents.OnBuildingSelectedForPlacement += OnBuildingSelected;
            UIEvents.OnPlacementCancelled += OnPlacementCancelled;
            UIEvents.OnRotateRequested += OnRotateRequested;
            UIEvents.OnToolModeChanged += OnToolModeChanged;
        }

        private void OnDisable()
        {
            UIEvents.OnBuildingSelectedForPlacement -= OnBuildingSelected;
            UIEvents.OnPlacementCancelled -= OnPlacementCancelled;
            UIEvents.OnRotateRequested -= OnRotateRequested;
            UIEvents.OnToolModeChanged -= OnToolModeChanged;
        }

        private void Start() => StartCoroutine(InitNextFrame());
        private void OnDestroy() { if (Instance == this) Instance = null; }
        private void OnApplicationQuit() => SaveActiveAccount();
        private void OnApplicationPause(bool paused) { if (paused) SaveActiveAccount(); }

        private IEnumerator InitNextFrame()
        {
            yield return null;
            GetComponent<MeadowGroundRenderer>()?.BuildMeadow();
            _visuals?.InitGridOverlay();
            LoadAccountIntoScene(UIAccountSaveManager.EnsureLoaded());
        }

        private void Update()
        {
            if (GameManager.Instance == null || Camera.main == null) return;
            FactoryIncomeTracker.Tick();

            bool modalOpen = UIController.Instance != null && UIController.Instance.IsAnyModalOpen;
            ToolMode tool = UIController.Instance != null ? UIController.Instance.ActiveTool : ToolMode.Select;
            _visuals?.UpdateGridFade(modalOpen, _ghostObj != null || tool == ToolMode.Place || tool == ToolMode.Move);

            if (modalOpen)
            {
                _visuals?.HideHover();
                _visuals?.HideArrow();
                _paintingBelts = false;
                return;
            }

            bool overUI = UIController.Instance != null && UIController.Instance.IsPointerOverUI;
            if (_ghostObj != null) { UpdateGhost(overUI); return; }

            if (tool == ToolMode.Delete)    UpdatePickTool(overUI, UIGridVisuals.DeleteColor, RequestDeleteBuilding);
            else if (tool == ToolMode.Move) UpdatePickTool(overUI, UIGridVisuals.InspectColor, StartMovingBuilding);
            else                            UpdateSelectTool(overUI);

            if (_inspected != null) _visuals?.ShowSelected(_inspected.GridPosition, _inspected.FacingDirection);
            else { _visuals?.HideSelected(); _visuals?.HideArrow(); }
        }

        // ==================== PLACEMENT & GHOST ====================

        private void OnBuildingSelected(BuildingDefinition def)
        {
            if (def == null || GameManager.Instance == null) return;
            RestoreCancelledMove();
            ClearInspection();
            ClearGhost();

            Building template = GetTemplate(def);
            if (template == null) return;

            _activeDef = def;
            _activeTemplate = template;
            _ghostDir = UIController.Instance != null ? (Direction)(UIController.Instance.FacingIndex % 4) : Direction.E;

            bool overUI = UIController.Instance != null && UIController.Instance.IsPointerOverUI;
            Vector2Int cell = Vector2Int.zero;
            if (!overUI && TryGetMouseCell(out Vector2Int hovered) && GameManager.Instance.IsInsideBounds(hovered))
                cell = hovered;
            else
                GameManager.Instance.TryFindNearestValidCell(template, GameManager.Instance.GetScreenCenterWorld(), out cell);

            SpawnGhost(template, cell, _ghostDir, immediateFollow: !overUI);
        }

        private void OnPlacementCancelled()
        {
            ClearGhost();
            RestoreCancelledMove();
        }

        private void OnToolModeChanged(ToolMode mode)
        {
            if (mode != ToolMode.Place && !_isMoving) ClearGhost();
            if (mode != ToolMode.Move && _isMoving) { ClearGhost(); RestoreCancelledMove(); }
            if (mode == ToolMode.Place || mode == ToolMode.Delete) ClearInspection();
            _visuals?.HideHover();
        }

        private void OnRotateRequested(int facingIndex)
        {
            _ghostDir = (Direction)(facingIndex % 4);
            if (_ghostObj != null) UIPlaceholderBuilding.ApplyFacingAnimation(_ghostObj, _ghostDir);
            else if (_inspected != null) RotateBuildingInPlace(_inspected);
        }

        private void SpawnGhost(Building template, Vector2Int cell, Direction dir, bool immediateFollow)
        {
            DestroyGhostObjectOnly();

            Building ghost = Instantiate(template, GameManager.Instance.GridToWorldCenter(cell), Quaternion.identity);
            ghost.gameObject.name = $"{template.name} (Ghost)";
            ghost.gameObject.SetActive(true);
            ghost.enabled = false;
            foreach (Collider2D col in ghost.GetComponentsInChildren<Collider2D>(true)) col.enabled = false;

            _ghostObj = ghost.gameObject;
            _ghostRenderers = _ghostObj.GetComponentsInChildren<SpriteRenderer>(true);
            _ghostCell = cell;
            _ghostDir = dir;
            _followMouse = immediateFollow;
            _spawnFrame = Time.frameCount;
            if (Mouse.current != null) _startMousePos = Mouse.current.position.ReadValue();

            UIPlaceholderBuilding.ApplyFacingAnimation(_ghostObj, _ghostDir);
            UpdateGhostTint();
        }

        private void UpdateGhost(bool overUI)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            if (!_followMouse && !overUI && (mouse.position.ReadValue() - _startMousePos).sqrMagnitude > 16f)
                _followMouse = true;

            if (_followMouse && !overUI && TryGetMouseCell(out Vector2Int hovered) && hovered != _ghostCell)
            {
                _ghostCell = hovered;
                _ghostObj.transform.position = GameManager.Instance.GridToWorldCenter(_ghostCell);
                UpdateGhostTint();
            }

            bool valid = CanPlaceAt(_ghostCell);
            _visuals?.ShowHover(_ghostCell, valid ? UIGridVisuals.ValidColor : UIGridVisuals.InvalidColor);
            _visuals?.ShowArrow(_ghostCell, _ghostDir, valid ? UIGridVisuals.InspectColor : UIGridVisuals.InvalidColor);

            bool isBelt = !_isMoving && _activeDef != null && _activeDef.id == "conveyor_belt";
            if (mouse.leftButton.wasReleasedThisFrame || overUI)
            {
                _paintingBelts = false;
                _lastBeltCell = new Vector2Int(int.MinValue, int.MinValue);
            }

            if (Time.frameCount > _spawnFrame && !overUI)
            {
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (isBelt) _paintingBelts = true;
                    _lastBeltCell = _ghostCell;
                    ConfirmPlacement(silentInvalid: false);
                }
                else if (_paintingBelts && isBelt && mouse.leftButton.isPressed && _ghostCell != _lastBeltCell)
                {
                    _lastBeltCell = _ghostCell;
                    ConfirmPlacement(silentInvalid: true);
                }
            }
        }

        private bool CanPlaceAt(Vector2Int cell)
        {
            if (GameManager.Instance == null || _activeTemplate == null) return false;
            if (!GameManager.Instance.CanPlaceBuilding(_activeTemplate, cell)) return false;
            return _isMoving || (_activeDef != null && EconomyState.CanAfford(_activeDef.costRiel));
        }

        private void UpdateGhostTint()
        {
            if (_ghostRenderers == null) return;
            Color tint = CanPlaceAt(_ghostCell) ? ValidGhostTint : InvalidGhostTint;
            int depth = Building.CalculateDepthOrder(_ghostCell) + Building.PreviewOrderOffset;

            foreach (SpriteRenderer sr in _ghostRenderers)
            {
                if (sr == null) continue;
                bool shadow = sr.gameObject.name.Contains("Shadow");
                sr.color = shadow ? ShadowGhostTint : tint;
                sr.sortingOrder = Mathf.Clamp(depth + (shadow ? -1 : 0), short.MinValue, short.MaxValue);
            }
        }

        private void ConfirmPlacement(bool silentInvalid)
        {
            if (!CanPlaceAt(_ghostCell))
            {
                if (!silentInvalid)
                {
                    UIAudioManager.Instance?.PlaySfx(UISfxType.Error);
                    if (!_isMoving && _activeDef != null && !EconomyState.CanAfford(_activeDef.costRiel))
                        GetComponent<UIWorldOverlay>()?.SpawnTextToast(GameManager.Instance.GridToWorldCenter(_ghostCell), "NOT ENOUGH RIEL", true);
                }
                return;
            }

            if (_isMoving) { CompleteMove(_ghostCell, _ghostDir); return; }
            if (_activeDef == null || !EconomyState.TrySpend(_activeDef.costRiel)) return;

            Building placed = PlaceInternal(_activeTemplate, _activeDef, _ghostCell, _ghostDir, _activeDef.costRiel);
            if (placed == null) { EconomyState.AddRiel(_activeDef.costRiel); return; }

            UIEvents.RaiseRielPopupRequested(placed.transform.position, -_activeDef.costRiel);
            UIEvents.RaiseBuildingPlaced(placed, _ghostCell, _activeDef);
            SaveActiveAccount();

            if (!EconomyState.CanAfford(_activeDef.costRiel)) UIController.Instance?.CancelPlacement();
            else UpdateGhostTint();
        }

        private Building PlaceInternal(Building template, BuildingDefinition def, Vector2Int cell, Direction dir, long cost, int level = 1)
        {
            if (!GameManager.Instance.TryPlaceBuilding(template, cell, dir)) return null;
            Building placed = GameManager.Instance.GetBuildingAt(cell);
            if (placed == null) return null;

            placed.gameObject.SetActive(true);
            placed.gameObject.name = def != null ? def.displayName : template.name;

            PlacedBuildingMeta meta = placed.GetComponent<PlacedBuildingMeta>();
            if (meta == null) meta = placed.gameObject.AddComponent<PlacedBuildingMeta>();
            if (def != null) meta.Configure(def);
            if (cost > 0) meta.costRiel = cost;
            meta.level = Mathf.Clamp(level, 1, UIPlaceholderBuilding.MaxUpgradeLevel);

            if (placed is UIPlaceholderBuilding sim) sim.SetUpgradeLevel(meta.level);
            UIPlaceholderBuilding.ApplyFacingAnimation(placed.gameObject, dir);
            placed.UpdateSortingOrder(cell, isPreview: false);

            if (!_placed.Contains(placed)) _placed.Add(placed);
            EconomyState.SetActiveMachineCount(_placed.Count);
            return placed;
        }

        private void DestroyGhostObjectOnly()
        {
            if (_ghostObj != null) { Destroy(_ghostObj); _ghostObj = null; }
            _ghostRenderers = null;
        }

        private void ClearGhost()
        {
            DestroyGhostObjectOnly();
            _activeDef = null;
            _activeTemplate = null;
            _followMouse = false;
            _paintingBelts = false;
            _lastBeltCell = new Vector2Int(int.MinValue, int.MinValue);
            _visuals?.HideHover();
            _visuals?.HideArrow();
        }

        // ==================== MOVE, DELETE, UPGRADE & INSPECT ====================

        public void StartMovingBuilding(Building b)
        {
            BuildingDefinition def = ResolveDefinition(b);
            Building template = GetTemplate(def);
            if (b == null || template == null) return;

            PlacedBuildingMeta meta = b.GetComponent<PlacedBuildingMeta>();
            _moveOriginCell = b.GridPosition;
            _moveOriginDir = b.FacingDirection;
            _moveDef = def;
            _moveCostRiel = meta != null && meta.costRiel > 0 ? meta.costRiel : def.costRiel;
            _moveLevel = meta != null && meta.level > 0 ? meta.level : 1;
            _isMoving = true;

            ClearInspection();
            _placed.Remove(b);
            GameManager.Instance.RemoveBuilding(_moveOriginCell);
            EconomyState.SetActiveMachineCount(_placed.Count);

            _activeDef = def;
            _activeTemplate = template;
            UIController.Instance?.SetFacingIndex((int)_moveOriginDir);
            UIController.Instance?.SetToolMode(ToolMode.Move);
            UIController.Instance?.ShowMoveBanner(def);
            SpawnGhost(template, _moveOriginCell, _moveOriginDir, immediateFollow: true);
        }

        private void CompleteMove(Vector2Int cell, Direction dir)
        {
            BuildingDefinition def = _moveDef;
            Building template = _activeTemplate;
            long cost = _moveCostRiel;
            int level = _moveLevel;
            _isMoving = false;
            _moveDef = null;
            ClearGhost();

            Building placed = PlaceInternal(template, def, cell, dir, cost, level);
            UIController.Instance?.HideMoveBanner();
            UIController.Instance?.SetToolMode(ToolMode.Select);
            if (placed != null) { InspectBuilding(placed); SaveActiveAccount(); }
        }

        private void RestoreCancelledMove()
        {
            if (!_isMoving) return;
            _isMoving = false;
            BuildingDefinition def = _moveDef;
            _moveDef = null;
            UIController.Instance?.HideMoveBanner();

            Building template = GetTemplate(def);
            if (template != null) PlaceInternal(template, def, _moveOriginCell, _moveOriginDir, _moveCostRiel, _moveLevel);
        }

        public void RequestDeleteBuilding(Building b)
        {
            if (b == null) return;
            BuildingDefinition def = ResolveDefinition(b);
            UIController.Instance?.OpenDeleteConfirmation(b, def, GetBuildingCost(b, def));
        }

        public void ExecuteDeleteBuilding(Building b)
        {
            if (b == null || GameManager.Instance == null) return;
            Vector2Int cell = b.GridPosition;
            Vector3 worldPos = b.transform.position;
            long refund = EconomyState.CalculateDeleteRefund(GetBuildingCost(b, ResolveDefinition(b)));

            if (_inspected == b) ClearInspection();
            _placed.Remove(b);
            GameManager.Instance.RemoveBuilding(cell);
            EconomyState.SetActiveMachineCount(_placed.Count);

            if (refund > 0) { EconomyState.AddRiel(refund); UIEvents.RaiseRielPopupRequested(worldPos, refund); }
            UIEvents.RaiseBuildingDeleted(cell, refund);
            SaveActiveAccount();
        }

        public bool TryUpgradeBuilding(Building b)
        {
            if (b is not UIPlaceholderBuilding sim || !sim.CanUpgrade) return false;
            BuildingDefinition def = ResolveDefinition(b);
            long cost = sim.GetNextUpgradeCostRiel(def != null ? def.costRiel : b.BuildCost);

            if (!EconomyState.TrySpend(cost))
            {
                UIAudioManager.Instance?.PlaySfx(UISfxType.Error);
                GetComponent<UIWorldOverlay>()?.SpawnTextToast(b.transform.position, "NOT ENOUGH RIEL", true);
                return false;
            }

            sim.SetUpgradeLevel(sim.UpgradeLevel + 1);
            PlacedBuildingMeta meta = b.GetComponent<PlacedBuildingMeta>();
            if (meta != null) { meta.costRiel += cost; meta.level = sim.UpgradeLevel; }

            UIAudioManager.Instance?.PlaySfx(UISfxType.Coin, 0.04f);
            UIEvents.RaiseRielPopupRequested(b.transform.position, -cost);
            GetComponent<UIWorldOverlay>()?.SpawnTextToast(b.transform.position + new Vector3(0f, 0.35f, 0f), $"UPGRADED LV.{sim.UpgradeLevel}!");

            if (_inspected == b) UIController.Instance?.RefreshInspector();
            SaveActiveAccount();
            return true;
        }

        public void InspectBuilding(Building b)
        {
            _inspected = b;
            BuildingDefinition def = ResolveDefinition(b);
            UIController.Instance?.ShowInspector(b, def, GetBuildingCost(b, def));
            UIEvents.RaiseBuildingInspected(b);
        }

        public void ClearInspection()
        {
            if (_inspected == null) return;
            _inspected = null;
            UIController.Instance?.HideInspector();
            UIEvents.RaiseBuildingInspected(null);
            _visuals?.HideSelected();
        }

        public void RotateBuildingInPlace(Building b)
        {
            if (b == null) return;
            Direction next = (Direction)(((int)b.FacingDirection + 1) % 4);
            b.Initialize(b.GridPosition, next);
            UIPlaceholderBuilding.ApplyFacingAnimation(b.gameObject, next);
            if (_inspected == b) UIController.Instance?.RefreshInspector();
            SaveActiveAccount();
        }

        private void UpdatePickTool(bool overUI, Color highlight, System.Action<Building> onClick)
        {
            if (overUI || !TryGetMouseCell(out Vector2Int cell)) { _visuals?.HideHover(); return; }
            Building hovered = GameManager.Instance.GetBuildingAt(cell);
            if (hovered == null) { _visuals?.HideHover(); return; }

            _visuals?.ShowHover(cell, highlight);
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) onClick(hovered);
        }

        private void UpdateSelectTool(bool overUI)
        {
            if (overUI || !TryGetMouseCell(out Vector2Int cell)) { _visuals?.HideHover(); return; }
            Building hovered = GameManager.Instance.GetBuildingAt(cell);
            if (hovered != null && hovered != _inspected) _visuals?.ShowHover(cell, UIGridVisuals.ValidColor);
            else _visuals?.HideHover();

            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                if (hovered != null) InspectBuilding(hovered);
                else if (_inspected != null) ClearInspection();
            }
        }

        // ==================== SAVE / LOAD & HELPERS ====================

        public void SaveActiveAccount()
        {
            var records = new List<PlacedBuildingRecord>(_placed.Count);
            foreach (Building b in _placed)
            {
                BuildingDefinition def = ResolveDefinition(b);
                if (b == null || def == null) continue;
                PlacedBuildingMeta meta = b.GetComponent<PlacedBuildingMeta>();
                records.Add(new PlacedBuildingRecord
                {
                    definitionId = def.id, cellX = b.GridPosition.x, cellY = b.GridPosition.y,
                    facingIndex = (int)b.FacingDirection, level = meta != null && meta.level > 0 ? meta.level : 1
                });
            }

            float playtime = UIController.Instance != null ? UIController.Instance.ElapsedPlaySeconds : 0f;
            int tier = UIController.Instance != null ? UIController.Instance.CurrentMilestoneTier : 0;
            UIAccountSaveManager.SaveCurrentState(EconomyState.BalanceRiel, playtime, records,
                FactoryIncomeTracker.TotalEarnedRiel, FactoryIncomeTracker.TotalOreSold, FactoryIncomeTracker.TotalPlatesSold, tier);
        }

        public void SwitchToAccount(string id) { SaveActiveAccount(); LoadAccountIntoScene(UIAccountSaveManager.SwitchAccount(id)); }
        public void CreateAndSwitchAccount(string name) { SaveActiveAccount(); LoadAccountIntoScene(UIAccountSaveManager.CreateNewAccount(name)); }

        private void LoadAccountIntoScene(AccountSaveData save)
        {
            if (save == null) return;
            UIController.Instance?.BeginAccountLoad();
            ClearGhost();
            _isMoving = false; _moveDef = null;
            ClearInspection();

            for (int i = _placed.Count - 1; i >= 0; i--)
                if (_placed[i] != null) GameManager.Instance?.RemoveBuilding(_placed[i].GridPosition);
            _placed.Clear();

            FactoryIncomeTracker.RestoreStats(save.totalEarnedRiel, save.totalOreSold, save.totalPlatesSold);
            EconomyState.SetBalance(save.balanceRiel);
            UIController.Instance?.SetPlaytimeSeconds(save.playtimeSeconds);
            UIController.Instance?.RefreshAccountLabels();

            if (GameManager.Instance != null && save.buildings != null)
            {
                foreach (PlacedBuildingRecord rec in save.buildings)
                {
                    BuildingDefinition def = FindDefinition(rec.definitionId);
                    Building template = GetTemplate(def);
                    if (def == null || template == null) continue;

                    int lvl = rec.level > 0 ? rec.level : 1;
                    long totalCost = def.costRiel + (lvl >= 2 ? (long)System.Math.Round(def.costRiel * 1.5) : 0) + (lvl >= 3 ? def.costRiel * 3 : 0);
                    PlaceInternal(template, def, new Vector2Int(rec.cellX, rec.cellY), (Direction)(Mathf.Abs(rec.facingIndex) % 4), totalCost, lvl);
                }
            }

            EconomyState.SetActiveMachineCount(_placed.Count);
            UIController.Instance?.SyncMilestonesFromAccount(save.milestoneTier, _placed);
        }

        public int GetMachineCountById(string defId)
        {
            int count = 0;
            foreach (Building b in _placed)
            {
                PlacedBuildingMeta meta = b != null ? b.GetComponent<PlacedBuildingMeta>() : null;
                if (meta != null && meta.definitionId == defId) count++;
            }
            return count;
        }

        private Building GetTemplate(BuildingDefinition def)
        {
            if (def == null) return null;
            if (_templates.TryGetValue(def.id, out Building cached) && cached != null) return cached;

            GameObject raw = def.LoadPrefab();
            if (raw == null) return null;
            Building existing = raw.GetComponent<Building>();
            if (existing != null) { _templates[def.id] = existing; return existing; }

            GameObject clone = Instantiate(raw, _templateHolder);
            clone.name = def.displayName;
            clone.SetActive(false);
            var placeholder = clone.AddComponent<UIPlaceholderBuilding>();
            placeholder.ConfigureFromDefinition(def);
            _templates[def.id] = placeholder;
            return placeholder;
        }

        private BuildingDefinition ResolveDefinition(Building b)
        {
            if (b == null) return null;
            PlacedBuildingMeta meta = b.GetComponent<PlacedBuildingMeta>();
            if (meta != null && !string.IsNullOrEmpty(meta.definitionId)) return FindDefinition(meta.definitionId);
            if (b is UIPlaceholderBuilding sim) return FindDefinition(sim.definitionId);
            return null;
        }

        private static BuildingDefinition FindDefinition(string id)
        {
            if (string.IsNullOrEmpty(id) || UIController.Instance == null) return null;
            foreach (BuildingDefinition def in UIController.Instance.Catalog)
                if (def.id == id) return def;
            return null;
        }

        private static long GetBuildingCost(Building b, BuildingDefinition def)
        {
            PlacedBuildingMeta meta = b != null ? b.GetComponent<PlacedBuildingMeta>() : null;
            if (meta != null && meta.costRiel > 0) return meta.costRiel;
            return def != null ? def.costRiel : (b != null ? b.BuildCost : 0);
        }

        private static bool TryGetMouseCell(out Vector2Int cell)
        {
            cell = Vector2Int.zero;
            if (Mouse.current == null || Camera.main == null || GameManager.Instance == null) return false;
            Vector2 sp = Mouse.current.position.ReadValue();
            Vector3 world = Camera.main.ScreenToWorldPoint(new Vector3(sp.x, sp.y, -Camera.main.transform.position.z));
            world.z = 0f;
            cell = GameManager.Instance.WorldToGrid(world);
            return true;
        }
    }
}
