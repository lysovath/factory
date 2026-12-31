using System.Collections.Generic;
using UnityEngine;

public enum Direction
{
    N = 0,
    E = 1,
    S = 2,
    W = 3,
}

public abstract class Building : MonoBehaviour
{
    [SerializeField] protected string buildingName;
    [SerializeField, TextArea(2, 4)] protected string description;
    [SerializeField] protected string categoryTag;
    [SerializeField] protected Sprite icon;
    [SerializeField] protected int buildCost = 10;
    [SerializeField] protected int maxOutput = 5;
    [SerializeField] protected float processTime = 1f;
    [SerializeField] protected bool showDirectionArrows = true;

    protected Queue<Item> outputInventory = new Queue<Item>();
    protected float currentTime = 0f;

    public const int ShadowOrderOffset = -10000;
    public const int PreviewOrderOffset = 10000;
    public const int DepthOrderStep = 10;

    public Vector2Int GridPosition { get; private set; }
    public Direction FacingDirection { get; private set; }
    public string BuildingName => string.IsNullOrEmpty(buildingName) ? name : buildingName;
    public string Description => description;
    public string CategoryTag => string.IsNullOrEmpty(categoryTag) ? GetDefaultCategoryTag() : categoryTag;
    public Sprite Icon => icon != null ? icon : FindBodySprite();
    public int BuildCost => buildCost;
    public bool ShowDirectionArrows => showDirectionArrows;

    protected virtual string GetDefaultCategoryTag() => "BUILDING";

    private Sprite FindBodySprite()
    {
        Sprite fallback = null;
        foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr == null || sr.sprite == null || DirectionIndicator.IsIndicatorObject(sr.gameObject) || DrillVisuals.IsSmokeObject(sr.gameObject))
                continue;

            if (sr.gameObject.name == "Body") return sr.sprite;
            if (fallback == null && !sr.gameObject.name.Contains("Shadow"))
                fallback = sr.sprite;
        }
        return fallback;
    }

    public bool IsOutputFull => outputInventory.Count >= maxOutput;
    public bool HasOutput => outputInventory.Count > 0;

    public static int CalculateDepthOrder(Vector2Int cell) => -(cell.x + cell.y) * DepthOrderStep;

    public virtual void UpdateSortingOrder(Vector2Int cell, bool isPreview = false)
    {
        int depthOrder = CalculateDepthOrder(cell);
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer sr in renderers)
        {
            if (DirectionIndicator.IsIndicatorObject(sr.gameObject) || DrillVisuals.IsSmokeObject(sr.gameObject)) continue;

            bool isShadow = sr.gameObject.name.Contains("Shadow");
            int targetOrder = isPreview
                ? depthOrder + PreviewOrderOffset + (isShadow ? -1 : 0)
                : depthOrder + (isShadow ? ShadowOrderOffset : 0);

            sr.sortingOrder = Mathf.Clamp(targetOrder, short.MinValue, short.MaxValue);
        }
    }

    public virtual void ApplyDirectionVisual(Direction direction)
    {
        Animator animator = GetComponent<Animator>();
        if (animator == null || animator.runtimeAnimatorController == null || !animator.gameObject.activeInHierarchy)
            return;

        int angle = (((int)direction % 4) + 4) % 4 * 90;
        int exactState = Animator.StringToHash($"turn_{angle}");
        if (animator.HasState(0, exactState))
        {
            animator.Play(exactState, 0, 0f);
            animator.Update(0f);
            return;
        }

        int axisState = Animator.StringToHash($"turn_{angle % 180}");
        if (animator.HasState(0, axisState))
        {
            animator.Play(axisState, 0, 0f);
            animator.Update(0f);
        }
    }

    public virtual void Initialize(Vector2Int gridPos, Direction direction)
    {
        GridPosition = gridPos;
        FacingDirection = direction;
        UpdateSortingOrder(gridPos, isPreview: false);
        ApplyDirectionVisual(direction);
    }

    public virtual IReadOnlyList<Direction> GetWorldInputDirections(Direction facing) =>
        System.Array.Empty<Direction>();

    public virtual IReadOnlyList<Direction> GetWorldOutputDirections(Direction facing) =>
        new[] { facing };

    public static Vector2Int DirectionToOffset(Direction dir) => dir switch
    {
        Direction.N => Vector2Int.up,
        Direction.E => Vector2Int.right,
        Direction.S => Vector2Int.down,
        Direction.W => Vector2Int.left,
        _ => Vector2Int.zero
    };

    protected virtual void Update()
    {
        ProcessItem();
        if (HasOutput) TryPushOutput();
    }

    public virtual bool TryAcceptItem(Item item, Vector2Int fromGridPos) => false;

    protected virtual void TryPushOutput()
    {
        Vector2Int targetPos = GridPosition + GetForwardOffset();
        Building neighbor = GameManager.Instance.GetBuildingAt(targetPos);

        if (neighbor != null && neighbor.TryAcceptItem(outputInventory.Peek(), GridPosition))
        {
            outputInventory.Dequeue();
        }
    }

    public Vector2Int GetForwardOffset() => DirectionToOffset(FacingDirection);

    public virtual bool CanBePlacedAt(Vector2Int gridPos) => true;
    public virtual void OnDemolish() => outputInventory.Clear();
    protected virtual void ProcessItem() { }
}
