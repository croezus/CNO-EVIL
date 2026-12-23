using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using CnoEvil.Config;
using CnoEvil.Core;

namespace CnoEvil.Patches
{
    // Patches on FR-80 Huntsman types (HuntsmenCompat). Prepare skips each class when the plugin is not installed.

    /// <summary>
    /// Towed decoy ECHO: the plugin rolls a capture from the aspect and steers the missile itself. While the mod is
    /// active, the decoy is an active decoy of the CNO-EVIL model instead (ADR-89).
    /// </summary>
    [HarmonyPatch]
    public static class EchoDecoyDriver_AssessThreats_Patch
    {
        public static bool Prepare()
        {
            return HuntsmenCompat.Method("EchoDecoyDriver", "AssessThreats").Count > 0 && HuntsmenCompat.EchoReady;
        }

        public static IEnumerable<MethodBase> TargetMethods()
        {
            return HuntsmenCompat.Method("EchoDecoyDriver", "AssessThreats");
        }

        [HarmonyPrefix]
        public static bool Prefix(Component __instance, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            try
            {
                return !HuntsmenCompat.TickTow(__instance);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("EchoDecoyDriver_AssessThreats_Patch", ex);
                return true;
            }
        }
    }

    /// <summary>
    /// The tow is cut (pilot, hit, terrain, end of the aircraft): the decoy leaves the model at once.
    /// </summary>
    [HarmonyPatch]
    public static class EchoDecoyDriver_Cut_Patch
    {
        public static bool Prepare()
        {
            return HuntsmenCompat.Method("EchoDecoyDriver", "Cut").Count > 0;
        }

        public static IEnumerable<MethodBase> TargetMethods()
        {
            return HuntsmenCompat.Method("EchoDecoyDriver", "Cut");
        }

        [HarmonyPostfix]
        public static void Postfix(Component __instance)
        {
            try
            {
                HuntsmenCompat.EndTow(__instance, false);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("EchoDecoyDriver_Cut_Patch", ex);
            }
        }
    }

    /// <summary>
    /// Track of a threat for the pages, the threat list and the voice (TalosBus.TryTrack) and for the locked target
    /// (HuntsmenContacts.Current, which gives the true position of a target without a vanilla track): an unlocated
    /// threat has no track, and its place is the passive fix or the measured bearing (ADR-90).
    /// </summary>
    [HarmonyPatch]
    public static class HuntsmenContact_Position_Patch
    {
        public static bool Prepare()
        {
            return Find().Count > 0;
        }

        public static IEnumerable<MethodBase> TargetMethods()
        {
            return Find();
        }

        // Both are static (Aircraft, Unit, out Vector3 global position ...) -> bool; TryTrack also has an instance
        // overload, which calls the static one
        private static List<MethodBase> Find()
        {
            List<MethodBase> list = HuntsmenCompat.Method("TalosBus", "TryTrack");
            list.AddRange(HuntsmenCompat.Method("HuntsmenContacts", "Current"));
            for (int i = list.Count - 1; i >= 0; i--)
            {
                ParameterInfo[] p = list[i].GetParameters();
                bool match = list[i].IsStatic && p.Length >= 3 && p[0].ParameterType == typeof(Aircraft) &&
                             p[1].ParameterType == typeof(Unit) && p[2].ParameterType == typeof(Vector3).MakeByRefType();
                if (!match) list.RemoveAt(i);
            }
            return list;
        }

        [HarmonyPostfix]
        public static void Postfix(Aircraft __0, Unit __1, ref Vector3 __2, ref bool __result)
        {
            try
            {
                if (__0 == null || !HuntsmenCompat.IsUnlocated(__0.NetworkHQ, __1)) return;
                __2 = HuntsmenCompat.PerceivedThreatPosition(__0, __1);
                __result = false;
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("HuntsmenContact_Position_Patch", ex);
            }
        }
    }

    /// <summary>
    /// Bearing of a threat without a track: the measured bearing of the CNO-EVIL receiver, when it hears the emitter.
    /// </summary>
    [HarmonyPatch]
    public static class TalosBus_TryBearing_Patch
    {
        public static bool Prepare()
        {
            return HuntsmenCompat.Method("TalosBus", "TryBearing").Count > 0;
        }

        public static IEnumerable<MethodBase> TargetMethods()
        {
            return HuntsmenCompat.Method("TalosBus", "TryBearing");
        }

        [HarmonyPostfix]
        public static void Postfix(Aircraft ___aircraft, Unit __0, ref float __1, ref bool __result)
        {
            try
            {
                if (!CnoEvilConfig.IsModActive) return;
                Vector3 direction;
                if (!HuntsmenCompat.TryGetBearing(___aircraft, __0, out direction)) return;
                __1 = Mathf.Repeat(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, 360.0f);
                __result = true;
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("TalosBus_TryBearing_Patch", ex);
            }
        }
    }

    /// <summary>
    /// Missile loops of the pages, the warning strip and the voice: the position of a missile that the aircraft only
    /// hears is on its bearing (HuntsmenCompat.PerceivedPosition).
    /// </summary>
    [HarmonyPatch]
    public static class Huntsmen_MissilePosition_Patch
    {
        public static bool Prepare()
        {
            return Find().Count > 0;
        }

