using System;

namespace Factory.UI
{
    // Shared Cambodian Riel (៛) balance and 50% delete refund helper.
    public static class EconomyState
    {
        public static long BalanceRiel { get; private set; } = 10000;
        public static long IncomePerSecond { get; private set; } = 0;

        public static event Action OnChanged;

        public static bool CanAfford(long cost) => BalanceRiel >= cost;

        public static bool TrySpend(long cost)
        {
            if (cost <= 0) return true;
            if (BalanceRiel < cost) return false;

            BalanceRiel -= cost;
            OnChanged?.Invoke();
            return true;
        }

        public static void AddRiel(long amount)
        {
            if (amount <= 0) return;
            BalanceRiel += amount;
            OnChanged?.Invoke();
        }

        public static void SetIncomeRate(long rielPerSecond)
        {
            IncomePerSecond = Math.Max(0, rielPerSecond);
            OnChanged?.Invoke();
        }

        // GDD rule: deleting a building refunds 50% of its cost.
        public static long GetDeleteRefund(long originalCost) => originalCost / 2;

        public static string FormatRiel(long amount) => $"{amount:N0} ៛";
    }
}
