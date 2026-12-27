using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;

namespace CnoEvil.Core
{
    /// <summary>
    /// Soft-dependency integration layer for Cold War SAM Pack (CWSP, no.ground.s75battery) and
    /// Cold War Naval Pack (CWNP, no.cwnp.naval). All reflection lookups are cached once per session
    /// and component lookups are cached per scene so hot paths stay allocation-free and avoid per-frame
    /// GetComponent calls. If either plugin is absent or its internal API changes, every check degrades
    /// safely without throwing.
    /// </summary>
    public static class ColdWarCompat
    {
        public const string SamPackGuid = "no.ground.s75battery";
        public const string NavalPackGuid = "no.cwnp.naval";

        // CWSP battery link radius (Rules.RadarLink / Rules.LauncherLink = 1000 m)
        public const float CwspLinkMeters = 1000.0f;
        public const float CwspLinkLimitMeters = 900.0f;
        public const float CwspRelocateKeepMeters = 950.0f;

        // Canonical CWSP jsonKeys (CatalogKeys.cs)
        public const string KeyS75Launcher = "cwsp_Launcher";
        public const string KeySnr75 = "cwsp_Director";
        public const string KeyP12 = "cwsp_P12";
        public const string KeyP15 = "cwsp_P15";
        public const string KeyS125Launcher = "cwsp_Neva";
        public const string KeySnr125 = "cwsp_SNR125";
        public const string KeyS200Launcher = "cwsp_Gammon";
        public const string KeySquarePair = "cwsp_SquarePair";
        public const string KeyP35 = "cwsp_P35";
        public const string KeyPrv17 = "cwsp_PRV17";
        public const string KeyS300Launcher = "cwsp_S300P";
        public const string KeyFlapLid = "cwsp_FlapLid";
        public const string KeyTinShield = "cwsp_TinShield";
        public const string KeyClamShell = "cwsp_ClamShell";
        public const string KeyHawkLauncher = "cwsp_Hawk";
        public const string KeyHpir = "cwsp_HPIR";
        public const string KeyPar = "cwsp_PAR";
        public const string KeyCwar = "cwsp_CWAR";
        public const string KeyPac1Launcher = "cwsp_PAC1";
        public const string KeyPac2Launcher = "cwsp_PAC2";
        public const string KeyMpq53 = "cwsp_MPQ53";
        public const string KeyBukLauncher = "cwsp_Buk";
        public const string KeyBukRadar = "cwsp_BukRadar";
        public const string KeyAdats = "cwsp_Adats";

        public const string KeyNevaRound = "cwsp_NevaRound";
        public const string KeyHawkRound = "cwsp_HawkRound";
        public const string KeyAdatsRound = "cwsp_AdatsRound";
        public const string KeyPac1Round = "cwsp_PAC1Round";
        public const string KeyPac2Round = "cwsp_PAC2Round";

        private static bool s_probed;
        private static bool s_samInstalled;
        private static bool s_navalInstalled;

        // CWSP reflection handles
        private static Type s_batteryUnitType;
        private static Type s_shotLifetimeType;
        private static MethodInfo s_canAdmitMethod;
        private static MethodInfo s_tracksMethod;
        private static FieldInfo s_singleChannelField;
        private static FieldInfo s_shotSlotField;
        private static MethodInfo s_matchesLaunchMethod;
        private static Func<Missile, Unit, bool> s_adatsVisible;

        // CWNP reflection handles
        private static Type s_osaDirectorType;

        // Per-scene caches keyed by UnityEngine.Object.GetInstanceID() (lazily created, cleared in ClearAll)
        private static Dictionary<int, Component> s_batteryUnitCache;
        private static Dictionary<int, Component> s_shotLifetimeCache;
        private static Dictionary<int, bool> s_osaRadarCache;
        private static Dictionary<int, Radar[]> s_shipRadarsCache;
        private static readonly object[] s_oneArg = new object[1];
        private static readonly object[] s_twoArgs = new object[2];

        public static bool SamPackInstalled
        {
            get
            {
                EnsureProbed();
                return s_samInstalled;
            }
        }

        public static bool NavalPackInstalled
        {
            get
            {
                EnsureProbed();
                return s_navalInstalled;
            }
        }