        public static IEnumerable<MethodBase> TargetMethods()
        {
            return Find();
        }

        private static List<MethodBase> Find()
        {
            List<MethodBase> list = HuntsmenCompat.Method("HuntsmenRadarMap", "Threats");
            list.AddRange(HuntsmenCompat.Method("HuntsmenCombatPortal", "Threats"));
            list.AddRange(HuntsmenCompat.Method("HuntsmenScreenLogic", "UpdateStrip"));
            list.AddRange(HuntsmenCompat.Method("TalosBus", "Defence"));
            list.AddRange(HuntsmenCompat.Method("TalosBus", "ReadMissiles"));
            return list;
        }

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            return PerceivedMissileTarget.Replace(instructions,
                AccessTools.Method(typeof(GlobalPositionExtensions), "GlobalPosition", new Type[] { typeof(Unit) }),
                AccessTools.Method(typeof(HuntsmenCompat), "PerceivedPosition"),
                "Huntsmen_MissilePosition_Patch: missile position not found in " + original.Name + ", the plugin data stays");
        }
    }

    /// <summary>
    /// Icon loops of the radar map and the combat page: an icon that CNO-EVIL hides on the map stays hidden here.
    /// </summary>
    [HarmonyPatch]
    public static class Huntsmen_HiddenIcons_Patch
    {
        public static bool Prepare()
        {
            return Find().Count > 0;
        }

        public static IEnumerable<MethodBase> TargetMethods()
        {
            return Find();
        }

        private static List<MethodBase> Find()
        {
            List<MethodBase> list = HuntsmenCompat.Method("HuntsmenRadarMap", "Units");
            list.AddRange(HuntsmenCompat.Method("HuntsmenCombatPortal", "PlotTracks"));
            return list;
        }

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            return PerceivedMissileTarget.Replace(instructions,
                AccessTools.Field(typeof(Unit), "disabled"),
                AccessTools.Method(typeof(HuntsmenCompat), "IsDisabledOrHidden"),
                "Huntsmen_HiddenIcons_Patch: icon test not found in " + original.Name + ", the plugin data stays");
        }
    }

    /// <summary>
    /// Emitter code on the threat list and the threat symbols: the plugin shows the designation of every emitter. The
    /// label follows the identification tier of the faction track, as on the pages of CNO-EVIL.
    /// </summary>
    [HarmonyPatch]
    public static class Huntsmen_ThreatCode_Patch
    {
        public static bool Prepare()
        {
            return Find().Count > 0;
        }

        public static IEnumerable<MethodBase> TargetMethods()
        {
            return Find();
        }

        private static List<MethodBase> Find()
        {
            List<MethodBase> list = HuntsmenCompat.Method("HuntsmenRadarMap", "Code");
            list.AddRange(HuntsmenCompat.Method("HuntsmenCombatPortal", "Code"));
            return list;
        }

        [HarmonyPostfix]
        public static void Postfix(Aircraft ___ac, Unit __0, ref string __result)
        {
            try
            {
                if (!CnoEvilConfig.IsModActive || ___ac == null) return;
                if (!ThreatClassification.IsTrackedThreat(__0, ___ac.NetworkHQ)) return;
                TriangulationTrack track;
                RWRTriangulationProcessor.TryPeekTrack(___ac.NetworkHQ, __0, out track);
                __result = TargetIdentification.GetLabel(__0, TargetIdentification.GetTier(track));
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("Huntsmen_ThreatCode_Patch", ex);
            }
        }
    }

    /// <summary>
    /// Warning strip: the plugin writes the range and the time of the nearest missile. When the aircraft only hears the
    /// missiles, it has no range, so the strip shows their number alone.
    /// </summary>
    [HarmonyPatch]
    public static class HuntsmenScreenLogic_UpdateStrip_Patch
    {
        private static Action<object, string> s_setText;
        private static bool s_bound;
        private static int s_count = -1;
        private static string s_text;

        public static bool Prepare()
        {
            return HuntsmenCompat.Method("HuntsmenScreenLogic", "UpdateStrip").Count > 0;
        }

        public static IEnumerable<MethodBase> TargetMethods()
        {
            return HuntsmenCompat.Method("HuntsmenScreenLogic", "UpdateStrip");
        }

        [HarmonyPostfix]
        public static void Postfix(object __instance, Aircraft ___ac)
        {
            try
            {
                if (!CnoEvilConfig.IsModActive || ___ac == null) return;
                bool anyRange;
                int count = HuntsmenCompat.CountWarned(___ac, out anyRange);
                if (count == 0 || anyRange) return;
                if (!s_bound)
                {
                    s_bound = true;
                    MethodInfo txt = AccessTools.DeclaredMethod(__instance.GetType(), "Txt", new Type[] { typeof(string), typeof(string), typeof(string), typeof(int) });
                    if (txt != null)
                    {
                        object[] args = new object[] { "st.msl", null, "red", 0 };
                        s_setText = (target, text) => { args[1] = text; txt.Invoke(target, args); };
                    }
                }
                if (s_setText == null) return;
                if (count != s_count)
                {
                    s_count = count;
                    s_text = count + " INB";
                }
                s_setText(__instance, s_text);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("HuntsmenScreenLogic_UpdateStrip_Patch", ex);
            }
        }
    }
}
