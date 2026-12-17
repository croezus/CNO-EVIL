using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using CnoEvil.Config;
using CnoEvil.Core;

namespace CnoEvil.Patches
{
    /// <summary>
    /// AI evasion of a radar missile (ADR-31). Vanilla beams the nearest warned missile on the side of the nose, blends
    /// only 30 % to the beam above 7 s to impact, and fires the selected countermeasure below 8 s while it flies within
    /// 20 deg of the beam. The postfix changes the evade vector:
    /// 1. Drag (AIMissileTactics.UpdateDrag): far missile, horizontal tail to the missile, full commitment.
    /// 2. Turn away (AIMissileTactics.RecentOwnCloud): after an ejection, the beam side away from the own cloud as the
    ///    missile sees it, full commitment.
    /// Then it computes the evade point and the countermeasure trigger again with the vanilla formulas. The pull-up
    /// below 2 s stays vanilla.
    /// </summary>
    [HarmonyPatch(typeof(AIPilotCombatModes), "EvadeModeRadar")]
    public static class AIPilotCombatModes_EvadeModeRadar_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(ref GlobalPosition evadeDestination, Aircraft ___aircraft, List<Missile> ___missileAlerts,
            float ___missileImpactTime, ref Vector3 ___missileEvadeVector, Vector3 ___randomErrorVector)
        {
            if (!CnoEvilConfig.IsModActive) return;
            try
            {
                if (___aircraft == null || ___aircraft.rb == null || ___missileAlerts == null || ___missileAlerts.Count == 0) return;
                Missile missile = ___missileAlerts[0];
                if (missile == null) return;

                Vector3 pos = ___aircraft.transform.position;
                Vector3 fromMissile = pos - missile.transform.position;
                Vector3 evade = ___missileEvadeVector;
                bool changed = false;

                if (AIMissileTactics.UpdateDrag(___aircraft, missile, ___missileImpactTime))
                {
                    Vector3 away = new Vector3(fromMissile.x, 0.0f, fromMissile.z);
                    if (away.sqrMagnitude > 1.0f)
                    {
                        evade = away.normalized;
                        changed = true;
                    }
                }
                else
                {
                    ChaffCloud cloud = AIMissileTactics.RecentOwnCloud(___aircraft);
                    if (cloud != null && cloud.Chaff != null && fromMissile.sqrMagnitude > 1.0f)
                    {
                        // Offset of the aircraft from its cloud across the missile line of sight
                        Vector3 los = fromMissile.normalized;
                        Vector3 offset = pos - cloud.Chaff.transform.position;
                        offset -= los * Vector3.Dot(offset, los);
                        if (Vector3.Dot(evade, offset) < 0.0f) evade = -evade;
                        AIMissileTactics.LogTurnAway(___aircraft, cloud);
                        changed = true;
                    }
                }
                if (!changed) return;

                ___missileEvadeVector = evade;
                Vector3 evadePoint = pos + evade * 1000.0f + ___randomErrorVector * 100.0f / Mathf.Max(___aircraft.skill, 0.01f);
                evadeDestination = evadePoint.ToGlobalPosition();

                // Vanilla tested the trigger with its own vector
                bool fire = ___missileImpactTime < 8.0f && Vector3.Angle(evade, ___aircraft.rb.linearVelocity) < 20.0f;
                if (fire != ___aircraft.countermeasureTrigger && ___aircraft.countermeasureManager != null)
                {
                    ___aircraft.Countermeasures(fire, ___aircraft.countermeasureManager.activeIndex);
                }
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("AIPilotCombatModes_EvadeModeRadar_Patch", ex);
            }
        }
    }

    /// <summary>
    /// AI helicopter countermeasure re-evaluation (1 Hz). Vanilla AIHeloCombatState.Countermeasures calls
    /// ChooseCountermeasure only once when entering EvadingMissiles, so a helicopter never switches from a decoy
    /// to chaff or from chaff to the jammer when entering the notch. While reacting to a radar missile, re-run
    /// ChooseCountermeasure on the nearest warned missile (matching AIPilotCombatModes.ChooseEvadeMode).
    /// </summary>
    [HarmonyPatch(typeof(AIHeloCombatState), "Countermeasures")]
    public static class AIHeloCombatState_Countermeasures_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Aircraft ___aircraft, MissileWarning ___missileWarningSystem,
            ref Missile ___reactingToMissiles, ref string ___countermeasureType, float ___missileReactTime)
        {
            if (!CnoEvilConfig.IsModActive) return;
            try
            {
                if (___aircraft == null || ___aircraft.countermeasureManager == null || ___missileWarningSystem == null) return;
                if (___missileReactTime > 0.0f || !___missileWarningSystem.IsWarning()) return;
                if (___countermeasureType != "ARH" && ___countermeasureType != "SARH") return;

                Missile nearest;
                if (!___missileWarningSystem.TryGetNearestIncoming(out nearest) || nearest == null) return;
                ___reactingToMissiles = nearest;
                ___countermeasureType = ___aircraft.countermeasureManager.ChooseCountermeasure(nearest);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("AIHeloCombatState_Countermeasures_Patch", ex);
            }
        }
    }

    /// <summary>
    /// AI helicopter radar missile evasion: turn away from own recent chaff/decoy cloud across the missile line
    /// of sight (mirrors AIPilotCombatModes_EvadeModeRadar_Patch without drag, which does not fit helicopters).
    /// </summary>
    [HarmonyPatch(typeof(AIHeloCombatState), "EvadeMissiles")]
    public static class AIHeloCombatState_EvadeMissiles_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Aircraft ___aircraft, Missile ___reactingToMissiles, string ___countermeasureType,
            float ___notchingCooldown, ref Vector3 ___missileEvadeVector, Vector3 ___randomErrorVector,
            ref GlobalPosition ___destination)
        {
            if (!CnoEvilConfig.IsModActive) return;
            try
            {
                if (___aircraft == null || ___reactingToMissiles == null) return;
                if (___countermeasureType != "ARH" && ___countermeasureType != "SARH") return;

                ChaffCloud cloud = AIMissileTactics.RecentOwnCloud(___aircraft);
                if (cloud == null || cloud.Chaff == null) return;

                Vector3 pos = ___aircraft.transform.position;
                Vector3 fromMissile = pos - ___reactingToMissiles.transform.position;
                if (fromMissile.sqrMagnitude <= 1.0f) return;

                Vector3 los = fromMissile.normalized;
                Vector3 offset = pos - cloud.Chaff.transform.position;
                offset -= los * Vector3.Dot(offset, los);

                Vector3 evade = ___missileEvadeVector;
                if (Vector3.Dot(evade, offset) < 0.0f)
                {
                    evade = -evade;
                    ___missileEvadeVector = evade;
                    AIMissileTactics.LogTurnAway(___aircraft, cloud);

                    ___destination = ___aircraft.GlobalPosition() + evade * 10000.0f +
                        ___randomErrorVector * 1000.0f / Mathf.Max(___aircraft.skill, 0.01f);

                    if (___notchingCooldown > 0.0f && ___aircraft.countermeasureManager != null)
                    {
                        bool fire = Vector3.Dot(evade, ___aircraft.transform.forward) > 0.5f;
                        if (fire != ___aircraft.countermeasureTrigger)
                        {
                            ___aircraft.Countermeasures(fire, ___aircraft.countermeasureManager.activeIndex);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("AIHeloCombatState_EvadeMissiles_Patch", ex);
            }
        }
    }

}
