using CnoEvil.Core;
using Xunit;

namespace CnoEvil.Tests
{
    public class EcmChargeBudgetTests
    {
        [Fact]
        public void StandardAircraft_DrainsInJamDurationAndThrottlesRefill()
        {
            const float maxCharge = 400.0f;
            const float dt = 0.02f;
            const float jamDuration = 12.0f;
            const float rechargeTime = 30.0f;

            // Active jamming from full charge: vanilla drew 50 kW * dt = 1 kJ -> charge = 399;
            // mod replaces vanilla drain with 400 / 12 * 0.02 = 0.6667 kJ (plus no refill above max)
            float afterJam = EcmChargeBudget.ComputeTickCharge(
                charge: 399.0f,
                chargeBefore: 400.0f,
                drawnBefore: 50.0f,
                maxCharge: maxCharge,
                extraCapacitance: 0.0f,
                jammerRate: 50.0f,
                jammerEnergy: 50.0f * dt,
                jammerTime: dt,
                hasHeavyUser: false,
                dt: dt,
                jamDurationS: jamDuration,
                rechargeTimeS: rechargeTime);
            Assert.Equal(400.0f - (400.0f / 12.0f) * dt, afterJam, 3);

            // Recharging while not jamming: vanilla gained +4 kJ in one tick, throttled to 400 / 30 * 0.02 = 0.2667 kJ
            float afterRefill = EcmChargeBudget.ComputeTickCharge(
                charge: 204.0f,
                chargeBefore: 200.0f,
                drawnBefore: 0.0f,
                maxCharge: maxCharge,
                extraCapacitance: 0.0f,
                jammerRate: 0.0f,
                jammerEnergy: 0.0f,
                jammerTime: 0.0f,
                hasHeavyUser: false,
                dt: dt,
                jamDurationS: jamDuration,
                rechargeTimeS: rechargeTime);
            Assert.Equal(200.0f + (400.0f / 30.0f) * dt, afterRefill, 3);
        }

        [Fact]
        public void HeavyPowerAircraft_WithExtraCapacitance_DoesNotClampToBaseMaxCharge()
        {
            // Mercator with 1.1 MW Laser + Power Module (~20 MJ total, ~400 kJ base maxCharge)
            const float maxCharge = 400.0f;
            const float extraCap = 19600.0f;
            const float dt = 0.02f;
            const float vanillaJamPower = 50.0f; // kW (> base 400/12 = 33.3 kW)
            float jammerEnergy = vanillaJamPower * dt;

            float afterJam = EcmChargeBudget.ComputeTickCharge(
                charge: 19950.0f - jammerEnergy,
                chargeBefore: 19950.0f,
                drawnBefore: vanillaJamPower,
                maxCharge: maxCharge,
                extraCapacitance: extraCap,
                jammerRate: vanillaJamPower,
                jammerEnergy: jammerEnergy,
                jammerTime: dt,
                hasHeavyUser: true,
                dt: dt,
                jamDurationS: 12.0f,
                rechargeTimeS: 30.0f);

            // Must NOT drop to 400 kJ; only loses max(vanillaJamPower, maxCharge/12) * dt = 1 kJ
            Assert.Equal(19950.0f - jammerEnergy, afterJam, 3);
        }

        [Fact]
        public void HeavyPowerAircraft_AddingSecondPowerModule_DoesNotIncreaseEcmDrain()
        {
            const float maxCharge = 400.0f;
            const float dt = 0.02f;
            const float vanillaJamPower = 20.0f; // kW (< base 400/12 = 33.33 kW)
            float jammerEnergy = vanillaJamPower * dt;

            float oneModuleStart = 20000.0f;
            float oneModuleAfter = EcmChargeBudget.ComputeTickCharge(
                charge: oneModuleStart - jammerEnergy,
                chargeBefore: oneModuleStart,
                drawnBefore: vanillaJamPower,
                maxCharge: maxCharge,
                extraCapacitance: 19600.0f,
                jammerRate: vanillaJamPower,
                jammerEnergy: jammerEnergy,
                jammerTime: dt,
                hasHeavyUser: true,
                dt: dt,
                jamDurationS: 12.0f,
                rechargeTimeS: 30.0f);

            float twoModulesStart = 39600.0f;
            float twoModulesAfter = EcmChargeBudget.ComputeTickCharge(
                charge: twoModulesStart - jammerEnergy,
                chargeBefore: twoModulesStart,
                drawnBefore: vanillaJamPower,
                maxCharge: maxCharge,
                extraCapacitance: 39200.0f,
                jammerRate: vanillaJamPower,
                jammerEnergy: jammerEnergy,
                jammerTime: dt,
                hasHeavyUser: true,
                dt: dt,
                jamDurationS: 12.0f,
                rechargeTimeS: 30.0f);

            float drainOne = oneModuleStart - oneModuleAfter;
            float drainTwo = twoModulesStart - twoModulesAfter;
            float expectedDrain = (maxCharge / 12.0f) * dt;

            Assert.Equal(expectedDrain, drainOne, 2);
            Assert.Equal(drainOne, drainTwo, 2);
        }

        [Fact]
        public void HeavyPowerAircraft_PowerModuleWithoutLaser_KeepsVanillaRefill()
        {
            // Mercator with AESA radar + 1 power module (no Laser): generator refill must stay unthrottled
            const float dt = 0.02f;
            float afterRefill = EcmChargeBudget.ComputeTickCharge(
                charge: 10020.0f,
                chargeBefore: 10000.0f,
                drawnBefore: 300.0f,
                maxCharge: 400.0f,
                extraCapacitance: 19600.0f,
                jammerRate: 0.0f,
                jammerEnergy: 0.0f,
                jammerTime: 0.0f,
                hasHeavyUser: true,
                dt: dt,
                jamDurationS: 12.0f,
                rechargeTimeS: 30.0f);

            Assert.Equal(10020.0f, afterRefill, 3);
        }

        /// <summary>A-053: two ECM pods (left and right pylon) both report the time of the tick.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TwoJammers_EmptyTheSupplyInTheSameTimeAsOne(bool heavyUser)
        {
            const float dt = 0.02f;
            const float podPower = 1.0f; // kW, below the base drain
            System.Func<int, float> after = jammers => EcmChargeBudget.ComputeTickCharge(
                charge: 200.0f - jammers * podPower * dt,
                chargeBefore: 200.0f,
                drawnBefore: jammers * podPower,
                maxCharge: 250.0f,
                extraCapacitance: 60.0f,
                jammerRate: jammers * podPower,
                jammerEnergy: jammers * podPower * dt,
                jammerTime: jammers * dt,
                hasHeavyUser: heavyUser,
                dt: dt,
                jamDurationS: 12.0f,
                rechargeTimeS: 30.0f);
            Assert.Equal(200.0f - (heavyUser ? 250.0f : 310.0f) / 12.0f * dt, after(1), 3);
            Assert.Equal(after(1), after(2), 3);
        }
    }
}
