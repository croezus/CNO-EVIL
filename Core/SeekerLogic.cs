using UnityEngine;

namespace CnoEvil.Core
{
    /// <summary>
    /// Decisions of the ARM, IR and cruise missile patches that need no scene (tests: SeekerTests; ADR-97).
    /// </summary>
    public static class SeekerLogic
    {
        /// <summary>Interval (s) of the line of sight check in vanilla ARMSeeker.TrackCurrentTarget.</summary>
        public const float ArmLosInterval = 0.25f;

        /// <summary>
        /// The ARM seeker may get its designated radar back in this step. Only when the vanilla line of sight check is due
        /// in the same call: between two checks vanilla returns the radar without a check, so a radar behind terrain
        /// would be tracked (A-001). After the first lock the radar must also be inside maxTargetAngle of the flight
        /// direction, as for a vanilla radar ping (A-040). 0 = no angle limit.
        /// </summary>
        public static bool MayGiveBack(float now, float lastLosCheck, bool hadLock, Vector3 velocity, Vector3 toRadar, float maxTargetAngle)
        {
            if (now - lastLosCheck <= ArmLosInterval) return false;
            return !hadLock || maxTargetAngle <= 0.0f || Vector3.Angle(velocity, toRadar) < maxTargetAngle;
        }

        /// <summary>The IR seeker holds the target: a flare is a source too, but not the target (A-046).</summary>
        public static bool IsIrLocked(bool achievedLock, bool sourceAlive, bool sourceIsFlare)
        {
            return achievedLock && sourceAlive && !sourceIsFlare;
        }

        /// <summary>
        /// Vanilla IRSeeker.Initialize gets a lock only when the target is within this distance (m) of the position that
        /// the faction knows.
        /// </summary>
        public const float IrHandoffRadius = 500.0f;

        /// <summary>The infrared seeker of a datalink missile finds the target at this distance (m) from its datum (A-094).</summary>
        public static bool FindsAtHandoff(float datumError)
        {
            return datumError <= IrHandoffRadius;
        }

        /// <summary>Vanilla keeps terminalMode when TerminalMode drops the target, so the lock also needs a target.</summary>
        public static bool IsCruiseLocked(bool terminalMode, bool hasTarget)
        {
            return terminalMode && hasTarget;
        }

        /// <summary>GetSeekerType of an anti-radiation seeker: vanilla uses "ARAD" (A-010).</summary>
        public static bool IsArmType(string seekerType)
        {
            return seekerType == "ARAD" || seekerType == "ARM";
        }
    }
}