        private static void EnsureProbed()
        {
            if (s_probed) return;
            s_probed = true;

            try
            {
                if (Chainloader.PluginInfos == null) return;

                PluginInfo samInfo;
                if (Chainloader.PluginInfos.TryGetValue(SamPackGuid, out samInfo) && samInfo != null && samInfo.Instance != null)
                {
                    s_samInstalled = true;
                    Assembly samAsm = samInfo.Instance.GetType().Assembly;
                    const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                    const BindingFlags staticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

                    s_batteryUnitType = samAsm.GetType("S75Pack.BatteryUnit", false);
                    if (s_batteryUnitType != null)
                    {
                        s_canAdmitMethod = s_batteryUnitType.GetMethod("CanAdmit", flags, null, new Type[] { typeof(Unit) }, null);
                        s_tracksMethod = s_batteryUnitType.GetMethod("Tracks", flags, null, new Type[] { typeof(Unit) }, null);
                        s_singleChannelField = s_batteryUnitType.GetField("singleChannel", flags);
                    }

                    s_shotLifetimeType = samAsm.GetType("S75Pack.ShotLifetime", false);
                    if (s_shotLifetimeType != null)
                    {
                        s_shotSlotField = s_shotLifetimeType.GetField("slot", flags);
                        s_matchesLaunchMethod = s_shotLifetimeType.GetMethod("MatchesLaunch", flags, null, new Type[] { typeof(Radar), typeof(Unit) }, null);
                    }

                    Type adatsType = samAsm.GetType("S75Pack.AdatsContact", false);
                    if (adatsType != null)
                    {
                        MethodInfo visible = adatsType.GetMethod("Visible", staticFlags, null, new Type[] { typeof(Missile), typeof(Unit) }, null);
                        if (visible != null && visible.ReturnType == typeof(bool))
                        {
                            s_adatsVisible = (Func<Missile, Unit, bool>)Delegate.CreateDelegate(typeof(Func<Missile, Unit, bool>), visible);
                        }
                    }
                }

                PluginInfo navalInfo;
                if (Chainloader.PluginInfos.TryGetValue(NavalPackGuid, out navalInfo) && navalInfo != null && navalInfo.Instance != null)
                {
                    s_navalInstalled = true;
                    Assembly navalAsm = navalInfo.Instance.GetType().Assembly;
                    s_osaDirectorType = navalAsm.GetType("ColdWarNaval.OsaDirector", false);
                }
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("ColdWarCompat.EnsureProbed", ex);
            }
        }

        public static void ClearAll()
        {
            if (s_batteryUnitCache != null) s_batteryUnitCache.Clear();
            if (s_shotLifetimeCache != null) s_shotLifetimeCache.Clear();
            if (s_osaRadarCache != null) s_osaRadarCache.Clear();
            if (s_shipRadarsCache != null) s_shipRadarsCache.Clear();
        }

        // ------------------------------------------------------------------ CWSP directors & seekers

        public static bool IsCwspDirectorKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return key == KeySnr75 || key == KeySnr125 || key == KeySquarePair ||
                   key == KeyFlapLid || key == KeyHpir || key == KeyMpq53;
        }

        public static bool IsCwspNonScanningRadar(Unit unit)
        {
            if (unit == null || unit.definition == null) return false;
            return unit.definition.jsonKey == KeyPrv17;
        }

        private static Component GetBatteryUnit(Unit unit)
        {
            if (unit == null || s_batteryUnitType == null) return null;
            if (s_batteryUnitCache == null) s_batteryUnitCache = new Dictionary<int, Component>();
            int id = unit.GetInstanceID();
            Component comp;
            if (!s_batteryUnitCache.TryGetValue(id, out comp) || comp == null)
            {
                // A missing component is not cached: the plugin can add it after the first query (A-092)
                comp = unit.GetComponent(s_batteryUnitType);
                if (comp != null) s_batteryUnitCache[id] = comp;
            }
            return comp;
        }

        private static Component GetShotLifetime(Missile missile)
        {
            if (missile == null || s_shotLifetimeType == null) return null;
            if (s_shotLifetimeCache == null) s_shotLifetimeCache = new Dictionary<int, Component>();
            int id = missile.GetInstanceID();
            Component comp;
            if (!s_shotLifetimeCache.TryGetValue(id, out comp) || comp == null)
            {
                comp = missile.GetComponent(s_shotLifetimeType);
                if (comp != null) s_shotLifetimeCache[id] = comp;
            }
            return comp;
        }

        /// <summary>
        /// Enforces CWSP fire-control director sector, support-radar link, and channel limits inside
        /// CNO-EVIL's Radar.CanSeeRadarReturn prefix (since CWSP yields TrackingGate when CNO-EVIL is active).
        /// Non-director units always return true.
        /// </summary>
        public static bool CanCwspDirectorAdmit(Radar radar, Unit target)
        {
            if (!SamPackInstalled || radar == null || target == null || s_canAdmitMethod == null) return true;
            Unit owner = radar.GetAttachedUnit();
            if (owner == null || owner.definition == null || !IsCwspDirectorKey(owner.definition.jsonKey)) return true;

            try
            {
                Component battery = GetBatteryUnit(owner);
                if (battery == null) return true;
                s_oneArg[0] = target;
                bool ok = (bool)s_canAdmitMethod.Invoke(battery, s_oneArg);
                s_oneArg[0] = null;
                return ok;
            }
            catch (Exception ex)
            {
                s_oneArg[0] = null;
                PatchErrorLog.Once("ColdWarCompat.CanCwspDirectorAdmit", ex);
                return true;
            }
        }

