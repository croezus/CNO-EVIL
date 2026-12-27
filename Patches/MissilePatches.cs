using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using CnoEvil.Config;
using CnoEvil.Components;
using CnoEvil.Core;

namespace CnoEvil.Patches
{
    /// <summary>
    /// Missile registration: datalink network missile tracking, and cleanup of the per-missile state on deregistration.
    /// </summary>
    [HarmonyPatch(typeof(Unit))]
    public static class MissilePatches
    {

        [HarmonyPatch("RegisterMissile")]
        [HarmonyPostfix]
        public static void RegisterMissile_Postfix(Unit __instance, Missile missile)
        {
            if (missile == null || __instance == null) return;
            if (!CnoEvilConfig.IsModActive) return;

            // Track active airborne missile for allied radar surveillance & datalink early warning
            DatalinkNetwork.RegisterMissile(missile);
        }

        [HarmonyPatch("DeregisterMissile")]
        [HarmonyPostfix]
        public static void DeregisterMissile_Postfix(Unit __instance, Missile missile)
        {
            if (missile == null) return;

            if (EvilLog.On(LogCat.Missile)) EvilEvents.MissileEnded(missile);

            int id = missile.GetInstanceID();
            ARHSeeker_GetRadarReturn_Patch.ClearCoastTimer(id);
            SARHSeeker_GetTrackingStrength_Patch.ClearCoastTimer(id);
            RadarHeight.Forget(id);

            // Deregister from allied Datalink surveillance network
            DatalinkNetwork.DeregisterMissile(missile);

            // Deregister launch dispersion offset
            TrackUncertaintyCalculator.UnregisterMissile(missile);
            SeekerDispersionHelper.ForgetMissile(missile);
            MissileThreatInference.Forget(missile);
            MissileSync.Forget(missile);
        }
    }

    /// <summary>
    /// AI launch doctrine shared by every fire path (CombatAI target lists, WeaponStation.Fire, turret target choice).
    /// </summary>
    internal static class AIDoctrine
    {
        public static float MinLaunchQuality
        {
            get { return CnoEvilConfig.AIMinLaunchQuality.Value; }
        }

        public static float MinLaunchHitProbability
        {
            get { return CnoEvilConfig.AIMinLaunchHitProbability.Value; }
        }

        /// <summary>
        /// A guided weapon (missile, guided bomb, guided shell) fires at a tracked threat (aircraft, ship, air defense,
        /// radar; ThreatClassification.IsTrackedThreat) only when:
        /// 1. the faction has a track of the target with Q >= AIMinLaunchQuality;
        /// 2. for a weapon that flies to the datum, the hit probability is >= AIMinLaunchHitProbability:
        ///    P = 1 - 0.5^((R / CEP)^2), R = max(seeker acquisition radius, warhead danger radius),
        ///    CEP = sqrt(track CEP^2 + vanilla round CEP^2) (Gaussian miss, half of the rounds inside the CEP); in memory the
        ///    track CEP includes the expected drift and fix error (SeekerDispersionHelper.PredictLaunchCep).
        /// SARH, laser and IR seekers home on the illumination, the spot or the heat source: rule 1 only.
        /// An IR missile with a datalink midcourse (AAM-98i) flies to the datum first: both rules (ADR-101).
        /// Unguided weapons and other targets (trucks, tanks, buildings): vanilla rules.
        /// No faction or no track on a tracked target: hold fire.
        /// SARH at any target (missiles included): the launcher's radar transmits, is not jammed or on a decoy, and holds
        /// its own track of the target (ADR-85).
        /// </summary>
        public static bool MeetsLaunchDoctrine(FactionHQ hq, Unit launcher, Unit target, WeaponInfo weaponInfo)
        {
            string reason;
            float value, limit;
            bool allowed = EvaluateLaunch(hq, launcher, target, weaponInfo, out reason, out value, out limit);
            if (!allowed && EvilLog.On(LogCat.AI)) EvilEvents.LaunchHold(launcher, target, weaponInfo, reason, value, limit);
            return allowed;
        }

