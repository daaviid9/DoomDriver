using System;

namespace DoomDriver.Core
{
    /// <summary>
    /// Pure C# domain rules for daily Overtime limits and end-of-day bankruptcy solvency checks.
    /// Free of MonoBehaviour / scene dependencies for direct EditMode unit testing.
    /// </summary>
    public static class ShiftLifecycleRules
    {
        public const int DefaultMaxOvertimeDeliveries = 2;

        /// <summary>
        /// Maximum total deliveries allowed in a single working day (quota + overtime cap when enabled).
        /// </summary>
        public static int GetMaxDailyDeliveries(int dailyQuota, int maxOvertimeDeliveries, bool allowOvertime)
        {
            int safeQuota = Math.Max(0, dailyQuota);
            int safeOvertime = Math.Max(0, maxOvertimeDeliveries);
            return allowOvertime ? safeQuota + safeOvertime : safeQuota;
        }

        /// <summary>
        /// Number of remaining overtime delivery slots for the current day.
        /// Before quota is met, returns the full overtime allowance; once in overtime, counts down to 0.
        /// </summary>
        public static int GetRemainingOvertimeDeliveries(int completedToday, int dailyQuota, int maxOvertimeDeliveries, bool allowOvertime)
        {
            if (!allowOvertime) return 0;
            int safeQuota = Math.Max(0, dailyQuota);
            int maxDaily = GetMaxDailyDeliveries(safeQuota, maxOvertimeDeliveries, true);
            int effectiveCount = Math.Max(safeQuota, Math.Max(0, completedToday));
            return Math.Max(0, maxDaily - effectiveCount);
        }

        /// <summary>
        /// True when the player has completed all allowed deliveries for today (quota + overtime cap).
        /// </summary>
        public static bool IsOvertimeCapReached(int completedToday, int dailyQuota, int maxOvertimeDeliveries, bool allowOvertime)
        {
            int maxDaily = GetMaxDailyDeliveries(dailyQuota, maxOvertimeDeliveries, allowOvertime);
            return completedToday >= maxDaily;
        }

        /// <summary>
        /// Evaluates end-of-day solvency when deducting mandatory daily bills.
        /// Returns true if the player can cover the bills (remaining balance >= 0);
        /// returns false (bankruptcy) if walletBalance - dailyBills < 0.
        /// </summary>
        public static bool CanCoverDailyBills(float walletBalance, float dailyBills)
        {
            float safeBills = Math.Max(0f, dailyBills);
            return (walletBalance - safeBills) >= -0.0001f;
        }

        /// <summary>
        /// Returns how much money the player was short of covering daily bills (0 when solvent).
        /// </summary>
        public static float GetBankruptcyShortfall(float walletBalance, float dailyBills)
        {
            float safeBills = Math.Max(0f, dailyBills);
            float shortfall = safeBills - walletBalance;
            return shortfall > 0.0001f ? shortfall : 0f;
        }
    }
}
