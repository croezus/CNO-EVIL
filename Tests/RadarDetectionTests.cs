using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CnoEvil.Config;
using CnoEvil.Core;
using Mono.Cecil;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>Detection range, radar horizon, the scan decision and the sources of the radar motion data.</summary>
    public class RadarDetectionTests
    {
        public RadarDetectionTests()
        {
            ConfigFixture.Ensure();
        }

        private static float Snr(float range, float rcs, ref RadarSpecs specs)
        {
            float noise = RadarPhysics.CalculateThermalNoiseFloor(specs.BandwidthHz, specs.NoiseFigureLinear);
            return RadarPhysics.CalculateSNRdB(RadarPhysics.CalculateEchoPower(range, rcs, ref specs), noise, 0.0f, 0.0f);
        }

        [Theory]
        [InlineData(RadarTemplate.Seeker, 20.0f)]
        [InlineData(RadarTemplate.Helicopter, 35.0f)]
        [InlineData(RadarTemplate.Fighter4thGen, 80.0f)]
        [InlineData(RadarTemplate.Fighter5thGenAESA, 100.0f)]
        [InlineData(RadarTemplate.NavalCBand, 120.0f)]
        [InlineData(RadarTemplate.HeavySBand, 100.0f)]
        [InlineData(RadarTemplate.TacticalXBand, 50.0f)]
        public void Template_HasItsStatedRange(RadarTemplate template, float km)
        {
            RadarSpecs specs = RadarSpecs.CreateTemplate(template);
            Assert.InRange(Snr(km * 1000.0f, 1.0f, ref specs), 9.0f, 11.0f);
        }

        [Fact]
        public void Range_FollowsTheFourthRootOfTheRcs()
        {
            RadarSpecs specs = RadarSpecs.CreateStandard4thGen();
            specs.AttrCoeff_dB_per_km = 0.0f;
            Assert.Equal(Snr(80000.0f, 1.0f, ref specs), Snr(40000.0f, 0.0625f, ref specs), 2);
        }

        [Theory]
        [InlineData(20.0f, 3.0f)]
        [InlineData(100.0f, 100.0f)]
        [InlineData(10000.0f, 50.0f)]
        public void SeaHorizon_IsTheFourThirdsFormula(float hA, float hB)
        {
            double limit = Math.Sqrt(RadarPhysics.TwoEffectiveRadius * hA) + Math.Sqrt(RadarPhysics.TwoEffectiveRadius * hB);
            float near = (float)(limit * 0.995);
            float far = (float)(limit * 1.005);
            Assert.False(RadarPhysics.IsBelowSeaHorizon(hA, hB, near * near));
            Assert.True(RadarPhysics.IsBelowSeaHorizon(hA, hB, far * far));
            Assert.True(RadarPhysics.IsBelowSeaHorizon(hB, hA, far * far));
        }

        [Theory]
        [InlineData(true, 3.0f, 3.2f, 3.0f)]
        [InlineData(true, 80.0f, 50.0f, 50.0f)]
        [InlineData(false, 0.0f, 12.0f, 12.0f)]
        [InlineData(false, 0.0f, -1.0f, 0.0f)]
        public void MissileHeight_IsAboveTheTerrainOrTheSea(bool hit, float distance, float aboveSea, float expected)
        {
            Assert.Equal(expected, RadarHeight.FromSurface(hit, distance, aboveSea));
        }

        [Fact]
        public void ScanDecision_IsTheSameWithTheDebugTelemetry()
        {
            for (int bits = 0; bits < 16; bits++)
            {
                bool valid = (bits & 1) != 0, held = (bits & 2) != 0, masked = (bits & 4) != 0, decoy = (bits & 8) != 0;
                Assert.Equal(Decide(false, valid, held, masked, decoy), Decide(true, valid, held, masked, decoy));
            }
        }

        // The order of Radar_CanSeeRadarReturn_Patch. A capture needs a clear path and a valid or held track.
        private static bool Decide(bool telemetry, bool valid, bool held, bool masked, bool decoy)
        {
            if (RadarSignalModel.StopsBeforePath(telemetry, held, valid)) return false;
            bool captured = decoy && !masked && (valid || held);
            return RadarSignalModel.IsDetected(valid, masked, captured);
        }

        /// <summary>
        /// TargetDetector.GetVelocity is zero for a radar without a body part (nose radars of Fighter1, Multirole1,
        /// Darkreach and EW1, Radome1), and Missile.radarAlt stays at 1000 m for most seeker classes.
        /// The mod reads both only through its helpers.
        /// </summary>
        [Theory]
        [InlineData("TargetDetector", "GetVelocity", "RadarPhysics")]
        [InlineData("Unit", "radarAlt", "RadarHeight")]
        public void RadarCode_ReadsMotionDataThroughTheHelper(string type, string member, string helper)
        {
            string[] scope = { "RadarPhysics", "RadarSignalModel", "RadarHeight", "RadarEmcon", "Radar_CanSeeRadarReturn_Patch",
                "ARHSeeker_GetRadarReturn_Patch", "SARHSeeker_GetTrackingStrength_Patch" };
            List<string> direct = new List<string>();
            bool helperReads = false;
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                foreach (TypeDefinition t in module.Types.Where(x => scope.Contains(x.Name)))
                foreach (MethodDefinition m in t.Methods.Where(x => x.HasBody))
                foreach (var i in m.Body.Instructions)
                {
                    MemberReference r = i.Operand as MemberReference;
                    if (r == null || r.Name != member || r.DeclaringType == null) continue;
                    if (member == "GetVelocity" ? r.DeclaringType.Name != type && r.DeclaringType.Name != "Radar" : r.DeclaringType.Name != type) continue;
                    if (t.Name == helper) helperReads = true;
                    else direct.Add(t.Name + "." + m.Name);
                }
            }
            Assert.Empty(direct);
            Assert.True(helperReads, helper + " does not read " + member);
        }
    }
}