        // reason, value and limit tell which rule failed, for the session log
        private static bool EvaluateLaunch(FactionHQ hq, Unit launcher, Unit target, WeaponInfo weaponInfo,
                                           out string reason, out float value, out float limit)
        {
            reason = null;
            value = 0.0f;
            limit = 0.0f;
            if (target == null || weaponInfo == null) return true;
            MunitionProfile p = MunitionCatalog.Get(weaponInfo);
            // A seeker class of another mod keeps the vanilla launch rules (its guidance is not the mod's)
            if (p.Kind == SeekerKind.Unguided || p.Kind == SeekerKind.OtherHoming) return true;
            if (hq == null)
            {
                reason = "no faction";
                return false;
            }
            // The illuminator rules apply to every target, missiles included: a SAM with its radar off (RadarEmcon) or
            // without its own track of the target cannot guide a SARH missile (ADR-85)
            if (p.Kind == SeekerKind.SemiActiveRadar && launcher != null && launcher.radar != null && !launcher.radar.activated)
            {
                reason = "illuminator off";
                return false;
            }
            if (p.Kind == SeekerKind.SemiActiveRadar && IsIlluminatorJammed(launcher, target))
            {
                reason = "illuminator jammed or on a decoy";
                return false;
            }
            if (p.Kind == SeekerKind.SemiActiveRadar && !IlluminatorSeesTarget(launcher, target))
            {
                reason = "illuminator has no track";
                return false;
            }
            if (!ThreatClassification.IsTrackedThreat(target, hq)) return true;

            TriangulationTrack track;
            bool hasTrack = RWRTriangulationProcessor.TryPeekTrack(hq, target, out track) && track != null;
            float quality = hasTrack ? track.TrackingQuality : 0.0f;
            reason = AiLogic.TrackHold(hasTrack, quality, MinLaunchQuality);
            if (reason != null)
            {
                if (hasTrack)
                {
                    value = quality;
                    limit = MinLaunchQuality;
                }
                return false;
            }
            if (MunitionCatalog.IgnoresDatum(p)) return true;

            float launchDistance = (launcher != null) ? Vector3.Distance(launcher.transform.position, target.transform.position) : 0.0f;
            float trackCep = SeekerDispersionHelper.PredictLaunchCep(track, target, launchDistance);
            float cep = Mathf.Sqrt(trackCep * trackCep + p.RoundCep * p.RoundCep);
            float basket = Mathf.Max(MunitionCatalog.GetAcquisitionRadius(p, target, PhysRadarTarget.RcsToward(target, launcher)), p.LethalRadius);
            float hitProbability;
            if (AiLogic.HitsOftenEnough(basket, cep, MinLaunchHitProbability, out hitProbability)) return true;
            reason = "hit probability too low";
            value = hitProbability;
            limit = MinLaunchHitProbability;
            return false;
        }

        /// <summary>
        /// The illuminator (the launcher's radar) holds its own track of the target with the same rules as the SARH seeker
        /// in flight (ADR-47): radar line of sight, monostatic SNR at or above the threshold, outside the Doppler notch, or
        /// HOJ on a self-screening jammer. A track of the faction from another sensor does not illuminate (ADR-85).
        /// A launcher without a radar keeps the vanilla rule.
        /// </summary>
        private static bool IlluminatorSeesTarget(Unit launcher, Unit target)
        {
            if (launcher == null) return true;
            Radar radar = launcher.radar as Radar;
            if (radar == null) return true;
            Transform scan = radar.GetScanPoint();
            Vector3 radarPos = (scan != null) ? scan.position : radar.transform.position;
            Vector3 targetPos = target.transform.position;
            bool byCurvature;
            if (RadarPhysics.IsRadarPathBlocked(radarPos, ShipRadarReturn.PathPoint(target), Mathf.Max(5.0f, target.maxRadius * 1.5f), false, out byCurvature))
                return false;
            float snrDb;
            return SARHSeeker_GetTrackingStrength_Patch.IlluminatorHoldsTrack(radar, target, radarPos,
                Vector3.Distance(radarPos, targetPos), out snrDb);
        }

