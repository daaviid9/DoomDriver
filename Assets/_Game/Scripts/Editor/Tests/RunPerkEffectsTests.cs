using DoomDriver.Economy;
using DoomDriver.Progression;
using NUnit.Framework;
using UnityEngine;

namespace DoomDriver.Tests
{
    /// <summary>
    /// EditMode tests for Dev 4 roguelike perk pure rules, DeliveryRewardCalculator modifiers,
    /// and VehicleHealth Bumper Armor / Reinforced Frame behavior.
    /// </summary>
    public class RunPerkEffectsTests
    {
        private DeliveryOrder CreateTestOrder(float basePayout = 20f, float maxTip = 10f, float timeLimit = 60f)
        {
            return new DeliveryOrder(
                orderId: "test_order",
                restaurantName: "Test Kitchen",
                customerName: "Test Customer",
                totalDistance: 500f,
                turnCount: 2,
                turnSequence: null,
                timeLimit: timeLimit,
                basePayout: basePayout,
                maxTip: maxTip,
                difficulty: DifficultyLevel.Easy);
        }

        [Test]
        public void RunPerkRules_SpeedMultiplier_CombinesHeavyFootAndAdrenaline()
        {
            Assert.AreEqual(1.08f, RunPerkRules.GetSpeedMultiplier(8f, 0f), 0.0001f);
            Assert.AreEqual(1.24f, RunPerkRules.GetSpeedMultiplier(24f, 0f), 0.0001f);
            Assert.AreEqual(1.20f, RunPerkRules.GetSpeedMultiplier(0f, 20f), 0.0001f);
            Assert.AreEqual(1.24f * 1.20f, RunPerkRules.GetSpeedMultiplier(24f, 20f), 0.0001f);
        }

        [Test]
        public void RunPerkRules_ReelDurationScale_MatchesFastForwardLevels()
        {
            Assert.AreEqual(0.80f, RunPerkRules.GetEffectiveReelDurationScale(20f), 0.0001f);
            Assert.AreEqual(0.65f, RunPerkRules.GetEffectiveReelDurationScale(35f), 0.0001f);
            Assert.AreEqual(0.50f, RunPerkRules.GetEffectiveReelDurationScale(50f), 0.0001f);
        }

        [Test]
        public void RunPerkRules_MissedTurnPenalty_ZeroWhenNoPenaltyRerouteOwned()
        {
            Assert.AreEqual(5f, RunPerkRules.GetEffectiveMissedTurnPenalty(5f, false), 0.0001f);
            Assert.AreEqual(0f, RunPerkRules.GetEffectiveMissedTurnPenalty(5f, true), 0.0001f);
        }

        [Test]
        public void RunPerkRules_TaxWriteOff_DiscountsDailyBillsAccurately()
        {
            Assert.AreEqual(30f, RunPerkRules.GetDiscountedDailyBills(40f, 25f), 0.001f);
            Assert.AreEqual(24f, RunPerkRules.GetDiscountedDailyBills(40f, 40f), 0.001f);
            Assert.AreEqual(0f, RunPerkRules.GetDiscountedDailyBills(0f, 40f), 0.001f);
        }

        [Test]
        public void DeliveryRewardCalculator_RainXWindshield_Adds15PercentTipOnlyWhenRaining()
        {
            DeliveryOrder order = CreateTestOrder(basePayout: 20f, maxTip: 10f, timeLimit: 60f);
            DeliveryResult clearResult = DeliveryRewardCalculator.Calculate(
                order, false, 0f, 30f, 0, 0.05f, 0m, false, 0,
                new DeliveryRewardModifiers(rainXTipBonusPercent: 15f, isRaining: false));

            DeliveryResult rainResult = DeliveryRewardCalculator.Calculate(
                order, false, 0f, 30f, 0, 0.05f, 0m, false, 0,
                new DeliveryRewardModifiers(rainXTipBonusPercent: 15f, isRaining: true));

            Assert.AreEqual(10.00m, clearResult.TimeTip);
            Assert.AreEqual(11.50m, rainResult.TimeTip);
        }

