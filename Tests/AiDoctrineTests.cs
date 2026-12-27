using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CnoEvil.Config;
using CnoEvil.Core;
using CnoEvil.Patches;
using HarmonyLib;
using Mono.Cecil;
using UnityEngine;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>
    /// AI launch rules, radar emission control and placement (audit phase 7, ADR-98).
    /// </summary>
    public class AiDoctrineTests
    {
        // ---------------------------------------------------------------- launch thresholds

        [Fact]
        public void Launch_NeedsATrackWithTheMinimumQuality()
        {
            ConfigFixture.Ensure();
            float limit = CnoEvilConfig.AIMinLaunchQuality.Value;
            Assert.Equal("no track", AiLogic.TrackHold(false, 1.0f, limit));
            Assert.Equal("Q too low", AiLogic.TrackHold(true, limit - 0.001f, limit));
            Assert.Null(AiLogic.TrackHold(true, limit, limit));
            Assert.Null(AiLogic.TrackHold(true, 1.0f, limit));
        }

        [Fact]
        public void Launch_NeedsTheMinimumHitProbability()
        {
            ConfigFixture.Ensure();
            float limit = CnoEvilConfig.AIMinLaunchHitProbability.Value;
            // P = 1 - 0.5^((R / CEP)^2) solved for the CEP at the limit
            const float basket = 1000.0f;
            float cepAtLimit = basket / Mathf.Sqrt(Mathf.Log(1.0f - limit) / Mathf.Log(0.5f));
            float p;
            Assert.True(AiLogic.HitsOftenEnough(basket, cepAtLimit * 0.99f, limit, out p));
            Assert.False(AiLogic.HitsOftenEnough(basket, cepAtLimit * 1.01f, limit, out p));
            Assert.Equal(limit, p, 1);
        }

        [Fact]
        public void HitProbability_IsHalf_WhenTheRadiusIsTheCep()
        {
            float p;
            AiLogic.HitsOftenEnough(500.0f, 500.0f, 0.0f, out p);
            Assert.Equal(0.5f, p, 3);
            Assert.True(AiLogic.HitsOftenEnough(0.0f, 0.0f, 0.9f, out p));
            Assert.False(AiLogic.HitsOftenEnough(0.0f, 100.0f, 0.1f, out p));
            Assert.True(AiLogic.HitsOftenEnough(float.PositiveInfinity, 5000.0f, 0.9f, out p));
        }

        /// <summary>
        /// A-068: a target at the edge of the acquisition radius is inside the cone and the detection range at some point of a
        /// straight flight to the datum. A target 2% outside never is.
        /// </summary>
        [Theory]
        [InlineData(10000.0f, 60.0f, 6000.0f)] // detection range decides
        [InlineData(10000.0f, 45.0f, 6000.0f)]
        [InlineData(5000.0f, 45.0f, 20000.0f)] // seeker cone decides
        [InlineData(5000.0f, 30.0f, 5200.0f)]
        public void ArhRadius_IsWhatTheSeekerCanReach(float terminalRange, float angle, float detection)
        {
            float radius = AiLogic.ArhAcquisitionRadius(terminalRange, angle, detection);
            Assert.True(SeekerSees(radius * 0.98f, terminalRange, angle, detection), "inside the radius");
            Assert.False(SeekerSees(radius * 1.02f, terminalRange, angle, detection), "outside the radius");
        }

        private static bool SeekerSees(float offset, float terminalRange, float angle, float detection)
        {
            for (float d = terminalRange; d > 0.0f; d -= 5.0f)
            {
                bool inCone = Mathf.Atan2(offset, d) * Mathf.Rad2Deg <= angle;
                if (inCone && Mathf.Sqrt(offset * offset + d * d) <= detection) return true;
            }
            return false;
        }

        [Fact]
        public void ArhRadius_IsTheCone_WithoutADetectionLimit()
        {
            Assert.Equal(5000.0f, AiLogic.ArhAcquisitionRadius(5000.0f, 45.0f, 0.0f), 0);
        }

        // ---------------------------------------------------------------- EMCON

        [Theory]
        [InlineData(true, true, 1)]
        [InlineData(false, true, 1)] // A-048: the ARM can home on each radar of the ship
        [InlineData(false, false, -1)]
        [InlineData(true, false, 1)] // ground radar
        public void Arm_ThreatensEachRadarOfTheShip(bool sameRadar, bool sameShip, int expected)
        {
            Assert.Equal(expected, AiLogic.ArmDesignation(sameRadar, sameShip));
        }

        [Theory]
        [InlineData(119.9f, 120.0f, -1.0f, AiLogic.EmconStep.StayOff)]
        [InlineData(120.0f, 120.0f, -1.0f, AiLogic.EmconStep.ImpactPassed)]
        [InlineData(111.4f, 120.0f, 110.0f, AiLogic.EmconStep.StayOff)]
        [InlineData(111.5f, 120.0f, 110.0f, AiLogic.EmconStep.ArmGone)]
        [InlineData(160.0f, 160.0f, -1.0f, AiLogic.EmconStep.MaxOffTime)]
        public void SilentRadar_SwitchesOn(float now, float offUntil, float goneSince, AiLogic.EmconStep expected)
        {
            Assert.Equal(expected, AiLogic.OffStep(now, 100.0f, offUntil, 60.0f, goneSince, 1.5f));
        }

        /// <summary>ARMs that never stop coming: the radar is on again at the longest off time.</summary>
        [Fact]
        public void SilentRadar_AlwaysSwitchesOn_UnderAnEndlessSalvo()
        {
            ConfigFixture.Ensure();
            float maxOff = CnoEvilConfig.AIRadarShutdownMaxOff_s.Value;
            float margin = CnoEvilConfig.AIRadarShutdownMargin_s.Value;
            float until = 20.0f;
            for (float now = 0.0f; now <= maxOff + 1.0f; now += 0.25f)
            {
                until = AiLogic.ExtendOff(now, 0.0f, until, maxOff, 30.0f, margin);
                AiLogic.EmconStep step = AiLogic.OffStep(now, 0.0f, until, maxOff, -1.0f, 1.5f);
                if (step == AiLogic.EmconStep.StayOff) continue;
                Assert.Equal(AiLogic.EmconStep.MaxOffTime, step);
                Assert.InRange(now, maxOff - 0.02f, maxOff + 0.25f);
                return;
            }
            Assert.Fail("The radar stayed off");
        }

        // ---------------------------------------------------------------- turret assignment

        [Theory]
        [InlineData(true, new[] { 9, 5, 3, 1 })]
        [InlineData(false, new[] { 1, 3, 5, 9 })] // mod off: vanilla order
        public void Targets_AreSortedByScore(bool highestFirst, int[] expected)
        {
            var scores = new List<int> { 5, 1, 9, 3 };
            AiLogic.Sort(scores, (a, b) => a.CompareTo(b), highestFirst);
            Assert.Equal(expected, scores);
        }

        /// <summary>
        /// A-073: vanilla has one List.Sort(Comparison) call in the method, and the transpiler replaces that method. The test
        /// runtime cannot read the vanilla body through Harmony, so Cecil counts the call and the transpiler gets it alone.
        /// </summary>
        [Fact]
        public void DistributeTurretTargets_SortsWithTheRule()
        {
            using (ModuleDefinition game = ModuleDefinition.ReadModule(typeof(FireControl).Assembly.Location))
            {
                MethodDefinition vanilla = game.GetType("FireControl").Methods.Single(x => x.Name == "DistributeTurretTargets");
                MethodReference call = vanilla.Body.Instructions.Select(x => x.Operand as MethodReference)
                    .Single(r => r != null && r.Name == "Sort");
                Assert.Contains("List`1<FireControl/ScoredTarget>", call.DeclaringType.FullName);
                Assert.Contains("Comparison`1", call.Parameters.Single().ParameterType.FullName);
            }

            System.Type list = typeof(List<>).MakeGenericType(AccessTools.Inner(typeof(FireControl), "ScoredTarget"));
            MethodInfo sort = list.GetMethods().Single(x => x.Name == "Sort" && x.GetParameters().Length == 1 &&
                x.GetParameters()[0].ParameterType.Name == "Comparison`1");
            var before = new List<CodeInstruction> { new CodeInstruction(System.Reflection.Emit.OpCodes.Callvirt, sort) };
            CodeInstruction after = FireControl_DistributeTurretTargets_Patch.Transpiler(before).Single();
            Assert.Equal(System.Reflection.Emit.OpCodes.Call, after.opcode);
            Assert.Equal("SortHighestFirst", ((MethodInfo)after.operand).Name);
        }

        // A-094
        [Theory]
        [InlineData(SeekerKind.Infrared, false, true)]
        [InlineData(SeekerKind.Infrared, true, false)]
        [InlineData(SeekerKind.SemiActiveRadar, false, true)]
        [InlineData(SeekerKind.OtherHoming, false, true)]
        [InlineData(SeekerKind.ActiveRadar, false, false)]
        public void IrMissileWithDatalink_NeedsTheDatum(SeekerKind kind, bool datalinkMidcourse, bool ignoresDatum)
        {
            Assert.Equal(ignoresDatum, AiLogic.IgnoresDatum(kind, datalinkMidcourse));
        }

        [Theory]
        [InlineData(0.0f, true)]
        [InlineData(500.0f, true)]
        [InlineData(501.0f, false)]
        public void IrHandoff_NeedsAGoodDatum(float datumError, bool expected)
        {
            Assert.Equal(expected, SeekerLogic.FindsAtHandoff(datumError));
        }

        // The limit is the constant of the vanilla seeker
        [Fact]
        public void IrHandoffRadius_IsTheVanillaLockLimit()
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(IRSeeker).Assembly.Location))
            {
                MethodDefinition m = module.GetType("IRSeeker").Methods.Single(x => x.Name == "Initialize");
                int call = m.Body.Instructions.ToList().FindIndex(i => i.Operand is MethodReference r && r.Name == "OutOfRange");
                Assert.Equal(SeekerLogic.IrHandoffRadius, m.Body.Instructions[call - 1].Operand);
            }
        }

        // ---------------------------------------------------------------- scene code (IL)

        private static List<string> Members(string type, string method)
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                MethodDefinition m = module.Types.Single(x => x.Name == type).Methods.Single(x => x.Name == method);
                return m.Body.Instructions.Select(i => i.Operand as MemberReference).Where(r => r != null).Select(r => r.Name).ToList();
            }
        }

        // A-101: vanilla gives 0 or float.MinValue for a target that the weapon cannot engage
        [Theory]
        [InlineData(float.MinValue, false)]
        [InlineData(0.0f, false)]
        [InlineData(0.1f, true)]
        public void Doctrine_IsAskedOnlyForAnEngageableTarget(float opportunity, bool asked)
        {
            Assert.Equal(asked, AiLogic.NeedsDoctrine(opportunity));
        }

        [Fact]
        public void VanillaScore_ComesBeforeTheDoctrine()
        {
            List<string> members = Members("FireControlDoctrineHelper", "AnalyzeTarget");
            int score = members.IndexOf("AnalyzeTarget"), gate = members.IndexOf("NeedsDoctrine"), doctrine = members.IndexOf("MeetsLaunchDoctrine");
            Assert.True(score >= 0 && score < gate && gate < doctrine);
        }

        [Theory]
        [InlineData("AIDoctrine", "EvaluateLaunch", "TrackHold")]
        [InlineData("AIDoctrine", "EvaluateLaunch", "HitsOftenEnough")]
        // SARH: the illuminator transmits, is not jammed and holds its own track
        [InlineData("AIDoctrine", "EvaluateLaunch", "activated")]
        [InlineData("AIDoctrine", "EvaluateLaunch", "IsIlluminatorJammed")]
        [InlineData("AIDoctrine", "EvaluateLaunch", "IlluminatorSeesTarget")]
        [InlineData("MunitionCatalog", "GetAcquisitionRadius", "ArhAcquisitionRadius")]
        [InlineData("RadarEmcon", "DesignationFor", "ArmDesignation")]
        [InlineData("RadarEmcon", "Evaluate", "OffStep")]
        [InlineData("RadarEmcon", "Evaluate", "ExtendOff")]
        // F10 and the option: every radar that EMCON holds off is switched on
        [InlineData("RadarEmcon", "Update", "RestoreAll")]
        // A-066: without the datalink a radar knows the ARMs that it detects itself
        [InlineData("RadarEmcon", "FindArmThreat", "EnableAlliedDatalink")]
        [InlineData("RadarEmcon", "FindArmThreat", "detectedTargets")]
        // A-067: a radar that is no longer Unit.radar, or whose aircraft a player took
        [InlineData("RadarEmcon", "Update", "EvaluateUnseen")]
        [InlineData("RadarEmcon", "EvaluateUnitRadar", "Release")]
        // A-090: the held-off radar is destroyed, the other radars of the aircraft follow the same switch
        [InlineData("RadarEmcon", "PruneDead", "RestoreAircraftSwitch")]
        [InlineData("RadarEmcon", "Evaluate", "RestoreAircraftSwitch")]
        [InlineData("RadarEmcon", "RestoreAll", "RestoreAircraftSwitch")]
        // A-093: an AI aircraft with more radars switches all of them, and an ARM at any of them is a threat
        [InlineData("RadarEmcon", "SetEmission", "SwitchOffOtherRadars")]
        [InlineData("RadarEmcon", "SetEmission", "SwitchOnOtherRadars")]
        [InlineData("RadarEmcon", "RestoreAircraftSwitch", "SwitchOnOtherRadars")]
        [InlineData("RadarEmcon", "DesignationFor", "HasOneEmissionControl")]
        // A-094: an IR missile with a datalink midcourse flies to the datum, so the hit probability counts
        [InlineData("MunitionCatalog", "ReadSeeker", "DatalinkMidcourse")]
        [InlineData("MunitionCatalog", "IgnoresDatum", "DatalinkMidcourse")]
        [InlineData("MunitionCatalog", "GetAcquisitionRadius", "DatalinkMidcourse")]
        // A-069: Turret.maxRange is 0 on a prefab
        [InlineData("DynamicPlacement", "WeaponRange", "GetWeaponStations")]
        // A-070: each station of a turret is judged by its own weapon
        [InlineData("Turret_AssessTargetPriority_Patch", "Transpiler", "ReplaceAnalyzeTarget")]
        public void SceneCode_UsesTheRule(string type, string method, string rule)
        {
            Assert.Contains(rule, Members(type, method));
        }
    }
}
