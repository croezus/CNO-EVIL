using System;
using CnoEvil.Config;
using CnoEvil.Core;
using UnityEngine;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>Surface reflection (ADR-71): X band, sea level 0.</summary>
    public class MultipathTests
    {
        private const float Lambda = 0.03155f;
        private const float Gain = 1400.0f;

        public MultipathTests()
        {
            ConfigFixture.Ensure();
        }

        private static double TwoWay(float antenna, float target, float range)
        {
            double f2 = RadarPhysics.MultipathPowerFactor(new Vector3(0.0f, antenna, 0.0f), new Vector3(range, target, 0.0f), target, Lambda, Gain);
            return f2 * f2;
        }

        private static double Db(double x)
        {
            return 10.0 * Math.Log10(x);
        }

        [Theory]
        [InlineData(10000.0f, 7.0)]
        [InlineData(15000.0f, -6.0)]
        [InlineData(18000.0f, -17.0)]
        [InlineData(20000.0f, -27.0)]
        public void SeaSkimmer_MatchesTheDocumentedLoss(float range, double expectedDb)
        {
            Assert.InRange(Db(TwoWay(20.0f, 3.0f, range)), expectedDb - 1.0, expectedDb + 1.0);
        }

        [Fact]
        public void Factor_StaysBetweenZeroAndFour()
        {
            for (float range = 500.0f; range < 60000.0f; range += 137.0f)
            {
                double f2 = Math.Sqrt(TwoWay(20.0f, 30.0f, range));
                Assert.InRange(f2, 0.0, 4.0);
            }
        }

        [Fact]
        public void HighTarget_IsNotAffected()
        {
            Assert.InRange(Db(TwoWay(20.0f, 5000.0f, 40000.0f)), -0.1, 0.1);
        }

        [Fact]
        public void LowTarget_HasNoStep_AtHalfAMetre()
        {
            double above = Db(TwoWay(20.0f, 0.55f, 8000.0f));
            double below = Db(TwoWay(20.0f, 0.45f, 8000.0f));
            Assert.True(above < -10.0);
            Assert.InRange(below - above, -3.0, 3.0);
        }

        [Fact]
        public void EchoOfASmallTarget_KeepsTheFullLoss()
        {
            // 0.01 m2 (nose of a sea-skimming missile) with 27 dB of loss is below the RCS floor of the radar equation
            RadarSpecs specs = RadarSpecs.CreateTacticalSAMRadar();
            float loss = (float)Math.Pow(10.0, -2.7);
            float free = RadarSignalModel.TargetEchoPower(20000.0f, 0.01f, 1.0f, ref specs);
            float low = RadarSignalModel.TargetEchoPower(20000.0f, 0.01f, loss, ref specs);
            Assert.Equal(-27.0, Db(low / free), 1);
        }
    }
}
