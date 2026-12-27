using System.Collections.Generic;
using System.Linq;
using CnoEvil.Components;
using CnoEvil.Config;
using CnoEvil.Core;
using Mono.Cecil;
using UnityEngine;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>
    /// The displays show what the sensors know (audit phase 9).
    /// </summary>
    public class DisplayTests
    {
        public DisplayTests()
        {
            ConfigFixture.Ensure();
        }

        private static readonly Vector3 East = new Vector3(200.0f, 0.0f, 0.0f);
        private static readonly Vector3 North = new Vector3(0.0f, 0.0f, 100.0f);

        private static GlobalPosition At(float x, float z)
        {
            return new GlobalPosition(x, 1000.0f, z);
        }

        // ---------------------------------------------------------------- scope contacts

        /// <summary>
        /// A-078: 2 s after the last own paint, without a report, the symbol is on the dead-reckoned position.
        /// </summary>
        [Fact]
        public void LostContact_IsDeadReckoned()
        {
            GlobalPosition pos;
            Vector3 vel;
            DisplayLogic.KnownState(At(1000.0f, 0.0f), East, 10.0f, false, default(GlobalPosition), Vector3.zero, 0.0f, 12.0f, out pos, out vel);
            Assert.Equal(1400.0f, pos.x, 2);
            Assert.Equal(East, vel);
        }

        /// <summary>
        /// A-079: a report that is older than the last own paint does not move the symbol back.
        /// </summary>
        [Theory]
        [InlineData(8.0f, 1400.0f, 0.0f)]    // report before the paint: own state
        [InlineData(11.0f, 5000.0f, 100.0f)] // report after the paint: report + 1 s
        public void LostContact_UsesTheNewestSource(float reportTime, float x, float z)
        {
            GlobalPosition pos;
            Vector3 vel;
            DisplayLogic.KnownState(At(1000.0f, 0.0f), East, 10.0f, true, At(5000.0f, 0.0f), North, reportTime, 12.0f, out pos, out vel);
            Assert.Equal(x, pos.x, 2);
            Assert.Equal(z, pos.z, 2);
        }

        [Fact]
        public void OwnContact_WinsOverAReport_AndIsNotMoved()
        {
            GlobalPosition pos;
            Vector3 vel;
            DisplayLogic.KnownState(At(1000.0f, 0.0f), East, 10.0f, true, At(5000.0f, 0.0f), North, 10.2f, 10.3f, out pos, out vel);
            Assert.Equal(1000.0f, pos.x, 2);
        }

        /// <summary>A contact that only the datalink has: the own time is -1000 s.</summary>
        [Fact]
        public void DatalinkContact_UsesTheReport()
        {
            GlobalPosition pos;
            Vector3 vel;
            DisplayLogic.KnownState(default(GlobalPosition), Vector3.zero, -1000.0f, true, At(5000.0f, 0.0f), North, 1.0f, 3.0f, out pos, out vel);
            Assert.Equal(5000.0f, pos.x, 2);
            Assert.Equal(200.0f, pos.z, 2);
        }

        // ---------------------------------------------------------------- map

        [Theory]
        [InlineData(0.0f, 16000.0f)]
        [InlineData(1.0f, 4000.0f)]
        [InlineData(2.0f, 4000.0f)]
        public void SeekerCone_LengthComesFromTheSignal(float signal, float expected)
        {
            Assert.Equal(expected, DisplayLogic.SeekerConeLength(16000.0f, signal), 1);
        }

        [Theory]
        [InlineData(false, true, true, true)]
        [InlineData(true, true, true, false)]   // A-049: laser, IR, SARH
        [InlineData(false, true, false, false)] // A-081: the faction lost the target
        [InlineData(false, false, true, false)]
        public void AimPoint_IsDispersedOnlyFromAKnownPosition(bool ignoresDatum, bool dispersion, bool estimate, bool expected)
        {
            Assert.Equal(expected, DisplayLogic.UsesDispersedAim(ignoresDatum, dispersion, estimate));
        }

        // ---------------------------------------------------------------- layout

        /// <summary>
        /// A-083 (HMD window 0.6 of the height, aspect 1.41) and A-084 (Su-30 screen texture): the limit of the screen
        /// keeps the shape of the texture.
        /// </summary>
        [Theory]
        [InlineData(1827.0f, 1296.0f, 1920.0f, 1080.0f)]
        [InlineData(2700.0f, 1080.0f, 1920.0f, 1080.0f)]
        [InlineData(2048.0f, 1024.0f, 1920.0f, 1080.0f)]
        [InlineData(2048.0f, 1024.0f, 1280.0f, 720.0f)]
        [InlineData(1066.0f, 756.0f, 3440.0f, 1440.0f)]
        public void TextureLimit_KeepsTheShape(float w, float h, float screenW, float screenH)
        {
            float scale = DisplayLogic.FitScale(w, h, screenW, screenH);
            Assert.InRange(scale, 0.01f, 1.0f);
            Assert.True(w * scale <= screenW + 0.01f && h * scale <= screenH + 0.01f);
            // As large as the limit allows
            Assert.True(scale == 1.0f || w * scale > screenW - 1.0f || h * scale > screenH - 1.0f);
        }

        /// <summary>
        /// A-085: the default HMD portal windows (x 0.14 and 0.86, height 0.35, aspect 1.41) stay on the screen.
        /// </summary>
        [Theory]
        [InlineData(1280.0f, 1024.0f)]
        [InlineData(1024.0f, 768.0f)]
        [InlineData(1920.0f, 1200.0f)]
        [InlineData(1920.0f, 1080.0f)]
        [InlineData(3440.0f, 1440.0f)]
        [InlineData(5120.0f, 1440.0f)]
        public void DefaultHmdWindows_StayOnTheScreen(float screenW, float screenH)
        {
            for (int i = 0; i < CnoEvilConfig.HMDPortalWindowCount; i++)
            {
                float h = CnoEvilConfig.HMDPortalPageSize[i].Value * screenH;
                float w = h * CnoEvilConfig.HMDPortalPagesAspect.Value;
                float x = DisplayLogic.KeepOnScreen(CnoEvilConfig.HMDPortalPageX[i].Value * screenW, w, screenW);
                float y = DisplayLogic.KeepOnScreen(CnoEvilConfig.HMDPortalPageY[i].Value * screenH, h, screenH);
                Assert.InRange(x, w * 0.5f, screenW - w * 0.5f);
                Assert.InRange(y, h * 0.5f, screenH - h * 0.5f);
                // On 16:9 and wider the configured place is used
                if (screenW / screenH > 1.77f) Assert.Equal(CnoEvilConfig.HMDPortalPageX[i].Value * screenW, x, 1);
            }
        }

        /// <summary>
        /// A-097: density (texels of a 1024 px wide texture per page unit) of two pages on the main screen of a TacScreen
        /// without a table entry. A small frame with the name 'border' is not the main screen.
        /// </summary>
        [Theory]
        [InlineData(100.0f, 100.0f, false)]
        [InlineData(300.0f, 300.0f, false)]
        [InlineData(1024.0f, 170.0f, false)]
        [InlineData(538.0f, 385.0f, true)]   // smallest vanilla main screen (UtilityHelo1)
        [InlineData(1024.0f, 363.0f, true)]
        [InlineData(1024.0f, 512.0f, true)]
        public void FallbackFrame_IsLargeEnoughForTwoPages(float w, float h, bool readable)
        {
            float density = DisplayLogic.PagePairScale(w, h, TacScreenPortalMFD.ContentHeight, TacScreenPortalMFD.MinContentWidth);
            Assert.Equal(readable, density >= TacScreenPortalMFD.SmallSlotDensity);
        }

        // ---------------------------------------------------------------- RWR

        [Theory]
        [InlineData(true, 1.0f, false)]
        [InlineData(true, 3.1f, true)]
        [InlineData(false, 0.1f, true)] // A-065: destroyed emitter
        public void Strobe_EndsWithTheEmitter(bool alive, float age, bool over)
        {
            Assert.Equal(over, RwrStateLogic.IsStrobeOver(alive, age, 3.0f));
        }

        // ---------------------------------------------------------------- HUD

        /// <summary>
        /// A-034: helicopter that beams a radar above it at low height: only the rotor flash burns through.
        /// </summary>
        [Fact]
        public void BurnThrough_OfAHelicopterInTheNotch_UsesTheRotorFlash()
        {
            Vector3 own = new Vector3(0.0f, 50.0f, 0.0f);
            Vector3 radarPos = new Vector3(0.0f, 50.0f, 20000.0f);
            DopplerResult d = DopplerClutterProcessor.ProcessDopplerAndClutter(radarPos, Vector3.zero, own, new Vector3(60.0f, 0.0f, 0.0f),
                CnoEvilConfig.EffectiveNotchThreshold, true, 0.5f, 50.0f);
            Assert.True(d.IsInsideClutterNotch);

            RadarSpecs radar = RadarSpecs.CreateSeekerRadar();
            JammerSpecs jammer = JammerSpecs.CreateForIntensity(0.5f);
            float full = ElectronicWarfare.CalculateBurnThroughRange(8.0f, 10.0f, ref jammer, ref radar);
            float notch = ElectronicWarfare.CalculateBurnThroughRange(DopplerClutterProcessor.FilteredTargetRcs(ref d, 8.0f, 0.5f), 10.0f, ref jammer, ref radar);
            Assert.Equal(0.25f, notch / full, 3);
        }

        [Theory]
        [InlineData(true, true, 0.05f, false)]
        [InlineData(true, true, 0.1f, true)]
        [InlineData(false, true, 0.0f, true)]
        [InlineData(true, false, 0.0f, true)]
        public void TargetText_IsHeld_UntilItIsOldOrTheTargetChanges(bool sameTarget, bool sameTier, float age, bool due)
        {
            Assert.Equal(due, DisplayLogic.IsTextDue(sameTarget, sameTier, age)); // A-102
        }

        [Theory]
        [InlineData(true, 0.2f, true)]
        [InlineData(false, 0.0f, false)] // the RWR alone
        [InlineData(true, 1.0f, false)]  // no sensor any more
        public void MissileRange_NeedsASensorPosition(bool hasPosition, float age, bool shown)
        {
            Assert.Equal(shown, DisplayLogic.ShowsMissileRange(hasPosition, age, 0.4f)); // A-088
        }

        // A-064: vanilla radars scan each 4 s
        [Fact]
        public void StrobeTime_IsLongerThanOneScan()
        {
            Assert.True((float)CnoEvilConfig.RWRStrobePersistence_s.DefaultValue > 4.0f);
        }

        // ---------------------------------------------------------------- scene code (IL)

        private static List<string> Members(ModuleDefinition module, string type, string method)
        {
            return module.Types.Single(x => x.Name == type).Methods.Where(x => x.Name == method && x.HasBody)
                .SelectMany(m => m.Body.Instructions).Select(i => i.Operand as MemberReference).Where(r => r != null).Select(r => r.Name).ToList();
        }

        [Theory]
        // A-011
        [InlineData("PortalPageRadar", "TickStrobes", "CanHearJammer")]
        [InlineData("PortalPageRadar", "TickStrobes", "get_EffectiveBearingJitterDegrees")]
        // A-034
        [InlineData("FlightHUDEWIndicator", "EstimateBurnThroughRange", "FilteredTargetRcs")]
        // A-049, A-081
        [InlineData("SeekerDispersionHelper", "TryGetGuidanceAimPoint", "UsesDispersedAim")]
        // A-065
        [InlineData("PhysRWRReceiver", "Update", "IsStrobeOver")]
        [InlineData("PhysRWRReceiver", "ApplyRemoteThreat", "disabled")]
        // A-078, A-079
        [InlineData("TacScreenTacticalDisplay", "GetKnownState", "KnownState")]
        [InlineData("PortalPageRadar", "KnownState", "KnownState")]
        // A-080
        [InlineData("DynamicMapPatches", "TryGetLocatedPosition", "TryGetKnownPosition")]
        [InlineData("DynamicMapPatches", "UpdateStrobes", "LayoutSeeker")]
        [InlineData("DynamicMapPatches", "LayoutSeeker", "LastDirection")]
        [InlineData("DynamicMapPatches", "LayoutSeeker", "SeekerConeLength")]
        // A-082
        [InlineData("PortalPageTsd", "TickPlan", "TryGetKnownPosition")]
        // A-095
        [InlineData("MiG29InstrumentDriver_Sample_Patch", "WriteTarget", "TryGetKnownPosition")]
        // A-096
        [InlineData("TacScreenPortalMFD", "FindAutoEotsSlot", "_glassLayout")]
        // A-097
        [InlineData("TacScreenPortalMFD", "ResolveMainRect", "PagePairScale")]
        // A-083, A-084, A-085
        [InlineData("HMDPortalPages", "SizeTexture", "FitScale")]
        [InlineData("TacScreenPortalMFD", "ApplyRenderScale", "FitScale")]
        [InlineData("HMDPortalPages", "Place", "KeepOnScreen")]
        // A-102
        [InlineData("CombatHUD_ShowTargetInfo_Patch", "Postfix", "Get")]
        [InlineData("PhysicalHMDCenter_UpdateTargetInfo_Patch", "Postfix", "Get")]
        public void SceneCode_UsesTheRule(string type, string method, string rule)
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                Assert.Contains(rule, Members(module, type, method));
            }
        }

        /// <summary>
        /// These methods get no position from the unit itself.
        /// </summary>
        [Theory]
        [InlineData("PortalPageRadar", "TickStrobes")]                    // A-011
        [InlineData("SeekerDispersionHelper", "TryGetGuidanceAimPoint")] // A-081
        [InlineData("TacScreenTacticalDisplay", "GetKnownState")]        // A-078
        [InlineData("TacScreenTacticalDisplay", "UpdateThreatStrobes")]  // A-039
        public void SceneCode_DoesNotReadTheTruePosition(string type, string method)
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location))
            {
                List<string> members = Members(module, type, method);
                Assert.NotEmpty(members);
                Assert.DoesNotContain("get_position", members);
                Assert.DoesNotContain("IsTerminalPitbullMissile", members);
            }
        }
    }
}