        /// <summary>
        /// A SARH launch needs the illuminator (the launcher's radar, vanilla SARHSeeker.Initialize) to track the target:
        /// a jamming pod that denies its track also holds fire (vanilla: a jammed unit cannot fire missiles). An active
        /// decoy that holds the track gate of the radar (RadarDecoySeduction) also holds fire.
        /// </summary>
        private static bool IsIlluminatorJammed(Unit launcher, Unit target)
        {
            if (launcher == null) return false;
            Radar radar = launcher.radar as Radar;
            if (radar == null) return false;
            ChaffCloud decoy;
            if (RadarDecoySeduction.TryGetCapture(radar, target, out decoy)) return true;
            if (!StandoffJamming.AnyActive) return false;
            Transform scan = radar.GetScanPoint();
            Vector3 radarPos = (scan != null) ? scan.position : radar.transform.position;
            return SARHSeeker_GetTrackingStrength_Patch.IlluminatorStandoffJammed(radar, target, radarPos,
                Vector3.Distance(radarPos, target.transform.position));
        }

        /// <summary>
        /// The AI of this unit is under the doctrine: the doctrine is on, and the unit is not flown by a human player.
        /// </summary>
        public static bool AppliesTo(Unit unit)
        {
            if (!CnoEvilConfig.IsModActive || unit == null) return false;
            if (!CnoEvilConfig.AIEvaluateMissileLaunchDoctrine.Value) return false;
            if (CombatHUD.i != null && CombatHUD.i.aircraft == unit) return false;
            Aircraft aircraft = unit as Aircraft;
            return aircraft == null || aircraft.Player == null;
        }
    }

