using UnityEngine;
using CnoEvil.Components;

namespace CnoEvil.Core
{
    /// <summary>
    /// Decisions of the RWR, the missile picture and the faction tracks that need no scene (tests: RwrTrackTests).
    /// </summary>
    public static class RwrStateLogic
    {
        /// <summary>Time (s) the missile guidance state stays after the last guidance ping when lower pings follow.</summary>
        public const float GuidanceHoldSeconds = 3.0f;

        /// <summary>
        /// A ping the own receiver measured. The hold counts from the last guidance ping: lower pings of the unit (a
        /// second radar) do not extend it (A-058).
        /// </summary>
        public static void RegisterPing(RwrThreatEntry entry, RwrThreatState state, float now)
        {
            bool hold = entry.State == RwrThreatState.MissileGuidance && state < RwrThreatState.MissileGuidance &&
                        now - entry.LastGuidanceTime < GuidanceHoldSeconds;
            if (!hold) entry.State = state;
            if (state == RwrThreatState.MissileGuidance) entry.LastGuidanceTime = now;
            entry.LastPingTime = now;
        }

        /// <summary>
        /// The guidance state comes from a ping at or after since, not only from the hold (host side of RwrFeedSync).
        /// </summary>
        public static bool IsGuidanceFresh(RwrThreatEntry entry, float since)
        {
            return entry.State == RwrThreatState.MissileGuidance && entry.LastGuidanceTime >= since;
        }

        /// <summary>
        /// Mirror client: a ping of the host receiver. Its state already contains the hold; only a fresh guidance ping
        /// moves the time of the guidance (A-059).
        /// </summary>
        public static void RegisterHostPing(RwrThreatEntry entry, RwrThreatState state, bool guidanceFresh, float pingTime)
        {
            entry.State = state;
            if (guidanceFresh) entry.LastGuidanceTime = pingTime;
            entry.LastPingTime = pingTime;
        }

        /// <summary>
        /// The strobe of an emitter ends with its time or with the emitter (A-065): every display reads the same list.
        /// </summary>
        public static bool IsStrobeOver(bool emitterAlive, float age, float persistence)
        {
            return !emitterAlive || age > persistence;
        }

        /// <summary>Time cap of a track. All times are timeSinceLevelLoad.</summary>
        public static bool IsMemoryOver(bool persistentStatic, bool hadContact, bool inContact, float lastUpdate, float lastDetection,
            float cap, float now)
        {
            if (persistentStatic) return false;
            if (!hadContact) return now - lastUpdate > cap;
            return !inContact && now - lastDetection > cap;
        }

        /// <summary>
        /// The unit can have a track of the faction: not its own unit and not a neutral one. A missile can have no faction.
        /// </summary>
        public static bool MayHoldTrack(bool unitHasFaction, bool sameFaction, bool isMissile)
        {
            return unitHasFaction ? !sameFaction : isMissile;
        }

        /// <summary>Dead-reckoned position. Global: the scene origin moves while the position is held.</summary>
        public static GlobalPosition Coast(GlobalPosition position, Vector3 velocity, float age)
        {
            return position + velocity * Mathf.Max(0.0f, age);
        }
    }
}
