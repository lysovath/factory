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

    private Building selectedPrefab;
    private Building ghostInstance;
    private SpriteRenderer[] ghostRenderers;
    private Vector2Int currentCell;
    private Direction currentDirection;
    private Vector2 startMouseScreenPos;
    private bool followPointer;
    private int spawnFrame;

    public bool IsPlacing => ghostInstance != null && selectedPrefab != null;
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
            startMouseScreenPos = Mouse.current.position.ReadValue();

        Vector3 spawnPos = GameManager.Instance.GridToWorldCenter(currentCell);
        ghostInstance = Instantiate(prefab, spawnPos, Quaternion.identity);
        ghostInstance.name = $"{prefab.name} (Ghost)";
        ghostInstance.enabled = false;

        foreach (Collider2D col in ghostInstance.GetComponentsInChildren<Collider2D>(true))
        {
            col.enabled = false;
        }

        ghostRenderers = ghostInstance.GetComponentsInChildren<SpriteRenderer>(true);
        UpdateGhostVisuals();
    }

    public void RotateClockwise()
    {
        if (!IsPlacing) return;
        currentDirection = (Direction)(((int)currentDirection + 1) % 4);
    }

    public bool ConfirmPlacement()
    {
        if (!IsPlacing || GameManager.Instance == null) return false;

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

    private void Update()
    {
        if (!IsPlacing || GameManager.Instance == null) return;

        if (mainCamera == null)
            mainCamera = Camera.main;

        HandleKeyboardInput();
        if (!IsPlacing) return;

        HandlePointerInput();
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

        if (!followPointer && !overUI && (mouseScreenPos - startMouseScreenPos).sqrMagnitude > 16f)
        {
            followPointer = true;
        }

        if (followPointer && !overUI)
        {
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

        bool isValid = GameManager.Instance.CanPlaceBuilding(selectedPrefab, currentCell);
        Color bodyTint = isValid ? validColor : invalidColor;

        ghostInstance.UpdateSortingOrder(currentCell, isPreview: true);

        foreach (SpriteRenderer sr in ghostRenderers)
        {
            if (sr == null) continue;
            bool isShadow = sr.gameObject.name.Contains("Shadow");
            sr.color = isShadow ? shadowTint : bodyTint;
        }
    }

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
