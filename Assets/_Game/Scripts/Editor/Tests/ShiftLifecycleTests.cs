using DoomDriver.Core;
using DoomDriver.Economy;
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

        [Test]
        public void BillsSchedule_RentDueOnDay7_AndDailyRampScalesFairly()
        {
            // Day 1: Loan €12 + Parking €13 = €25 (no Rent, no Energy Drinks)
            Assert.IsFalse(BillsManager.IsRentDueOnDay(1, 7));
            Assert.AreEqual(6, BillsManager.CalculateDaysUntilNextRent(1, 7));
            Assert.AreEqual(25f, BillsManager.CalculateBillsForDay(1, 12f, 13f, 7f, 75f, 7), 0.001f);

            // Day 2: €25 + €7 ramp = €32
            Assert.IsFalse(BillsManager.IsRentDueOnDay(2, 7));
            Assert.AreEqual(5, BillsManager.CalculateDaysUntilNextRent(2, 7));
            Assert.AreEqual(32f, BillsManager.CalculateBillsForDay(2, 12f, 13f, 7f, 75f, 7), 0.001f);

            // Day 6: €25 + 5*€7 = €60
            Assert.AreEqual(1, BillsManager.CalculateDaysUntilNextRent(6, 7));
            Assert.AreEqual(60f, BillsManager.CalculateBillsForDay(6, 12f, 13f, 7f, 75f, 7), 0.001f);

            // Day 7: €25 + 6*€7 + €75 Rent = €142
            Assert.IsTrue(BillsManager.IsRentDueOnDay(7, 7));
            Assert.AreEqual(0, BillsManager.CalculateDaysUntilNextRent(7, 7));
            Assert.AreEqual(142f, BillsManager.CalculateBillsForDay(7, 12f, 13f, 7f, 75f, 7), 0.001f);

            // Day 14: next weekly rent
            Assert.IsTrue(BillsManager.IsRentDueOnDay(14, 7));
            Assert.AreEqual(0, BillsManager.CalculateDaysUntilNextRent(14, 7));
        }
    }
}
