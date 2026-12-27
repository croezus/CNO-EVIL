using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using CnoEvil.Core;
using CnoEvil.Config;

namespace CnoEvil.Patches
{
    /// <summary>
    /// ARAD launch datum: the faction track + launch dispersion (Y at the target level). A radar that emits is
    /// found by the vanilla passive seeker for the whole flight; a radar that stays silent leaves the missile on
    /// the datum: with a good track it hits the site, with a poor track it falls on empty ground.
    /// </summary>
    [HarmonyPatch(typeof(ARMSeeker), "Initialize", new Type[] { typeof(Unit), typeof(GlobalPosition) })]
    public static class ARMSeeker_Initialize_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(ARMSeeker __instance, Unit target, Missile ___missile, ref GlobalPosition ___knownPos, ref Vector3 ___knownVel)
        {
            try
            {
                if (!SeekerDispersionHelper.ShouldRun(__instance, ___missile)) return;

                Radar r = (target != null) ? (target.radar as Radar) : null;
                if (r != null) ArmActivationGate.RegisterDesignatedRadar(__instance, r);

                SeekerDispersionHelper.ApplyLaunchDatum(___missile, target, ref ___knownPos, ref ___knownVel);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("ARMSeeker_Initialize_Patch", ex);
            }
        }
    }

    /// <summary>
    /// Optional ARM activation range (ARMSeekerActivationRange_m > 0): the passive seeker listens only within
    /// this distance of the datum or of the radar designated at launch. 0 = vanilla.
    /// </summary>
    public static class ArmActivationGate
    {
        private static readonly ConditionalWeakTable<ARMSeeker, Radar> s_designatedRadars = new ConditionalWeakTable<ARMSeeker, Radar>();

        public static void RegisterDesignatedRadar(ARMSeeker seeker, Radar radar)
        {
            if (seeker == null || radar == null) return;
            s_designatedRadars.Remove(seeker);
            s_designatedRadars.Add(seeker, radar);
        }

        public static Radar GetDesignatedRadar(ARMSeeker seeker)
        {
            Radar designated;
            return (seeker != null && s_designatedRadars.TryGetValue(seeker, out designated)) ? designated : null;
        }

        /// <summary>
        /// ADR-82: the seeker was launched at a radar and ARMSeekerHoldDesignatedRadar is on. The radar reference can be
        /// a destroyed Unity object (C# reference test): the missile then still flies to its datum and selects no other emitter.
        /// </summary>
        public static bool HoldsDesignated(ARMSeeker seeker, out Radar designated)
        {
            designated = null;
            if (!CnoEvilConfig.ARMSeekerHoldDesignatedRadar.Value) return false;
            if (seeker == null || !s_designatedRadars.TryGetValue(seeker, out designated)) return false;
            return (object)designated != null;
        }

        /// <summary>
        /// True when the seeker may listen: no activation range set, or the missile is within it.
        /// </summary>
        public static bool IsActive(ARMSeeker seeker, Missile missile, GlobalPosition knownPos)
        {
            float range = MunitionCatalog.ArmActivationRange;
            if (range <= 0.0f) return true;

            Vector3 missilePos = missile.transform.position;
            float dist = Vector3.Distance(missilePos, knownPos.ToLocalPosition());
            Radar designated = GetDesignatedRadar(seeker);
            if (designated != null)
            {
                dist = Mathf.Min(dist, Vector3.Distance(missilePos, designated.transform.position));
            }
            return dist <= range;
        }
    }

    /// <summary>
    /// Emitter search of the ARM seeker.
    /// - Activation range (ARMSeekerActivationRange_m > 0): outside it the seeker evaluates and tracks nothing.
    /// - Designated radar (activation range, or ADR-82 hold): TrackCurrentTarget gets the radar designated at launch
    ///   again when it emits and the vanilla line-of-sight check is due in the same call (SeekerLogic.MayGiveBack).
    /// - ADR-82 hold: EvaluateRadarSources sees only the designated radar in recentReturns. Vanilla otherwise selects
    ///   any radar that pinged the missile, so an ARM whose radar stopped went to an AI fighter radar nearby.
    ///   An ARM launched without a target keeps the vanilla search.
    /// </summary>
    [HarmonyPatch]
    public static class ARMSeeker_Search_Patch
    {
        private const string TrackCurrentTargetName = "TrackCurrentTarget";

        [HarmonyTargetMethods]
        public static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ARMSeeker), "EvaluateRadarSources");
            yield return AccessTools.Method(typeof(ARMSeeker), TrackCurrentTargetName);
        }

        [HarmonyPrefix]
        public static bool Prefix(ARMSeeker __instance, MethodBase __originalMethod, ref Radar __result, Missile ___missile, GlobalPosition ___knownPos, ref Radar ___targetedRadar, List<Radar> ___recentReturns, float ___lastLOSCheck, float ___maxTargetAngle, bool __runOriginal)
        {
            // Another mod skipped the original before this prefix: keep its result
            if (!__runOriginal) return false;
            try
            {
                float range = MunitionCatalog.ArmActivationRange;
                Radar designated;
                bool hold = ArmActivationGate.HoldsDesignated(__instance, out designated);
                if (range <= 0.0f && !hold) return true;
                if (!SeekerDispersionHelper.ShouldRun(__instance, ___missile)) return true;

                if (range > 0.0f && !ArmActivationGate.IsActive(__instance, ___missile, ___knownPos))
                {
                    __result = null;
                    return false;
                }

                if (__originalMethod.Name == TrackCurrentTargetName)
                {
                    if (!hold) designated = ArmActivationGate.GetDesignatedRadar(__instance);
                    if (___targetedRadar == null && (object)designated != null)
                    {
                        Radar emitter = FindEmitter(designated);
                        if (emitter != null && SeekerLogic.MayGiveBack(Time.timeSinceLevelLoad, ___lastLOSCheck,
                                ARMSeeker_EmitterLoss_Patch.HadLock(__instance), ___missile.rb.linearVelocity,
                                emitter.transform.position - ___missile.transform.position, ___maxTargetAngle))
                        {
                            ___targetedRadar = emitter;
                        }
                    }
                    return true;
                }

                if (hold && ___recentReturns != null)
                {
                    // A C# reference test: a destroyed radar still knows its ship
                    Ship designatedShip = ((object)designated != null) ? (designated.GetAttachedUnit() as Ship) : null;
                    for (int i = ___recentReturns.Count - 1; i >= 0; i--)
                    {
                        Radar candidate = ___recentReturns[i];
                        if ((object)candidate == (object)designated) continue;
                        if (designatedShip != null && candidate != null && candidate.GetAttachedUnit() == designatedShip) continue;
                        ___recentReturns.RemoveAt(i);
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("ARMSeeker_Search_Patch", ex);
                return true;
            }
        }

        /// <summary>
        /// The designated radar when it emits, else another emitting radar of the same ship (multi-radar ships, e.g. CWNP
        /// Atlant / Orlan). The designated radar can be a destroyed Unity object: vanilla destroys the Radar component of
        /// a dead radar, but its attached unit stays readable.
        /// </summary>
        private static Radar FindEmitter(Radar designated)
        {
            if (designated != null && designated.activated) return designated;
            Ship ship = designated.GetAttachedUnit() as Ship;
            if (ship == null || ship.disabled) return null;
            Radar[] shipRadars = ColdWarCompat.GetShipRadars(ship);
            if (shipRadars == null) return null;
            for (int i = 0; i < shipRadars.Length; i++)
            {
                if (shipRadars[i] != null && shipRadars[i].activated && shipRadars[i].IsOperational()) return shipRadars[i];
            }
            return null;
        }
    }

    /// <summary>
    /// Emitter loss (ADR-74). While the seeker tracks a radar, vanilla Seek writes the true radar position into the
    /// datum each frame. When the radar stops (or terrain blocks it), the seeker keeps only its angle memory: the datum
    /// gets the launch miss of the missile (CEP of the launch track), limited to the distance at the loss multiplied by
    /// tan(ARMSeekerMemoryAngleError_deg). A poor launch track and an early shutdown can make the missile miss.
    /// TrackCurrentTarget runs first in Seek, before the datum is used for the aimpoint, so the offset applies in the
    /// same frame. One offset per lock: a new lock writes the true position again.
    /// </summary>
    [HarmonyPatch(typeof(ARMSeeker), "TrackCurrentTarget")]
    public static class ARMSeeker_EmitterLoss_Patch
    {
        private sealed class LockState
        {
            public bool Locked;
            public bool HadLock;
        }

        private static readonly ConditionalWeakTable<ARMSeeker, LockState> s_states = new ConditionalWeakTable<ARMSeeker, LockState>();

        /// <summary>The seeker tracked a radar at least once in this flight.</summary>
        internal static bool HadLock(ARMSeeker seeker)
        {
            LockState state;
            return s_states.TryGetValue(seeker, out state) && state.HadLock;
        }

        [HarmonyPostfix]
        public static void Postfix(ARMSeeker __instance, Radar __result, Missile ___missile, Radar ___targetedRadar, ref GlobalPosition ___knownPos)
        {
            try
            {
                if (!SeekerDispersionHelper.ShouldRun(__instance, ___missile)) return;
                if (!___missile.LocalSim) return;

                LockState state = s_states.GetOrCreateValue(__instance);
                if (__result != null)
                {
                    state.Locked = true;
                    state.HadLock = true;
                    return;
                }
                if (!state.Locked) return;
                state.Locked = false;

                // A destroyed radar: the missile hit it or the site is dead. Nothing to hide.
                Radar lost = ___targetedRadar;
                bool destroyed = lost == null || !lost.IsOperational();
                EvilEvents.SeekerReturn(___missile, destroyed ? SeekerLoss.EmitterDestroyed :
                    (lost.activated ? SeekerLoss.EmitterBlocked : SeekerLoss.EmitterOff));
                if (destroyed) return;

                float angleDeg = CnoEvilConfig.ARMSeekerMemoryAngleError_deg.Value;
                if (angleDeg <= 0.0f) return;

                Vector3 offset;
                if (!TrackUncertaintyCalculator.TryGetMissileDispersion(___missile, out offset)) return;
                offset.y = 0.0f;
                float mag = offset.magnitude;
                if (mag < 0.01f) return;

                float range = Vector3.Distance(___missile.transform.position, ___knownPos.ToLocalPosition());
                float limit = range * Mathf.Tan(Mathf.Min(angleDeg, 45.0f) * Mathf.Deg2Rad);
                if (mag > limit) offset *= limit / mag;

                ___knownPos = ___knownPos + offset;

                if (EvilLog.On(LogCat.Missile))
                {
                    Radar held;
                    EvilLog.Write(LogCat.Missile, "ARM {0} lost emitter {1} at {2:F0} m: datum offset {3:F0} m (launch miss {4:F0} m), {5}",
                        ___missile.GetInstanceID(), EvilLog.Name(lost.GetAttachedUnit()), range, offset.magnitude, mag,
                        ArmActivationGate.HoldsDesignated(__instance, out held) ? "holds designated radar" : "free search");
                }
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("ARMSeeker_EmitterLoss_Patch", ex);
            }
        }
    }
}
