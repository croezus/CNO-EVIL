using UnityEngine;

namespace CnoEvil.Core
{
    /// <summary>
    /// Decisions of the displays that need no scene (tests: DisplayTests).
    /// </summary>
    public static class DisplayLogic
    {
        /// <summary>A paint by the own radar or optics not older than this (s) counts as contact now.</summary>
        public const float OwnContactSeconds = 0.5f;

        /// <summary>
        /// State of a scope contact as the cockpit knows it: the last own paint while in contact, else the newest of the
        /// last own paint and the datalink report, dead-reckoned to now. Never the live position of a lost contact
        /// (A-078). Positions are global: the scene origin moves while they are held (A-079).
        /// </summary>
        public static void KnownState(GlobalPosition ownPosition, Vector3 ownVelocity, float ownTime,
            bool hasReport, GlobalPosition reportPosition, Vector3 reportVelocity, float reportTime,
            float now, out GlobalPosition position, out Vector3 velocity)
        {
            bool inContact = now - ownTime <= OwnContactSeconds;
            if (!inContact && hasReport && reportTime > ownTime)
            {
                velocity = reportVelocity;
                position = RwrStateLogic.Coast(reportPosition, reportVelocity, now - reportTime);
                return;
            }
            velocity = ownVelocity;
            position = inContact ? ownPosition : RwrStateLogic.Coast(ownPosition, ownVelocity, now - ownTime);
        }

        /// <summary>Time (s) a target info text is held (the rate of the vanilla target screen).</summary>
        public const float TextHoldSeconds = 0.1f;

        /// <summary>The target info text must be built again: another target or ident tier, or the text is old (A-102).</summary>
        public static bool IsTextDue(bool sameTarget, bool sameTier, float age)
        {
            return !sameTarget || !sameTier || age >= TextHoldSeconds;
        }

        /// <summary>
        /// Range of a missile in the threat list: only while a sensor gives its position, not from the own RWR alone (A-088).
        /// lastKnownAge: time (s) since the last sensor contact of any kind.
        /// </summary>
        public static bool ShowsMissileRange(bool hasPosition, float lastKnownAge, float maxAge)
        {
            return hasPosition && lastKnownAge <= maxAge;
        }

        /// <summary>
        /// Length (m) of the map cone of an active seeker: the receiver knows no range, so the cone goes from the range
        /// at which it can hear a seeker (weak signal) to a quarter of it (full signal), as on the TacScreen (A-080).
        /// </summary>
        public static float SeekerConeLength(float maxDetectRange, float signalStrength01)
        {
            return Mathf.Lerp(maxDetectRange, 0.25f * maxDetectRange, Mathf.Clamp01(signalStrength01));
        }

        /// <summary>
        /// The aim point of a missile is the known target position plus its launch dispersion. False: show the point
        /// the missile steers to. That is so for a seeker that ignores the datum (A-049), without a dispersion, and
        /// when the faction has no position of the target (A-081).
        /// </summary>
        public static bool UsesDispersedAim(bool ignoresDatum, bool hasDispersion, bool hasEstimate)
        {
            return !ignoresDatum && hasDispersion && hasEstimate;
        }

        /// <summary>
        /// Factor (at most 1) that fits a texture into the limits. One factor for both sides: a limit on each side alone
        /// changes the shape, so the canvas in the texture is cut and stretched (A-083, A-084). A limit of 0 is unknown.
        /// </summary>
        public static float FitScale(float width, float height, float maxWidth, float maxHeight)
        {
            float scale = 1.0f;
            if (maxWidth > 0.0f && width > maxWidth) scale = maxWidth / width;
            if (maxHeight > 0.0f && height * scale > maxHeight) scale = maxHeight / height;
            return scale;
        }

        /// <summary>
        /// Canvas units per page unit of two pages side by side on a screen. Both sizes must fit: a narrow screen gets
        /// taller pages at the scale of its width (ADR-68).
        /// </summary>
        public static float PagePairScale(float width, float height, float pageHeight, float minPairWidth)
        {
            return Mathf.Min(height / pageHeight, width / minPairWidth);
        }

        /// <summary>
        /// Center of a window that keeps the window on the screen (A-085). A window larger than the screen is centered.
        /// </summary>
        public static float KeepOnScreen(float center, float windowSize, float screenSize)
        {
            float half = windowSize * 0.5f;
            if (windowSize >= screenSize) return screenSize * 0.5f;
            return Mathf.Clamp(center, half, screenSize - half);
        }
    }
}
