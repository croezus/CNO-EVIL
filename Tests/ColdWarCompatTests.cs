using System.Collections.Generic;
using System.Reflection;
using Xunit;
using CnoEvil.Core;

namespace CnoEvil.Tests
{
    public class ColdWarCompatTests
    {
        [Theory]
        [InlineData(ColdWarCompat.KeyS75Launcher, false, ColdWarCompat.KeySnr75, true)]
        [InlineData(ColdWarCompat.KeySnr75, true, ColdWarCompat.KeyP12, true)]
        [InlineData(ColdWarCompat.KeySnr75, true, ColdWarCompat.KeyP15, true)]
        [InlineData(ColdWarCompat.KeyS125Launcher, false, ColdWarCompat.KeySnr125, true)]
        [InlineData(ColdWarCompat.KeySnr125, true, "RadarTruck1", true)]
        [InlineData(ColdWarCompat.KeyS200Launcher, false, ColdWarCompat.KeySquarePair, true)]
        [InlineData(ColdWarCompat.KeySquarePair, true, ColdWarCompat.KeyP35, true)]
        [InlineData(ColdWarCompat.KeySquarePair, true, ColdWarCompat.KeyPrv17, true)]
        [InlineData(ColdWarCompat.KeyS300Launcher, false, ColdWarCompat.KeyFlapLid, true)]
        [InlineData(ColdWarCompat.KeyFlapLid, true, ColdWarCompat.KeyTinShield, true)]
        [InlineData(ColdWarCompat.KeyFlapLid, true, ColdWarCompat.KeyClamShell, true)]
        [InlineData(ColdWarCompat.KeyHawkLauncher, false, ColdWarCompat.KeyHpir, true)]
        [InlineData(ColdWarCompat.KeyHpir, true, ColdWarCompat.KeyPar, true)]
        [InlineData(ColdWarCompat.KeyHpir, true, ColdWarCompat.KeyCwar, true)]
        [InlineData(ColdWarCompat.KeyPac1Launcher, false, ColdWarCompat.KeyMpq53, true)]
        [InlineData(ColdWarCompat.KeyPac2Launcher, false, ColdWarCompat.KeyMpq53, true)]
        [InlineData(ColdWarCompat.KeyBukLauncher, true, ColdWarCompat.KeyBukRadar, true)]
        public void CwspBatteryLinksMatchSymmetricallyAt1000Meters(string keyA, bool radarA, string keyB, bool radarB)
        {
            float radiusAB;
            Assert.True(ColdWarCompat.IsCwspBatteryLink(keyA, radarA, keyB, radarB, out radiusAB));
            Assert.Equal(ColdWarCompat.CwspLinkMeters, radiusAB);

            float radiusBA;
            Assert.True(ColdWarCompat.IsCwspBatteryLink(keyB, radarB, keyA, radarA, out radiusBA));
            Assert.Equal(ColdWarCompat.CwspLinkMeters, radiusBA);
        }

        [Theory]
        [InlineData(ColdWarCompat.KeyS75Launcher, false, ColdWarCompat.KeyFlapLid, true)]
        [InlineData(ColdWarCompat.KeyS300Launcher, false, ColdWarCompat.KeyMpq53, true)]
        [InlineData(ColdWarCompat.KeySnr75, true, ColdWarCompat.KeySnr125, true)]
        [InlineData(ColdWarCompat.KeySnr125, true, ColdWarCompat.KeyPrv17, true)]
        [InlineData(ColdWarCompat.KeyFlapLid, true, ColdWarCompat.KeyP35, true)]
        [InlineData(ColdWarCompat.KeyBukLauncher, true, ColdWarCompat.KeyTinShield, true)]
        [InlineData("SAM1", false, "RadarTruck1", true)]
        public void UnrelatedUnitsDoNotFormCwspBatteryLink(string keyA, bool radarA, string keyB, bool radarB)
        {
            float radius;
            Assert.False(ColdWarCompat.IsCwspBatteryLink(keyA, radarA, keyB, radarB, out radius));
            Assert.Equal(0.0f, radius);
        }

