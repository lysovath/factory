using System;
using System.Globalization;

namespace Factory.UI
{
    /// <summary>
    /// Shared Cambodian Riel (៛) economy state for game UI.
    /// Teammates working on the Economy / Selling system can update balance and income rate here,
    /// and the HUD / Building Shop will refresh automatically.
    /// </summary>
    public static class EconomyState
    {
        public const string CurrencySymbol = "៛";
        public const float DeleteRefundRatio = 0.5f;

        private static long _balanceRiel = 10000;
        private static long _incomePerSecondRiel = 0;
        private static int _activeMachineCount = 0;

        public static long BalanceRiel => _balanceRiel;
        public static long IncomePerSecondRiel => _incomePerSecondRiel;
        public static int ActiveMachineCount => _activeMachineCount;

        public static event Action<long> OnBalanceChanged;
        public static event Action<long> OnIncomeRateChanged;
        public static event Action<int> OnMachineCountChanged;

        public static void SetBalance(long newBalanceRiel)
        {
            long clamped = Math.Max(0, newBalanceRiel);
            if (_balanceRiel == clamped) return;
            _balanceRiel = clamped;
            OnBalanceChanged?.Invoke(_balanceRiel);
        }

        public static void AddRiel(long amount)
        {
            if (amount <= 0) return;
            SetBalance(_balanceRiel + amount);
        }

        public static bool CanAfford(long costRiel) => _balanceRiel >= costRiel;

        public static bool TrySpend(long costRiel)
        {
            if (costRiel < 0 || _balanceRiel < costRiel) return false;
            SetBalance(_balanceRiel - costRiel);
            return true;
        }

        public static long CalculateDeleteRefund(long originalCostRiel)
        {
            return (long)Math.Round(originalCostRiel * DeleteRefundRatio, MidpointRounding.AwayFromZero);
        }

        public static void SetIncomeRate(long rielPerSecond)
        {
            long clamped = Math.Max(0, rielPerSecond);
            if (_incomePerSecondRiel == clamped) return;
            _incomePerSecondRiel = clamped;
            OnIncomeRateChanged?.Invoke(_incomePerSecondRiel);
        }

        public static void SetActiveMachineCount(int count)
        {
            int clamped = Math.Max(0, count);
            if (_activeMachineCount == clamped) return;
            _activeMachineCount = clamped;
            OnMachineCountChanged?.Invoke(_activeMachineCount);
        }

        public static string FormatRiel(long amount)
        {
            return $"{amount.ToString("N0", CultureInfo.InvariantCulture)} {CurrencySymbol}";
        }
    }
}