        [Test]
        public void DeliveryRewardCalculator_ThermalHotBag_BoostsTipAndAddsCollisionFine()
        {
            DeliveryOrder order = CreateTestOrder(basePayout: 20f, maxTip: 10f, timeLimit: 60f);
            DeliveryResult result = DeliveryRewardCalculator.Calculate(
                order, false, 0f, 30f, lostHp: 40, damagePenaltyPerHp: 0.05f, missedTurnPenalty: 0m,
                isQuotaMet: false, overtimeBonusPercent: 0,
                perkModifiers: new DeliveryRewardModifiers(
                    thermalHotBagTipBonusPercent: 50f,
                    thermalHotBagFinePerCollision: 2f,
                    unabsorbedCollisionCount: 2));

            Assert.AreEqual(15.00m, result.TimeTip);
            Assert.AreEqual(6.00m, result.DamagePenalty); // (40 * 0.05 = 2.00) + (2 * 2.00 = 4.00)
            Assert.AreEqual(29.00m, result.NetEarnings);
        }

        [Test]
        public void DeliveryRewardCalculator_VipExpress_DoublesTipOnlyAbove35PercentRemainingTime()
        {
            DeliveryOrder order = CreateTestOrder(basePayout: 20f, maxTip: 10f, timeLimit: 60f);
            // 30s elapsed on 60s limit => 50% left (> 35%) -> 2x tip
            DeliveryResult fastResult = DeliveryRewardCalculator.Calculate(
                order, false, 0f, 30f, 0, 0.05f, 0m, false, 0,
                new DeliveryRewardModifiers(vipExpressThresholdPercent: 35f, vipExpressTipMultiplier: 2f));

            // 40s elapsed on 60s limit => 33.3% left (<= 35%) -> normal tip
            DeliveryResult slowResult = DeliveryRewardCalculator.Calculate(
                order, false, 0f, 40f, 0, 0.05f, 0m, false, 0,
                new DeliveryRewardModifiers(vipExpressThresholdPercent: 35f, vipExpressTipMultiplier: 2f));

            Assert.AreEqual(20.00m, fastResult.TimeTip);
            Assert.AreEqual(10.00m, slowResult.TimeTip);
        }

        [Test]
        public void VehicleHealth_BumperArmorAndReinforcedFrame_BehaveCorrectly()
        {
            var go = new GameObject("TestVehiclePerkHealth");
            var health = go.AddComponent<VehicleHealth>();
            try
            {
                health.ResetHealth();
                int baseMax = health.MaxHealth;

                // Reinforced Frame Lv 1: +15 MaxHP and +20 heal
                health.SetBonusMaxHealth(15);
                Assert.AreEqual(baseMax + 15, health.MaxHealth);

                // Bumper Armor Lv 2: 2 shields per delivery
                health.SetPerkShieldCapacity(2);
                Assert.AreEqual(2, health.RemainingDeliveryShields);

                // First two hits absorbed with 0 HP lost and 0 unabsorbed collisions
                Assert.AreEqual(VehicleHealth.CollisionDamageOutcome.AbsorbedByShield, health.TryApplyCollisionDamage(40));
                Assert.AreEqual(VehicleHealth.CollisionDamageOutcome.AbsorbedByShield, health.TryApplyCollisionDamage(40));
                Assert.AreEqual(baseMax, health.CurrentHealth);
                Assert.AreEqual(0, health.UnabsorbedCollisionsThisDelivery);
                Assert.AreEqual(0, health.RemainingDeliveryShields);

                // Third hit deals damage and increments unabsorbed collisions
                Assert.AreEqual(VehicleHealth.CollisionDamageOutcome.Damaged, health.TryApplyCollisionDamage(30));
                Assert.AreEqual(baseMax - 30, health.CurrentHealth);
                Assert.AreEqual(1, health.UnabsorbedCollisionsThisDelivery);

                // Heal +20 HP (Reinforced Frame instant heal)
                health.Heal(20);
                Assert.AreEqual(baseMax - 10, health.CurrentHealth);

                // Reset restores shields and clears collision count
                health.ResetHealth();
                Assert.AreEqual(2, health.RemainingDeliveryShields);
                Assert.AreEqual(0, health.UnabsorbedCollisionsThisDelivery);
                Assert.AreEqual(baseMax + 15, health.CurrentHealth);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
