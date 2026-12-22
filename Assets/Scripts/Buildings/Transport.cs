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

    private float _moveTimer;
    private int _outputIndex;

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
        return true;
    }

    protected override void TryPushOutput()
    {
        if (_moveTimer < moveCooldown || outputDirs.Count == 0) return;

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
                _outputIndex = (idx + 1) % outputDirs.Count;
                _moveTimer = 0f;
                return;
            }
        }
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

    private Direction RotateLocal(Direction localDir) =>
        (Direction)(((int)localDir + (int)FacingDirection) % 4);

    private static Vector2Int DirectionToOffset(Direction dir) => dir switch
    {
        Direction.N => Vector2Int.up,
        Direction.E => Vector2Int.right,
        Direction.S => Vector2Int.down,
        Direction.W => Vector2Int.left,
        _ => Vector2Int.zero
    };

    private static Direction GetDirectionFromOffset(Vector2Int delta)
    {
        if (delta == Vector2Int.up) return Direction.N;
        if (delta == Vector2Int.right) return Direction.E;
        if (delta == Vector2Int.down) return Direction.S;
        return Direction.W;
    }
}
