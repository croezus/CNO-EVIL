using System;
using HarmonyLib;
using UnityEngine;
using CnoEvil.Core;

namespace CnoEvil.Patches
{
    /// <summary>
    /// Guided artillery (155 mm, MLRS): launch datum = faction track + dispersion. Vanilla starts the datum on the
    /// ground point along the launch velocity at sea level (y = 0) and moves it to the target only while the
    /// faction tracks it; the mod datum has the target altitude. The vanilla round error (CEP) stays.
    /// </summary>
    [HarmonyPatch(typeof(InertialSeekerShell), "Initialize", new Type[] { typeof(Unit), typeof(GlobalPosition) })]
    public static class InertialSeekerShell_Initialize_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(
            InertialSeekerShell __instance,
            Unit target,
            Missile ___missile,
            ref GlobalPosition ___knownPos,
            ref Vector3 ___knownVel)
        {
            try
            {
                if (!SeekerDispersionHelper.ShouldRun(__instance, ___missile)) return;

                Unit t = (target != null && !target.disabled) ? target : SeekerDispersionHelper.GetTargetForMissile(___missile);
                SeekerDispersionHelper.ApplyLaunchDatum(___missile, t, ref ___knownPos, ref ___knownVel);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("InertialSeekerShell_Initialize_Patch", ex);
            }
        }
    }

    /// <summary>
    /// Vanilla moves the datum to the true target while the faction tracks it. For a target the mod guides, the
    /// datum is the faction track + dispersion, or stays at the last track datum when the faction lost it.
    /// Before the first track datum the vanilla update stands (+ dispersion), so the round never keeps the
    /// sea-level start datum because of the mod.
    /// </summary>
    [HarmonyPatch(typeof(InertialSeekerShell), "UpdateTargetPosition")]
    public static class InertialSeekerShell_UpdateTargetPosition_Patch
    {
        [HarmonyPrefix]
        public static void Prefix(GlobalPosition ___knownPos, out GlobalPosition __state)
        {
            __state = ___knownPos;
        }

        [HarmonyPostfix]
        public static void Postfix(
            InertialSeekerShell __instance,
            bool ___useDatalink,
            bool ___useLaser,
            Missile ___missile,
            Unit ___targetUnit,
            ref GlobalPosition ___knownPos,
            ref Vector3 ___knownVel,
            GlobalPosition __state)
        {
            try
            {
                if (!SeekerDispersionHelper.ShouldRun(__instance, ___missile) || !___useDatalink) return;

                // Laser-guided round (155 mm, MLRS) on a target its faction lases: the vanilla datum has no track error
                // (A-045). The track itself does not read the lased state (ADR-86).
                if (___useLaser && ___targetUnit != null && ___missile.NetworkHQ != null &&
                    ___missile.NetworkHQ.IsTargetLased(___targetUnit)) return;

                SeekerDispersionHelper.CorrectDatum(___missile, ___targetUnit, ref ___knownPos, ref ___knownVel, __state, true);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("InertialSeekerShell_UpdateTargetPosition_Patch", ex);
            }
        }
    }

    /// <summary>
    /// Ballistic missile (Piledriver TBM) impact point at launch: for a target the mod guides, the faction track +
    /// dispersion, else the vanilla target position + dispersion. Without a target, the aimpoint of the launch
    /// (vanilla 0.35: 100 km ahead of the launcher). The flight (SetTrajectory, burn, re-entry) stays vanilla.
    /// </summary>
    [HarmonyPatch(typeof(BallisticMissileGuidance), "Initialize", new Type[] { typeof(Unit), typeof(GlobalPosition) })]
    public static class BallisticMissileGuidance_Initialize_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(
            BallisticMissileGuidance __instance,
            Unit target,
            GlobalPosition aimpoint,
            Missile ___missile,
            float ___maxTargetSpeed,
            ref GlobalPosition ___knownPos,
            ref Vector3 ___knownVel,
            ref Vector3 ___errorOffset,
            ref float ___targetAngle)
        {
            try
            {
                if (!SeekerDispersionHelper.ShouldRun(__instance, ___missile)) return;

                Unit t = (target != null && !target.disabled) ? target : SeekerDispersionHelper.GetTargetForMissile(___missile);
                if (t != null)
                {
                    // Without a track: the vanilla target position + dispersion. The aimpoint argument is never the target:
                    // Missile.LocalStart passes the point 100 km ahead of the launcher (A-043).
                    if (!SeekerDispersionHelper.IsModGuided(___missile, t)) return;
                    SeekerDispersionHelper.ApplyLaunchDatum(___missile, t, ref ___knownPos, ref ___knownVel);
                    ___knownVel = Vector3.ClampMagnitude(___knownVel, ___maxTargetSpeed);
                    return;
                }

                // No target: fly to the aimpoint of the launch
                if (aimpoint != default(GlobalPosition))
                {
                    ___knownPos = aimpoint;
                    ___knownVel = Vector3.zero;
                    ___errorOffset = Vector3.zero;
                    ___missile.SetAimpoint(aimpoint, Vector3.zero);

                    // Ballistic launch angle for the true distance to the aimpoint: range = v^2 sin(2a) / g has a low
                    // solution (0..45 deg) and a high one (90 deg - low). A ballistic missile flies the high one.
                    Vector3 diff = aimpoint.ToLocalPosition() - ___missile.transform.position;
                    diff.y = 0f;
                    float dist = diff.magnitude;
                    float dV = ___missile.GetRemainingDeltaV();
                    if (dV > 10f)
                    {
                        float sinVal = Mathf.Clamp01(dist * 9.81f / (dV * dV));
                        float lowAngle = Mathf.Asin(sinVal) * 0.5f * Mathf.Rad2Deg;
                        ___targetAngle = 90f - lowAngle;
                    }
                }
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("BallisticMissileGuidance_Initialize_Patch", ex);
            }
        }
    }

    /// <summary>
    /// Vanilla BallisticMissileGuidance.SetTrajectory refreshes knownPos and knownVel every 0.5 s from vanilla
    /// FactionHQ truth while IsTargetBeingTracked is true, overwriting the launch datum and dispersion of mod-guided
    /// targets (e.g. ships, SAMs, radars engaged by Piledriver / HLT-TBM). On each 0.5 s update tick, supply the
    /// faction datalink state (or freeze the datum with zero velocity when lost) and temporarily hide targetUnit from
    /// the vanilla overwrite block; the finalizer restores targetUnit.
    /// </summary>
    [HarmonyPatch(typeof(BallisticMissileGuidance), "SetTrajectory")]
    public static class BallisticMissileGuidance_SetTrajectory_Patch
    {
        [HarmonyPrefix]
        public static void Prefix(
            BallisticMissileGuidance __instance,
            Missile ___missile,
            float ___lastTargetUpdate,
            float ___maxTargetSpeed,
            ref Unit ___targetUnit,
            ref GlobalPosition ___knownPos,
            ref Vector3 ___knownVel,
            out Unit __state)
        {
            __state = null;
            try
            {
                if (!SeekerDispersionHelper.ShouldRun(__instance, ___missile)) return;
                if (___targetUnit == null || ___targetUnit.disabled) return;
                if (!SeekerDispersionHelper.IsModGuided(___missile, ___targetUnit)) return;
                if (Time.timeSinceLevelLoad - ___lastTargetUpdate < 0.5f) return;

                GlobalPosition known;
                Vector3 vel;
                if (SeekerDispersionHelper.TryGetDatalinkTargetState(___missile, ___targetUnit, out known, out vel))
                {
                    ___knownPos = known;
                    ___knownVel = Vector3.ClampMagnitude(vel, ___maxTargetSpeed);
                }
                else
                {
                    ___knownVel = Vector3.zero;
                }

                __state = ___targetUnit;
                ___targetUnit = null;
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("BallisticMissileGuidance_SetTrajectory_Patch", ex);
            }
        }

        [HarmonyFinalizer]
        public static void Finalizer(ref Unit ___targetUnit, Unit __state)
        {
            if (__state != null) ___targetUnit = __state;
        }
    }
}
