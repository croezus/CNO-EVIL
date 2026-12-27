using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using NuclearOption.PhysicalHUD;
using CnoEvil.Config;
using CnoEvil.Core;

namespace CnoEvil.Patches
{
    /// <summary>
    /// Missile threat list of the 2D and the 3D HUD: vanilla shows the seeker type and the true range of each warned missile.
    /// The RWR measures no range, so the range shows only while a sensor gives the position of the missile
    /// (MissileWarningModel.KnowsRange; A-088, ADR-103). The seeker type stays.
    /// </summary>
    public static class ThreatListPatches
    {
        private static readonly Dictionary<string, string> s_labels = new Dictionary<string, string>();
        private static readonly HashSet<PhysicalThreatItem> s_withoutRange = new HashSet<PhysicalThreatItem>();

        // The vanilla text without the range
        private static string Label(string seekerType)
        {
            string key = seekerType ?? string.Empty;
            string label;
            if (!s_labels.TryGetValue(key, out label))
            {
                label = "Missile [" + key + "]";
                s_labels[key] = label;
            }
            return label;
        }

        public static void ClearAll()
        {
            s_withoutRange.Clear();
        }

        [HarmonyPatch(typeof(ThreatItem), "AnimateItem")]
        public static class ThreatItem_AnimateItem_Patch
        {
            [HarmonyPostfix]
            public static void Postfix(Missile ___missile, Text ___text)
            {
                try
                {
                    if (!CnoEvilConfig.IsModActive) return;
                    if (___missile == null || ___text == null || !___text.isActiveAndEnabled || CombatHUD.i == null) return;
                    if (MissileWarningModel.KnowsRange(CombatHUD.i.aircraft, ___missile)) return;
                    ___text.text = Label(___missile.GetSeekerType());
                }
                catch (Exception ex)
                {
                    PatchErrorLog.Once("ThreatItem_AnimateItem_Patch", ex);
                }
            }
        }

        /// <summary>
        /// Vanilla writes the text only when the range step or the seeker mode changes, so the postfix writes on the same frames.
        /// </summary>
        [HarmonyPatch(typeof(PhysicalThreatItem), "RefreshDisplay")]
        public static class PhysicalThreatItem_RefreshDisplay_Patch
        {
            public struct TextState
            {
                public float Bucket;
                public Missile.SeekerMode Mode;
            }

            [HarmonyPrefix]
            public static void Prefix(float ___lastDistanceBucket, Missile.SeekerMode ___lastSeekerMode, out TextState __state)
            {
                __state.Bucket = ___lastDistanceBucket;
                __state.Mode = ___lastSeekerMode;
            }

            [HarmonyPostfix]
            public static void Postfix(PhysicalThreatItem __instance, Aircraft aircraft, bool canUpdateText, TextMeshPro ___threatText,
                TextBox ___textBox, string ___cachedSeekerPrefix, ref float ___lastDistanceBucket, Missile.SeekerMode ___lastSeekerMode,
                ref int ___stringLength, TextState __state)
            {
                try
                {
                    if (!canUpdateText || !__instance.IsActive || ___threatText == null) return;
                    if (!CnoEvilConfig.IsModActive || MissileWarningModel.KnowsRange(aircraft, __instance.TrackedMissile))
                    {
                        // Vanilla writes the range again at the next text update
                        if (s_withoutRange.Remove(__instance)) ___lastDistanceBucket = -1.0f;
                        return;
                    }

                    bool written = __state.Bucket != ___lastDistanceBucket || __state.Mode != ___lastSeekerMode;
                    if (!s_withoutRange.Add(__instance) && !written) return;
                    ___threatText.text = ___cachedSeekerPrefix;
                    ___stringLength = ___cachedSeekerPrefix.Length;
                    if (___textBox != null) ___textBox.RefreshBox();
                }
                catch (Exception ex)
                {
                    PatchErrorLog.Once("PhysicalThreatItem_RefreshDisplay_Patch", ex);
                }
            }
        }
    }
}
