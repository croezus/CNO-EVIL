using System;
using CnoEvil.Config;
using CnoEvil.Core;
using Xunit;

namespace CnoEvil.Tests
{
    public class RadarPhysicsTests
    {
        public RadarPhysicsTests()
        {
            ConfigFixture.Ensure();
        }

        // Specs without atmospheric loss, so the pure radar equation is tested
        private static RadarSpecs Fighter()
        {
            RadarSpecs specs = RadarSpecs.CreateStandard4thGen();
            specs.AttrCoeff_dB_per_km = 0.0f;
            return specs;
        }

        private static double Db(double ratio)
        {
            return 10.0 * Math.Log10(ratio);
        }

        [Fact]
        public void EchoPower_FallsBy12dB_WhenRangeDoubles()
        {
            RadarSpecs specs = Fighter();
            float near = RadarPhysics.CalculateEchoPower(20000.0f, 1.0f, ref specs);
            float far = RadarPhysics.CalculateEchoPower(40000.0f, 1.0f, ref specs);
            Assert.Equal(-12.04, Db(far / near), 2);
        }

        [Fact]
        public void EchoPower_IsProportionalToRcs()
        {
            RadarSpecs specs = Fighter();
            float small = RadarPhysics.CalculateEchoPower(30000.0f, 1.0f, ref specs);
            float big = RadarPhysics.CalculateEchoPower(30000.0f, 10.0f, ref specs);
            Assert.Equal(10.0, Db(big / small), 3);
        }

        [Fact]
        public void CalibrateToRange_GivesCalibrationSnrOnOneSquareMetre()
        {
            RadarSpecs specs = Fighter();
            const float reference = 74000.0f;
            RadarSpecs.CalibrateToRange(ref specs, reference);

            float noise = RadarPhysics.CalculateThermalNoiseFloor(specs.BandwidthHz, specs.NoiseFigureLinear);
            float echo = RadarPhysics.CalculateEchoPower(reference, 1.0f, ref specs) / CnoEvilConfig.RadarPowerFactor;
            float snr = RadarPhysics.CalculateSNRdB(echo, noise, 0.0f, 0.0f);
            Assert.Equal(RadarSpecs.CalibrationSNR_dB, snr, 2);
        }

        [Fact]
        public void Snr_IsMinus50_WithoutEcho()
        {
            Assert.Equal(-50.0f, RadarPhysics.CalculateSNRdB(0.0f, 1e-14f, 0.0f, 0.0f));
        }

        [Fact]
        public void Snr_DropsBy3dB_WhenInterferenceDoubles()
        {
            float clean = RadarPhysics.CalculateSNRdB(1e-12f, 1e-14f, 0.0f, 0.0f);
            float jammed = RadarPhysics.CalculateSNRdB(1e-12f, 1e-14f, 0.0f, 1e-14f);
            Assert.Equal(-3.01, jammed - clean, 2);
        }

        [Fact]
        public void BurnThroughRange_MatchesEchoToJammerRatio()
        {
            // At the burn-through range the echo over the jamming power (divided by K) is the SNR threshold
            RadarSpecs radar = Fighter();
            RadarSpecs.CalibrateToRange(ref radar, 74000.0f);
            JammerSpecs jammer = JammerSpecs.CreateStandardPod();
            const float rcs = 5.0f;
            const float thresholdDb = 10.0f;
            float k = ElectronicWarfare.BurnThroughRatio;

            float rBurn = ElectronicWarfare.CalculateBurnThroughRange(rcs, thresholdDb, ref jammer, ref radar, k);
            float echo = RadarPhysics.CalculateEchoPower(rBurn, rcs, ref radar);
            float jam = ElectronicWarfare.CalculateJammerPowerAtReceiver(rBurn, ref jammer, ref radar) / k;
            Assert.Equal(thresholdDb, Db(echo / jam), 1);
        }

        [Fact]
        public void JammerPower_FallsBy6dB_WhenRangeDoubles()
        {
            RadarSpecs radar = Fighter();
            JammerSpecs jammer = JammerSpecs.CreateStandardPod();
            float near = ElectronicWarfare.CalculateJammerPowerAtReceiver(20000.0f, ref jammer, ref radar);
            float far = ElectronicWarfare.CalculateJammerPowerAtReceiver(40000.0f, ref jammer, ref radar);
            Assert.Equal(-6.02, Db(far / near), 2);
        }

        [Fact]
        public void SeaClutter_IsWeakerThanLandClutter()
        {
            RadarSpecs specs = Fighter();
            float land = RadarPhysics.CalculateClutterPower(30000.0f, -5.0f, 5000.0f, 100.0f, ref specs, false);
            float sea = RadarPhysics.CalculateClutterPower(30000.0f, -5.0f, 5000.0f, 100.0f, ref specs, true);
            Assert.True(land > 0.0f);
            Assert.True(sea < land);
        }

        [Fact]
        public void AtmosphericLoss_IsOne_WithoutAttenuation()
        {
            Assert.Equal(1.0f, RadarPhysics.CalculateAtmosphericLossLinear(100000.0f, 0.0f));
        }

        [Theory]
        [InlineData(0.005f, true)]
        [InlineData(0.02f, true)]
        [InlineData(0.08f, false)]
        [InlineData(0.0f, false)]
        public void StealthClass_UsesThreshold(float radarSize, bool stealth)
        {
            Assert.Equal(stealth, AspectRCSProfile.IsStealthAirframe(radarSize));
        }

        [Fact]
        public void StealthWeight_BlendsFromOneToZero()
        {
            Assert.Equal(1.0f, AspectRCSProfile.StealthWeight(AspectRCSProfile.StealthBlendLowRcs));
            Assert.Equal(0.0f, AspectRCSProfile.StealthWeight(AspectRCSProfile.StealthBlendHighRcs));
            Assert.Equal(0.5f, AspectRCSProfile.StealthWeight(AspectRCSProfile.StealthRcsThreshold), 2);
        }
    }
}
