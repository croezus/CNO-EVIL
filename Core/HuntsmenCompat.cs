using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using CnoEvil.Components;
using CnoEvil.Config;
using CnoEvil.Patches;

namespace CnoEvil.Core
{
    /// <summary>
    /// FR-80 Huntsman (nukeops.huntsmen). Two parts (ADR-89, ADR-90):
    /// - its towed decoy ECHO becomes an active decoy of the CNO-EVIL model (ChaffCloud with TowedBody): the radar and
    ///   seeker rules decide the capture, the plugin keeps the cable, the fuse and the loss of the decoy;
    /// - its own displays and voice get the positions that the faction and the own sensors know.
    /// The types are found by name. Without the plugin, or after a rename, the patches are skipped.
    /// </summary>
    public static class HuntsmenCompat
    {
        public const string PluginGuid = "nukeops.huntsmen";
        private const string Ns = "NukeOps.NX.";

        // Place of a contact that has a measured bearing and no range: past the edge of every FR-80 page, which draw
        // such a point on their rim
        private const float BearingOnlyRange = 60000.0f;

        /// <summary>
        /// The declared method of a plugin type, as a list for TargetMethods (empty when the mod is not installed).
        /// </summary>
        public static List<MethodBase> Method(string typeName, string name)
        {
            List<MethodBase> list = new List<MethodBase>();
            Type t = AccessTools.TypeByName(Ns + typeName);
            if (t == null) return list;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            MethodInfo[] methods = t.GetMethods(flags);
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name == name) list.Add(methods[i]);
            }
            return list;
        }

        #region Displays

        private static bool s_startupResolved;
        private static Type s_startupType;

        /// <summary>
        /// The self-test of the FR-80 screens (HuntsmenStartup), or null. It keeps every screen dark until the throttle
        /// opens, then draws on all of them for some seconds. The plugin disables the component at the end.
        /// </summary>
        public static Behaviour StartupOf(Aircraft aircraft)
        {
            if (!s_startupResolved)
            {
                s_startupResolved = true;
                s_startupType = AccessTools.TypeByName(Ns + "HuntsmenStartup");
            }
            return aircraft != null && s_startupType != null ? aircraft.GetComponent(s_startupType) as Behaviour : null;
        }

        private static Aircraft LocalAircraft
        {
            get { return CombatHUD.i != null ? CombatHUD.i.aircraft : null; }
        }

        /// <summary>
        /// A hostile unit that the map of the player does not show (UnitMapIcon_UpdateIcon_Patch): a tracked threat
        /// that the faction has not located.
        /// </summary>
        public static bool IsUnlocated(FactionHQ hq, Unit unit)
        {
            if (!CnoEvilConfig.IsModActive || hq == null || unit == null) return false;
            return ThreatClassification.IsTrackedThreat(unit, hq) && !UnitMapIcon_UpdateIcon_Patch.IsLocatedThreat(hq, unit);
        }

        /// <summary>
        /// Replaces Unit.disabled in the icon loops of the FR-80 pages: they read the vanilla map icons but do not test
        /// that an icon is shown, so an icon that the mod hides was drawn there.
        /// </summary>
        public static bool IsDisabledOrHidden(Unit unit)
        {
            if (unit.disabled) return true;
            try
            {
                if (!CnoEvilConfig.IsModActive || !CnoEvilConfig.HideUnlocatedThreatIcons.Value) return false;
                return IsUnlocated(DynamicMap.i != null ? DynamicMap.i.HQ : null, unit);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("HuntsmenCompat.IsDisabledOrHidden", ex);
                return false;
            }
        }

        /// <summary>
        /// Replaces GlobalPosition(Unit) in the missile loops: a warned missile without kinematics (heard by the RWR
        /// only) is on its measured bearing, not at its true position. Every other unit keeps its position.
        /// </summary>
        public static GlobalPosition PerceivedPosition(Unit unit)
        {
            Missile missile = unit as Missile;
            if (missile == null || !CnoEvilConfig.IsModActive) return unit.GlobalPosition();
            try
            {
                Aircraft own = LocalAircraft;
                MissileWarningModel.Warning w = GetWarning(own, missile);
                if (w == null || w.HasKinematics) return unit.GlobalPosition();
                Vector3 direction;
                if (TryGetBearing(own, missile, out direction) || TryGetBearing(own, missile.owner, out direction))
                    return (own.transform.position + direction * BearingOnlyRange).ToGlobalPosition();
                // Not heard at this moment: the last known place, else the warning has no place at all
                return w.Position != Vector3.zero ? w.Position.ToGlobalPosition() : own.GlobalPosition();
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("HuntsmenCompat.PerceivedPosition", ex);
                return unit.GlobalPosition();
            }
        }

        /// <summary>
        /// Warned missiles of the player aircraft, and whether the aircraft knows the range of one of them at least.
        /// </summary>
        public static int CountWarned(Aircraft aircraft, out bool anyRange)
        {
            anyRange = false;
            int count = 0;
            Dictionary<Missile, MissileWarningModel.Warning> warnings = MissileWarningModel.GetWarnings(aircraft);
            if (warnings == null) return 0;
            foreach (MissileWarningModel.Warning w in warnings.Values)
            {
                if (!w.Warned || w.Missile == null || w.Missile.disabled) continue;
                count++;
                anyRange |= w.HasKinematics;
            }
            return count;
        }

        private static MissileWarningModel.Warning GetWarning(Aircraft own, Missile missile)
        {
            Dictionary<Missile, MissileWarningModel.Warning> warnings = MissileWarningModel.GetWarnings(own);
            MissileWarningModel.Warning w;
            return (warnings != null && warnings.TryGetValue(missile, out w)) ? w : null;
        }

        /// <summary>
        /// Measured direction (world, unit length) of the last RWR contact with the emitter.
        /// </summary>
        public static bool TryGetBearing(Aircraft own, Unit emitter, out Vector3 direction)
        {
            direction = Vector3.zero;
            if (own == null || emitter == null) return false;
            PhysRWRReceiver receiver = PhysRWRReceiver.Get(own);
            if (receiver == null) return false;
            foreach (RwrThreatEntry t in receiver.ActiveThreats)
            {
                if (t == null || t.EmitterUnit != emitter || t.LastDirection.sqrMagnitude < 0.0001f) continue;
                direction = t.LastDirection.normalized;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Place of an unlocated threat for the pages: the passive fix, else the measured bearing, else the last place
        /// the faction knew, else the own aircraft (no information).
        /// </summary>
        public static Vector3 PerceivedThreatPosition(Aircraft own, Unit unit)
        {
            TriangulationTrack track;
            RWRTriangulationProcessor.TryPeekTrack(own.NetworkHQ, unit, out track);
            if (track != null && track.IsTriangulated && track.LastFixTime > 0.0f) return track.EstimatedCenter.AsVector3();
            Vector3 direction;
            if (TryGetBearing(own, unit, out direction))
                return (own.transform.position + direction * BearingOnlyRange).ToGlobalPosition().AsVector3();
            if (track != null && track.LastKnownTime > 0.0f) return track.LastKnownGlobalPosition.AsVector3();
            return own.GlobalPosition().AsVector3();
        }

        #endregion

        #region ECHO

        private sealed class Tow
        {
            public ChaffCloud Cloud;
            public int Id;
        }

        private static readonly Dictionary<Component, Tow> s_tows = new Dictionary<Component, Tow>();
        private static bool s_echoResolved;
        private static FieldInfo s_aircraft;
        private static FieldInfo s_body;
        private static FieldInfo s_velocity;
        private static FieldInfo s_captured;
        private static MethodInfo s_releaseAll;
        private static MethodInfo s_release;
        private static MethodInfo s_divertFuse;
        private static readonly object[] s_missileArg = new object[1];

        /// <summary>
        /// Every member that TickTow uses exists. When one is missing the plugin keeps its own capture rules.
        /// </summary>
        public static bool EchoReady
        {
            get
            {
                if (!s_echoResolved)
                {
                    s_echoResolved = true;
                    Type t = AccessTools.TypeByName(Ns + "EchoDecoyDriver");
                    if (t != null)
                    {
                        s_aircraft = AccessTools.Field(t, "Aircraft");
                        s_body = AccessTools.Field(t, "decoyBody");
                        s_velocity = AccessTools.Field(t, "decoyVelWorld");
                        s_captured = AccessTools.Field(t, "activeCaptured");
                        s_releaseAll = AccessTools.DeclaredMethod(t, "ReleaseAll", Type.EmptyTypes);
                        s_release = AccessTools.DeclaredMethod(t, "Release", new Type[] { typeof(Missile) });
                        s_divertFuse = AccessTools.DeclaredMethod(t, "DivertFuse", new Type[] { typeof(Missile) });
                    }
                }
                return s_aircraft != null && s_body != null && s_velocity != null && s_captured != null &&
                       s_releaseAll != null && s_release != null && s_divertFuse != null;
            }
        }

        /// <summary>
        /// Replaces EchoDecoyDriver.AssessThreats (every 0.2 s while the decoy is out, never on a joined client). The
        /// towed body is a decoy of ChaffCloudRegistry. A missile whose seeker the model gives to this decoy goes into
        /// the list of the plugin, which then detonates it at the decoy and cuts the tow on a hit.
        /// </summary>
        /// <returns>False: the plugin must use its own rules.</returns>
        public static bool TickTow(Component driver)
        {
            if (!CnoEvilConfig.IsModActive || !CnoEvilConfig.DecoyEnabled.Value || !EchoReady)
            {
                EndTow(driver, true);
                return false;
            }
            Aircraft aircraft = s_aircraft.GetValue(driver) as Aircraft;
            Transform body = s_body.GetValue(driver) as Transform;
            List<Missile> captured = s_captured.GetValue(driver) as List<Missile>;
            if (aircraft == null || body == null || captured == null) return false;

            Tow tow;
            if (!s_tows.TryGetValue(driver, out tow))
            {
                // Captures of the plugin rules from before the mod was turned on
                s_releaseAll.Invoke(driver, null);
                tow = new Tow();
                tow.Cloud = ChaffCloudRegistry.AddTowed(body, aircraft);
                tow.Id = tow.Cloud.Id;
                s_tows.Add(driver, tow);
            }
            tow.Cloud.TowedVelocity = (Vector3)s_velocity.GetValue(driver);

            for (int i = captured.Count - 1; i >= 0; i--)
            {
                Missile m = captured[i];
                if (m != null && !m.disabled && ChaffSeduction.IsHeldBy(m.GetInstanceID(), tow.Cloud, tow.Id)) continue;
                captured.RemoveAt(i);
                InvokeWith(s_release, driver, m);
            }
            List<Missile> missiles = DatalinkNetwork.ActiveMissiles;
            for (int i = 0; i < missiles.Count; i++)
            {
                Missile m = missiles[i];
                if (m == null || m.disabled || !ChaffSeduction.IsHeldBy(m.GetInstanceID(), tow.Cloud, tow.Id) || captured.Contains(m)) continue;
                captured.Add(m);
                InvokeWith(s_divertFuse, driver, m);
            }
            return true;
        }

        private static void InvokeWith(MethodInfo method, Component driver, Missile missile)
        {
            s_missileArg[0] = missile;
            method.Invoke(driver, s_missileArg);
            s_missileArg[0] = null;
        }

        /// <summary>
        /// The tow was cut, or the mod was turned off with the decoy out (release: the plugin takes its fuses back).
        /// </summary>
        public static void EndTow(Component driver, bool release)
        {
            Tow tow;
            if (s_tows.Count == 0 || (object)driver == null || !s_tows.TryGetValue(driver, out tow)) return;
            s_tows.Remove(driver);
            ChaffCloudRegistry.RemoveTowed(tow.Cloud, tow.Id);
            if (release && driver != null) s_releaseAll.Invoke(driver, null);
        }

        #endregion

        public static void ClearAll()
        {
            s_tows.Clear();
        }
    }
}
