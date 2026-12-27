using System.Collections.Generic;
using Factory.UI;
using UnityEngine;

/// <summary>
/// Accepts any <see cref="Item"/> from any direction and immediately sells it for Riel (៛).
/// Tracks a shared rolling income rate across all active sell buildings for <see cref="EconomyState"/>.
/// </summary>
public class SellBuilding : Building
{
    [SerializeField] private float priceMultiplier = 1f;

    private const float IncomeWindowSeconds = 5f;
    private const float RateRefreshInterval = 0.5f;

    private static readonly Direction[] AllDirections =
    {
        Direction.N, Direction.E, Direction.S, Direction.W
    };

    private static readonly Queue<(float time, long amount)> RecentSales = new Queue<(float, long)>();
    private static long _windowTotalRiel;
    private static int _activeCount;
    private static float _nextRateUpdateTime;

    private void OnEnable()
    {
        _activeCount++;
    }

    private void OnDisable()
    {
        _activeCount = Mathf.Max(0, _activeCount - 1);
        if (_activeCount == 0)
        {
            RecentSales.Clear();
            _windowTotalRiel = 0;
            EconomyState.SetIncomeRate(0);
        }
    }

    protected override void Update()
    {
        if (Time.time >= _nextRateUpdateTime)
        {
            _nextRateUpdateTime = Time.time + RateRefreshInterval;
            UpdateIncomeRate();
        }
    }

    public override bool TryAcceptItem(Item item, Vector2Int fromGridPos)
    {
        if (item == null) return false;

        long value = System.Math.Max(0L, (long)Mathf.Round(item.price * priceMultiplier));
        if (value > 0)
        {
            EconomyState.AddRiel(value);
            RecentSales.Enqueue((Time.time, value));
            _windowTotalRiel += value;
            UpdateIncomeRate();
        }

        return true;
    }

    public override IReadOnlyList<Direction> GetWorldInputDirections(Direction facing) => AllDirections;

    protected override string GetDefaultCategoryTag() => "SELLING";

    public override IReadOnlyList<Direction> GetWorldOutputDirections(Direction facing) =>
        System.Array.Empty<Direction>();

    protected override void TryPushOutput() { }

    private static void UpdateIncomeRate()
    {
        float cutoff = Time.time - IncomeWindowSeconds;
        while (RecentSales.Count > 0 && RecentSales.Peek().time < cutoff)
        {
            _windowTotalRiel -= RecentSales.Dequeue().amount;
        }

        long ratePerSecond = (long)Mathf.Round(_windowTotalRiel / IncomeWindowSeconds);
        if (ratePerSecond != EconomyState.IncomePerSecond)
        {
            EconomyState.SetIncomeRate(ratePerSecond);
        }
    }
}