    /// <summary>
    /// Removes the targets that fail AIDoctrine.MeetsLaunchDoctrine from AI missile target lists.
    /// </summary>
    [HarmonyPatch(typeof(CombatAI), "LookForMissileTargets")]
    public static class CombatAI_LookForMissileTargets_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Aircraft aircraft, WeaponStation weaponStation, List<Unit> outTargets, ref int __result)
        {
            try
            {
                if (!AIDoctrine.AppliesTo(aircraft)) return;
                if (weaponStation == null || weaponStation.WeaponInfo == null || outTargets == null || outTargets.Count == 0) return;

                for (int i = outTargets.Count - 1; i >= 0; i--)
                {
                    if (!AIDoctrine.MeetsLaunchDoctrine(aircraft.NetworkHQ, aircraft, outTargets[i], weaponStation.WeaponInfo))
                    {
                        outTargets.RemoveAt(i);
                    }
                }
                __result = outTargets.Count;
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("CombatAI_LookForMissileTargets_Patch", ex);
            }
        }
    }

    /// <summary>
    /// Last gate of every AI shot (aircraft, ships, air defense, artillery): a guided weapon that fails
    /// AIDoctrine.MeetsLaunchDoctrine does not fire. Each station is judged by its own weapon.
    /// </summary>
    [HarmonyPatch(typeof(WeaponStation), "Fire")]
    public static class WeaponStation_Fire_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(WeaponStation __instance, Unit owner, Unit target)
        {
            try
            {
                if (!AIDoctrine.AppliesTo(owner)) return true;
                if (__instance.WeaponInfo == null || target == null) return true;

                return AIDoctrine.MeetsLaunchDoctrine(owner.NetworkHQ, owner, target, __instance.WeaponInfo);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("WeaponStation_Fire_Patch", ex);
                return true;
            }
        }
    }

    /// <summary>
    /// Turret target choice: a station whose weapon may not fire at the candidate scores 0, so the turret does not hold a
    /// target that it cannot engage. Each station is judged by its own weapon: a turret with a gun and a missile uses the
    /// gun while the missile is held (A-070).
    /// </summary>
    [HarmonyPatch(typeof(Turret), "AssessTargetPriority")]
    public static class Turret_AssessTargetPriority_Patch
    {
        /// <summary>
        /// A defensive-only turret (CIWS) engages a missile when the missile flies at its own unit
        /// (MissileThreatInference), not when the true target ID is its own.
        /// </summary>
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return FireControlDoctrineHelper.ReplaceAnalyzeTarget(
                PerceivedMissileTarget.ReplaceTargetId(instructions, "Turret_AssessTargetPriority_Patch"),
                "Turret_AssessTargetPriority_Patch");
        }
    }

    /// <summary>
    /// Shared doctrine gate for the target evaluation of Turret and FireControl (SAM turret distribution and strategic/salvo
    /// planning). Replaces their CombatAI.AnalyzeTarget calls so targets failing AIDoctrine.MeetsLaunchDoctrine
    /// score 0 and are skipped before turrets hold them or strategic launchers deploy.
    /// </summary>
    internal static class FireControlDoctrineHelper
    {
        public static IEnumerable<CodeInstruction> ReplaceAnalyzeTarget(IEnumerable<CodeInstruction> instructions, string patchName)
        {
            return PerceivedMissileTarget.Replace(
                instructions,
                AccessTools.Method(typeof(CombatAI), "AnalyzeTarget"),
                AccessTools.Method(typeof(FireControlDoctrineHelper), "AnalyzeTarget"),
                patchName + ": CombatAI.AnalyzeTarget call not found, vanilla evaluation kept");
        }

        public static OpportunityThreat AnalyzeTarget(
            WeaponStation weaponStation,
            Unit analyzer,
            TrackingInfo trackingInfo,
            out bool waitingForAlliedAttacks,
            float armorTierOptimism,
            float targetDistance,
            float maxRangeMultiplier)
        {
            // The cheap vanilla score first: the doctrine casts rays, and the callers use only a score above 0 (A-101)
            OpportunityThreat score = CombatAI.AnalyzeTarget(weaponStation, analyzer, trackingInfo, out waitingForAlliedAttacks,
                armorTierOptimism, targetDistance, maxRangeMultiplier);
            if (!AiLogic.NeedsDoctrine(score.opportunity)) return score;
            try
            {
                Unit target;
                if (AIDoctrine.AppliesTo(analyzer) &&
                    weaponStation != null &&
                    weaponStation.WeaponInfo != null &&
                    trackingInfo != null &&
                    trackingInfo.TryGetUnit(out target) &&
                    !AIDoctrine.MeetsLaunchDoctrine(analyzer.NetworkHQ, analyzer, target, weaponStation.WeaponInfo))
                {
                    waitingForAlliedAttacks = false;
                    return new OpportunityThreat(0.0f, 0.0f);
                }
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("FireControlDoctrineHelper.AnalyzeTarget", ex);
            }
            return score;
        }
    }

    /// <summary>
    /// FireControl turret assignment: skip targets that fail AIDoctrine so radar-linked SAM batteries do not hold
    /// blocked targets on turrets instead of switching to engageable ones. The targets are sorted from the highest score:
    /// vanilla sorts from the lowest, so with more targets than turrets the most important ones got no turret (A-073).
    /// </summary>
    [HarmonyPatch(typeof(FireControl), "DistributeTurretTargets")]
    public static class FireControl_DistributeTurretTargets_Patch
    {
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            Type scored = AccessTools.Inner(typeof(FireControl), "ScoredTarget");
            System.Reflection.MethodInfo sort = null;
            System.Reflection.MethodInfo replacement = null;
            if (scored != null)
            {
                Type comparison = typeof(Comparison<>).MakeGenericType(scored);
                sort = AccessTools.Method(typeof(List<>).MakeGenericType(scored), "Sort", new Type[] { comparison });
                replacement = AccessTools.Method(typeof(FireControl_DistributeTurretTargets_Patch), "SortHighestFirst").MakeGenericMethod(scored);
            }
            return PerceivedMissileTarget.Replace(
                FireControlDoctrineHelper.ReplaceAnalyzeTarget(instructions, "FireControl_DistributeTurretTargets_Patch"),
                sort, replacement, "FireControl_DistributeTurretTargets_Patch: target sort not found, vanilla order kept");
        }

        // The same stack as List<T>.Sort(Comparison<T>). While the mod is off: the vanilla order
        public static void SortHighestFirst<T>(List<T> targets, Comparison<T> comparison)
        {
            AiLogic.Sort(targets, comparison, CnoEvilConfig.IsModActive);
        }
    }

    /// <summary>
    /// FireControl strategic/salvo assessment (ships, HLT-TBM): skip targets that fail AIDoctrine before PlanSalvo
    /// deploys launchers and queues shots that WeaponStation_Fire_Patch would block.
    /// </summary>
    [HarmonyPatch(typeof(FireControl), "HQTargetAssessment")]
    public static class FireControl_HQTargetAssessment_Patch
    {
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return FireControlDoctrineHelper.ReplaceAnalyzeTarget(instructions, "FireControl_HQTargetAssessment_Patch");
        }
    }

    /// <summary>
    /// Transpiler helpers: air defense reads the perceived target of a missile (MissileThreatInference)
    /// instead of Missile.target / Missile.targetID. The stack shape stays the same (Missile -> Unit / PersistentID).
    /// </summary>
    internal static class PerceivedMissileTarget
    {
        private const string NotFoundWarning = ": missile target read not found, vanilla target kept";

        public static IEnumerable<CodeInstruction> ReplaceTargetId(IEnumerable<CodeInstruction> instructions, string patchName)
        {
            return Replace(instructions, AccessTools.PropertyGetter(typeof(Missile), "targetID"),
                AccessTools.Method(typeof(MissileThreatInference), "PerceivedTargetId"), patchName + NotFoundWarning);
        }

        public static IEnumerable<CodeInstruction> ReplaceTarget(IEnumerable<CodeInstruction> instructions, string patchName)
        {
            return Replace(instructions, AccessTools.Field(typeof(Missile), "target"),
                AccessTools.Method(typeof(MissileThreatInference), "PerceivedTarget"), patchName + NotFoundWarning);
        }

        /// <summary>
        /// Replaces every read of the original member (call or field load) with a static call to the replacement,
        /// which must take the same stack. Logs notFoundWarning when the original is not in the method.
        /// </summary>
        public static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> instructions, System.Reflection.MemberInfo original,
            System.Reflection.MethodInfo replacement, string notFoundWarning)
        {
            var codes = new List<CodeInstruction>(instructions);
            int replaced = 0;
            if (original != null && replacement != null)
            {
                for (int i = 0; i < codes.Count; i++)
                {
                    if (codes[i].operand != null && codes[i].operand.Equals(original))
                    {
                        // In place: labels and exception blocks stay on the instruction
                        codes[i].opcode = System.Reflection.Emit.OpCodes.Call;
                        codes[i].operand = replacement;
                        replaced++;
                    }
                }
            }
            if (replaced == 0 && CnoEvilPlugin.Log != null)
            {
                CnoEvilPlugin.Log.LogWarning(notFoundWarning);
            }
            return codes;
        }
    }

    /// <summary>
    /// Intercept value of a missile for air defense: the vanilla formula on the perceived target. A light missile
    /// (blast below 500) on no unit's path gets priority 0, as vanilla gives a missile without a target.
    /// </summary>
    [HarmonyPatch(typeof(Missile), "InterceptPriority")]
    public static class Missile_InterceptPriority_Patch
    {
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return PerceivedMissileTarget.ReplaceTarget(instructions, "Missile_InterceptPriority_Patch");
        }
    }

    /// <summary>
    /// Threat of a missile to the analyzing unit (x3 when it flies at that unit): the perceived target.
    /// </summary>
    [HarmonyPatch(typeof(CombatAI), "AnalyzeTarget")]
    public static class CombatAI_AnalyzeTarget_Patch
    {
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return PerceivedMissileTarget.ReplaceTargetId(instructions, "CombatAI_AnalyzeTarget_Patch");
        }
    }

    /// <summary>
    /// Vanilla requires the target position to be accurate to 100 m for every AI attack mode. For radar threats
    /// the mod tracks, the faction's own error estimate must instead fall within what the weapon still kills
    /// (MunitionCatalog.GetAcceptableAimError): seeker acquisition radius, warhead danger radius, or 100 m.
    /// The launch dispersion is gated separately (AIDoctrine.MeetsLaunchDoctrine).
    /// </summary>
    [HarmonyPatch(typeof(AIPilotCombatModes), "ManageTarget")]
    public static class AIPilotCombatModes_ManageTarget_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Aircraft ___aircraft, Unit ___currentTarget, WeaponInfo ___currentWeaponInfo, ref bool ___targetAccurate)
        {
            try
            {
                if (!CnoEvilConfig.IsModActive) return;
                if (___aircraft == null || ___currentTarget == null || ___currentTarget.disabled) return;

                TriangulationTrack track;
                if (!FactionTrackKnowledge.TryGetHostileTrack(___aircraft.NetworkHQ, ___currentTarget, out track)) return;

                GlobalPosition estimate;
                float error;
                if (!RWRTriangulationProcessor.TryGetFactionEstimate(track, ___currentTarget, out estimate, out error))
                {
                    ___targetAccurate = false; // Vanilla returns early and would keep a stale value
                    return;
                }

                float allowed = MunitionCatalog.GetAcceptableAimError(___currentWeaponInfo, ___currentTarget, ___aircraft);
                ___targetAccurate = error <= allowed;
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("AIPilotCombatModes_ManageTarget_Patch", ex);
            }
        }
    }

    /// <summary>
    /// Intercept lead: the transpiler replaces the true target velocity of the vanilla lead
    /// (destination = knownPos + targetVel * min(dist / speed, 20 s)) with the velocity the faction knows.
    /// Crank (postfix, ADR-31): vanilla is in this mode, not in UseMissiles, while the faction has more missiles in flight
    /// at the target than it needs (TrackingInfo.missileAttacks > CalcAttacksNeeded). While the own ARH missile (before
    /// seeker lock) or SARH missile flies at the target, the destination turns AICrankAngle_deg off the target. When
    /// vanilla wants another shot it changes to UseMissiles, which has no crank, and turns the target into the launch
    /// arc (minAlignment). Evasion still overrides the crank (RunEvadeMode runs after RunAttackMode).
    /// </summary>
    [HarmonyPatch(typeof(AIPilotCombatModes), "FlyToTarget")]
    public static class AIPilotCombatModes_FlyToTarget_Patch
    {
        private static readonly Func<AIPilotCombatModes, Unit> f_getCurrentTarget =
            FastReflection.CreateFieldGetter<AIPilotCombatModes, Unit>("currentTarget");
        private static readonly Func<AIPilotCombatModes, Aircraft> f_getAircraft =
            FastReflection.CreateFieldGetter<AIPilotCombatModes, Aircraft>("aircraft");

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var getVelocity = AccessTools.PropertyGetter(typeof(Rigidbody), "linearVelocity");
            var leadVelocity = AccessTools.Method(typeof(AIPilotCombatModes_FlyToTarget_Patch), "KnownLeadVelocity");
            var codes = new List<CodeInstruction>(instructions);
            for (int i = 0; i < codes.Count; i++)
            {
                if (getVelocity != null && leadVelocity != null && codes[i].Calls(getVelocity))
                {
                    // Stack: rb -> rb, this -> KnownLeadVelocity(rb, this). The labels of the replaced call go to the
                    // first new instruction, so a branch to them also loads 'this'.
                    var loadThis = new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0);
                    loadThis.labels.AddRange(codes[i].labels);
                    loadThis.blocks.AddRange(codes[i].blocks);
                    codes[i] = new CodeInstruction(System.Reflection.Emit.OpCodes.Call, leadVelocity);
                    codes.Insert(i, loadThis);
                    return codes;
                }
            }
            if (CnoEvilPlugin.Log != null)
            {
                CnoEvilPlugin.Log.LogWarning("AIPilotCombatModes_FlyToTarget_Patch: Rigidbody.linearVelocity read not found, vanilla lead kept");
            }
            return codes;
        }

        [HarmonyPrefix]
        public static void Prefix(GlobalPosition ___destination, out GlobalPosition __state)
        {
            __state = ___destination;
        }

        [HarmonyPostfix]
        public static void Postfix(Aircraft ___aircraft, Unit ___currentTarget, ref GlobalPosition ___destination, GlobalPosition __state)
        {
            if (!CnoEvilConfig.IsModActive || !CnoEvilConfig.AICrankEnabled.Value) return;
            try
            {
                if (___aircraft == null) return;
                // A vanilla early return keeps the destination of the last frame, which is already cranked
                if (___destination == __state) return;
                bool crank = ___currentTarget != null && AIMissileTactics.HasMissileToSupport(___aircraft, ___currentTarget);
                AIMissileTactics.SetCranking(___aircraft, crank);
                if (!crank) return;
                Vector3 point = AIMissileTactics.CrankPoint(___aircraft.transform.position, ___aircraft.transform.forward,
                    ___destination.ToLocalPosition());
                ___destination = point.ToGlobalPosition();
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("AIPilotCombatModes_FlyToTarget_Patch.Postfix", ex);
            }
        }

        /// <summary>
        /// Target velocity for the vanilla lead: the faction-known velocity for a mod-tracked hostile threat,
        /// the vanilla true velocity for everything else and while the mod is off.
        /// </summary>
        public static Vector3 KnownLeadVelocity(Rigidbody rb, AIPilotCombatModes self)
        {
            try
            {
                Vector3 trueVel = rb.linearVelocity;
                if (!CnoEvilConfig.IsModActive || self == null || f_getCurrentTarget == null || f_getAircraft == null) return trueVel;

                Unit target = f_getCurrentTarget(self);
                Aircraft aircraft = f_getAircraft(self);
                if (aircraft == null) return trueVel;

                TriangulationTrack track;
                if (!FactionTrackKnowledge.TryGetHostileTrack(aircraft.NetworkHQ, target, out track)) return trueVel;
                return RWRTriangulationProcessor.GetFactionLeadVelocity(track, target);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("AIPilotCombatModes_FlyToTarget_Patch.KnownLeadVelocity", ex);
                return (rb != null) ? rb.linearVelocity : Vector3.zero;
            }
        }
    }

    /// <summary>
    /// Launch: the launch dispersion. Missile.StartMissile calls Unit.RegisterMissile before
    /// TargetIDChanged resolves Missile.target, so the target is known only after StartMissile.
    /// </summary>
    [HarmonyPatch(typeof(Missile), "StartMissile")]
    public static class Missile_StartMissile_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Missile __instance)
        {
            if (__instance == null) return;
            try
            {
                Unit target = SeekerDispersionHelper.GetTargetForMissile(__instance);
                if (CnoEvilConfig.IsModActive && target != null && !target.disabled)
                {
                    SeekerDispersionHelper.GetDispersionForMissile(__instance, target);
                }
                if (EvilLog.On(LogCat.Missile)) EvilEvents.MissileLaunched(__instance, target);
                // Also while the mod is off: the crank needs the missiles that are in flight when F10 turns it on
                AIMissileTactics.RegisterLaunch(__instance);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("Missile_StartMissile_Patch", ex);
            }
        }
    }

    /// <summary>
    /// Server watchdog: detonates munitions that left the battlefield (MissileMaxBattlefieldRadius_km, below -150 m,
    /// above 60 km). All other fuzing (miss, lost target, low speed) is vanilla SlowChecks.
    /// </summary>
    [HarmonyPatch(typeof(Missile), "ServerFixedUpdate")]
    public static class Missile_ServerFixedUpdate_Watchdog_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Missile __instance)
        {
            try
            {
                if (!CnoEvilConfig.IsModActive || __instance == null || __instance.disabled) return;
                if (!CnoEvilConfig.MissileEnforceSelfDestructWatchdog.Value) return;

                // Strict safety gate: NEVER detonate young or un-armed munitions!
                // Protects launching aircraft, pylon release, canister launch, and low-altitude cruise missiles.
                if (__instance.timeSinceSpawn < 10.0f || !__instance.IsArmed()) return;

                // Throttle: every 10th physics step, spread over the missiles. A fixed-step count, not Time.frameCount:
                // at a frame rate that is a multiple of the physics rate some missiles would never pass a frame test.
                int step = (int)(Time.fixedTime / Time.fixedDeltaTime + 0.5f);
                if ((step + (__instance.GetInstanceID() & 0x7fffffff)) % 10 != 0) return;

                // Ballistic missile (Piledriver TBM) flies vanilla: 250 km range and an apogee above the limits below
                MissileSeeker seeker = SeekerDispersionHelper.GetSeeker(__instance);
                if (seeker is BallisticMissileGuidance) return;

                GlobalPosition gPos = __instance.GlobalPosition();
                Vector3 vel = __instance.rb != null ? __instance.rb.linearVelocity : Vector3.zero;

                // 1. Universal Battlefield Boundary, Deep Water & Edge-of-Atmosphere Check
                // Uses true world coordinates (GlobalPosition), completely immune to floating origin offsets!
                float maxRadiusKm = CnoEvilConfig.MissileMaxBattlefieldRadius_km.Value;
                float maxRadiusM = maxRadiusKm * 1000.0f;
                float distSq = gPos.x * gPos.x + gPos.z * gPos.z;
                bool outsideRadius = maxRadiusM > 0.0f && distSq > maxRadiusM * maxRadiusM;  // 0 = no radius limit
                if (outsideRadius || gPos.y < -150.0f || gPos.y > 60000.0f)
                {
                    __instance.Detonate(vel, false, false);
                    return;
                }
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("Missile_ServerFixedUpdate_Watchdog_Patch", ex);
            }
        }
    }
}
