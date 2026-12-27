using System;
using CnoEvil.Config;
using CnoEvil.Core;
using UnityEngine;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>Doppler notch, clutter background and the clutter that stays in the target filter.</summary>
    public class DopplerClutterTests
    {
        private const float Notch = 20.0f;
        private const float SidelobeDb = -35.0f;

        public DopplerClutterTests()
        {
            ConfigFixture.Ensure();
        }

        // Target 20 km north of the radar. radial: speed away from the radar (m/s), the rest of the speed is across.
        private static DopplerResult Run(float radial, float elevationDeg, float agl, float ecm = 0.0f, bool herm = false,
            bool ship = false, Vector3 radarVel = default(Vector3))
        {
            float e = elevationDeg * (float)Math.PI / 180.0f;
            Vector3 los = new Vector3(0.0f, (float)Math.Sin(e), (float)Math.Cos(e));
            Vector3 vel = los * radial + new Vector3(200.0f, 0.0f, 0.0f);
            return DopplerClutterProcessor.ProcessDopplerAndClutter(Vector3.zero, radarVel, los * 20000.0f, vel, Notch, herm, ecm, agl, ship);
        }

        [Theory]
        [InlineData(0.0f, true)]
        [InlineData(19.9f, true)]
        [InlineData(-19.9f, true)]
        [InlineData(20.1f, false)]
        [InlineData(-20.1f, false)]
        public void Notch_UsesTheGroundRadialSpeed(float radial, bool rejected)
        {
            Assert.Equal(rejected, Run(radial, -3.0f, 1000.0f).TrackRejectedByNotch);
            // The speed of the radar does not move the notch
            Assert.Equal(rejected, Run(radial, -3.0f, 1000.0f, radarVel: new Vector3(0.0f, 0.0f, 300.0f)).TrackRejectedByNotch);
        }

        [Theory]
        [InlineData(5.0f, 119.0f, true)]
        [InlineData(5.0f, 121.0f, false)]
        [InlineData(1.4f, 299.0f, true)]
        [InlineData(1.6f, 299.0f, false)]
        [InlineData(1.4f, 301.0f, false)]
        [InlineData(-0.1f, 1000.0f, false)]
        [InlineData(-0.3f, 1000.0f, true)]
        public void ClutterBackground_Limits(float elevationDeg, float agl, bool background)
        {
            DopplerResult d = Run(0.0f, elevationDeg, agl);
            Assert.Equal(background, d.HasClutterBackground);
            Assert.Equal(background, d.TrackRejectedByNotch);
        }

        /// <summary>
        /// A-025: from 10 km the horizon is 2.8 deg below the horizontal; above it only the sky is behind the target.
        /// Radar height 0 (unknown or on the ground) keeps the fixed limit.
        /// </summary>
        [Theory]
        [InlineData(-1.0f, 10000.0f, false)]
        [InlineData(-2.6f, 10000.0f, false)]
        [InlineData(-2.8f, 10000.0f, true)]
        [InlineData(-4.0f, 10000.0f, true)]
        [InlineData(-1.0f, 1000.0f, true)]
        [InlineData(-0.1f, 0.0f, false)]
        [InlineData(-0.3f, 0.0f, true)]
        public void LookDown_StartsAtTheHorizonOfTheRadar(float elevationDeg, float radarHeight, bool background)
        {
            float e = elevationDeg * (float)Math.PI / 180.0f;
            Vector3 los = new Vector3(0.0f, (float)Math.Sin(e), (float)Math.Cos(e));
            DopplerResult d = DopplerClutterProcessor.ProcessDopplerAndClutter(Vector3.zero, Vector3.zero, los * 20000.0f,
                new Vector3(200.0f, 0.0f, 0.0f), Notch, false, 0.0f, 5000.0f, false, radarHeight);
            Assert.Equal(background, d.IsLookingDown);
            Assert.Equal(background, d.TrackRejectedByNotch);
        }

        [Fact]
        public void LowTargetBelowAHighRadar_StaysInTheClutter()
        {
            DopplerResult d = DopplerClutterProcessor.ProcessDopplerAndClutter(Vector3.zero, Vector3.zero, new Vector3(0.0f, 0.0f, 20000.0f),
                new Vector3(200.0f, 0.0f, 0.0f), Notch, false, 0.0f, 100.0f, false, 10000.0f);
            Assert.True(d.TrackRejectedByNotch);
        }

        [Fact]
        public void Ecm_WidensTheNotch_AndRejectsAgainstTheSky()
        {
            float edge = Notch * (1.0f + CnoEvilConfig.ECMNotchWidening.Value);
            Assert.True(Run(edge - 0.5f, 10.0f, 5000.0f, ecm: 1.0f).TrackRejectedByNotch);
            Assert.False(Run(edge + 0.5f, 10.0f, 5000.0f, ecm: 1.0f).TrackRejectedByNotch);
            Assert.False(Run(0.0f, 10.0f, 5000.0f).TrackRejectedByNotch);
        }

        [Fact]
        public void HelicopterInTheNotch_KeepsOnlyTheRotorFlash()
        {
            DopplerResult d = Run(0.0f, -3.0f, 50.0f, herm: true);
            Assert.False(d.TrackRejectedByNotch);
            Assert.Equal(0.5f, DopplerClutterProcessor.FilteredTargetRcs(ref d, 3.0f, 0.5f));
            DopplerResult sky = Run(0.0f, 10.0f, 5000.0f, herm: true);
            Assert.Equal(3.0f, DopplerClutterProcessor.FilteredTargetRcs(ref sky, 3.0f, 0.5f));
        }

        [Fact]
        public void Ship_IsNeverRejected_AndHasTheFullClutter()
        {
            DopplerResult d = Run(0.0f, -3.0f, 5.0f, ship: true);
            Assert.False(d.TrackRejectedByNotch);
            Assert.Equal(1.0f, DopplerClutterProcessor.ClutterDopplerSuppression(ref d, SidelobeDb));
        }

        [Fact]
        public void Suppression_HasNoStep_AtTheNotchAndAtTheEdge()
        {
            // Fast radar behind an opening target: the target is in the sidelobe band
            Vector3 radarVel = new Vector3(0.0f, 0.0f, 250.0f);
            float edge = Notch * CnoEvilConfig.EffectiveNotchClutterEdgeFactor;
            Assert.True(StepDb(Notch, radarVel) < 0.5f);
            Assert.True(StepDb(edge, radarVel) < 0.5f);
        }

        private static float StepDb(float speed, Vector3 radarVel)
        {
            DopplerResult a = Run(speed - 0.05f, -3.0f, 1000.0f, radarVel: radarVel);
            DopplerResult b = Run(speed + 0.05f, -3.0f, 1000.0f, radarVel: radarVel);
            float sa = DopplerClutterProcessor.ClutterDopplerSuppression(ref a, SidelobeDb);
            float sb = DopplerClutterProcessor.ClutterDopplerSuppression(ref b, SidelobeDb);
            return (float)Math.Abs(10.0 * Math.Log10(sa / sb));
        }

        [Fact]
        public void TailChase_HasSidelobeClutter_OnlyForAMovingRadar()
        {
            Vector3 fighter = new Vector3(0.0f, 0.0f, 250.0f);
            DopplerResult moving = Run(200.0f, -3.0f, 1000.0f, radarVel: fighter);
            DopplerResult still = Run(200.0f, -3.0f, 1000.0f);
            DopplerResult headOn = Run(-200.0f, -3.0f, 1000.0f, radarVel: fighter);
            Assert.Equal(Math.Pow(10.0, SidelobeDb * 0.1), DopplerClutterProcessor.ClutterDopplerSuppression(ref moving, SidelobeDb), 6);
            Assert.Equal(0.0f, DopplerClutterProcessor.ClutterDopplerSuppression(ref still, SidelobeDb));
            Assert.Equal(0.0f, DopplerClutterProcessor.ClutterDopplerSuppression(ref headOn, SidelobeDb));
        }

        [Fact]
        public void ClutterRcs_HasNoStep_WhereTheBeamCrossesTheHorizontal()
        {
            RadarSpecs s = RadarSpecs.CreateStandard4thGen();
            float range;
            float below = RadarPhysics.CalculateClutterRcs(20000.0f, -0.01f, 100.0f, 50.0f, s.AntennaGainLinear, s.BandwidthHz, out range);
            float above = RadarPhysics.CalculateClutterRcs(20000.0f, 0.01f, 100.0f, 50.0f, s.AntennaGainLinear, s.BandwidthHz, out range);
            Assert.True(Math.Abs(10.0 * Math.Log10(below / above)) < 1.0);
        }
    }
}
