using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CnoEvil.Config;
using CnoEvil.Core;
using UnityEngine;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>
    /// Range of the vanilla radars on the vanilla targets. With the environment variable CNOEVIL_RANGE_TABLE (a file path)
    /// the test also writes the table.
    /// </summary>
    public class RadarRangeTableTests
    {
        private static readonly KeyValuePair<string, RadarTemplate>[] s_radars =
        {
            Radar("Radome1", RadarTemplate.HeavySBand), Radar("Radar_CJ1", RadarTemplate.HeavySBand),
            Radar("HLT-R", RadarTemplate.HeavySBand), Radar("RadarContainer1", RadarTemplate.HeavySBand),
            Radar("Destroyer1", RadarTemplate.NavalCBand), Radar("RadarSAM1", RadarTemplate.TacticalXBand),
            Radar("Multirole1", RadarTemplate.Fighter5thGenAESA), Radar("Fighter1", RadarTemplate.Fighter4thGen),
            Radar("VTOLTrainer1", RadarTemplate.Fighter4thGen),
        };

        private static readonly string[] s_munitions = { "AAM2", "ARM1", "ARM2", "AShM1", "AShM3", "CruiseMissile1", "SAM_Radar2", "ballisticMissile1" };

        public RadarRangeTableTests()
        {
            ConfigFixture.Ensure();
        }

        private static KeyValuePair<string, RadarTemplate> Radar(string key, RadarTemplate template)
        {
            return new KeyValuePair<string, RadarTemplate>(key, template);
        }

        private static RadarSpecs Specs(KeyValuePair<string, RadarTemplate> radar)
        {
            VanillaData.RadarData data = VanillaData.Radars[radar.Key];
            RadarSpecs specs = RadarSpecs.CreateTemplate(radar.Value);
            RadarSpecs.CalibrateToRange(ref specs, RadarSpecs.GetVanillaReferenceRange(data.MaxRange, data.MinSignal));
            return specs;
        }

        // Largest range (m) with a detection, noise only. The vanilla search stops at 2 x maxRange.
        private static float FreeRange(KeyValuePair<string, RadarTemplate> radar, float rcs)
        {
            RadarSpecs specs = Specs(radar);
            float noise = RadarPhysics.CalculateThermalNoiseFloor(specs.BandwidthHz, specs.NoiseFigureLinear);
            float low = 100.0f, high = 2.0f * VanillaData.Radars[radar.Key].MaxRange;
            for (int i = 0; i < 40; i++)
            {
                float mid = 0.5f * (low + high);
                if (RadarPhysics.CalculateSNRdB(RadarPhysics.CalculateEchoPower(mid, rcs, ref specs), noise, 0.0f, 0.0f) >= CnoEvilConfig.EffectiveMinSNR) low = mid;
                else high = mid;
            }
            return low;
        }

        // Tail chase over land: radar at 5000 m, target at 1000 m flies away with 220 m/s
        private static float TailChaseRange(KeyValuePair<string, RadarTemplate> radar, float rcs, float radarSpeed)
        {
            RadarSpecs specs = Specs(radar);
            float noise = RadarPhysics.CalculateThermalNoiseFloor(specs.BandwidthHz, specs.NoiseFigureLinear);
            float best = 0.0f;
            for (float ground = 4000.0f; ground < 2.0f * VanillaData.Radars[radar.Key].MaxRange; ground += 250.0f)
            {
                Vector3 from = new Vector3(0.0f, 5000.0f, 0.0f), to = new Vector3(0.0f, 1000.0f, ground);
                float dist = (to - from).magnitude;
                DopplerResult d = DopplerClutterProcessor.ProcessDopplerAndClutter(from, new Vector3(0.0f, 0.0f, radarSpeed), to,
                    new Vector3(0.0f, 0.0f, 220.0f), CnoEvilConfig.EffectiveNotchThreshold, false, 0.0f, 1000.0f, false, 5000.0f);
                float clutter = RadarPhysics.CalculateClutterPower(dist, d.ElevationAngleDeg, 5000.0f, 1000.0f, ref specs) *
                                DopplerClutterProcessor.ClutterDopplerSuppression(ref d, CnoEvilConfig.EffectiveRadarSidelobeClutterDb);
                if (RadarPhysics.CalculateSNRdB(RadarPhysics.CalculateEchoPower(dist, rcs, ref specs), noise, clutter, 0.0f) >= CnoEvilConfig.EffectiveMinSNR) best = dist;
            }
            return best;
        }

        private static AspectRCSProfile Profile(string key, float rcs)
        {
            switch (key)
            {
                case "AttackHelo1":
                case "UtilityHelo1": return AspectRCSProfile.CreateHelicopter(rcs);
                case "CargoJet1":
                case "QuadVTOL1":
                case "Darkreach":
                case "FastBomber1": return AspectRCSProfile.CreateLargeAircraft(rcs);
                default: return AspectRCSProfile.CreateFighter(rcs);
            }
        }

        [Fact]
        public void OneSquareMetre_IsDetectedAtTheReferenceRange()
        {
            foreach (KeyValuePair<string, RadarTemplate> radar in s_radars)
            {
                VanillaData.RadarData data = VanillaData.Radars[radar.Key];
                float reference = Math.Min(2.0f * data.MaxRange, data.MaxRange / data.MinSignal);
                Assert.InRange(FreeRange(radar, 1.0f), reference * 0.995f, reference * 1.005f);
            }
        }

        [Fact]
        public void TailChase_IsShorterForAMovingRadar()
        {
            KeyValuePair<string, RadarTemplate> fighter = Radar("Fighter1", RadarTemplate.Fighter4thGen);
            Assert.True(TailChaseRange(fighter, 0.2f, 250.0f) < TailChaseRange(fighter, 0.2f, 0.0f));
        }

        [Fact]
        public void TailChase_StillShowsACleanFighter()
        {
            // ADR-93: at the default sidelobe level a fighter radar detects the tail of Fighter1 below it, but not a stealth airframe
            KeyValuePair<string, RadarTemplate> fighter = Radar("Fighter1", RadarTemplate.Fighter4thGen);
            Assert.True(TailChaseRange(fighter, Profile("Fighter1", 0.08f).TailRCS, 250.0f) > 30000.0f);
            Assert.Equal(0.0f, TailChaseRange(fighter, Profile("SmallFighter1", 0.001f).TailRCS, 250.0f));
        }

        [Fact]
        public void WriteTable_WhenAPathIsGiven()
        {
            string path = Environment.GetEnvironmentVariable("CNOEVIL_RANGE_TABLE");
            if (string.IsNullOrEmpty(path)) return;

            StringBuilder s = new StringBuilder();
            s.Append("# Radar range by target\n\nGenerated by `RadarRangeTableTests` (set `CNOEVIL_RANGE_TABLE` to this file). Do not edit by hand.\n\n");
            s.Append("Range in km at `MinSNR_dB`, default config: nose / beam / tail. Clean target (no stores, no ECM), noise only: no clutter, notch, ");
            s.Append("multipath or horizon. `=` : the limit is the vanilla search range, 2 x `maxRange`.\n\n| Target | radarSize |");
            foreach (KeyValuePair<string, RadarTemplate> r in s_radars) s.Append(' ').Append(r.Key).Append(" |");
            s.Append("\n|---|---|");
            foreach (KeyValuePair<string, RadarTemplate> r in s_radars) s.Append("---|");
            s.Append('\n');
            foreach (KeyValuePair<string, float> a in VanillaData.AircraftRadarSize) Row(s, a.Key, a.Value, Profile(a.Key, a.Value));
            foreach (string m in s_munitions) Row(s, m, VanillaData.MunitionRadarSize[m], AspectRCSProfile.CreateMissile(VanillaData.MunitionRadarSize[m]));

            s.Append("\n## Tail chase in look-down\n\nRadar at 5000 m, target at 1000 m over land that flies away with 220 m/s, tail aspect. ");
            s.Append("`250` : radar at 250 m/s (correct). `0` : radar speed zero, as before the fix of A-020 (no sidelobe clutter).\n\n");
            s.Append("| Target | Fighter1 250 | Fighter1 0 | Multirole1 250 | Multirole1 0 |\n|---|---|---|---|---|\n");
            foreach (KeyValuePair<string, float> a in VanillaData.AircraftRadarSize)
            {
                float tail = Profile(a.Key, a.Value).TailRCS;
                s.Append("| ").Append(a.Key);
                foreach (int i in new[] { 7, 6 })
                {
                    s.Append(" | ").Append(Km(TailChaseRange(s_radars[i], tail, 250.0f)));
                    s.Append(" | ").Append(Km(TailChaseRange(s_radars[i], tail, 0.0f)));
                }
                s.Append(" |\n");
            }
            File.WriteAllText(path, s.ToString());
        }

        private static void Row(StringBuilder s, string key, float size, AspectRCSProfile p)
        {
            s.Append("| ").Append(key).Append(" | ").Append(size.ToString(CultureInfo.InvariantCulture)).Append(" |");
            foreach (KeyValuePair<string, RadarTemplate> r in s_radars)
            {
                float limit = 2.0f * VanillaData.Radars[r.Key].MaxRange * 0.999f;
                float[] v = { FreeRange(r, p.NoseRCS), FreeRange(r, p.BeamRCS), FreeRange(r, p.TailRCS) };
                for (int i = 0; i < 3; i++) s.Append(i == 0 ? " " : " / ").Append(Km(v[i])).Append(v[i] >= limit ? "=" : "");
                s.Append(" |");
            }
            s.Append('\n');
        }

        private static string Km(float metres)
        {
            return (metres * 0.001f).ToString("F0", CultureInfo.InvariantCulture);
        }
    }
}
