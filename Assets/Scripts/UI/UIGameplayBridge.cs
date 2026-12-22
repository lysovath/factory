using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Factory.UI
{
    /// <summary>
    /// Phase 2 Gameplay Bridge — connects the UI Toolkit HUD/Hotbar/Catalog/Inspector/Refund/Account UI
    /// directly to GameManager's isometric grid, FloorGenerator bounds, Camera zoom/pan, and JSON saves.
    /// Auto-mounted by UIBootstrap so zero scene edits or teammate file modifications are required.
    /// </summary>
    public class UIGameplayBridge : MonoBehaviour
    {
        public static UIGameplayBridge Instance { get; private set; }

        private static readonly Color ValidGhostColor = new Color(0.45f, 1f, 0.45f, 0.74f);
        private static readonly Color InvalidGhostColor = new Color(1f, 0.35f, 0.35f, 0.74f);
        private static readonly Color ShadowGhostColor = new Color(1f, 1f, 1f, 0.32f);

        private static readonly Color ValidDiamondColor = new Color(0.58f, 0.86f, 0.44f, 0.92f);
        private static readonly Color InvalidDiamondColor = new Color(0.86f, 0.34f, 0.28f, 0.92f);
        private static readonly Color InspectDiamondColor = new Color(0.96f, 0.70f, 0.30f, 0.95f);
        private static readonly Color DeleteDiamondColor = new Color(0.84f, 0.32f, 0.27f, 0.95f);
        private static readonly Color GridInnerColor = new Color(0.95f, 0.91f, 0.81f, 0.24f);
        private static readonly Color GridBorderColor = new Color(0.90f, 0.78f, 0.56f, 0.52f);

        private readonly Dictionary<string, Building> _templateCache = new Dictionary<string, Building>();
        private readonly List<Building> _placedBuildings = new List<Building>();
        private readonly List<LineRenderer> _gridInnerLines = new List<LineRenderer>();
        private LineRenderer _gridBorderLine;

        private Transform _templateHolder;
        private Material _lineMaterial;
        private LineRenderer _hoverDiamond;
        private LineRenderer _selectedDiamond;
        private LineRenderer _facingArrowShaft;
        private LineRenderer _facingArrowHead;
        private GameObject _gridOverlayRoot;

        // Placement & Move ghost state
        private BuildingDefinition _activePlacementDef;
        private Building _activePlacementTemplate;
        private GameObject _ghostObject;
        private SpriteRenderer[] _ghostRenderers;
        private Vector2Int _ghostCell;
        private Direction _ghostDirection = Direction.E;
        private bool _ghostFollowPointer;
        private Vector2 _ghostStartMousePos;
        private int _ghostSpawnFrame;
        private bool _isPaintingBelts;
        private Vector2Int _lastPaintedCell = new Vector2Int(int.MinValue, int.MinValue);

        // Moving an existing building (cancelled move restores it cleanly)
        private bool _isMovingExisting;
        private Vector2Int _moveOriginCell;
        private Direction _moveOriginDirection;
        private BuildingDefinition _moveDefinition;
        private long _moveOriginalCostRiel;
        private int _moveOriginalLevel = 1;

        // Inspected building
        private Building _inspectedBuilding;

        // Fallback camera pan, middle-mouse drag & zoom + Clash-of-Clans context-aware grid fade
        private float _baseOrthoSize = 5f;
        private float _currentZoomPercent = 100f;
        private bool _hasExternalCameraScript;
        private bool _isDraggingMap;
        private Vector3 _dragWorldOrigin;
        private GridOverlayMode _gridOverlayMode = GridOverlayMode.OnBuild;
        private float _gridCurrentAlpha = 0f;

        public IReadOnlyList<Building> PlacedBuildings => _placedBuildings;
        public Building InspectedBuilding => _inspectedBuilding;
        public bool IsMovingExisting => _isMovingExisting;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            var holder = new GameObject("UI_BuildingTemplates");
            holder.transform.SetParent(transform, false);
            holder.SetActive(false);
            _templateHolder = holder.transform;

            Shader lineShader = Shader.Find("Sprites/Default");
            _lineMaterial = lineShader != null ? new Material(lineShader) : null;

            _hoverDiamond = CreateDiamondLine("HoverTileHighlight", 5000);
            _selectedDiamond = CreateDiamondLine("SelectedTileHighlight", 4990);
            _facingArrowShaft = CreateOpenLine("FacingArrowShaft", 2, 0.08f, 5020);
            _facingArrowHead = CreateOpenLine("FacingArrowHead", 3, 0.08f, 5025);
        }

        private void OnEnable()
        {
            UIEvents.OnBuildingSelectedForPlacement += HandleBuildingSelected;
            UIEvents.OnPlacementCancelled += HandlePlacementCancelled;
            UIEvents.OnRotateRequested += HandleRotateRequested;
            UIEvents.OnToolModeChanged += HandleToolModeChanged;
            UIEvents.OnZoomPercentChanged += HandleZoomChanged;
            UIEvents.OnGridOverlayToggled += HandleGridOverlayToggled;
            UIEvents.OnGridOverlayModeChanged += HandleGridOverlayModeChanged;
        }

        private void OnDisable()
        {
            UIEvents.OnBuildingSelectedForPlacement -= HandleBuildingSelected;
            UIEvents.OnPlacementCancelled -= HandlePlacementCancelled;
            UIEvents.OnRotateRequested -= HandleRotateRequested;
            UIEvents.OnToolModeChanged -= HandleToolModeChanged;
            UIEvents.OnZoomPercentChanged -= HandleZoomChanged;
            UIEvents.OnGridOverlayToggled -= HandleGridOverlayToggled;
            UIEvents.OnGridOverlayModeChanged -= HandleGridOverlayModeChanged;
        }

        private void Start()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                _baseOrthoSize = cam.orthographicSize > 0.1f ? cam.orthographicSize : 5f;
                _hasExternalCameraScript = DetectExternalCameraController(cam);
            }

            StartCoroutine(InitializeAfterFloorReady());
        }

        private IEnumerator InitializeAfterFloorReady()
        {
            // Wait one frame so FloorGenerator.Start() and GameManager.Awake() have finished.
            yield return null;

            // Build the seamless Clash-of-Clans sage meadow clearing (replaces separated tile grid visuals).
            GetComponent<MeadowGroundRenderer>()?.BuildMeadow();

            _gridOverlayMode = (GridOverlayMode)Mathf.Clamp(PlayerPrefs.GetInt("UI_GridMode", (int)GridOverlayMode.OnBuild), 0, 2);
            RebuildGridOverlay();
            _gridCurrentAlpha = _gridOverlayMode == GridOverlayMode.AlwaysOn ? 1f : 0f;
            ApplyGridAlpha(_gridCurrentAlpha);

            LoadAccountIntoScene(UIAccountSaveManager.EnsureLoaded());
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_lineMaterial != null) Destroy(_lineMaterial);
        }

        private void OnApplicationQuit()
        {
            SaveActiveAccount();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveActiveAccount();
        }

        private void Update()
        {
            if (GameManager.Instance == null || Camera.main == null) return;

            FactoryIncomeTracker.Tick();
            bool modalOpen = UIController.Instance != null && UIController.Instance.IsAnyModalOpen;
            if (!modalOpen)
            {
                UpdateFallbackCamera();
            }

            UpdateGridOverlayFade(modalOpen);

            if (modalOpen)
            {
                SetLineVisible(_hoverDiamond, false);
                SetFacingArrowVisible(false);
                _isDraggingMap = false;
                _isPaintingBelts = false;
                return;
            }

            bool overUI = UIController.Instance != null && UIController.Instance.IsPointerOverUI;
            ToolMode tool = UIController.Instance != null ? UIController.Instance.ActiveTool : ToolMode.Select;

            if (_ghostObject != null)
            {
                UpdateGhostPlacement(overUI);
                return;
            }

            if (tool == ToolMode.Delete)
            {
                UpdateDeleteTool(overUI);
            }
            else if (tool == ToolMode.Move)
            {
                UpdateMovePickTool(overUI);
            }
            else
            {
                UpdateSelectInspectTool(overUI);
            }

            UpdateSelectedDiamond();
        }

        // ==================== PLACEMENT & GHOST PREVIEW ====================

        private void HandleBuildingSelected(BuildingDefinition def)
        {
            if (def == null || GameManager.Instance == null) return;

            RestoreCancelledMoveIfNeeded();
            ClearInspection();
            ClearGhost();

            Building template = GetOrCreateBuildingTemplate(def);
            if (template == null)
            {
                Debug.LogWarning($"[UI] Could not load prefab for '{def.displayName}' ({def.prefabResourcePath}).");
                return;
            }

            _activePlacementDef = def;
            _activePlacementTemplate = template;
            _ghostDirection = UIController.Instance != null
                ? (Direction)(UIController.Instance.FacingIndex % 4)
                : Direction.E;

            Vector2Int startCell = Vector2Int.zero;
            bool pointerOverUI = UIController.Instance != null && UIController.Instance.IsPointerOverUI;
            if (!pointerOverUI && TryGetMouseCell(out Vector2Int mouseCell) && GameManager.Instance.IsInsideBounds(mouseCell))
            {
                startCell = mouseCell;
            }
            else
            {
                Vector3 centerWorld = GameManager.Instance.GetScreenCenterWorld();
                if (GameManager.Instance.TryFindNearestValidCell(template, centerWorld, out Vector2Int validCell))
                    startCell = validCell;
            }

            SpawnGhost(template, startCell, _ghostDirection, immediateFollow: !pointerOverUI);
        }

        private void HandlePlacementCancelled()
        {
            ClearGhost();
            RestoreCancelledMoveIfNeeded();
        }

        private void HandleToolModeChanged(ToolMode mode)
        {
            if (mode != ToolMode.Place && !_isMovingExisting)
            {
                ClearGhost();
            }

            if (mode != ToolMode.Move && _isMovingExisting)
            {
                ClearGhost();
                RestoreCancelledMoveIfNeeded();
            }

            if (mode == ToolMode.Place || mode == ToolMode.Delete)
            {
                ClearInspection();
            }

            SetLineVisible(_hoverDiamond, false);
        }

        private void HandleRotateRequested(int facingIndex)
        {
            Direction dir = (Direction)(facingIndex % 4);
            _ghostDirection = dir;

            if (_ghostObject != null)
            {
                UIPlaceholderBuilding.ApplyFacingAnimation(_ghostObject, dir);
                return;
            }

            // If a building is currently open in the Inspector, pressing [R] rotates it in place!
            if (_inspectedBuilding != null)
            {
                RotateBuildingInPlace(_inspectedBuilding);
            }
        }

        private void SpawnGhost(Building template, Vector2Int cell, Direction dir, bool immediateFollow = false)
        {
            DestroyGhostObjectOnly();

            Vector3 pos = GameManager.Instance.GridToWorldCenter(cell);
            Building ghostBuilding = Instantiate(template, pos, Quaternion.identity);
            ghostBuilding.gameObject.name = $"{template.name} (Ghost)";
            ghostBuilding.gameObject.SetActive(true);
            ghostBuilding.enabled = false;

            foreach (Collider2D col in ghostBuilding.GetComponentsInChildren<Collider2D>(true))
            {
                col.enabled = false;
            }

            _ghostObject = ghostBuilding.gameObject;
            _ghostRenderers = _ghostObject.GetComponentsInChildren<SpriteRenderer>(true);
            _ghostCell = cell;
            _ghostDirection = dir;
            _ghostFollowPointer = immediateFollow;
            _ghostSpawnFrame = Time.frameCount;

            if (Mouse.current != null)
                _ghostStartMousePos = Mouse.current.position.ReadValue();

            UIPlaceholderBuilding.ApplyFacingAnimation(_ghostObject, _ghostDirection);
            UpdateGhostVisuals();
        }

        private void UpdateGhostPlacement(bool overUI)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            Vector2 mouseScreen = mouse.position.ReadValue();
            if (!_ghostFollowPointer && !overUI && (mouseScreen - _ghostStartMousePos).sqrMagnitude > 16f)
            {
                _ghostFollowPointer = true;
            }

            if (_ghostFollowPointer && !overUI && TryGetMouseCell(out Vector2Int hoveredCell))
            {
                if (hoveredCell != _ghostCell)
                {
                    _ghostCell = hoveredCell;
                    _ghostObject.transform.position = GameManager.Instance.GridToWorldCenter(_ghostCell);
                    UpdateGhostVisuals();
                }
            }

            bool isValid = CanPlaceGhostAt(_ghostCell);
            DrawDiamondAtCell(_hoverDiamond, _ghostCell, isValid ? ValidDiamondColor : InvalidDiamondColor);
            DrawFacingArrow(_ghostCell, _ghostDirection, isValid ? InspectDiamondColor : InvalidDiamondColor);

            bool isBelt = !_isMovingExisting && _activePlacementDef != null && _activePlacementDef.id == "conveyor_belt";
            if (mouse.leftButton.wasReleasedThisFrame || overUI)
            {
                _isPaintingBelts = false;
                _lastPaintedCell = new Vector2Int(int.MinValue, int.MinValue);
            }

            if (Time.frameCount > _ghostSpawnFrame && !overUI)
            {
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (isBelt) _isPaintingBelts = true;
                    _lastPaintedCell = _ghostCell;
                    ConfirmGhostPlacement(silentInvalid: false);
                }
                else if (_isPaintingBelts && isBelt && mouse.leftButton.isPressed && _ghostCell != _lastPaintedCell)
                {
                    _lastPaintedCell = _ghostCell;
                    ConfirmGhostPlacement(silentInvalid: true);
                }
            }
        }

        private bool CanPlaceGhostAt(Vector2Int cell)
        {
            if (GameManager.Instance == null || _activePlacementTemplate == null) return false;
            if (!GameManager.Instance.CanPlaceBuilding(_activePlacementTemplate, cell)) return false;

            if (_isMovingExisting) return true;
            return _activePlacementDef != null && EconomyState.CanAfford(_activePlacementDef.costRiel);
        }

        private void UpdateGhostVisuals()
        {
            if (_ghostObject == null || _ghostRenderers == null) return;

            bool isValid = CanPlaceGhostAt(_ghostCell);
            Color tint = isValid ? ValidGhostColor : InvalidGhostColor;
            int depthOrder = Building.CalculateDepthOrder(_ghostCell) + Building.PreviewOrderOffset;

            for (int i = 0; i < _ghostRenderers.Length; i++)
            {
                SpriteRenderer sr = _ghostRenderers[i];
                if (sr == null) continue;
                bool isShadow = sr.gameObject.name.Contains("Shadow");
                sr.color = isShadow ? ShadowGhostColor : tint;
                sr.sortingOrder = Mathf.Clamp(depthOrder + (isShadow ? -1 : 0), short.MinValue, short.MaxValue);
            }
        }

        private void ConfirmGhostPlacement(bool silentInvalid = false)
        {
            if (!CanPlaceGhostAt(_ghostCell))
            {
                if (!silentInvalid)
                {
                    UIAudioManager.Instance?.PlaySfx(UISfxType.Error);
                    Vector3 pos = GameManager.Instance.GridToWorldCenter(_ghostCell);
                    if (!_isMovingExisting && _activePlacementDef != null && !EconomyState.CanAfford(_activePlacementDef.costRiel))
                    {
                        UIWorldOverlay overlay = GetComponent<UIWorldOverlay>();
                        overlay?.SpawnTextToast(pos, "NOT ENOUGH RIEL", isWarning: true);
                    }
                }
                return;
            }

            if (_isMovingExisting)
            {
                CompleteMovePlacement(_ghostCell, _ghostDirection);
                return;
            }

            if (_activePlacementDef == null || !EconomyState.TrySpend(_activePlacementDef.costRiel))
                return;

            Building placed = PlaceBuildingInternal(_activePlacementTemplate, _activePlacementDef, _ghostCell, _ghostDirection, _activePlacementDef.costRiel);
            if (placed == null)
            {
                EconomyState.AddRiel(_activePlacementDef.costRiel);
                return;
            }

            UIEvents.RaiseRielPopupRequested(placed.transform.position, -_activePlacementDef.costRiel);
            UIEvents.RaiseBuildingPlaced(placed, _ghostCell, _activePlacementDef);
            SaveActiveAccount();

            // Stay in placement mode if player can afford another (great for laying belts!), else exit cleanly.
            if (!EconomyState.CanAfford(_activePlacementDef.costRiel))
            {
                UIController.Instance?.CancelPlacement();
            }
            else
            {
                UpdateGhostVisuals();
            }
        }

        private Building PlaceBuildingInternal(Building template, BuildingDefinition def, Vector2Int cell, Direction dir, long costOverride, int level = 1)
        {
            if (GameManager.Instance == null || template == null) return null;
            if (!GameManager.Instance.TryPlaceBuilding(template, cell, dir)) return null;

            Building placed = GameManager.Instance.GetBuildingAt(cell);
            if (placed == null) return null;

            if (!placed.gameObject.activeSelf)
                placed.gameObject.SetActive(true);

            placed.gameObject.name = def != null ? def.displayName : template.name;

            PlacedBuildingMeta meta = placed.GetComponent<PlacedBuildingMeta>();
            if (meta == null) meta = placed.gameObject.AddComponent<PlacedBuildingMeta>();
            if (def != null) meta.Configure(def);
            if (costOverride > 0) meta.costRiel = costOverride;
            meta.level = Mathf.Clamp(level, 1, UIPlaceholderBuilding.MaxUpgradeLevel);

            if (placed is UIPlaceholderBuilding sim)
            {
                sim.SetUpgradeLevel(meta.level);
            }

            UIPlaceholderBuilding.ApplyFacingAnimation(placed.gameObject, dir);
            placed.UpdateSortingOrder(cell, isPreview: false);

            if (!_placedBuildings.Contains(placed))
                _placedBuildings.Add(placed);

            EconomyState.SetActiveMachineCount(_placedBuildings.Count);
            return placed;
        }

        public bool TryUpgradeBuilding(Building building)
        {
            if (building is not UIPlaceholderBuilding sim || !sim.CanUpgrade) return false;

            BuildingDefinition def = ResolveDefinition(building);
            long baseCost = def != null ? def.costRiel : building.BuildCost;
            long upgradeCost = sim.GetNextUpgradeCostRiel(baseCost);
            if (!EconomyState.TrySpend(upgradeCost))
            {
                UIAudioManager.Instance?.PlaySfx(UISfxType.Error);
                GetComponent<UIWorldOverlay>()?.SpawnTextToast(building.transform.position, "NOT ENOUGH RIEL", isWarning: true);
                return false;
            }

            sim.SetUpgradeLevel(sim.UpgradeLevel + 1);
            PlacedBuildingMeta meta = building.GetComponent<PlacedBuildingMeta>();
            if (meta != null)
            {
                meta.costRiel += upgradeCost;
                meta.level = sim.UpgradeLevel;
            }

            UIAudioManager.Instance?.PlaySfx(UISfxType.Coin, 0.04f);
            UIEvents.RaiseRielPopupRequested(building.transform.position, -upgradeCost);
            GetComponent<UIWorldOverlay>()?.SpawnTextToast(building.transform.position + new Vector3(0f, 0.35f, 0f), $"UPGRADED LV.{sim.UpgradeLevel}!");

            if (_inspectedBuilding == building)
                UIController.Instance?.RefreshInspector();

            SaveActiveAccount();
            return true;
        }

        public int GetMachineCountById(string defId)
        {
            int count = 0;
            for (int i = 0; i < _placedBuildings.Count; i++)
            {
                Building b = _placedBuildings[i];
                if (b == null) continue;
                PlacedBuildingMeta meta = b.GetComponent<PlacedBuildingMeta>();
                if (meta != null && meta.definitionId == defId) count++;
            }
            return count;
        }

        private void DestroyGhostObjectOnly()
        {
            if (_ghostObject != null)
            {
                Destroy(_ghostObject);
                _ghostObject = null;
            }
            _ghostRenderers = null;
        }

        private void ClearGhost()
        {
            DestroyGhostObjectOnly();
            _activePlacementDef = null;
            _activePlacementTemplate = null;
            _ghostFollowPointer = false;
            _isPaintingBelts = false;
            _lastPaintedCell = new Vector2Int(int.MinValue, int.MinValue);
            SetLineVisible(_hoverDiamond, false);
            SetFacingArrowVisible(false);
        }

        // ==================== MOVE EXISTING BUILDING ====================

        public void StartMovingBuilding(Building building)
        {
            if (building == null || GameManager.Instance == null) return;

            BuildingDefinition def = ResolveDefinition(building);
            if (def == null) return;

            Building template = GetOrCreateBuildingTemplate(def);
            if (template == null) return;

            PlacedBuildingMeta meta = building.GetComponent<PlacedBuildingMeta>();
            _moveOriginCell = building.GridPosition;
            _moveOriginDirection = building.FacingDirection;
            _moveDefinition = def;
            _moveOriginalCostRiel = meta != null && meta.costRiel > 0 ? meta.costRiel : def.costRiel;
            _moveOriginalLevel = meta != null && meta.level > 0 ? meta.level : 1;
            _isMovingExisting = true;

            ClearInspection();
            _placedBuildings.Remove(building);
            GameManager.Instance.RemoveBuilding(_moveOriginCell);
            EconomyState.SetActiveMachineCount(_placedBuildings.Count);

            _activePlacementDef = def;
            _activePlacementTemplate = template;

            UIController.Instance?.SetFacingIndex((int)_moveOriginDirection);
            UIController.Instance?.SetToolMode(ToolMode.Move);
            UIController.Instance?.ShowMoveBanner(def);

            SpawnGhost(template, _moveOriginCell, _moveOriginDirection, immediateFollow: true);
        }

        private void CompleteMovePlacement(Vector2Int newCell, Direction newDir)
        {
            BuildingDefinition def = _moveDefinition;
            Building template = _activePlacementTemplate;
            long originalCost = _moveOriginalCostRiel;
            int originalLevel = _moveOriginalLevel;

            _isMovingExisting = false;
            _moveDefinition = null;
            ClearGhost();

            Building placed = PlaceBuildingInternal(template, def, newCell, newDir, originalCost, originalLevel);
            UIController.Instance?.HideMoveBanner();
            UIController.Instance?.SetToolMode(ToolMode.Select);

            if (placed != null)
            {
                InspectBuilding(placed);
                SaveActiveAccount();
            }
        }

        private void RestoreCancelledMoveIfNeeded()
        {
            if (!_isMovingExisting) return;

            BuildingDefinition def = _moveDefinition;
            Vector2Int originCell = _moveOriginCell;
            Direction originDir = _moveOriginDirection;
            long originalCost = _moveOriginalCostRiel;
            int originalLevel = _moveOriginalLevel;

            _isMovingExisting = false;
            _moveDefinition = null;
            UIController.Instance?.HideMoveBanner();

            if (def != null)
            {
                Building template = GetOrCreateBuildingTemplate(def);
                if (template != null)
                {
                    PlaceBuildingInternal(template, def, originCell, originDir, originalCost, originalLevel);
                }
            }
        }

        private void UpdateMovePickTool(bool overUI)
        {
            if (overUI || !TryGetMouseCell(out Vector2Int cell))
            {
                SetLineVisible(_hoverDiamond, false);
                return;
            }

            Building hovered = GameManager.Instance.GetBuildingAt(cell);
            if (hovered != null)
            {
                DrawDiamondAtCell(_hoverDiamond, cell, InspectDiamondColor);
                if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                {
                    StartMovingBuilding(hovered);
                }
            }
            else
            {
                SetLineVisible(_hoverDiamond, false);
            }
        }

        // ==================== DELETE & 50% RIEL REFUND ====================

        private void UpdateDeleteTool(bool overUI)
        {
            if (overUI || !TryGetMouseCell(out Vector2Int cell))
            {
                SetLineVisible(_hoverDiamond, false);
                return;
            }

            Building hovered = GameManager.Instance.GetBuildingAt(cell);
            if (hovered != null)
            {
                DrawDiamondAtCell(_hoverDiamond, cell, DeleteDiamondColor);
                if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                {
                    RequestDeleteBuilding(hovered);
                }
            }
            else
            {
                SetLineVisible(_hoverDiamond, false);
            }
        }

        public void RequestDeleteBuilding(Building building)
        {
            if (building == null) return;
            BuildingDefinition def = ResolveDefinition(building);
            long costRiel = GetBuildingCostRiel(building, def);
            UIController.Instance?.OpenDeleteConfirmation(building, def, costRiel);
        }

        public void ExecuteDeleteBuilding(Building building)
        {
            if (building == null || GameManager.Instance == null) return;

            Vector2Int cell = building.GridPosition;
            Vector3 worldPos = building.transform.position;
            BuildingDefinition def = ResolveDefinition(building);
            long originalCost = GetBuildingCostRiel(building, def);
            long refund = EconomyState.CalculateDeleteRefund(originalCost);

            if (_inspectedBuilding == building)
                ClearInspection();

            _placedBuildings.Remove(building);
            GameManager.Instance.RemoveBuilding(cell);
            EconomyState.SetActiveMachineCount(_placedBuildings.Count);

            if (refund > 0)
            {
                EconomyState.AddRiel(refund);
                UIEvents.RaiseRielPopupRequested(worldPos, refund);
            }

            UIEvents.RaiseBuildingDeleted(cell, refund);
            SaveActiveAccount();
        }

        // ==================== SELECT & MACHINE INSPECTOR ====================

        private void UpdateSelectInspectTool(bool overUI)
        {
            if (overUI || !TryGetMouseCell(out Vector2Int cell))
            {
                SetLineVisible(_hoverDiamond, false);
                return;
            }

            Building hovered = GameManager.Instance.GetBuildingAt(cell);
            if (hovered != null && hovered != _inspectedBuilding)
            {
                DrawDiamondAtCell(_hoverDiamond, cell, ValidDiamondColor);
            }
            else
            {
                SetLineVisible(_hoverDiamond, false);
            }

            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                if (hovered != null)
                {
                    InspectBuilding(hovered);
                }
                else if (_inspectedBuilding != null)
                {
                    ClearInspection();
                }
            }
        }

        public void InspectBuilding(Building building)
        {
            _inspectedBuilding = building;
            BuildingDefinition def = ResolveDefinition(building);
            long costRiel = GetBuildingCostRiel(building, def);

            UIController.Instance?.ShowInspector(building, def, costRiel);
            UIEvents.RaiseBuildingInspected(building);
            UpdateSelectedDiamond();
        }

        public void ClearInspection()
        {
            if (_inspectedBuilding == null) return;
            _inspectedBuilding = null;
            UIController.Instance?.HideInspector();
            UIEvents.RaiseBuildingInspected(null);
            SetLineVisible(_selectedDiamond, false);
        }

        public void RotateBuildingInPlace(Building building)
        {
            if (building == null) return;
            Direction nextDir = (Direction)(((int)building.FacingDirection + 1) % 4);
            building.Initialize(building.GridPosition, nextDir);
            UIPlaceholderBuilding.ApplyFacingAnimation(building.gameObject, nextDir);

            if (_inspectedBuilding == building)
            {
                UIController.Instance?.RefreshInspector();
            }

            SaveActiveAccount();
        }

        private void UpdateSelectedDiamond()
        {
            if (_inspectedBuilding != null)
            {
                DrawDiamondAtCell(_selectedDiamond, _inspectedBuilding.GridPosition, InspectDiamondColor);
                DrawFacingArrow(_inspectedBuilding.GridPosition, _inspectedBuilding.FacingDirection, InspectDiamondColor);
            }
            else
            {
                SetLineVisible(_selectedDiamond, false);
                if (_ghostObject == null) SetFacingArrowVisible(false);
            }
        }

        // ==================== ACCOUNT SAVE / LOAD / SWITCH ====================

        public void SaveActiveAccount()
        {
            var records = new List<PlacedBuildingRecord>(_placedBuildings.Count);
            for (int i = 0; i < _placedBuildings.Count; i++)
            {
                Building b = _placedBuildings[i];
                if (b == null) continue;

                BuildingDefinition def = ResolveDefinition(b);
                if (def == null) continue;

                PlacedBuildingMeta meta = b.GetComponent<PlacedBuildingMeta>();
                int lvl = meta != null && meta.level > 0 ? meta.level : 1;

                records.Add(new PlacedBuildingRecord
                {
                    definitionId = def.id,
                    cellX = b.GridPosition.x,
                    cellY = b.GridPosition.y,
                    facingIndex = (int)b.FacingDirection,
                    level = lvl
                });
            }

            float playtime = UIController.Instance != null ? UIController.Instance.ElapsedPlaySeconds : 0f;
            int milestoneTier = UIController.Instance != null ? UIController.Instance.CurrentMilestoneTier : 0;
            UIAccountSaveManager.SaveCurrentState(
                EconomyState.BalanceRiel,
                playtime,
                records,
                FactoryIncomeTracker.TotalEarnedRiel,
                FactoryIncomeTracker.TotalOreSold,
                FactoryIncomeTracker.TotalPlatesSold,
                milestoneTier);
        }

        public void SwitchToAccount(string accountId)
        {
            SaveActiveAccount();
            AccountSaveData save = UIAccountSaveManager.SwitchAccount(accountId);
            LoadAccountIntoScene(save);
        }

        public void CreateAndSwitchAccount(string displayName)
        {
            SaveActiveAccount();
            AccountSaveData save = UIAccountSaveManager.CreateNewAccount(displayName);
            LoadAccountIntoScene(save);
        }

        private void LoadAccountIntoScene(AccountSaveData save)
        {
            if (save == null) return;

            UIController.Instance?.BeginAccountLoad();
            ClearGhost();
            _isMovingExisting = false;
            _moveDefinition = null;
            ClearInspection();
            ClearAllPlacedBuildings();
            FactoryIncomeTracker.RestoreStats(save.totalEarnedRiel, save.totalOreSold, save.totalPlatesSold);

            EconomyState.SetBalance(save.balanceRiel);
            UIController.Instance?.SetPlaytimeSeconds(save.playtimeSeconds);
            UIController.Instance?.RefreshAccountLabels();

            if (GameManager.Instance != null && save.buildings != null)
            {
                for (int i = 0; i < save.buildings.Count; i++)
                {
                    PlacedBuildingRecord rec = save.buildings[i];
                    BuildingDefinition def = FindDefinitionById(rec.definitionId);
                    if (def == null) continue;

                    Building template = GetOrCreateBuildingTemplate(def);
                    if (template == null) continue;

                    Vector2Int cell = new Vector2Int(rec.cellX, rec.cellY);
                    Direction dir = (Direction)(Mathf.Abs(rec.facingIndex) % 4);
                    int lvl = rec.level > 0 ? rec.level : 1;
                    long totalCost = def.costRiel;
                    if (lvl >= 2) totalCost += (long)System.Math.Round(def.costRiel * 1.5);
                    if (lvl >= 3) totalCost += def.costRiel * 3;
                    PlaceBuildingInternal(template, def, cell, dir, totalCost, lvl);
                }
            }

            EconomyState.SetActiveMachineCount(_placedBuildings.Count);
            UIController.Instance?.SyncMilestonesFromAccount(save.milestoneTier, _placedBuildings);
        }

        private void ClearAllPlacedBuildings()
        {
            if (GameManager.Instance == null)
            {
                _placedBuildings.Clear();
                return;
            }

            for (int i = _placedBuildings.Count - 1; i >= 0; i--)
            {
                Building b = _placedBuildings[i];
                if (b != null)
                {
                    GameManager.Instance.RemoveBuilding(b.GridPosition);
                }
            }
            _placedBuildings.Clear();
            EconomyState.SetActiveMachineCount(0);
        }

        // ==================== CAMERA PAN, ZOOM & GRID OVERLAY ====================

        private void HandleZoomChanged(float zoomPercent)
        {
            _currentZoomPercent = Mathf.Clamp(zoomPercent, 50f, 200f);
            ApplyCameraZoom();
        }

        private void ApplyCameraZoom()
        {
            Camera cam = Camera.main;
            if (cam == null || !cam.orthographic) return;
            cam.orthographicSize = Mathf.Clamp(_baseOrthoSize * (100f / _currentZoomPercent), 2.2f, 12f);
        }

        private void UpdateFallbackCamera()
        {
            if (_hasExternalCameraScript) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                Vector2 move = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;

                if (move.sqrMagnitude > 0.001f)
                {
                    float speed = 9f * (cam.orthographicSize / _baseOrthoSize);
                    Vector3 pos = cam.transform.position + (Vector3)(move.normalized * speed * Time.unscaledDeltaTime);
                    pos.x = Mathf.Clamp(pos.x, -26f, 26f);
                    pos.y = Mathf.Clamp(pos.y, -15f, 15f);
                    cam.transform.position = pos;
                }
            }

            Mouse mouse = Mouse.current;
            bool overUI = UIController.Instance != null && UIController.Instance.IsPointerOverUI;
            if (mouse != null)
            {
                // Middle-mouse drag camera pan (Clash-of-Clans drag feel!)
                if (!overUI && mouse.middleButton.wasPressedThisFrame)
                {
                    _isDraggingMap = true;
                    Vector2 sp = mouse.position.ReadValue();
                    _dragWorldOrigin = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, -cam.transform.position.z));
                    _dragWorldOrigin.z = 0f;
                }
                else if (mouse.middleButton.wasReleasedThisFrame)
                {
                    _isDraggingMap = false;
                }

                if (_isDraggingMap && mouse.middleButton.isPressed)
                {
                    Vector2 sp = mouse.position.ReadValue();
                    Vector3 currentWorld = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, -cam.transform.position.z));
                    currentWorld.z = 0f;
                    Vector3 delta = _dragWorldOrigin - currentWorld;
                    Vector3 pos = cam.transform.position + delta;
                    pos.x = Mathf.Clamp(pos.x, -26f, 26f);
                    pos.y = Mathf.Clamp(pos.y, -15f, 15f);
                    cam.transform.position = pos;
                }

                if (!overUI)
                {
                    float scrollY = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scrollY) > 0.01f)
                    {
                        float step = scrollY > 0f ? 10f : -10f;
                        UIController.Instance?.SetZoomPercent(_currentZoomPercent + step);
                    }
                }
            }
        }

        private static bool DetectExternalCameraController(Camera cam)
        {
            MonoBehaviour[] scripts = cam.GetComponents<MonoBehaviour>();
            for (int i = 0; i < scripts.Length; i++)
            {
                if (scripts[i] == null) continue;
                string typeName = scripts[i].GetType().Name;
                if (typeName == "UniversalAdditionalCameraData") continue;
                return true;
            }
            return false;
        }

        private void HandleGridOverlayToggled(bool visible)
        {
            _gridOverlayMode = visible ? GridOverlayMode.AlwaysOn : GridOverlayMode.Off;
        }

        private void HandleGridOverlayModeChanged(GridOverlayMode mode)
        {
            _gridOverlayMode = mode;
        }

        private void UpdateGridOverlayFade(bool modalOpen)
        {
            if (_gridOverlayRoot == null) return;

            ToolMode tool = UIController.Instance != null ? UIController.Instance.ActiveTool : ToolMode.Select;
            bool isPlacingOrMoving = !modalOpen && (_ghostObject != null || tool == ToolMode.Place || tool == ToolMode.Move);

            float targetAlpha = _gridOverlayMode switch
            {
                GridOverlayMode.AlwaysOn => modalOpen ? 0f : 1f,
                GridOverlayMode.OnBuild => isPlacingOrMoving ? 1f : 0f,
                _ => 0f
            };

            if (Mathf.Abs(_gridCurrentAlpha - targetAlpha) > 0.002f)
            {
                _gridCurrentAlpha = Mathf.MoveTowards(_gridCurrentAlpha, targetAlpha, Time.unscaledDeltaTime * 6.5f);
                ApplyGridAlpha(_gridCurrentAlpha);
            }
        }

        private void ApplyGridAlpha(float alpha)
        {
            if (_gridOverlayRoot == null) return;
            bool visible = alpha > 0.005f;
            if (_gridOverlayRoot.activeSelf != visible)
                _gridOverlayRoot.SetActive(visible);

            if (!visible) return;

            Color inner = new Color(GridInnerColor.r, GridInnerColor.g, GridInnerColor.b, GridInnerColor.a * alpha);
            for (int i = 0; i < _gridInnerLines.Count; i++)
            {
                LineRenderer lr = _gridInnerLines[i];
                if (lr == null) continue;
                lr.startColor = inner;
                lr.endColor = inner;
            }

            if (_gridBorderLine != null)
            {
                Color border = new Color(GridBorderColor.r, GridBorderColor.g, GridBorderColor.b, GridBorderColor.a * alpha);
                _gridBorderLine.startColor = border;
                _gridBorderLine.endColor = border;
            }
        }

        private void RebuildGridOverlay()
        {
            if (_gridOverlayRoot != null)
                Destroy(_gridOverlayRoot);

            _gridInnerLines.Clear();
            _gridBorderLine = null;

            if (GameManager.Instance == null || GameManager.Instance.FloorGenerator == null || GameManager.Instance.Grid == null)
                return;

            FloorGenerator floor = GameManager.Instance.FloorGenerator;
            Grid grid = GameManager.Instance.Grid;
            _gridOverlayRoot = new GameObject("UI_IsometricGridOverlay");
            _gridOverlayRoot.transform.SetParent(transform, false);

            int minX = floor.MinX;
            int maxX = floor.MaxX;
            int minY = floor.MinY;
            int maxY = floor.MaxY;
            Vector3 offset = floor.center;

            // Inner build-grid lines (soft translucent Clash-of-Clans grid shown only when placing/moving)
            for (int x = minX + 1; x <= maxX; x++)
            {
                Vector3 a = grid.CellToWorld(new Vector3Int(x, minY, 0)) + offset;
                Vector3 b = grid.CellToWorld(new Vector3Int(x, maxY + 1, 0)) + offset;
                AddGridLine(a, b);
            }

            for (int y = minY + 1; y <= maxY; y++)
            {
                Vector3 a = grid.CellToWorld(new Vector3Int(minX, y, 0)) + offset;
                Vector3 b = grid.CellToWorld(new Vector3Int(maxX + 1, y, 0)) + offset;
                AddGridLine(a, b);
            }

            // Crisp outer buildable-meadow boundary diamond
            var borderGo = new GameObject("GridBorder");
            borderGo.transform.SetParent(_gridOverlayRoot.transform, false);
            _gridBorderLine = borderGo.AddComponent<LineRenderer>();
            _gridBorderLine.useWorldSpace = true;
            _gridBorderLine.loop = true;
            _gridBorderLine.positionCount = 4;
            _gridBorderLine.startWidth = 0.055f;
            _gridBorderLine.endWidth = 0.055f;
            _gridBorderLine.sortingOrder = FloorGenerator.FloorBodySortingOrder + 12;
            if (_lineMaterial != null) _gridBorderLine.sharedMaterial = _lineMaterial;

            Vector3 p0 = grid.CellToWorld(new Vector3Int(minX, minY, 0)) + offset;
            Vector3 p1 = grid.CellToWorld(new Vector3Int(maxX + 1, minY, 0)) + offset;
            Vector3 p2 = grid.CellToWorld(new Vector3Int(maxX + 1, maxY + 1, 0)) + offset;
            Vector3 p3 = grid.CellToWorld(new Vector3Int(minX, maxY + 1, 0)) + offset;
            p0.z = p1.z = p2.z = p3.z = 0f;
            _gridBorderLine.SetPosition(0, p0);
            _gridBorderLine.SetPosition(1, p1);
            _gridBorderLine.SetPosition(2, p2);
            _gridBorderLine.SetPosition(3, p3);
        }

        private void AddGridLine(Vector3 a, Vector3 b)
        {
            var go = new GameObject("GridLine");
            go.transform.SetParent(_gridOverlayRoot.transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.startWidth = 0.03f;
            lr.endWidth = 0.03f;
            lr.sortingOrder = FloorGenerator.FloorBodySortingOrder + 10;
            if (_lineMaterial != null) lr.sharedMaterial = _lineMaterial;
            lr.startColor = GridInnerColor;
            lr.endColor = GridInnerColor;
            a.z = 0f;
            b.z = 0f;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            _gridInnerLines.Add(lr);
        }

        // ==================== HELPERS ====================

        private Building GetOrCreateBuildingTemplate(BuildingDefinition def)
        {
            if (def == null) return null;
            if (_templateCache.TryGetValue(def.id, out Building cached) && cached != null)
                return cached;

            GameObject rawPrefab = def.LoadPrefab();
            if (rawPrefab == null) return null;

            // Prefer teammates' real Building component if already attached to the prefab on disk!
            Building existing = rawPrefab.GetComponent<Building>();
            if (existing != null)
            {
                _templateCache[def.id] = existing;
                return existing;
            }

            // Runtime fallback template (never modifies prefab assets on disk).
            GameObject clone = Instantiate(rawPrefab, _templateHolder);
            clone.name = def.displayName;
            clone.SetActive(false);

            var placeholder = clone.AddComponent<UIPlaceholderBuilding>();
            placeholder.ConfigureFromDefinition(def);

            _templateCache[def.id] = placeholder;
            return placeholder;
        }

        private BuildingDefinition ResolveDefinition(Building building)
        {
            if (building == null) return null;

            PlacedBuildingMeta meta = building.GetComponent<PlacedBuildingMeta>();
            if (meta != null && !string.IsNullOrEmpty(meta.definitionId))
            {
                BuildingDefinition byId = FindDefinitionById(meta.definitionId);
                if (byId != null) return byId;
            }

            if (building is UIPlaceholderBuilding ph && !string.IsNullOrEmpty(ph.definitionId))
            {
                BuildingDefinition byPh = FindDefinitionById(ph.definitionId);
                if (byPh != null) return byPh;
            }

            if (UIController.Instance != null)
            {
                IReadOnlyList<BuildingDefinition> catalog = UIController.Instance.Catalog;
                string cleanName = building.gameObject.name.Replace("(Clone)", "").Trim();
                for (int i = 0; i < catalog.Count; i++)
                {
                    if (string.Equals(catalog[i].displayName, cleanName, System.StringComparison.OrdinalIgnoreCase))
                        return catalog[i];
                }
            }

            return null;
        }

        private static BuildingDefinition FindDefinitionById(string id)
        {
            if (string.IsNullOrEmpty(id) || UIController.Instance == null) return null;
            IReadOnlyList<BuildingDefinition> catalog = UIController.Instance.Catalog;
            for (int i = 0; i < catalog.Count; i++)
            {
                if (catalog[i].id == id) return catalog[i];
            }
            return null;
        }

        private static long GetBuildingCostRiel(Building building, BuildingDefinition def)
        {
            PlacedBuildingMeta meta = building != null ? building.GetComponent<PlacedBuildingMeta>() : null;
            if (meta != null && meta.costRiel > 0) return meta.costRiel;
            if (def != null) return def.costRiel;
            return building != null ? building.BuildCost : 0;
        }

        private static bool TryGetMouseCell(out Vector2Int cell)
        {
            cell = Vector2Int.zero;
            if (Mouse.current == null || Camera.main == null || GameManager.Instance == null)
                return false;

            Vector2 screen = Mouse.current.position.ReadValue();
            Camera cam = Camera.main;
            Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
            world.z = 0f;
            cell = GameManager.Instance.WorldToGrid(world);
            return true;
        }

        private LineRenderer CreateDiamondLine(string objName, int sortingOrder)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.positionCount = 4;
            lr.startWidth = 0.06f;
            lr.endWidth = 0.06f;
            lr.sortingOrder = sortingOrder;
            if (_lineMaterial != null) lr.sharedMaterial = _lineMaterial;
            lr.enabled = false;
            return lr;
        }

        private static void DrawDiamondAtCell(LineRenderer lr, Vector2Int cell, Color color)
        {
            if (lr == null || GameManager.Instance == null || GameManager.Instance.Grid == null) return;
            Grid grid = GameManager.Instance.Grid;

            Vector3 p0 = grid.CellToWorld(new Vector3Int(cell.x, cell.y, 0));
            Vector3 p1 = grid.CellToWorld(new Vector3Int(cell.x + 1, cell.y, 0));
            Vector3 p2 = grid.CellToWorld(new Vector3Int(cell.x + 1, cell.y + 1, 0));
            Vector3 p3 = grid.CellToWorld(new Vector3Int(cell.x, cell.y + 1, 0));
            p0.z = p1.z = p2.z = p3.z = 0f;

            lr.startColor = color;
            lr.endColor = color;
            lr.SetPosition(0, p0);
            lr.SetPosition(1, p1);
            lr.SetPosition(2, p2);
            lr.SetPosition(3, p3);
            lr.enabled = true;
        }

        private LineRenderer CreateOpenLine(string objName, int pointCount, float width, int sortingOrder)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = false;
            lr.positionCount = pointCount;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.numCapVertices = 2;
            lr.sortingOrder = sortingOrder;
            if (_lineMaterial != null) lr.sharedMaterial = _lineMaterial;
            lr.enabled = false;
            return lr;
        }

        private void DrawFacingArrow(Vector2Int cell, Direction dir, Color color)
        {
            if (_facingArrowShaft == null || _facingArrowHead == null || GameManager.Instance == null) return;

            Vector2Int offset = dir switch
            {
                Direction.N => Vector2Int.up,
                Direction.E => Vector2Int.right,
                Direction.S => Vector2Int.down,
                Direction.W => Vector2Int.left,
                _ => Vector2Int.right
            };

            Vector3 center = GameManager.Instance.GridToWorldCenter(cell);
            Vector3 neighbor = GameManager.Instance.GridToWorldCenter(cell + offset);
            Vector3 vec = neighbor - center;
            vec.z = 0f;
            if (vec.sqrMagnitude < 0.0001f) return;

            Vector3 unit = vec.normalized;
            Vector3 perp = new Vector3(-unit.y, unit.x, 0f);

            Vector3 start = center + vec * 0.14f;
            Vector3 tip = center + vec * 0.56f;
            Vector3 leftWing = tip - unit * 0.24f + perp * 0.17f;
            Vector3 rightWing = tip - unit * 0.24f - perp * 0.17f;

            _facingArrowShaft.startColor = color;
            _facingArrowShaft.endColor = color;
            _facingArrowShaft.SetPosition(0, start);
            _facingArrowShaft.SetPosition(1, tip);
            _facingArrowShaft.enabled = true;

            _facingArrowHead.startColor = color;
            _facingArrowHead.endColor = color;
            _facingArrowHead.SetPosition(0, leftWing);
            _facingArrowHead.SetPosition(1, tip);
            _facingArrowHead.SetPosition(2, rightWing);
            _facingArrowHead.enabled = true;
        }

        private void SetFacingArrowVisible(bool visible)
        {
            if (_facingArrowShaft != null) _facingArrowShaft.enabled = visible;
            if (_facingArrowHead != null) _facingArrowHead.enabled = visible;
        }

        private static void SetLineVisible(LineRenderer lr, bool visible)
        {
            if (lr != null) lr.enabled = visible;
        }
    }
}
