using UnityEngine;

namespace CnoEvil.Core
{
    /// <summary>
    /// Decisions of the ARH and SARH seeker patches that need no scene (tests: RadarSeekerTests; ADR-96).
    /// </summary>
    public static class RadarSeekerLogic
    {
        /// <summary>
        /// A memory coast that was not evaluated for this long (s) is not valid: three ARH evaluation intervals. The seeker
        /// evaluates a running coast at 4 Hz or faster, so only a pause of the mod (F10) makes one that old.
        /// </summary>
        public const float CoastStaleSeconds = 0.75f;

        /// <summary>
        /// A target in the notch may be held on memory: a coast exists (running or spent), or the last evaluation gave a
        /// return of the target itself. A seeker without a return, or whose last return was a cloud or decoy, does not
        /// know the target state, so it has nothing to dead-reckon.
        /// </summary>
        public static bool MayCoast(bool coastExists, float lastStrength, float minSignal, bool lastReturnWasCloud)
        {
            return coastExists || (lastStrength >= minSignal && !lastReturnWasCloud);
        }

        public static bool IsCoastStale(float now, float lastEvaluated)
        {
            return now - lastEvaluated > CoastStaleSeconds;
        }

        /// <summary>
        /// A free seeker may be captured by this object. While the notch rejects the target, only an active decoy can: it
        /// passes the Doppler filter, a dipole cloud next to a beaming target does not.
        /// </summary>
        public static bool MayCapture(bool isDecoy, bool targetRejected, bool chaffOn, bool decoyOn)
        {
            return isDecoy ? decoyOn : chaffOn && !targetRejected;
        }

        /// <summary>
        /// A free track gate goes to the clouds in its cell: their share of the echo power reaches the threshold.
        /// </summary>
        public static bool CapturesCell(float cloudRcs, float targetRcs, float threshold)
        {
            return cloudRcs > 0.0f && cloudRcs / (cloudRcs + Mathf.Max(0.0f, targetRcs)) >= threshold;
        }

        /// <summary>
        /// A captured gate stays on the clouds while the target in the cell is not stronger. cloudRcs is the echo of all
        /// clouds in the cell, as for the capture: against one cloud alone, a group that captured the gate would lose it
        /// at the next evaluation (A-051). ratioMin: ChaffCaptureRatioMin; a lower share than 1/2 that may capture also holds.
        /// </summary>
        public static bool HoldsCell(float cloudRcs, float targetRcs, float ratioMin)
        {
            float share = Mathf.Min(0.5f, Mathf.Clamp01(ratioMin));
            return Mathf.Max(0.0f, targetRcs) * share <= cloudRcs * (1.0f - share);
        }

        /// <summary>
        /// Doppler result for the echo of a cloud or decoy that holds the seeker. While the notch rejects the target, the
        /// tracked object is outside the main-lobe clutter line, as rotor sidebands are: only sidelobe clutter stays.
        /// </summary>
        public static DopplerResult CloudDoppler(DopplerResult target)
        {
            if (target.TrackRejectedByNotch) target.RotorModulation = true;
            return target;
        }

        /// <summary>
        /// The ARH seeker holds a target now. Vanilla never clears radarLockEstablished after a loss, so the lock also
        /// needs a return and a target of the missile (A-016).
        /// </summary>
        public static bool IsArhLocked(bool lockEstablished, float returnStrength, float minSignal, bool hasTarget)
        {
            return lockEstablished && hasTarget && returnStrength >= minSignal;
        }

        /// <summary>Target direction outside the seeker angle; 0 = no limit.</summary>
        public static bool IsOutsideAngle(Vector3 forward, Vector3 toTarget, float limitDeg)
        {
            return limitDeg > 0.0f && Vector3.Angle(forward, toTarget) > limitDeg;
        }
    }
}
