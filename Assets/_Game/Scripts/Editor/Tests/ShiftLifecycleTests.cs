using DoomDriver.Core;
using NUnit.Framework;

namespace DoomDriver.Tests
{
    public class ShiftLifecycleTests
    {
        [Test]
        public void MaxDailyDeliveries_IncludesOvertimeCapWhenEnabled()
        {
            Assert.AreEqual(5, ShiftLifecycleRules.GetMaxDailyDeliveries(dailyQuota: 3, maxOvertimeDeliveries: 2, allowOvertime: true));
            Assert.AreEqual(3, ShiftLifecycleRules.GetMaxDailyDeliveries(dailyQuota: 3, maxOvertimeDeliveries: 2, allowOvertime: false));
        }

        [Test]
        public void RemainingOvertimeDeliveries_CountsDownAfterQuota()
        {
            Assert.AreEqual(2, ShiftLifecycleRules.GetRemainingOvertimeDeliveries(completedToday: 0, dailyQuota: 3, maxOvertimeDeliveries: 2, allowOvertime: true));
            Assert.AreEqual(2, ShiftLifecycleRules.GetRemainingOvertimeDeliveries(completedToday: 3, dailyQuota: 3, maxOvertimeDeliveries: 2, allowOvertime: true));
            Assert.AreEqual(1, ShiftLifecycleRules.GetRemainingOvertimeDeliveries(completedToday: 4, dailyQuota: 3, maxOvertimeDeliveries: 2, allowOvertime: true));
            Assert.AreEqual(0, ShiftLifecycleRules.GetRemainingOvertimeDeliveries(completedToday: 5, dailyQuota: 3, maxOvertimeDeliveries: 2, allowOvertime: true));
            Assert.AreEqual(0, ShiftLifecycleRules.GetRemainingOvertimeDeliveries(completedToday: 6, dailyQuota: 3, maxOvertimeDeliveries: 2, allowOvertime: true));
        }

        [Test]
        public void IsOvertimeCapReached_TriggersAtQuotaPlusTwo()
        {
            Assert.IsFalse(ShiftLifecycleRules.IsOvertimeCapReached(completedToday: 3, dailyQuota: 3, maxOvertimeDeliveries: 2, allowOvertime: true));
            Assert.IsFalse(ShiftLifecycleRules.IsOvertimeCapReached(completedToday: 4, dailyQuota: 3, maxOvertimeDeliveries: 2, allowOvertime: true));
            Assert.IsTrue(ShiftLifecycleRules.IsOvertimeCapReached(completedToday: 5, dailyQuota: 3, maxOvertimeDeliveries: 2, allowOvertime: true));
        }

        [Test]
        public void CanCoverDailyBills_AllowsExactCoverageAndFlagsDebtOrShortfall()
        {
            Assert.IsTrue(ShiftLifecycleRules.CanCoverDailyBills(walletBalance: 25f, dailyBills: 25f));
            Assert.IsTrue(ShiftLifecycleRules.CanCoverDailyBills(walletBalance: 80f, dailyBills: 25f));
            Assert.IsFalse(ShiftLifecycleRules.CanCoverDailyBills(walletBalance: 24.99f, dailyBills: 25f));
            Assert.IsFalse(ShiftLifecycleRules.CanCoverDailyBills(walletBalance: -10f, dailyBills: 25f));
        }

        [Test]
        public void GetBankruptcyShortfall_ReturnsPositiveDifferenceIncludingDebt()
        {
            Assert.AreEqual(0f, ShiftLifecycleRules.GetBankruptcyShortfall(walletBalance: 30f, dailyBills: 25f), 0.001f);
            Assert.AreEqual(0f, ShiftLifecycleRules.GetBankruptcyShortfall(walletBalance: 25f, dailyBills: 25f), 0.001f);
            Assert.AreEqual(10f, ShiftLifecycleRules.GetBankruptcyShortfall(walletBalance: 15f, dailyBills: 25f), 0.001f);
            Assert.AreEqual(35f, ShiftLifecycleRules.GetBankruptcyShortfall(walletBalance: -10f, dailyBills: 25f), 0.001f);
        }
    }
}
