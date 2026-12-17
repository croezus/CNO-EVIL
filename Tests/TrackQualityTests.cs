using System;
using CnoEvil.Config;
using CnoEvil.Core;
using Xunit;

namespace CnoEvil.Tests
{
    public class TrackQualityTests
    {
        public TrackQualityTests()
        {
            ConfigFixture.Ensure();
        }

        [Fact]
        public void Cep_AtFullQuality_IsCepMin()
        {
            Assert.Equal(CnoEvilConfig.CepMin_m.Value, TrackUncertaintyCalculator.CalculateCep(1.0f, 50000.0f), 3);
        }

        [Fact]
        public void Cep_DecreasesWithQuality()
        {
            float previous = float.MaxValue;
            for (int i = 0; i <= 10; i++)
            {
                float cep = TrackUncertaintyCalculator.CalculateCep(i * 0.1f, 40000.0f);
                Assert.True(cep <= previous, string.Format("CEP grew at Q {0}", i * 0.1f));
                previous = cep;
            }
        }

        [Fact]
        public void Cep_GrowsWithDistance()
        {
            float near = TrackUncertaintyCalculator.CalculateCep(0.5f, 5000.0f);
            float far = TrackUncertaintyCalculator.CalculateCep(0.5f, 60000.0f);
            Assert.True(far >= near);
        }

        [Theory]
        [InlineData(100.0f)]
        [InlineData(300.0f)]
        [InlineData(1000.0f)]
        public void QualityFromFixError_IsInverseOfCepQualityTerm(float sigma)
        {
            // The Q term of the CEP (distance 0) at the Q of a fix is the CEP of that fix: 1.1774 sigma
            float q = TrackUncertaintyCalculator.QualityFromFixError(sigma);
            float cep = TrackUncertaintyCalculator.CalculateCep(q, 0.0f);
            float expected = Math.Max(CnoEvilConfig.CepMin_m.Value, sigma * 1.17741f);
            Assert.Equal(expected, cep, 0);
        }

        [Fact]
        public void HitProbability_IsHalf_AtOneCep()
        {
            Assert.Equal(0.5f, TrackUncertaintyCalculator.HitProbability(40.0f, 40.0f), 4);
        }

        [Fact]
        public void HitProbability_Limits()
        {
            Assert.Equal(0.0f, TrackUncertaintyCalculator.HitProbability(0.0f, 40.0f));
            Assert.Equal(1.0f, TrackUncertaintyCalculator.HitProbability(float.PositiveInfinity, 40.0f));
            Assert.Equal(1.0f, TrackUncertaintyCalculator.HitProbability(10.0f, 0.0f));
        }
    }
}
