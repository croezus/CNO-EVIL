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
    /// Transitions of the ARH and SARH seekers (Docs/Audit/SeekerStates.md).
    /// </summary>
    public class RadarSeekerTests
    {
        private const float MinSignal = 0.5f;

        // ---------------------------------------------------------------- return -> notch -> coast -> loss

        [Fact]
        public void Coast_StartsOnlyFromAReturnOfTheTarget()
        {
            Assert.True(RadarSeekerLogic.MayCoast(false, 1.0f, MinSignal, false));
            Assert.True(RadarSeekerLogic.MayCoast(false, MinSignal, MinSignal, false));
            // Lost to terrain, angle or SNR before the notch: the lock flag of vanilla is still set
            Assert.False(RadarSeekerLogic.MayCoast(false, 0.0f, MinSignal, false));
            // The last return was a cloud or decoy
            Assert.False(RadarSeekerLogic.MayCoast(false, 5.0f, MinSignal, true));
            // Running or spent: SeekerMemoryCoast.Holds decides
            Assert.True(RadarSeekerLogic.MayCoast(true, 0.0f, MinSignal, false));
        }

        private static bool Coast(ref MemoryCoastState state, float now, float x)
        {
            float error;
            return ElectronicWarfare.EvaluateMemoryCoast(ref state, now, new GlobalPosition(x, 1000.0f, 0.0f), 5000.0f, 0.0f, true, 2.5f, out error);
        }

        [Fact]
        public void Coast_HoldsAStraightTarget_UntilTheTimeEnds()
        {
            MemoryCoastState s = MemoryCoastState.Begin(100.0f, new GlobalPosition(0.0f, 1000.0f, 0.0f), new Vector3(250.0f, 0.0f, 0.0f));
            Assert.True(Coast(ref s, 100.0f, 0.0f));
            Assert.True(Coast(ref s, 102.4f, 600.0f));
            Assert.False(Coast(ref s, 102.5f, 625.0f));
        }

        [Fact]
        public void Coast_LosesATurningTarget_AndASpentCoastStaysSpent()
        {
            MemoryCoastState s = MemoryCoastState.Begin(100.0f, new GlobalPosition(0.0f, 1000.0f, 0.0f), new Vector3(250.0f, 0.0f, 0.0f));
            // Gate: 5000 m x tan(0.035) x 0.7 = 122 m
            Assert.True(Coast(ref s, 101.0f, 130.0f));
            Assert.False(Coast(ref s, 101.0f, 120.0f));
            s.Spent = true;
            Assert.False(Coast(ref s, 101.0f, 250.0f));
        }

        [Fact]
        public void Coast_IsStaleAfterAPauseOfTheMod()
        {
            MemoryCoastState s = MemoryCoastState.Begin(100.0f, new GlobalPosition(0.0f, 0.0f, 0.0f), Vector3.zero);
            Assert.False(RadarSeekerLogic.IsCoastStale(100.0f, s.LastEvaluated));
            Assert.False(RadarSeekerLogic.IsCoastStale(100.27f, s.LastEvaluated));
            Assert.True(RadarSeekerLogic.IsCoastStale(101.0f, s.LastEvaluated));
        }

        // ---------------------------------------------------------------- chaff and decoys

        [Theory]
        [InlineData(true, false, true)]
        [InlineData(true, true, true)]
        [InlineData(false, false, true)]
        [InlineData(false, true, false)]
        public void InTheNotch_OnlyADecoyMakesANewCapture(bool decoy, bool notched, bool expected)
        {
            Assert.Equal(expected, RadarSeekerLogic.MayCapture(decoy, notched, true, true));
            Assert.False(RadarSeekerLogic.MayCapture(decoy, notched, false, false));
        }

        [Fact]
        public void HeldCloud_IsNotMaskedByTheNotchOfTheTarget()
        {
            ConfigFixture.Ensure();
            DopplerResult d = new DopplerResult
            {
                HasClutterBackground = true, IsInsideClutterNotch = true, TrackRejectedByNotch = true,
                EffectiveNotch = 30.0f, TargetGroundRadialSpeed = 5.0f, PlatformSpeed = 900.0f, RelativeRadialVelocity = 850.0f
            };
            float db = CnoEvilConfig.EffectiveSeekerSidelobeClutterDb;
            DopplerResult cloud = RadarSeekerLogic.CloudDoppler(d);
            Assert.Equal(1.0f, DopplerClutterProcessor.ClutterDopplerSuppression(ref d, db));
            Assert.Equal(Mathf.Pow(10.0f, db / 10.0f), DopplerClutterProcessor.ClutterDopplerSuppression(ref cloud, db), 6);

            d.TrackRejectedByNotch = false;
            Assert.False(RadarSeekerLogic.CloudDoppler(d).RotorModulation);
        }

        // ---------------------------------------------------------------- lock state, angle, thresholds

        [Fact]
        public void ArhLock_NeedsAReturnAndATarget()
        {
            Assert.True(RadarSeekerLogic.IsArhLocked(true, 1.0f, MinSignal, true));
            Assert.False(RadarSeekerLogic.IsArhLocked(true, 0.0f, MinSignal, true));
            Assert.False(RadarSeekerLogic.IsArhLocked(true, 1.0f, MinSignal, false));
            Assert.False(RadarSeekerLogic.IsArhLocked(false, 1.0f, MinSignal, true));
        }

        [Fact]
        public void SeekerAngle_ZeroIsNoLimit()
        {
            Vector3 at50 = new Vector3(Mathf.Sin(50.0f * Mathf.Deg2Rad), 0.0f, Mathf.Cos(50.0f * Mathf.Deg2Rad));
            Assert.True(RadarSeekerLogic.IsOutsideAngle(Vector3.forward, at50, 45.0f));
            Assert.False(RadarSeekerLogic.IsOutsideAngle(Vector3.forward, at50, 60.0f));
            Assert.False(RadarSeekerLogic.IsOutsideAngle(Vector3.forward, Vector3.back, 0.0f));
        }

        /// <summary>Vanilla compares with ">" (DatalinkMode) and ">=" (TerminalMode, SARH): both must pass.</summary>
        [Fact]
        public void WeakestReturn_IsAboveEachVanillaMinSignal()
        {
            ConfigFixture.Ensure();
            float weakest = RadarSignalModel.ArhSeekerStrength(CnoEvilConfig.EffectiveMinSNR, 0.0f, false);
            Assert.Equal(1.0f, weakest);
            Assert.Equal(0.0f, RadarSignalModel.ArhSeekerStrength(CnoEvilConfig.EffectiveMinSNR - 0.01f, 0.0f, false));
            foreach (var arh in VanillaData.ArhMissiles.Values) Assert.True(weakest > arh.MinSignal);
            foreach (var radar in VanillaData.Radars.Values) Assert.True(weakest > radar.MinSignal);
        }

        // ---------------------------------------------------------------- scene code (IL)

        private static List<MethodReference> Calls(ModuleDefinition module, string type, string method)
        {
            TypeDefinition t = module.Types.Single(x => x.Name == type);
            MethodDefinition m = t.Methods.Single(x => x.Name == method);
            return m.Body.Instructions.Where(i => i.OpCode.FlowControl == FlowControl.Call)
                .Select(i => i.Operand as MethodReference).Where(r => r != null).ToList();
        }

        /// <summary>ADR-22, A-004: guidance moves only the datum.</summary>
        [Fact]
        public void SeekerPatches_NeverSetTheTargetOrTheAimPoint()
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                var bad = from t in module.Types
                          where t.Name.StartsWith("ARHSeeker_") || t.Name.StartsWith("SARHSeeker_")
                          from m in t.Methods
                          where m.HasBody
                          from i in m.Body.Instructions
                          let r = i.Operand as MethodReference
                          where r != null && r.DeclaringType.Name == "Missile" && (r.Name == "SetTarget" || r.Name == "SetAimpoint")
                          select t.Name + "." + m.Name;
                Assert.Empty(bad);
            }
        }

        /// <summary>A-006: each path check to a target uses the same point as the radar.</summary>
        [Theory]
        [InlineData("ARHSeeker_GetRadarReturn_Patch", "Prefix")]
        [InlineData("SARHSeeker_GetTrackingStrength_Patch", "Evaluate")]
        [InlineData("AIDoctrine", "IlluminatorSeesTarget")]
        public void PathChecks_UseThePathPointOfTheTarget(string type, string method)
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                List<MethodReference> calls = Calls(module, type, method);
                Assert.Contains(calls, r => r.Name == "IsRadarPathBlocked");
                Assert.Contains(calls, r => r.Name == "PathPoint" && r.DeclaringType.Name == "ShipRadarReturn");
            }
        }

        /// <summary>A-003: number of exits without a view that end the coast and the capture.</summary>
        [Theory]
        [InlineData("ARHSeeker_GetRadarReturn_Patch", "Prefix", 3)]
        [InlineData("SARHSeeker_GetTrackingStrength_Patch", "Prefix", 3)]
        [InlineData("SARHSeeker_GetTrackingStrength_Patch", "Evaluate", 3)]
        public void ExitsWithoutAView_EndTheCoastAndTheCapture(string type, string method, int exits)
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                Assert.Equal(exits, Calls(module, type, method).Count(r => r.Name == "EndView"));
            }
        }

        /// <summary>A-100: a loss in the notch is held as each other result, so the path is not checked in each physics step.</summary>
        [Fact]
        public void SarhPrefix_HoldsEveryResult()
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                List<MethodReference> calls = Calls(module, "SARHSeeker_GetTrackingStrength_Patch", "Prefix");
                Assert.Contains(calls, r => r.Name == "set_Item");
                Assert.DoesNotContain(calls, r => r.Name == "Remove");
            }
        }

        /// <summary>A-025: each radar gives its height for its horizon (the default argument is the constant 0).</summary>
        [Theory]
        [InlineData("RadarSignalModel", "EvaluateRadar")]
        [InlineData("RadarSignalModel", "EvaluateArhDoppler")]
        [InlineData("SARHSeeker_GetTrackingStrength_Patch", "Evaluate")]
        public void DopplerCallers_GiveTheRadarHeight(string type, string method)
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                List<Instruction> code = module.Types.Single(x => x.Name == type).Methods.Single(x => x.Name == method).Body.Instructions.ToList();
                int call = code.FindIndex(i => i.Operand is MethodReference r && r.Name == "ProcessDopplerAndClutter");
                Assert.True(call > 0);
                Assert.NotEqual(OpCodes.Ldc_R4, code[call - 1].OpCode);
            }
        }

        /// <summary>A-016: a missile that lost its target must not hold the launcher in support again.</summary>
        [Fact]
        public void AiSupport_EndsWhenTheSeekerGoesActive()
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                List<MethodReference> calls = Calls(module, "AIMissileTactics", "HasMissileToSupport");
                Assert.Contains(calls, r => r.Name == "HasSeekerGoneActive");
                Assert.DoesNotContain(calls, r => r.Name == "IsSeekerTerminalLocked");
            }
        }
    }
}
