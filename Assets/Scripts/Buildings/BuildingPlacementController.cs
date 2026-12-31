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

    private Building selectedPrefab;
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

    public bool IsPlacing => ghostInstance != null && selectedPrefab != null;
    public bool IsSelling => isSelling;
    public Building SelectedPrefab => selectedPrefab;
    public bool CanAffordSelected => selectedPrefab != null && EconomyState.CanAfford(selectedPrefab.BuildCost);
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
        ClearSellHighlight();
        ClearHoveredArrows();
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
            return;
        }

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
            if (sr == null || sr.gameObject.name.Contains("Shadow") || DirectionIndicator.IsIndicatorObject(sr.gameObject))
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

        if (Time.frameCount > spawnFrame && !overUI && Mouse.current.leftButton.wasPressedThisFrame)
        {
            ConfirmPlacement();
        }
    }

    private void UpdateGhostVisuals()
    {
        if (ghostInstance == null || ghostRenderers == null) return;

        bool canPlace = GameManager.Instance.CanPlaceBuilding(selectedPrefab, currentCell);
        bool canAfford = EconomyState.CanAfford(selectedPrefab.BuildCost);
        bool isValid = canPlace && canAfford;
        Color bodyTint = isValid ? validColor : invalidColor;

        ghostInstance.UpdateSortingOrder(currentCell, isPreview: true);
        DirectionIndicator.Refresh(ghostInstance, currentDirection, currentCell, isPreview: true);

        foreach (SpriteRenderer sr in ghostRenderers)
        {
            if (sr == null || DirectionIndicator.IsIndicatorObject(sr.gameObject)) continue;
            bool isShadow = sr.gameObject.name.Contains("Shadow");
            sr.color = isShadow ? shadowTint : bodyTint;
        }
    }

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
