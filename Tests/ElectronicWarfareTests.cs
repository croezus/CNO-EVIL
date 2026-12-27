using System.Collections.Generic;
using System.Linq;
using CnoEvil.Config;
using CnoEvil.Core;
using Mono.Cecil;
using Mono.Cecil.Cil;
using UnityEngine;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>
    /// Jamming, chaff, decoys and countermeasure counts (audit phase 5).
    /// </summary>
    [Collection(ConfigFixture.Exclusive)]
    public class ElectronicWarfareTests
    {
        /// <summary>A-054: the RCS floor is the floor of the echo (FS-20 nose: 0.0002 m2).</summary>
        [Theory]
        [InlineData(0.0002f)]
        [InlineData(0.05f)]
        public void BurnThroughRange_OfASmallTarget_MatchesTheEcho(float rcs)
        {
            ConfigFixture.Ensure();
            RadarSpecs radar = RadarSpecs.CreateSeekerRadar();
            JammerSpecs jammer = JammerSpecs.CreateForIntensity(0.001f);
            float range = ElectronicWarfare.CalculateBurnThroughRange(rcs, 10.0f, ref jammer, ref radar);
            float echo = RadarPhysics.CalculateEchoPower(range, rcs, ref radar);
            float jam = ElectronicWarfare.CalculateJammerPowerAtReceiver(range, ref jammer, ref radar);
            Assert.InRange(10.0f * Mathf.Log10(echo / jam), 9.5f, 10.1f);
        }

        // ---------------------------------------------------------------- capture and hold

        /// <summary>A-051: a group of clouds that captures the gate also holds it while nothing changes.</summary>
        [Theory]
        [InlineData(0.5f)]
        [InlineData(0.3f)]
        [InlineData(0.8f)]
        public void Capture_IsHeld_WithTheSameEchoes(float ratioMin)
        {
            using (ConfigFixture.Override())
            {
                CnoEvilConfig.ChaffCaptureRatioMin.Value = ratioMin;
                int captures = 0;
                for (int clouds = 1; clouds <= 3; clouds++)
                {
                    for (int id = 1; id <= 200; id++)
                    {
                        for (float target = 0.02f; target < 3.0f; target *= 1.3f)
                        {
                            float total = clouds * 0.35f;
                            if (!RadarSeekerLogic.CapturesCell(total, target, ChaffSeduction.Threshold(id, 7, 0.0f))) continue;
                            captures++;
                            Assert.True(RadarSeekerLogic.HoldsCell(total, target, ratioMin));
                        }
                    }
                }
                Assert.True(captures > 0);
            }
        }

        [Fact]
        public void Hold_EndsWhenTheTargetIsStrongerThanAllClouds()
        {
            // Two clouds of 0.35 m2 against 0.5 m2: each one alone is weaker than the target
            Assert.True(RadarSeekerLogic.HoldsCell(0.7f, 0.5f, 0.5f));
            Assert.False(RadarSeekerLogic.HoldsCell(0.35f, 0.5f, 0.5f));
            Assert.False(RadarSeekerLogic.HoldsCell(0.7f, 0.71f, 0.5f));
            Assert.False(RadarSeekerLogic.CapturesCell(0.0f, 0.0f, 0.5f));
        }

        [Fact]
        public void Threshold_IsStable_InItsLimits_AndRisesWithTheJamTolerance()
        {
            ConfigFixture.Ensure();
            float min = CnoEvilConfig.ChaffCaptureRatioMin.Value;
            float lowest = 1.0f;
            float highest = 0.0f;
            for (int id = -500; id < 500; id++)
            {
                float t = ChaffSeduction.Threshold(id, 3, 0.0f);
                Assert.Equal(t, ChaffSeduction.Threshold(id, 3, 0.0f));
                Assert.InRange(t, min, 0.95f);
                Assert.InRange(ChaffSeduction.Threshold(id, 3, 0.5f), t, 1.0f);
                lowest = Mathf.Min(lowest, t);
                highest = Mathf.Max(highest, t);
            }
            Assert.True(lowest < min + 0.02f && highest > 0.93f);
        }

        /// <summary>Radars and ARH seekers track the leading edge, SARH seekers do not.</summary>
        [Fact]
        public void LeadingEdge_RejectsADecoyBehindTheTarget_ForActiveReceiversOnly()
        {
            ConfigFixture.Ensure();
            float half = 0.5f * CnoEvilConfig.ChaffSeekerRangeGate_m.Value;
            Assert.True(ChaffSeduction.LeadingEdgeRejects(true, 5000.0f + half + 1.0f, 5000.0f));
            Assert.False(ChaffSeduction.LeadingEdgeRejects(true, 5000.0f + half - 1.0f, 5000.0f));
            Assert.False(ChaffSeduction.LeadingEdgeRejects(true, 4900.0f, 5000.0f));
            Assert.False(ChaffSeduction.LeadingEdgeRejects(false, 5000.0f + half + 1.0f, 5000.0f));
        }

        // ---------------------------------------------------------------- jamming pod beam

        [Fact]
        public void PodBeam_IsFlatInside_AndEndsAtTheEdge()
        {
            Assert.Equal(1.0f, JammingConeProcessor.BeamGain(0.0f));
            Assert.Equal(0.87f, JammingConeProcessor.BeamGain(0.5f), 2);
            Assert.Equal(0.1f, JammingConeProcessor.BeamGain(1.0f), 3);
            Assert.Equal(0.0f, JammingConeProcessor.BeamGain(1.01f));
            Assert.Equal(1.0f, JammingConeProcessor.BeyondTargetFactor(20000.0f, 20000.0f));
            Assert.Equal(0.5f, JammingConeProcessor.BeyondTargetFactor(22500.0f, 20000.0f), 3);
            Assert.Equal(0.0f, JammingConeProcessor.BeyondTargetFactor(25001.0f, 20000.0f));
        }

        [Fact]
        public void ReceiverGain_HasAMainLobeAndASidelobeFloor()
        {
            const float gain = 900.0f; // Beam width 6.8 deg
            const float sidelobe = 0.001f;
            float half = 0.5f * Mathf.Sqrt(41253.0f / gain) * Mathf.Deg2Rad;
            Assert.Equal(gain, JammingConeProcessor.ReceiverGain(gain, sidelobe, 1.0f), 2);
            Assert.InRange(JammingConeProcessor.ReceiverGain(gain, sidelobe, Mathf.Cos(half)), 445.0f, 455.0f);
            Assert.Equal(gain * sidelobe, JammingConeProcessor.ReceiverGain(gain, sidelobe, 0.0f), 4);
            Assert.Equal(gain * sidelobe, JammingConeProcessor.ReceiverGain(gain, sidelobe, -1.0f), 4);
        }

        // ---------------------------------------------------------------- counts

        [Theory]
        [InlineData(64, 20, 6, 64, 20, 6)]
        [InlineData(0, 0, 90, 0, 0, 13)]     // Decoy cap
        [InlineData(60, 30, 13, 60, 30, 0)]  // The excess goes from the decoys first
        [InlineData(80, 30, 13, 80, 10, 0)]  // then from the chaff
        [InlineData(200, 30, 13, 90, 0, 0)]
        [InlineData(-5, -1, -1, 0, 0, 0)]
        public void Counts_StayInTheBudgetAndTheDecoyCap(int f, int c, int d, int flares, int chaff, int decoys)
        {
            ConfigFixture.Ensure();
            CmCounts r = new CmCounts(f, c, d).Clamped(90, CountermeasureLoadout.DecoyCap(90));
            Assert.Equal(new[] { flares, chaff, decoys }, new[] { r.Flares, r.Chaff, r.Decoys });
        }

        // ---------------------------------------------------------------- scene code (IL)

        private static MethodDefinition Method(ModuleDefinition module, string type, string method)
        {
            return module.Types.Single(x => x.Name == type).Methods.Single(x => x.Name == method);
        }

        private static List<string> Calls(MethodDefinition m)
        {
            return m.Body.Instructions.Where(i => i.OpCode.FlowControl == FlowControl.Call)
                .Select(i => i.Operand as MethodReference).Where(r => r != null).Select(r => r.Name).ToList();
        }

        /// <summary>A-051: seekers and radars use the same two rules, on the echo of all clouds in the cell.</summary>
        [Theory]
        [InlineData("ChaffSeduction")]
        [InlineData("RadarDecoySeduction")]
        public void CaptureAndHold_UseTheSameCellEcho(string type)
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                List<string> capture = Calls(Method(module, type, "Evaluate"));
                Assert.Contains("CellEcho", capture);
                Assert.Contains("CapturesCell", capture);
                List<string> hold = Calls(Method(module, type, "StillHolds"));
                Assert.Contains("CellEcho", hold);
                Assert.Contains("HoldsCell", hold);
            }
        }

        /// <summary>A-052: a jammer call that another mod skipped must not change the ECM of the aircraft.</summary>
        [Fact]
        public void JammerFire_KnowsThatTheOriginalWasSkipped()
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                Assert.Contains(Method(module, "RadarJammer_Fire_Patch", "Postfix").Parameters, p => p.Name == "__runOriginal");
            }
        }

        /// <summary>A-055, A-056: a launched cloud always gets an end, and only an active mod changes its values.</summary>
        [Fact]
        public void ChaffLaunch_ChecksTheMod_AndRemovesTheObject()
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                List<string> calls = Calls(Method(module, "RadarChaff_LaunchChaff_Patch", "Postfix"));
                Assert.Contains("get_IsModActive", calls);
                Assert.Contains("Destroy", calls);
            }
        }
    }
}