        /// <summary>
        /// True when a separate CWSP fire-control director (which carries no weapons/turrets of its own, so
        /// vanilla Unit.CheckIsTarget is always false) is actively tracking the given target.
        /// Used by RadarLockModel to emit Track/HardLock RWR states.
        /// </summary>
        public static bool IsCwspDirectorTracking(Unit radarUnit, Unit target)
        {
            if (!SamPackInstalled || radarUnit == null || target == null || s_tracksMethod == null) return false;
            if (radarUnit.definition == null || !IsCwspDirectorKey(radarUnit.definition.jsonKey)) return false;

            try
            {
                Component battery = GetBatteryUnit(radarUnit);
                if (battery == null) return false;
                s_oneArg[0] = target;
                bool tracking = (bool)s_tracksMethod.Invoke(battery, s_oneArg);
                s_oneArg[0] = null;
                return tracking;
            }
            catch (Exception ex)
            {
                s_oneArg[0] = null;
                PatchErrorLog.Once("ColdWarCompat.IsCwspDirectorTracking", ex);
                return false;
            }
        }

        /// <summary>
        /// Enforces CWSP guidance channel and optical/beam-rider rules inside CNO-EVIL's
        /// SARHSeeker.GetTrackingStrength prefix (since CWSP yields GameRadarLink when CNO-EVIL is active):
        /// - ADATS MIM-146: requires AdatsContact.Visible on LocalSim.
        /// - S-125 / MIM-23 Hawk: requires matching SNR-125 / HPIR single-channel slot and live track on server.
        /// - CWSP directors (SNR-75, Flap Lid, Square Pair, MPQ-53): requires director live track on server.
        /// All other missiles return true.
        /// </summary>
        public static bool CanCwspSeekerGuide(Missile missile, Radar illuminator, Unit target)
        {
            if (!SamPackInstalled || missile == null || missile.definition == null) return true;
            string roundKey = missile.definition.jsonKey;
            if (string.IsNullOrEmpty(roundKey) || !roundKey.StartsWith("cwsp_", StringComparison.Ordinal)) return true;

            try
            {
                if (roundKey == KeyAdatsRound)
                {
                    if (missile.LocalSim && s_adatsVisible != null && target != null)
                    {
                        return s_adatsVisible(missile, target);
                    }
                    return true;
                }

                if (illuminator == null) return false;
                Unit station = illuminator.GetAttachedUnit();
                if (station == null || station.disabled || station.definition == null) return false;
                string stationKey = station.definition.jsonKey;

                bool neva = roundKey == KeyNevaRound;
                bool hawk = roundKey == KeyHawkRound;
                if (neva || hawk)
                {
                    string expectedStation = neva ? KeySnr125 : KeyHpir;
                    if (stationKey != expectedStation) return false;
                    if (!station.IsServer || target == null) return true;
                    if (s_singleChannelField == null || s_shotSlotField == null || s_matchesLaunchMethod == null || s_tracksMethod == null) return true;

                    Component panel = GetBatteryUnit(station);
                    Component record = GetShotLifetime(missile);
                    if (panel == null || record == null) return true;

                    object slot = s_shotSlotField.GetValue(record);
                    object activeChannel = s_singleChannelField.GetValue(panel);
                    if (slot == null || !ReferenceEquals(activeChannel, slot)) return false;

                    s_twoArgs[0] = illuminator;
                    s_twoArgs[1] = target;
                    bool matches = (bool)s_matchesLaunchMethod.Invoke(record, s_twoArgs);
                    s_twoArgs[0] = null;
                    s_twoArgs[1] = null;
                    if (!matches) return false;

                    s_oneArg[0] = target;
                    bool tracks = (bool)s_tracksMethod.Invoke(panel, s_oneArg);
                    s_oneArg[0] = null;
                    return tracks;
                }

                if (roundKey == KeyPac1Round || roundKey == KeyPac2Round)
                {
                    return stationKey == KeyMpq53;
                }

                // Other CWSP rounds guided by a CWSP director (S-75, S-200, S-300P; excludes naval S-300F Fort / Sarych Buk)
                if (IsCwspDirectorKey(stationKey) && station.IsServer && target != null && s_tracksMethod != null)
                {
                    Component panel = GetBatteryUnit(station);
                    if (panel != null)
                    {
                        s_oneArg[0] = target;
                        bool tracks = (bool)s_tracksMethod.Invoke(panel, s_oneArg);
                        s_oneArg[0] = null;
                        return tracks;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                s_oneArg[0] = null;
                s_twoArgs[0] = null;
                s_twoArgs[1] = null;
                PatchErrorLog.Once("ColdWarCompat.CanCwspSeekerGuide", ex);
                return true;
            }
        }

        // ------------------------------------------------------------------ CWSP battery topology (pure, unit-testable)

        /// <summary>
        /// True when two CWSP units belong to the same SAM battery link (launcher-to-director or
        /// director-to-search/height-finder radar, or Buk-to-9S18). linkRadiusMeters is 1000 m.
        /// Pure key/type logic so DynamicPlacement and xUnit tests can evaluate it without scene state.
        /// </summary>
        public static bool IsCwspBatteryLink(string keyA, bool isRadarA, string keyB, bool isRadarB, out float linkRadiusMeters)
        {
            linkRadiusMeters = 0.0f;
            if (string.IsNullOrEmpty(keyA) || string.IsNullOrEmpty(keyB)) return false;

            if (MatchesDirectedPair(keyA, isRadarA, keyB, isRadarB) || MatchesDirectedPair(keyB, isRadarB, keyA, isRadarA))
            {
                linkRadiusMeters = CwspLinkMeters;
                return true;
            }
            return false;
        }

        private static bool MatchesDirectedPair(string fromKey, bool fromIsRadar, string toKey, bool toIsRadar)
        {
            switch (fromKey)
            {
                case KeyS75Launcher:
                    return toKey == KeySnr75;
                case KeySnr75:
                    return toKey == KeyP12 || toKey == KeyP15 || (toIsRadar && !IsCwspDirectorKey(toKey) && toKey != KeyPrv17);
                case KeyS125Launcher:
                    return toKey == KeySnr125;
                case KeySnr125:
                    return toIsRadar && !IsCwspDirectorKey(toKey) && toKey != KeyPrv17;
                case KeyS200Launcher:
                    return toKey == KeySquarePair;
                case KeySquarePair:
                    return toKey == KeyP35 || toKey == KeyPrv17;
                case KeyS300Launcher:
                    return toKey == KeyFlapLid;
                case KeyFlapLid:
                    return toKey == KeyTinShield || toKey == KeyClamShell;
                case KeyHawkLauncher:
                    return toKey == KeyHpir;
                case KeyHpir:
                    return toKey == KeyPar || toKey == KeyCwar;
                case KeyPac1Launcher:
                case KeyPac2Launcher:
                    return toKey == KeyMpq53;
                case KeyBukLauncher:
                    return toKey == KeyBukRadar;
                default:
                    return false;
            }
        }

        public static bool IsCwspUnitKey(string key)
        {
            return !string.IsNullOrEmpty(key) && key.StartsWith("cwsp_", StringComparison.Ordinal);
        }

        // ------------------------------------------------------------------ CWNP multi-radar ships

        /// <summary>
        /// True when a Radar component belongs to a CWNP OsaDirector (Pop Group short-range X-band tracker
        /// mounted on Prj. 1164 Atlant or Prj. 1144 Orlan). Cached per Radar to avoid per-frame GetComponent.
        /// </summary>
        public static bool IsCwnpOsaRadar(Radar radar)
        {
            if (!NavalPackInstalled || radar == null || s_osaDirectorType == null) return false;
            if (s_osaRadarCache == null) s_osaRadarCache = new Dictionary<int, bool>();
            int id = radar.GetInstanceID();
            bool isOsa;
            if (!s_osaRadarCache.TryGetValue(id, out isOsa))
            {
                isOsa = radar.GetComponent(s_osaDirectorType) != null;
                s_osaRadarCache[id] = isOsa;
            }
            return isOsa;
        }

        /// <summary>
        /// Cached list of all Radar components on a Ship (supports multi-radar cruisers such as CWNP Atlant
        /// and Orlan without per-frame GetComponentsInChildren calls).
        /// </summary>
        public static Radar[] GetShipRadars(Ship ship)
        {
            if (ship == null) return null;
            if (s_shipRadarsCache == null) s_shipRadarsCache = new Dictionary<int, Radar[]>();
            int id = ship.GetInstanceID();
            Radar[] radars;
            if (!s_shipRadarsCache.TryGetValue(id, out radars))
            {
                radars = ship.GetComponentsInChildren<Radar>(true);
                s_shipRadarsCache[id] = radars;
            }
            return radars;
        }
    }
}
