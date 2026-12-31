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

    [Header("Conveyor Motion")]
    [SerializeField, Min(0.05f)] private float travelTime = 0.75f;
    [SerializeField, Min(1)] private int maxItemsOnBelt = 3;
    [SerializeField, Range(0.15f, 1f)] private float minSpacing = 0.33f;

    [Header("Visual Settings")]
    [SerializeField] private Transform itemSpawnPoint; // Optional manual anchor
    [SerializeField] private Vector3 itemVisualOffset = Vector3.zero;
    [SerializeField] private int itemSortingOrderOffset = 2;

    private class BeltSlot
    {
        public Item item;
        public float progress; // 0 = entry edge, 0.5 = belt center, 1 = exit edge
        public Direction entryDir;
        public Direction exitDir;
        public GameObject visual;
        public Vector3 pivotToCenter;
    }

    private float _moveTimer;
    private int _outputIndex;
    private SpriteRenderer _bodyRenderer;
    private readonly List<BeltSlot> _slots = new List<BeltSlot>();

    private void Awake()
    {
        _bodyRenderer = FindBodyRenderer(gameObject);
    }

    protected override string GetDefaultCategoryTag() => "BELTS";

    protected override void Update()
    {
        _moveTimer += Time.deltaTime;
        if (_slots.Count > 0)
        {
            AdvanceItems();
            TryPushOutput();
        }
    }

    public override bool TryAcceptItem(Item item, Vector2Int fromGridPos)
    {
        if (item == null || _slots.Count >= maxItemsOnBelt) return false;
        if (filterItem != null && item != filterItem) return false;

        Direction incomingDir = GetDirectionFromOffset(fromGridPos - GridPosition);
        if (!IsAllowedInput(incomingDir)) return false;

        return EnqueueSafe(item, incomingDir);
    }

    protected virtual bool EnqueueSafe(Item item)
    {
        Direction fallbackEntry = inputDirs.Count > 0
            ? RotateLocal(inputDirs[0])
            : RotateLocal(Direction.S);
        return EnqueueSafe(item, fallbackEntry);
    }

    private bool EnqueueSafe(Item item, Direction worldEntryDir)
    {
        if (_slots.Count > 0 && _slots[_slots.Count - 1].progress < minSpacing)
            return false;

        Direction worldExitDir = outputDirs.Count > 0
            ? RotateLocal(outputDirs[_outputIndex % outputDirs.Count])
            : FacingDirection;

        BeltSlot slot = new BeltSlot
        {
            item = item,
            progress = 0f,
            entryDir = worldEntryDir,
            exitDir = worldExitDir
        };

        SpawnSlotVisual(slot);
        UpdateSlotVisualPosition(slot);
        _slots.Add(slot);
        return true;
    }

    private void AdvanceItems()
    {
        float deltaProgress = Time.deltaTime / Mathf.Max(0.05f, travelTime);

        for (int i = 0; i < _slots.Count; i++)
        {
            BeltSlot slot = _slots[i];
            float maxProgress = i == 0 ? 1f : Mathf.Clamp01(_slots[i - 1].progress - minSpacing);
            slot.progress = Mathf.Min(slot.progress + deltaProgress, maxProgress);
            UpdateSlotVisualPosition(slot);
        }
    }

    protected override void TryPushOutput()
    {
        if (GameManager.Instance == null || _slots.Count == 0 || _moveTimer < moveCooldown || outputDirs.Count == 0)
            return;

        BeltSlot front = _slots[0];
        if (front.progress < 1f) return;

        for (int i = 0; i < outputDirs.Count; i++)
        {
            int idx = (_outputIndex + i) % outputDirs.Count;
            Direction worldDir = RotateLocal(outputDirs[idx]);
            Vector2Int targetPos = GridPosition + DirectionToOffset(worldDir);

            Building neighbor = GameManager.Instance.GetBuildingAt(targetPos);
            if (neighbor == null) continue;

            if (neighbor.TryAcceptItem(front.item, GridPosition))
            {
                DestroySlotVisual(front);
                _slots.RemoveAt(0);
                _outputIndex = (idx + 1) % outputDirs.Count;
                _moveTimer = 0f;
                return;
            }
        }
    }

    public override void OnDemolish()
    {
        ClearAllSlots();
        base.OnDemolish();
    }

    private void OnDestroy()
    {
        ClearAllSlots();
    }

    private void SpawnSlotVisual(BeltSlot slot)
    {
        if (slot.item == null || slot.item.prefab == null) return;

        GameObject vis = Instantiate(slot.item.prefab, transform);
        vis.transform.localRotation = Quaternion.identity;
        vis.transform.position = transform.position;
        slot.visual = vis;

        SpriteRenderer itemBody = FindBodyRenderer(vis);
        if (itemBody != null)
        {
            Vector3 pivotOffset = itemBody.bounds.center - vis.transform.position;
            pivotOffset.z = 0f;
            slot.pivotToCenter = pivotOffset;
        }

        // Keep spawned item body and shadow above the belt sprite at its current depth order.
        int baseOrder = _bodyRenderer != null ? _bodyRenderer.sortingOrder : 0;
        foreach (SpriteRenderer sr in vis.GetComponentsInChildren<SpriteRenderer>())
        {
            bool isShadow = sr.gameObject.name.Contains("Shadow");
            sr.sortingOrder = Mathf.Clamp(
                baseOrder + itemSortingOrderOffset + (isShadow ? -1 : 0),
                short.MinValue,
                short.MaxValue
            );
        }
    }

    private void UpdateSlotVisualPosition(BeltSlot slot)
    {
        if (slot.visual == null) return;

        Vector3 center = itemSpawnPoint != null
            ? itemSpawnPoint.position
            : (_bodyRenderer != null ? _bodyRenderer.bounds.center : transform.position);
        center.z = transform.position.z;

        Vector3 entryEdge = center + GetWorldDelta(slot.entryDir) * 0.5f;
        Vector3 exitEdge = center + GetWorldDelta(slot.exitDir) * 0.5f;

        Vector3 pathPos = slot.progress <= 0.5f
            ? Vector3.Lerp(entryEdge, center, slot.progress * 2f)
            : Vector3.Lerp(center, exitEdge, (slot.progress - 0.5f) * 2f);

        slot.visual.transform.position = pathPos - slot.pivotToCenter + itemVisualOffset;
    }

    private static Vector3 GetWorldDelta(Direction dir)
    {
        Vector2Int offset = DirectionToOffset(dir);
        Grid grid = GameManager.Instance != null ? GameManager.Instance.Grid : null;
        if (grid != null)
        {
            Vector3 origin = grid.GetCellCenterWorld(Vector3Int.zero);
            Vector3 neighbor = grid.GetCellCenterWorld(new Vector3Int(offset.x, offset.y, 0));
            return new Vector3(neighbor.x - origin.x, neighbor.y - origin.y, 0f);
        }

        return new Vector3(offset.x, offset.y, 0f);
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

    private static void DestroySlotVisual(BeltSlot slot)
    {
        if (slot.visual != null)
        {
            Destroy(slot.visual);
            slot.visual = null;
        }
    }

    private void ClearAllSlots()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            DestroySlotVisual(_slots[i]);
        }
        _slots.Clear();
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
