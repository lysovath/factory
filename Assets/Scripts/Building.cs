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
    [SerializeField] protected int buildCost = 10;
    [SerializeField] protected int maxOutput = 5;
    [SerializeField] protected float processTime = 1f;

    protected Queue<Item> outputInventory = new Queue<Item>();
    protected float currentTime = 0f;

    public Vector2Int GridPosition { get; private set; }
    public Direction FacingDirection { get; private set; }
    public int BuildCost => buildCost;

    public bool IsOutputFull => outputInventory.Count >= maxOutput;
    public bool HasOutput => outputInventory.Count > 0;

    public virtual void Initialize(Vector2Int gridPos, Direction direction)
    {
        GridPosition = gridPos;
        FacingDirection = direction;
    }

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

    public Vector2Int GetForwardOffset() => FacingDirection switch
    {
        Direction.N => Vector2Int.up,
        Direction.E => Vector2Int.right,
        Direction.S => Vector2Int.down,
        Direction.W => Vector2Int.left,
        _ => Vector2Int.zero
    };

    public virtual bool CanBePlacedAt(Vector2Int gridPos) => true;
    public virtual void OnDemolish() => outputInventory.Clear();
    protected virtual void ProcessItem() { }
}
