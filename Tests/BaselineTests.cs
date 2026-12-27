using System;
using System.Collections.Generic;
using CnoEvil.Config;
using CnoEvil.Core;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>
    /// The test base of the audit: config overrides, the vanilla data table and the loss causes of the seeker log.
    /// </summary>
    [Collection(ConfigFixture.Exclusive)]
    public class BaselineTests
    {
        [Fact]
        public void ConfigOverride_RestoresTheValues()
        {
            ConfigFixture.Ensure();
            float snr = CnoEvilConfig.MinSNR_dB.Value;
            bool hoj = CnoEvilConfig.HOJEnabled.Value;
            using (ConfigFixture.Override())
            {
                CnoEvilConfig.MinSNR_dB.Value = snr + 3.0f;
                CnoEvilConfig.HOJEnabled.Value = !hoj;
                Assert.Equal(snr + 3.0f, CnoEvilConfig.MinSNR_dB.Value);
            }
            Assert.Equal(snr, CnoEvilConfig.MinSNR_dB.Value);
            Assert.Equal(hoj, CnoEvilConfig.HOJEnabled.Value);
        }

        [Fact]
        public void VanillaRadars_KeepTheirRangeAfterCalibration()
        {
            ConfigFixture.Ensure();
            Assert.Equal(20, VanillaData.Radars.Count);
            foreach (KeyValuePair<string, VanillaData.RadarData> pair in VanillaData.Radars)
            {
                float range = RadarSpecs.GetVanillaReferenceRange(pair.Value.MaxRange, pair.Value.MinSignal);
                RadarSpecs specs = RadarSpecs.CreateFromVanilla(pair.Value.MaxRange, pair.Value.MinSignal);
                float echo = RadarPhysics.CalculateEchoPower(range, 1.0f, ref specs) / CnoEvilConfig.RadarPowerFactor;
                float noise = RadarPhysics.CalculateThermalNoiseFloor(specs.BandwidthHz, specs.NoiseFigureLinear);
                float snr = RadarPhysics.CalculateSNRdB(echo, noise, 0.0f, 0.0f);
                Assert.True(Math.Abs(snr - RadarSpecs.CalibrationSNR_dB) < 0.05f, pair.Key + ": " + snr + " dB at " + range + " m");
            }
        }

        [Fact]
        public void VanillaData_IsComplete()
        {
            Assert.Equal(3, VanillaData.ArhMissiles.Count);
            Assert.Equal(2, VanillaData.SarhMissiles.Count);
            Assert.Equal(16, VanillaData.AircraftRadarSize.Count);
            Assert.Equal(44, VanillaData.MunitionRadarSize.Count);
            Assert.All(VanillaData.MunitionRadarSize.Values, rcs => Assert.True(rcs > 0.0f));
        }

        [Fact]
        public void SeekerLoss_EachCauseHasItsOwnText()
        {
            HashSet<string> texts = new HashSet<string>();
            foreach (SeekerLoss loss in Enum.GetValues(typeof(SeekerLoss)))
            {
                Assert.True(texts.Add(SeekerReturnLog.Text(loss)), loss + " has the text of another cause");
            }
        }

        [Fact]
        public void SeekerReturnLog_ReportsEachChangeOnce_AfterTheFirstReturn()
        {
            SeekerReturnLog log = new SeekerReturnLog();
            log.Report(SeekerLoss.SeekerOff);
            Assert.False(log.TakeChange());          // midcourse
            log.Report(SeekerLoss.None);
            Assert.False(log.TakeChange());          // first return: the lock line reports it
            log.Report(SeekerLoss.Notch);
            Assert.True(log.TakeChange());
            log.Report(SeekerLoss.Notch);
            Assert.False(log.TakeChange());
            log.Report(SeekerLoss.PathBlocked);
            Assert.True(log.TakeChange());
            log.Report(SeekerLoss.None);
            Assert.True(log.TakeChange());
        }
    }
}
