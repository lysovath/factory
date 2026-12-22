using UnityEngine;

public abstract class Extraction : Building
{
    protected abstract Item OutputItem { get; }

    // Check placement
    public override bool CanBePlacedAt(Vector2Int gridPos) => OutputItem != null;

    // Produce ore
    protected override void ProcessItem()
    {
        if (IsOutputFull || OutputItem == null) return;

        // Production timer
        float cycleTime = Mathf.Max(0.01f, processTime);
        currentTime += Time.deltaTime;
        if (currentTime < cycleTime) return;
        currentTime %= cycleTime;

        // Create and store ore
        Item item = Instantiate(OutputItem, transform);
        if (item != null) outputInventory.Enqueue(item);
    }

    // Transfer ore
    protected override void TryPushOutput()
    {
        if (GameManager.Instance == null) return;

        Item item = outputInventory.Peek();
        int count = outputInventory.Count;
        base.TryPushOutput();

        // Detach transferred ore
        if (outputInventory.Count < count && item != null && item.transform.parent == transform)
            item.transform.SetParent(null);
    }

    // Clean up remaining ore
    public override void OnDemolish()
    {
        foreach (Item item in outputInventory)
        {
            if (item != null) Destroy(item.gameObject);
        }
        base.OnDemolish();
    }
}