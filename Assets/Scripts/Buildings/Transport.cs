using System.Collections.Generic;
using UnityEngine;

public class Transport : Building
{
    [Header("Port Directions (Local to FacingDirection)")]
    [SerializeField] private List<Direction> inputDirs = new() { Direction.S };
    [SerializeField] private List<Direction> outputDirs = new() { Direction.N };

    [Header("Transport Settings")]
    [SerializeField] private Item filterItem; // Optional
    [SerializeField] private float moveCooldown = 0.25f;

    [Header("Visual Settings")]
    [SerializeField] private Transform itemSpawnPoint; // Optional manual anchor
    [SerializeField] private Vector3 itemVisualOffset = Vector3.zero;
    [SerializeField] private int itemSortingOrderOffset = 2;

    private float _moveTimer;
    private int _outputIndex;
    private GameObject _currentVisual;
    private Item _currentVisualItem;
    private SpriteRenderer _bodyRenderer;

    private void Awake()
    {
        _bodyRenderer = FindBodyRenderer(gameObject);
    }

    protected override string GetDefaultCategoryTag() => "BELTS";

    protected override void Update()
    {
        _moveTimer += Time.deltaTime;
        if (HasOutput) TryPushOutput();
    }

    public override bool TryAcceptItem(Item item, Vector2Int fromGridPos)
    {
        if (item == null || IsOutputFull) return false;
        if (filterItem != null && item != filterItem) return false;

        Direction incomingDir = GetDirectionFromOffset(fromGridPos - GridPosition);
        return IsAllowedInput(incomingDir) && EnqueueSafe(item);
    }

    protected virtual bool EnqueueSafe(Item item)
    {
        outputInventory.Enqueue(item);
        RefreshVisual();
        return true;
    }

    protected override void TryPushOutput()
    {
        if (GameManager.Instance == null || _moveTimer < moveCooldown || outputDirs.Count == 0) return;

        for (int i = 0; i < outputDirs.Count; i++)
        {
            int idx = (_outputIndex + i) % outputDirs.Count;
            Direction worldDir = RotateLocal(outputDirs[idx]);
            Vector2Int targetPos = GridPosition + DirectionToOffset(worldDir);

            Building neighbor = GameManager.Instance.GetBuildingAt(targetPos);
            if (neighbor == null) continue;

            Item next = outputInventory.Peek();
            if (neighbor.TryAcceptItem(next, GridPosition))
            {
                outputInventory.Dequeue();
                RefreshVisual();
                _outputIndex = (idx + 1) % outputDirs.Count;
                _moveTimer = 0f;
                return;
            }
        }
    }

    public override void OnDemolish()
    {
        ClearVisual();
        base.OnDemolish();
    }

    private void RefreshVisual()
    {
        Item frontItem = outputInventory.Count > 0 ? outputInventory.Peek() : null;

        if (frontItem == _currentVisualItem && (frontItem == null || _currentVisual != null))
            return;

        ClearVisual();
        if (frontItem == null || frontItem.prefab == null) return;

        _currentVisual = Instantiate(frontItem.prefab, transform);
        _currentVisual.transform.localRotation = Quaternion.identity;
        _currentVisualItem = frontItem;

        // Center the item's visual sprite on the middle of the belt (or optional itemSpawnPoint).
        Vector3 targetCenter = itemSpawnPoint != null
            ? itemSpawnPoint.position
            : (_bodyRenderer != null ? _bodyRenderer.bounds.center : transform.position);
        targetCenter.z = transform.position.z;
        _currentVisual.transform.position = targetCenter;

        SpriteRenderer itemBody = FindBodyRenderer(_currentVisual);
        if (itemBody != null)
        {
            Vector3 pivotToCenter = itemBody.bounds.center - _currentVisual.transform.position;
            pivotToCenter.z = 0f;
            _currentVisual.transform.position -= pivotToCenter;
        }

        _currentVisual.transform.position += itemVisualOffset;

        // Keep spawned item body and shadow above the belt sprite at its current depth order.
        int baseOrder = _bodyRenderer != null ? _bodyRenderer.sortingOrder : 0;
        foreach (SpriteRenderer sr in _currentVisual.GetComponentsInChildren<SpriteRenderer>())
        {
            bool isShadow = sr.gameObject.name.Contains("Shadow");
            sr.sortingOrder = Mathf.Clamp(
                baseOrder + itemSortingOrderOffset + (isShadow ? -1 : 0),
                short.MinValue,
                short.MaxValue
            );
        }
    }

    private static SpriteRenderer FindBodyRenderer(GameObject target)
    {
        SpriteRenderer fallback = null;
        foreach (SpriteRenderer sr in target.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr.gameObject.name == "Body") return sr;
            if (fallback == null && !sr.gameObject.name.Contains("Shadow"))
                fallback = sr;
        }
        return fallback;
    }

    private void ClearVisual()
    {
        if (_currentVisual != null)
        {
            Destroy(_currentVisual);
            _currentVisual = null;
        }
        _currentVisualItem = null;
    }

    public override IReadOnlyList<Direction> GetWorldInputDirections(Direction facing) =>
        RotateList(inputDirs, facing);

    public override IReadOnlyList<Direction> GetWorldOutputDirections(Direction facing) =>
        RotateList(outputDirs, facing);

    private static List<Direction> RotateList(List<Direction> localDirs, Direction facing)
    {
        List<Direction> rotated = new List<Direction>(localDirs.Count);
        foreach (Direction localDir in localDirs)
        {
            rotated.Add(RotateLocal(localDir, facing));
        }
        return rotated;
    }

    private bool IsAllowedInput(Direction worldIncomingDir)
    {
        foreach (Direction localIn in inputDirs)
        {
            if (RotateLocal(localIn) == worldIncomingDir)
                return true;
        }
        return false;
    }

    private Direction RotateLocal(Direction localDir) => RotateLocal(localDir, FacingDirection);

    private static Direction RotateLocal(Direction localDir, Direction facing) =>
        (Direction)(((int)localDir + (int)facing) % 4);

    private static Direction GetDirectionFromOffset(Vector2Int delta)
    {
        if (delta == Vector2Int.up) return Direction.N;
        if (delta == Vector2Int.right) return Direction.E;
        if (delta == Vector2Int.down) return Direction.S;
        return Direction.W;
    }
}
