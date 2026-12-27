using UnityEngine;

public class Extraction : Building
{
    [SerializeField] protected Item outputItem;

    protected virtual Item OutputItem => outputItem;

    protected override string GetDefaultCategoryTag() => "MINING";


    // Produce ore
    protected override void ProcessItem()
    {
        if (IsOutputFull || OutputItem == null) return;

        // Production timer
        float cycleTime = Mathf.Max(0.01f, processTime);
        currentTime += Time.deltaTime;
        if (currentTime < cycleTime) return;
        currentTime %= cycleTime;

        outputInventory.Enqueue(OutputItem);
    }

    // Transfer ore
    protected override void TryPushOutput()
    {
        if (GameManager.Instance == null || !HasOutput) return;
        base.TryPushOutput();
    }
}