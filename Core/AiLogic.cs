using System;
using System.Collections.Generic;
using UnityEngine;

namespace CnoEvil.Core
{
    /// <summary>
    /// Decisions of the AI launch doctrine and of RadarEmcon that need no scene (tests: AiDoctrineTests; ADR-98).
    /// </summary>
    public static class AiLogic
    {
        /// <summary>What a radar that EMCON holds off does in this tick.</summary>
        public enum EmconStep
        {
            StayOff,
            /// <summary>Every ARM that silenced the radar is gone: on, no lockout.</summary>
            ArmGone,
            /// <summary>The estimated impact is over: on, no lockout.</summary>
            ImpactPassed,
            /// <summary>AIRadarShutdownMaxOff_s is over: on, and the radar stays on for the lockout time.</summary>
            MaxOffTime
        }

        /// <summary>The vanilla score lets the weapon engage the target: only then the launch doctrine can change the result.</summary>
        public static bool NeedsDoctrine(float opportunity)
        {
            return opportunity > 0.0f;
        }

        /// <summary>
        /// Why the track of the faction does not allow a guided launch at a tracked threat, or null when it does.
        /// </summary>
        public static string TrackHold(bool hasTrack, float quality, float minQuality)
        {
            if (!hasTrack) return "no track";
            return quality < minQuality ? "Q too low" : null;
        }

        /// <summary>The rounds that fly to a datum with this CEP hit often enough. basket: seeker or lethal radius (m).</summary>
        public static bool HitsOftenEnough(float basket, float cep, float minProbability, out float probability)
        {
            probability = 1.0f;
            if (cep <= 0.0f) return true;
            probability = TrackUncertaintyCalculator.HitProbability(basket, cep);
            return probability >= minProbability;
        }

        /// <summary>
        /// The seeker homes on something other than the datum. An IR seeker with a datalink midcourse flies to the datum
        /// first (A-094).
        /// </summary>
        public static bool IgnoresDatum(SeekerKind kind, bool datalinkMidcourse)
        {
            if (datalinkMidcourse) return false;
            return kind == SeekerKind.SemiActiveRadar || kind == SeekerKind.Laser ||
                   kind == SeekerKind.Infrared || kind == SeekerKind.Unguided || kind == SeekerKind.OtherHoming;
        }

        /// <summary>
        /// Radius (m) around the datum in which an ARH seeker finds the target: the seeker cone at its activation range,
        /// limited by the detection range (m, 0 = no limit). The target at the edge of the cone is at a slant range, so
        /// the detection range gives detectionRange * sin(angle) to the side (A-068).
        /// </summary>
        public static float ArhAcquisitionRadius(float terminalRange, float seekerAngleDeg, float detectionRange)
        {
            float angle = Mathf.Clamp(seekerAngleDeg, 0.0f, 80.0f) * Mathf.Deg2Rad;
            float cone = Mathf.Max(0.0f, terminalRange) * Mathf.Tan(angle);
            if (detectionRange <= 0.0f) return cone;
            return Mathf.Min(cone, detectionRange * Mathf.Sin(angle));
        }

        /// <summary>
        /// Sorts with an ascending comparison, then turns the order around when highestFirst is true. No allocation.
        /// </summary>
        public static void Sort<T>(List<T> list, Comparison<T> ascending, bool highestFirst)
        {
            list.Sort(ascending);
            if (!highestFirst) return;
            for (int i = 0, j = list.Count - 1; i < j; i++, j--)
            {
                T item = list[i];
                list[i] = list[j];
                list[j] = item;
            }
        }

        /// <summary>
        /// 1 = an ARM that holds a designated radar threatens this radar, -1 = it does not. The seeker changes to another
        /// emitting radar of the same ship when the designated one is silent or destroyed (ARMSeeker_Search_Patch, A-048).
        /// An aircraft counts as one unit too: all its radars go off together (ADR-100).
        /// </summary>
        public static int ArmDesignation(bool isDesignatedRadar, bool onUnitOfDesignatedRadar)
        {
            return isDesignatedRadar || onUnitOfDesignatedRadar ? 1 : -1;
        }

        /// <summary>
        /// New end of the off time when an ARM still flies at a silent radar: later only, and not after the longest off time.
        /// </summary>
        public static float ExtendOff(float now, float offSince, float offUntil, float maxOff, float timeToGo, float margin)
        {
            return Mathf.Min(offSince + maxOff, Mathf.Max(offUntil, now + timeToGo + margin));
        }

        /// <summary>
        /// The step of a silent radar. causesGoneSince: time when the last ARM that silenced it was gone, below 0 = one still
        /// flies.
        /// </summary>
        public static EmconStep OffStep(float now, float offSince, float offUntil, float maxOff, float causesGoneSince, float goneDelay)
        {
            if (now >= offUntil) return now >= offSince + maxOff - 0.01f ? EmconStep.MaxOffTime : EmconStep.ImpactPassed;
            return causesGoneSince >= 0.0f && now - causesGoneSince >= goneDelay ? EmconStep.ArmGone : EmconStep.StayOff;
        }
    }
}
