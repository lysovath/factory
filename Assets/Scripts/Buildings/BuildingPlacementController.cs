using System;
using System.Collections.Generic;
using Factory.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class BuildingPlacementController : MonoBehaviour
{
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Direction defaultDirection = Direction.N;

    [SerializeField] private Color validColor = new Color(0.35f, 1f, 0.35f, 0.65f);
    [SerializeField] private Color invalidColor = new Color(1f, 0.35f, 0.35f, 0.65f);
    [SerializeField] private Color shadowTint = new Color(1f, 1f, 1f, 0.35f);
    [SerializeField] private Color sellHighlightColor = new Color(1f, 0.4f, 0.4f, 1f);

    [Header("Hold to Move Placed Building")]
    [SerializeField, Min(0.2f)] private float holdToMoveDuration = 3f;

    private const float HoldVisualDeadzone = 0.1f;
    private const int HoldRingSize = 25;

    private Building selectedPrefab;
    private Building relocatingBuilding;
    private Vector2Int relocateOriginCell;
    private Direction relocateOriginDirection;
    private bool relocatingHeldSincePickup;
    private readonly Dictionary<SpriteRenderer, Color> savedRelocateColors = new Dictionary<SpriteRenderer, Color>();
    private readonly List<Collider2D> disabledRelocateColliders = new List<Collider2D>();

    private Building holdTargetBuilding;
    private Vector2Int holdTargetCell;
    private float holdTimer;
    private Vector3 holdRingWorldPos;
    private GameObject holdRingObject;
    private SpriteRenderer holdRingRenderer;
    private Texture2D holdRingTexture;
    private Sprite holdRingSprite;
    private Color[] holdRingPixels;

    private Building ghostInstance;
    private SpriteRenderer[] ghostRenderers;
    private Vector2Int currentCell;
    private Direction currentDirection;
    private Vector2 startMouseScreenPos;
    private Vector2 lastMouseScreenPos;
    private bool followPointer;
    private int spawnFrame;

    private bool isSelling;
    private Building hoveredSellBuilding;
    private Building hoveredArrowBuilding;
    private readonly Dictionary<SpriteRenderer, Color> savedSellColors = new Dictionary<SpriteRenderer, Color>();

    public event Action<Building> OnCannotAfford;

    public bool IsRelocating => ghostInstance != null && relocatingBuilding != null;
    public bool IsPlacing => ghostInstance != null && (selectedPrefab != null || relocatingBuilding != null);
    public bool IsSelling => isSelling;
    public Building SelectedPrefab => selectedPrefab;
    public Building ActivePlacementBuilding => relocatingBuilding != null ? relocatingBuilding : selectedPrefab;
    public bool CanAffordSelected => IsRelocating || (selectedPrefab != null && EconomyState.CanAfford(selectedPrefab.BuildCost));
    public Vector2Int CurrentCell => currentCell;
    public Direction CurrentDirection => currentDirection;

    private void Awake()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;
    }

    public void OnSelectBuilding(Building prefab)
    {
        if (prefab == null || GameManager.Instance == null)
        {
            Debug.LogWarning("Cannot start placement: missing building prefab or GameManager instance.");
            return;
        }

        ExitSellMode();
        CancelHoldToMove();
        ClearHoveredArrows();
        CancelPlacement();

        Vector3 screenCenterWorld = GameManager.Instance.GetScreenCenterWorld();
        if (!GameManager.Instance.TryFindNearestValidCell(prefab, screenCenterWorld, out Vector2Int startCell))
        {
            Debug.LogWarning($"No valid grid cell available to place '{prefab.name}'.");
            return;
        }

        selectedPrefab = prefab;
        currentDirection = defaultDirection;
        currentCell = startCell;
        followPointer = false;
        spawnFrame = Time.frameCount;

        if (Mouse.current != null)
        {
            startMouseScreenPos = Mouse.current.position.ReadValue();
            lastMouseScreenPos = startMouseScreenPos;
        }

        Vector3 spawnPos = GameManager.Instance.GridToWorldCenter(currentCell);
        ghostInstance = Instantiate(prefab, spawnPos, Quaternion.identity);
        ghostInstance.name = $"{prefab.name} (Ghost)";
        ghostInstance.enabled = false;

        foreach (Collider2D col in ghostInstance.GetComponentsInChildren<Collider2D>(true))
        {
            col.enabled = false;
        }

        ghostRenderers = ghostInstance.GetComponentsInChildren<SpriteRenderer>(true);
        ghostInstance.ApplyDirectionVisual(currentDirection);
        UpdateGhostVisuals();
    }

    public void RotateClockwise()
    {
        if (!IsPlacing) return;
        currentDirection = (Direction)(((int)currentDirection + 1) % 4);
        ghostInstance.ApplyDirectionVisual(currentDirection);
        DirectionIndicator.Refresh(ghostInstance, currentDirection, currentCell, isPreview: true);
    }

    public bool ConfirmPlacement()
    {
        if (!IsPlacing || GameManager.Instance == null) return false;

        if (IsRelocating)
        {
            if (!GameManager.Instance.CanPlaceBuilding(relocatingBuilding, currentCell))
                return false;

            Building moved = relocatingBuilding;
            Vector2Int targetCell = currentCell;
            Direction targetDir = currentDirection;

            RestoreRelocatedBuildingState(moved);
            ClearRelocationTracking();

            return GameManager.Instance.PlaceExistingBuilding(moved, targetCell, targetDir);
        }

        if (!GameManager.Instance.CanPlaceBuilding(selectedPrefab, currentCell))
            return false;

        if (!EconomyState.CanAfford(selectedPrefab.BuildCost))
        {
            OnCannotAfford?.Invoke(selectedPrefab);
            return false;
        }

        if (!GameManager.Instance.TryPlaceBuilding(selectedPrefab, currentCell, currentDirection))
            return false;

        CancelPlacement();
        return true;
    }

    public void CancelPlacement()
    {
        CancelHoldToMove();

        if (relocatingBuilding != null)
        {
            Building restored = relocatingBuilding;
            Vector2Int originCell = relocateOriginCell;
            Direction originDir = relocateOriginDirection;

            RestoreRelocatedBuildingState(restored);
            ClearRelocationTracking();

            if (GameManager.Instance != null)
            {
                if (!GameManager.Instance.PlaceExistingBuilding(restored, originCell, originDir))
                {
                    Vector3 fallbackWorld = GameManager.Instance.GridToWorldCenter(originCell);
                    if (GameManager.Instance.TryFindNearestValidCell(restored, fallbackWorld, out Vector2Int fallbackCell))
                    {
                        GameManager.Instance.PlaceExistingBuilding(restored, fallbackCell, originDir);
                    }
                }
            }
            return;
        }

        if (ghostInstance != null)
        {
            Destroy(ghostInstance.gameObject);
            ghostInstance = null;
        }

        selectedPrefab = null;
        ghostRenderers = null;
        followPointer = false;
    }

    public void EnterSellMode()
    {
        if (isSelling) return;
        CancelHoldToMove();
        CancelPlacement();
        isSelling = true;
        spawnFrame = Time.frameCount;
    }

    public void ExitSellMode()
    {
        isSelling = false;
        ClearSellHighlight();
    }

    public void ToggleSellMode()
    {
        if (isSelling) ExitSellMode();
        else EnterSellMode();
    }

    private void OnEnable()
    {
        EconomyState.OnChanged += HandleEconomyChanged;
    }

    private void OnDisable()
    {
        EconomyState.OnChanged -= HandleEconomyChanged;
        CancelHoldToMove();
        if (IsRelocating) CancelPlacement();
        ClearSellHighlight();
        ClearHoveredArrows();
    }

    private void OnDestroy()
    {
        if (holdRingObject != null) Destroy(holdRingObject);
        if (holdRingSprite != null) Destroy(holdRingSprite);
        if (holdRingTexture != null) Destroy(holdRingTexture);
    }

    private void HandleEconomyChanged()
    {
        if (IsPlacing) UpdateGhostVisuals();
    }

    private void Update()
    {
        if (GameManager.Instance == null) return;

        if (mainCamera == null)
            mainCamera = Camera.main;

        if (isSelling)
        {
            HandleSellMode();
            return;
        }

        if (!IsPlacing)
        {
            UpdateHoveredArrows();
            HandleHoldToMoveInput();
            return;
        }

        CancelHoldToMove();
        ClearHoveredArrows();

        HandleKeyboardInput();
        if (!IsPlacing) return;

        HandlePointerInput();
    }

    private bool TryGetHoveredCell(out Vector2Int hoveredCell)
    {
        hoveredCell = default;
        if (Mouse.current == null || mainCamera == null || IsPointerOverUI())
            return false;

        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();
        Vector3 worldPos = mainCamera.ScreenToWorldPoint(new Vector3(mouseScreenPos.x, mouseScreenPos.y, -mainCamera.transform.position.z));
        worldPos.z = 0f;
        hoveredCell = GameManager.Instance.WorldToGrid(worldPos);
        return true;
    }

    private void UpdateHoveredArrows()
    {
        Building target = TryGetHoveredCell(out Vector2Int hoveredCell)
            ? GameManager.Instance.GetBuildingAt(hoveredCell)
            : null;
        SetHoveredArrows(target);
    }

    private void SetHoveredArrows(Building target)
    {
        if (target == hoveredArrowBuilding) return;

        ClearHoveredArrows();
        hoveredArrowBuilding = target;
        if (target != null)
        {
            DirectionIndicator.Refresh(target, target.FacingDirection, target.GridPosition, isPreview: false);
        }
    }

    private void ClearHoveredArrows()
    {
        if (hoveredArrowBuilding != null)
        {
            DirectionIndicator.Hide(hoveredArrowBuilding);
            hoveredArrowBuilding = null;
        }
    }

    private void HandleSellMode()
    {
        if (Mouse.current == null || mainCamera == null) return;

        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            ExitSellMode();
            ClearHoveredArrows();
            return;
        }

        if (!TryGetHoveredCell(out Vector2Int hoveredCell))
        {
            ClearSellHighlight();
            ClearHoveredArrows();
            return;
        }

        Building target = GameManager.Instance.GetBuildingAt(hoveredCell);
        SetSellHighlight(target);
        SetHoveredArrows(target);

        if (Time.frameCount > spawnFrame && Mouse.current.leftButton.wasPressedThisFrame && target != null)
        {
            ClearSellHighlight();
            ClearHoveredArrows();
            GameManager.Instance.SellBuilding(hoveredCell);
        }
    }

    private void SetSellHighlight(Building target)
    {
        if (target == hoveredSellBuilding) return;

        ClearSellHighlight();
        hoveredSellBuilding = target;
        if (target == null) return;

        foreach (SpriteRenderer sr in target.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr == null || sr.gameObject.name.Contains("Shadow") || DirectionIndicator.IsIndicatorObject(sr.gameObject) || DrillVisuals.IsSmokeObject(sr.gameObject))
                continue;

            savedSellColors[sr] = sr.color;
            sr.color = sellHighlightColor;
        }
    }

    private void ClearSellHighlight()
    {
        foreach (KeyValuePair<SpriteRenderer, Color> pair in savedSellColors)
        {
            if (pair.Key != null)
                pair.Key.color = pair.Value;
        }
        savedSellColors.Clear();
        hoveredSellBuilding = null;
    }

    private void HandleKeyboardInput()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelPlacement();
            return;
        }

        if (Keyboard.current.rKey.wasPressedThisFrame)
        {
            RotateClockwise();
        }

        if (Time.frameCount > spawnFrame &&
            (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
        {
            ConfirmPlacement();
        }
    }

    private void HandlePointerInput()
    {
        if (Mouse.current == null || mainCamera == null) return;

        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            CancelPlacement();
            return;
        }

        bool overUI = IsPointerOverUI();
        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();

        bool justStartedFollowing = false;
        if (!followPointer && !overUI && (mouseScreenPos - startMouseScreenPos).sqrMagnitude > 16f)
        {
            followPointer = true;
            justStartedFollowing = true;
        }

        bool mouseMoved = (mouseScreenPos - lastMouseScreenPos).sqrMagnitude > 0.01f;
        if (followPointer && !overUI && (justStartedFollowing || mouseMoved))
        {
            lastMouseScreenPos = mouseScreenPos;
            Vector3 worldPos = mainCamera.ScreenToWorldPoint(new Vector3(mouseScreenPos.x, mouseScreenPos.y, -mainCamera.transform.position.z));
            worldPos.z = 0f;

            Vector2Int hoveredCell = GameManager.Instance.WorldToGrid(worldPos);
            if (hoveredCell != currentCell)
            {
                currentCell = hoveredCell;
                ghostInstance.transform.position = GameManager.Instance.GridToWorldCenter(currentCell);
                UpdateGhostVisuals();
            }
        }

        if (relocatingHeldSincePickup)
        {
            if (!Mouse.current.leftButton.isPressed)
            {
                relocatingHeldSincePickup = false;
                if (IsRelocating && !overUI && currentCell != relocateOriginCell &&
                    GameManager.Instance.CanPlaceBuilding(relocatingBuilding, currentCell))
                {
                    ConfirmPlacement();
                }
            }
            return;
        }

        if (Time.frameCount > spawnFrame && !overUI && Mouse.current.leftButton.wasPressedThisFrame)
        {
            ConfirmPlacement();
        }
    }

    private void UpdateGhostVisuals()
    {
        Building activeBuilding = ActivePlacementBuilding;
        if (ghostInstance == null || ghostRenderers == null || activeBuilding == null) return;

        bool canPlace = GameManager.Instance.CanPlaceBuilding(activeBuilding, currentCell);
        bool canAfford = CanAffordSelected;
        bool isValid = canPlace && canAfford;
        Color bodyTint = isValid ? validColor : invalidColor;

        ghostInstance.UpdateSortingOrder(currentCell, isPreview: true);
        DirectionIndicator.Refresh(ghostInstance, currentDirection, currentCell, isPreview: true);

        foreach (SpriteRenderer sr in ghostRenderers)
        {
            if (sr == null || DirectionIndicator.IsIndicatorObject(sr.gameObject) || DrillVisuals.IsSmokeObject(sr.gameObject))
                continue;
            bool isShadow = sr.gameObject.name.Contains("Shadow");
            sr.color = isShadow ? shadowTint : bodyTint;
        }
    }

    private void HandleHoldToMoveInput()
    {
        if (Mouse.current == null || mainCamera == null || Time.timeScale <= 0f)
        {
            CancelHoldToMove();
            return;
        }

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (TryGetHoveredCell(out Vector2Int pressedCell))
            {
                Building target = GameManager.Instance.GetBuildingAt(pressedCell);
                if (target != null)
                {
                    holdTargetBuilding = target;
                    holdTargetCell = pressedCell;
                    holdTimer = 0f;
                    holdRingWorldPos = CalculateHoldRingPosition(target, pressedCell);
                }
            }
            return;
        }

        if (holdTargetBuilding == null) return;

        if (!Mouse.current.leftButton.isPressed ||
            !TryGetHoveredCell(out Vector2Int hoveredCell) ||
            hoveredCell != holdTargetCell ||
            GameManager.Instance.GetBuildingAt(holdTargetCell) != holdTargetBuilding)
        {
            CancelHoldToMove();
            return;
        }

        holdTimer += Time.deltaTime;
        float duration = Mathf.Max(0.2f, holdToMoveDuration);
        float progress = Mathf.Clamp01(holdTimer / duration);

        if (holdTimer >= HoldVisualDeadzone)
        {
            UpdateHoldRingVisual(progress, holdRingWorldPos, holdTargetCell);
        }

        if (holdTimer >= duration)
        {
            Building targetToMove = holdTargetBuilding;
            CancelHoldToMove();
            BeginRelocateBuilding(targetToMove);
        }
    }

    private void BeginRelocateBuilding(Building target)
    {
        if (target == null || GameManager.Instance == null) return;

        Vector2Int originCell = target.GridPosition;
        Direction originDir = target.FacingDirection;

        ClearSellHighlight();
        ClearHoveredArrows();

        if (!GameManager.Instance.DetachBuilding(originCell, out Building detached) || detached != target)
            return;

        selectedPrefab = null;
        relocatingBuilding = target;
        relocateOriginCell = originCell;
        relocateOriginDirection = originDir;
        relocatingHeldSincePickup = Mouse.current != null && Mouse.current.leftButton.isPressed;

        currentCell = originCell;
        currentDirection = originDir;
        followPointer = true;
        spawnFrame = Time.frameCount;

        if (Mouse.current != null)
        {
            startMouseScreenPos = Mouse.current.position.ReadValue();
            lastMouseScreenPos = startMouseScreenPos;
        }

        target.enabled = false;

        disabledRelocateColliders.Clear();
        foreach (Collider2D col in target.GetComponentsInChildren<Collider2D>(true))
        {
            if (col != null && col.enabled)
            {
                col.enabled = false;
                disabledRelocateColliders.Add(col);
            }
        }

        savedRelocateColors.Clear();
        ghostRenderers = target.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer sr in ghostRenderers)
        {
            if (sr == null || DirectionIndicator.IsIndicatorObject(sr.gameObject) || DrillVisuals.IsSmokeObject(sr.gameObject))
                continue;
            savedRelocateColors[sr] = sr.color;
        }

        ghostInstance = target;
        ghostInstance.transform.position = GameManager.Instance.GridToWorldCenter(currentCell);
        ghostInstance.ApplyDirectionVisual(currentDirection);
        UpdateGhostVisuals();
    }

    private void RestoreRelocatedBuildingState(Building building)
    {
        if (building != null)
        {
            DirectionIndicator.Hide(building);
        }

        foreach (KeyValuePair<SpriteRenderer, Color> pair in savedRelocateColors)
        {
            if (pair.Key != null)
                pair.Key.color = pair.Value;
        }
        savedRelocateColors.Clear();

        for (int i = 0; i < disabledRelocateColliders.Count; i++)
        {
            if (disabledRelocateColliders[i] != null)
                disabledRelocateColliders[i].enabled = true;
        }
        disabledRelocateColliders.Clear();
    }

    private void ClearRelocationTracking()
    {
        relocatingBuilding = null;
        relocatingHeldSincePickup = false;
        ghostInstance = null;
        ghostRenderers = null;
        followPointer = false;
    }

    private void CancelHoldToMove()
    {
        holdTargetBuilding = null;
        holdTimer = 0f;
        if (holdRingRenderer != null)
        {
            holdRingRenderer.enabled = false;
        }
    }

    private static Vector3 CalculateHoldRingPosition(Building target, Vector2Int cell)
    {
        Vector3 basePos = GameManager.Instance != null
            ? GameManager.Instance.GridToWorldCenter(cell)
            : target.transform.position;

        float highestY = basePos.y + 0.75f;
        foreach (SpriteRenderer sr in target.GetComponentsInChildren<SpriteRenderer>(false))
        {
            if (sr == null || !sr.enabled || sr.sprite == null) continue;
            if (sr.gameObject.name.Contains("Shadow") ||
                DirectionIndicator.IsIndicatorObject(sr.gameObject) ||
                DrillVisuals.IsSmokeObject(sr.gameObject))
                continue;

            highestY = Mathf.Max(highestY, sr.bounds.max.y);
        }

        return new Vector3(basePos.x, highestY + 0.4f, 0f);
    }

    private void EnsureHoldRingInitialized()
    {
        if (holdRingRenderer != null) return;

        holdRingTexture = new Texture2D(HoldRingSize, HoldRingSize, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "HoldToMoveRingTexture"
        };
        holdRingPixels = new Color[HoldRingSize * HoldRingSize];
        holdRingSprite = Sprite.Create(
            holdRingTexture,
            new Rect(0, 0, HoldRingSize, HoldRingSize),
            new Vector2(0.5f, 0.5f),
            pixelsPerUnit: 32f
        );

        holdRingObject = new GameObject("HoldToMoveIndicator");
        holdRingObject.transform.localScale = new Vector3(1.35f, 1.35f, 1f);
        holdRingRenderer = holdRingObject.AddComponent<SpriteRenderer>();
        holdRingRenderer.sprite = holdRingSprite;
        holdRingRenderer.enabled = false;
    }

    private void UpdateHoldRingVisual(float progress, Vector3 worldPos, Vector2Int cell)
    {
        EnsureHoldRingInitialized();

        const float center = (HoldRingSize - 1) * 0.5f;
        Color outlineColor = new Color(0.10f, 0.08f, 0.14f, 0.95f);
        Color trackColor = new Color(0.16f, 0.14f, 0.20f, 0.80f);
        Color fillColor = Color.Lerp(
            new Color(0.96f, 0.70f, 0.30f, 1f),
            new Color(0.35f, 1f, 0.45f, 1f),
            progress
        );

        for (int y = 0; y < HoldRingSize; y++)
        {
            float dy = y - center;
            for (int x = 0; x < HoldRingSize; x++)
            {
                float dx = x - center;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                int idx = y * HoldRingSize + x;

                if (r > 11.5f || r < 5.5f)
                {
                    holdRingPixels[idx] = Color.clear;
                    continue;
                }

                if (r >= 10.2f || r <= 6.8f)
                {
                    holdRingPixels[idx] = outlineColor;
                    continue;
                }

                float angle = Mathf.Atan2(dx, dy);
                if (angle < 0f) angle += Mathf.PI * 2f;
                float normAngle = angle / (Mathf.PI * 2f);

                holdRingPixels[idx] = normAngle <= progress ? fillColor : trackColor;
            }
        }

        holdRingTexture.SetPixels(holdRingPixels);
        holdRingTexture.Apply();

        holdRingObject.transform.position = worldPos;
        int sortingOrder = Building.CalculateDepthOrder(cell) + Building.PreviewOrderOffset + 250;
        holdRingRenderer.sortingOrder = Mathf.Clamp(sortingOrder, short.MinValue, short.MaxValue);
        holdRingRenderer.enabled = true;
    }

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
