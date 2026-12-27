using System.Collections.Generic;
using System.Linq;
using CnoEvil.Core;
using Mono.Cecil;
using Mono.Cecil.Cil;
using UnityEngine;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>
    /// ARM, IR, optical, cruise, ballistic and artillery seekers (audit phase 4, ADR-97).
    /// </summary>
    public class SeekerTests
    {
        // ---------------------------------------------------------------- ARM

        /// <summary>
        /// A-001: vanilla TrackCurrentTarget + Seek with the prefix, radar behind a hill, 50 Hz. No step may track it.
        /// </summary>
        [Fact]
        public void Arm_DoesNotTrackARadarBehindTerrain()
        {
            float lastCheck = 0.0f;
            int tracked = 0;
            for (int step = 1; step <= 500; step++)
            {
                float now = 1.0f + step * 0.02f;
                bool targeted = SeekerLogic.MayGiveBack(now, lastCheck, true, Vector3.forward, Vector3.forward, 45.0f);
                if (targeted && now - lastCheck > SeekerLogic.ArmLosInterval)
                {
                    lastCheck = now;
                    targeted = false; // line of sight blocked
                }
                if (targeted) tracked++;
            }
            Assert.Equal(0, tracked);
        }

        [Theory]
        [InlineData(false, 180.0f, true)] // first lock after the launch: no limit
        [InlineData(true, 40.0f, true)]
        [InlineData(true, 50.0f, false)]
        [InlineData(true, 180.0f, false)] // radar on again behind the missile
        public void Arm_FindsItsRadarAgain_OnlyAhead(bool hadLock, float angle, bool expected)
        {
            float a = angle * Mathf.Deg2Rad;
            var toRadar = new Vector3(Mathf.Sin(a), 0.0f, Mathf.Cos(a)) * 5000.0f;
            Assert.Equal(expected, SeekerLogic.MayGiveBack(10.0f, 0.0f, hadLock, Vector3.forward * 700.0f, toRadar, 45.0f));
        }

        // ---------------------------------------------------------------- lock state and seeker type

        [Theory]
        [InlineData(true, true, false, true)]
        [InlineData(true, true, true, false)]  // on a flare
        [InlineData(true, false, false, false)] // source gone
        [InlineData(false, true, false, false)]
        public void IrLock_IsOnTheTargetOnly(bool achieved, bool alive, bool flare, bool expected)
        {
            Assert.Equal(expected, SeekerLogic.IsIrLocked(achieved, alive, flare));
        }

        [Fact]
        public void CruiseLock_EndsWithTheTarget()
        {
            Assert.True(SeekerLogic.IsCruiseLocked(true, true));
            Assert.False(SeekerLogic.IsCruiseLocked(true, false));
            Assert.False(SeekerLogic.IsCruiseLocked(false, true));
        }

        [Theory]
        [InlineData("ARAD", true)]
        [InlineData("ARM", true)]
        [InlineData("IR", false)]
        [InlineData(null, false)]
        public void ArmType_AcceptsTheVanillaName(string type, bool expected)
        {
            Assert.Equal(expected, SeekerLogic.IsArmType(type));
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

        [Theory]
        // A-001, A-040: the designated radar comes back only through the rule
        [InlineData("ARMSeeker_Search_Patch", "Prefix", "MayGiveBack")]
        // A-043: without a track the datum is the vanilla target position, not the point 100 km ahead of the launcher
        [InlineData("BallisticMissileGuidance_Initialize_Patch", "Postfix", "ApplyLaunchDatum")]
        // A-044
        [InlineData("SeekerDispersionHelper", "ApplyLaunchDatum", "IsReleasedByCarrier")]
        [InlineData("SeekerDispersionHelper", "GetDispersionForMissile", "IsReleasedByCarrier")]
        // A-045
        [InlineData("InertialSeekerShell_UpdateTargetPosition_Patch", "Postfix", "IsTargetLased")]
        // A-046
        [InlineData("SeekerDispersionHelper", "IsSeekerTerminalLocked", "IsIrLocked")]
        [InlineData("SeekerDispersionHelper", "IsSeekerTerminalLocked", "IsCruiseLocked")]
        // A-010
        [InlineData("MunitionCatalog", "ReadSeeker", "IsArmType")]
        [InlineData("RadarEmcon", "IsArm", "IsArmType")]
        [InlineData("MissileWarningModel", "DatalinkWarns", "IsArmType")]
        public void SceneCode_UsesTheRule(string type, string method, string rule)
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                Assert.Contains(rule, Calls(Method(module, type, method)));
            }
        }

        /// <summary>
        /// A-042: vanilla TerminalMode drops the target for good when knownVel is above maxTargetSpeed at its start, and
        /// vanilla keeps knownVel at zero until then.
        /// </summary>
        [Theory]
        [InlineData("OpticalSeekerCruiseMissile_Initialize_Patch")]
        [InlineData("OpticalSeekerCruiseMissile_UpdateTargetParameters_Patch")]
        public void CruisePatches_DoNotWriteTheTargetVelocity(string type)
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                Assert.DoesNotContain(Method(module, type, "Postfix").Parameters, p => p.Name == "___knownVel");
            }
        }
    }
}