        [Fact]
        public void KeyClassifiersAndCacheClearWorkWithoutPlugins()
        {
            Assert.True(ColdWarCompat.IsCwspDirectorKey(ColdWarCompat.KeySnr75));
            Assert.True(ColdWarCompat.IsCwspDirectorKey(ColdWarCompat.KeySnr125));
            Assert.True(ColdWarCompat.IsCwspDirectorKey(ColdWarCompat.KeySquarePair));
            Assert.True(ColdWarCompat.IsCwspDirectorKey(ColdWarCompat.KeyFlapLid));
            Assert.True(ColdWarCompat.IsCwspDirectorKey(ColdWarCompat.KeyHpir));
            Assert.True(ColdWarCompat.IsCwspDirectorKey(ColdWarCompat.KeyMpq53));
            Assert.False(ColdWarCompat.IsCwspDirectorKey(ColdWarCompat.KeyP35));
            Assert.True(ColdWarCompat.IsCwspUnitKey(ColdWarCompat.KeyBukLauncher));
            Assert.False(ColdWarCompat.IsCwspUnitKey("SAM1"));
            ColdWarCompat.ClearAll();
        }

        [Fact]
        public void CwspFireControlRadarsHavePhysicalBandOverrides()
        {
            FieldInfo field = typeof(PlatformOverrides).GetField("s_byJsonKey", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(field);
            var table = (Dictionary<string, PlatformOverride>)field.GetValue(null);

            Assert.Equal(RadarTemplate.TacticalXBand, table[ColdWarCompat.KeySnr75].Radar);
            Assert.Equal(RadarTemplate.TacticalXBand, table[ColdWarCompat.KeySnr125].Radar);
            Assert.Equal(RadarTemplate.TacticalXBand, table[ColdWarCompat.KeySquarePair].Radar);
            Assert.Equal(RadarTemplate.TacticalXBand, table[ColdWarCompat.KeyFlapLid].Radar);
            Assert.Equal(RadarTemplate.TacticalXBand, table[ColdWarCompat.KeyHpir].Radar);
            Assert.Equal(RadarTemplate.TacticalXBand, table[ColdWarCompat.KeyCwar].Radar);
            Assert.Equal(RadarTemplate.NavalCBand, table[ColdWarCompat.KeyMpq53].Radar);
        }

        [Fact]
        public void CwnpShipsHaveBroadsideRcsEntries()
        {
            FieldInfo field = typeof(ShipRcsDatabase).GetField("s_byJsonKey", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(field);
            var table = (Dictionary<string, float>)field.GetValue(null);

            Assert.True(table["cwnp_Sarych956"] > 100000.0f);
            Assert.True(table["cwnp_CG47"] > 140000.0f);
            Assert.True(table["cwnp_CG52"] > 140000.0f);
            Assert.True(table["cwnp_DDG993"] > 140000.0f);
            Assert.True(table["cwnp_Atlant1164"] > 180000.0f);
            Assert.True(table["cwnp_Orlan1144"] > 600000.0f);
        }

        [Fact]
        public void HeavyColdWarMissilesHaveFlightRcsOverrides()
        {
            FieldInfo field = typeof(MunitionRCSDatabase).GetField("s_flightRcsOverride", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(field);
            var table = (Dictionary<string, float>)field.GetValue(null);

            Assert.Equal(0.25f, table["cwnp_BazaltInfo"]);
            Assert.Equal(0.30f, table["cwnp_GranitInfo"]);
            Assert.Equal(0.15f, table["cwnp_MoskitInfo"]);
            Assert.Equal(0.05f, table["cwnp_RGM109BInfo"]);
            Assert.Equal(0.05f, table["cwnp_RGM109CInfo"]);
            Assert.Equal(0.03f, table["cwnp_RGM84DInfo"]);
            Assert.Equal(0.15f, table["cwsp_WeaponInfo"]);
            Assert.Equal(0.30f, table["cwsp_GammonInfo"]);
        }
    }
}
