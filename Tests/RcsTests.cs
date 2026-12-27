using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CnoEvil.Core;
using Mono.Cecil;
using UnityEngine;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>
    /// RCS model: aspects, profiles, rotor flash, stores and overrides.
    /// </summary>
    public class RcsTests
    {
        // ---------------------------------------------------------------- aspects

        [Fact]
        public void Axes_AreNoseRightTop()
        {
            AspectRCSProfile p = new AspectRCSProfile { NoseRCS = 1, BeamRCS = 2, TailRCS = 3, DorsalRCS = 4, VentralRCS = 5 };
            Assert.Equal(1.0f, AspectRCS.AspectRcs(Vector3.forward, ref p), 4);
            Assert.Equal(2.0f, AspectRCS.AspectRcs(Vector3.right, ref p), 4);
            Assert.Equal(2.0f, AspectRCS.AspectRcs(Vector3.left, ref p), 4);
            Assert.Equal(3.0f, AspectRCS.AspectRcs(Vector3.back, ref p), 4);
            Assert.Equal(4.0f, AspectRCS.AspectRcs(Vector3.up, ref p), 4);
            Assert.Equal(5.0f, AspectRCS.AspectRcs(Vector3.down, ref p), 4);
        }

        [Fact]
        public void Aspect_HasNoStep_AndStaysInsideTheProfile()
        {
            foreach (KeyValuePair<string, VanillaData.UnitSize> unit in VanillaData.Units)
            {
                if (unit.Value.Kind != "Aircraft") continue;
                AspectRCSProfile p = Profile(unit.Key, unit.Value);
                float min = Mathf.Min(p.NoseRCS, Mathf.Min(p.TailRCS, p.VentralRCS)), max = Mathf.Max(p.BeamRCS, p.DorsalRCS);
                for (int el = -90; el <= 90; el += 5)
                {
                    float before = -1.0f;
                    for (int az = 0; az <= 360; az++)
                    {
                        double a = az * Math.PI / 180.0, e = el * Math.PI / 180.0;
                        float rcs = AspectRCS.AspectRcs(new Vector3((float)(Math.Sin(a) * Math.Cos(e)), (float)Math.Sin(e), (float)(Math.Cos(a) * Math.Cos(e))), ref p);
                        Assert.InRange(rcs, min * 0.999f, max * 1.001f);
                        if (before > 0.0f) Assert.InRange(rcs / before, 0.85f, 1.18f);
                        before = rcs;
                    }
                }
            }
        }

        [Fact]
        public void MissileProfile_FollowsTheGameValue_From001()
        {
            AspectRCSProfile aam = AspectRCSProfile.CreateMissile(0.01f);
            Assert.Equal(0.003f, aam.NoseRCS, 5);
            Assert.Equal(0.018f, aam.BeamRCS, 5);
            Assert.Equal(0.01f, aam.TailRCS, 5);
            Assert.Equal(0.015f, aam.DorsalRCS, 5);
            Assert.Equal(0.006f, AspectRCSProfile.CreateMissile(0.02f).NoseRCS, 5);
            // Smaller game values use the profile of 0.01 m2 (ADR-94)
            Assert.Equal(aam.NoseRCS, AspectRCSProfile.CreateMissile(0.001f).NoseRCS);
            Assert.Equal(aam.BeamRCS, AspectRCSProfile.CreateMissile(0.001f).BeamRCS);
        }

        [Fact]
        public void RotorFlash_NeedsATurningRotor()
        {
            AspectRCSProfile helo = AspectRCSProfile.CreateHelicopter(0.02f);
            AspectRCSProfile fighter = AspectRCSProfile.CreateFighter(0.02f);
            Assert.Equal(0.0f, AspectRCS.GetHelicopterRotorFlash(ref helo, 0.0f));
            Assert.Equal(0.0f, AspectRCS.GetHelicopterRotorFlash(ref helo, 0.3f));
            Assert.InRange(AspectRCS.GetHelicopterRotorFlash(ref helo, 0.45f), 0.0049f, 0.0051f);
            Assert.Equal(0.01f, AspectRCS.GetHelicopterRotorFlash(ref helo, 1.0f), 5);
            Assert.Equal(0.0f, AspectRCS.GetHelicopterRotorFlash(ref fighter, 1.0f));
        }

        // ---------------------------------------------------------------- stores

        [Fact]
        public void ExternalMount_IsPylonPlusLoadedRounds()
        {
            // AAM2_double: RCS 0.01, emptyRCS 0.001; full, one fired, empty, rearmed
            Assert.Equal(0.01f, DoubleMount(1, 1), 5);
            Assert.Equal(0.0055f, DoubleMount(0, 1), 5);
            Assert.Equal(0.001f, DoubleMount(0, 0), 5);
            Assert.Equal(0.01f, DoubleMount(1, 1), 5);
        }

        private readonly StoreRcsSum _sum = new StoreRcsSum();

        private float DoubleMount(int ammoA, int ammoB)
        {
            object hp = new object();
            _sum.Clear();
            _sum.AddHardpoint(hp, false, false, 0.001f, 0.0f);
            _sum.AddRounds(false, false, 0.01f, 0.0045f, ammoA, 0.0f);
            _sum.AddRounds(false, false, 0.01f, 0.0045f, ammoB, 0.0f);
            return _sum.Total;
        }

        [Fact]
        public void StoreWithoutAWeapon_CountsOnce()
        {
            // A-029, A-031: the radome of the EW-25 has no Weapon; a hardpoint in two stations counts one time
            object hp = new object();
            _sum.AddHardpoint(hp, false, false, 0.05f, 0.0f);
            _sum.AddHardpoint(hp, false, false, 0.05f, 0.0f);
            Assert.Equal(0.05f, _sum.Total, 5);
            Assert.True(_sum.IsCounted(hp));
            _sum.AddHardpoint(new object(), false, false, 0.05f, 0.0f);
            Assert.Equal(0.1f, _sum.Total, 5);
        }

        [Fact]
        public void DetachedHardpoint_AddsNothing()
        {
            // A-030: a torn off wing takes its stores away
            _sum.AddHardpoint(new object(), true, false, 0.05f, 0.0f);
            _sum.AddRounds(true, false, 0.1f, 0.05f, 2, 0.0f);
            Assert.Equal(0.0f, _sum.Total);
        }

        /// <summary>
        /// The scene code cannot run without the engine, so its IL is checked:
        /// A-028 the flight override reaches the missile; A-029 the stores come from the hardpoints; A-030 torn off parts are left out.
        /// </summary>
        [Theory]
        [InlineData("PhysRadarTarget", "InitializeProfile", "GetInFlightRCS")]
        [InlineData("AspectRCS", "CalculateStoresRCSPenalty", "hardpointSets")]
        [InlineData("AspectRCS", "IsDetached", "IsDetached")]
        [InlineData("PhysRadarTarget", "GetRotorSpeedRatio", "GetRPMRatio")]
        [InlineData("AspectRCS", "AddHardpoint", "IsGunMount")]
        public void SceneCode_Uses(string type, string method, string member)
        {
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(AspectRCS).Assembly.Location))
            {
                Assert.Contains(module.Types.Where(t => t.Name == type).SelectMany(t => t.Methods).Where(m => m.Name == method && m.HasBody)
                    .SelectMany(m => m.Body.Instructions), i => i.Operand is MemberReference && ((MemberReference)i.Operand).Name == member);
            }
        }

        [Fact]
        public void VanillaUnitRcs_IsOnlyAFallback()
        {
            // A-032: Unit.RCS has no aspect and is 1 m2 for every ship. These types read it only without a PhysRadarTarget.
            string[] fallback = { "PhysRadarTarget", "RadarSignalModel", "SARHSeeker_GetTrackingStrength_Patch", "FlightHUDEWIndicator" };
            using (ModuleDefinition module = ModuleDefinition.ReadModule(typeof(AspectRCS).Assembly.Location))
            {
                Assert.Empty(module.GetTypes().Where(t => !fallback.Contains(t.Name)).SelectMany(t => t.Methods).Where(m => m.HasBody)
                    .Where(m => m.Body.Instructions.Any(i => i.Operand is FieldReference && ((FieldReference)i.Operand).Name == "RCS" &&
                        ((FieldReference)i.Operand).DeclaringType.Name == "Unit")).Select(m => m.DeclaringType.Name + "." + m.Name));
            }
        }

        [Fact]
        public void Bay_IsHiddenUntilTheDoorsOpen()
        {
            Assert.Equal(0.0f, AspectRCS.HardpointRcs(true, 0.0f, 0.0f));
            Assert.Equal(0.25f, AspectRCS.HardpointRcs(true, 0.0f, 1.0f), 5);
            Assert.Equal(0.125f, AspectRCS.HardpointRcs(true, 0.0f, 0.5f), 5);
            // Enclosed pod: the shell always, a smaller cavity
            Assert.Equal(0.02f, AspectRCS.HardpointRcs(true, 0.02f, 0.0f), 5);
            Assert.Equal(0.17f, AspectRCS.HardpointRcs(true, 0.02f, 1.0f), 5);
            Assert.Equal(0.0f, AspectRCS.RoundsRcs(true, 0.1f, 0.0f, 2, 0.0f));
            Assert.Equal(0.1f, AspectRCS.RoundsRcs(true, 0.1f, 0.0f, 2, 0.5f), 5);
            Assert.Equal(0.0f, AspectRCS.RoundsRcs(false, 0.1f, 0.05f, 0, 0.0f));
        }

        [Fact]
        public void GunBay_OpensOnlyASmallCavity()
        {
            // FS-20: internal cannon behind doors that open while it fires; not more than the external 20 mm gun pod
            Assert.Equal(0.0f, AspectRCS.HardpointRcs(true, 0.0f, 0.0f, true));
            Assert.Equal(0.01f, AspectRCS.HardpointRcs(true, 0.0f, 1.0f, true), 5);
            // T/A-30: gun pod shell with doors
            Assert.Equal(0.013f, AspectRCS.HardpointRcs(true, 0.003f, 1.0f, true), 5);

            _sum.AddHardpoint(new object(), false, true, 0.0f, 1.0f, true);
            Assert.Equal(0.01f, _sum.Total, 5);
        }

        [Fact]
        public void FlightOverride_IsFoundByTheExactName()
        {
            float rcs;
            Assert.True(MunitionRCSDatabase.TryGetFlightOverride("mig29smt_KAB500L_info", out rcs));
            Assert.Equal(0.15f, rcs);
            Assert.False(MunitionRCSDatabase.TryGetFlightOverride("AAM2_info", out rcs));
            Assert.False(MunitionRCSDatabase.TryGetFlightOverride(null, out rcs));
        }

        // ---------------------------------------------------------------- vanilla units

        [Fact]
        public void ShipTable_HasEveryVanillaHull()
        {
            FieldInfo field = typeof(ShipRcsDatabase).GetField("s_byJsonKey", BindingFlags.Static | BindingFlags.NonPublic);
            Dictionary<string, float> table = (Dictionary<string, float>)field.GetValue(null);
            foreach (KeyValuePair<string, VanillaData.UnitSize> unit in VanillaData.Units)
            {
                if (unit.Value.Kind == "Ship") Assert.True(table.ContainsKey(unit.Key), unit.Key);
            }
        }

        [Fact]
        public void EveryCombatUnit_HasAGameRadarSize()
        {
            foreach (KeyValuePair<string, VanillaData.UnitSize> unit in VanillaData.Units)
            {
                if (unit.Value.Kind != "Unit") Assert.True(unit.Value.RadarSize > 0.0f, unit.Key);
            }
        }

        private static AspectRCSProfile Profile(string key, VanillaData.UnitSize u)
        {
            float rcs = Mathf.Max(0.0002f, u.RadarSize);
            if (u.Kind == "Aircraft")
            {
                if (key == "AttackHelo1" || key == "UtilityHelo1") return AspectRCSProfile.CreateHelicopter(rcs);
                return AspectRCSProfile.IsLargeAirframe(u.Length, u.Width) ? AspectRCSProfile.CreateLargeAircraft(rcs) : AspectRCSProfile.CreateFighter(rcs);
            }
            float broadside = AspectRCSProfile.BroadsideFromMean(rcs, u.Length, u.Width);
            if (u.Kind == "Ship")
            {
                FieldInfo field = typeof(ShipRcsDatabase).GetField("s_byJsonKey", BindingFlags.Static | BindingFlags.NonPublic);
                broadside = ((Dictionary<string, float>)field.GetValue(null))[key];
            }
            return AspectRCSProfile.CreateSurface(broadside, u.Length, u.Width, u.Height);
        }

        [Fact]
        public void WriteTable_WhenAPathIsGiven()
        {
            string path = Environment.GetEnvironmentVariable("CNOEVIL_RCS_TABLE");
            if (string.IsNullOrEmpty(path)) return;

            StringBuilder s = new StringBuilder();
            s.Append("# RCS of all units by aspect\n\nGenerated by `RcsTests` (set `CNOEVIL_RCS_TABLE` to this file) from the data of game 0.35.4. Do not edit by hand.\n\n");
            s.Append("m2, clean unit: no stores, closed bays. Flash = rotor flash (HERM) at full rotor speed, added to every aspect.\n");
            foreach (string kind in new[] { "Aircraft", "Munition", "Ship", "Vehicle", "Building", "Unit" })
            {
                s.Append("\n## ").Append(kind).Append("\n\n| jsonKey | Name | radarSize | Nose | Beam | Tail | Top | Belly | Flash |\n|---|---|---|---|---|---|---|---|---|\n");
                if (kind == "Munition")
                {
                    foreach (KeyValuePair<string, float> m in VanillaData.MunitionRadarSize) Row(s, m.Key, "", m.Value, AspectRCSProfile.CreateMissile(m.Value));
                    continue;
                }
                foreach (KeyValuePair<string, VanillaData.UnitSize> u in VanillaData.Units)
                {
                    if (u.Value.Kind == kind) Row(s, u.Key, u.Value.Name, u.Value.RadarSize, Profile(u.Key, u.Value));
                }
            }
            File.WriteAllText(path, s.ToString());
        }

        private static void Row(StringBuilder s, string key, string name, float size, AspectRCSProfile p)
        {
            s.Append("| ").Append(key).Append(" | ").Append(name);
            foreach (float v in new[] { size, p.NoseRCS, p.BeamRCS, p.TailRCS, p.DorsalRCS, p.VentralRCS, p.RotorHERM_RCS })
            {
                s.Append(" | ").Append(v.ToString("G3", CultureInfo.InvariantCulture).Contains("E") ? v.ToString("F0", CultureInfo.InvariantCulture) : v.ToString("G3", CultureInfo.InvariantCulture));
            }
            s.Append(" |\n");
        }
    }
}
