using System.Collections.Generic;
using UnityEngine;

namespace CnoEvil.Core
{
    /// <summary>
    /// Height above the terrain (m) for the radar model. Vanilla sets Missile.radarAlt to 1000 m at launch, and only the
    /// cruise missile, guided shell and glide bomb seekers update it. For all other missiles the value stays 1000 m to the
    /// end of the flight, so a missile gets its own height here. The vanilla field is not written: vanilla guidance reads it.
    /// </summary>
    public static class RadarHeight
    {
        private const float RefreshInterval = 0.25f;
        private const float CastLength = 10000.0f;

        private struct Sample
        {
            public float Time;
            public float Height;
        }

        private static readonly Dictionary<int, Sample> s_missiles = new Dictionary<int, Sample>();

        public static float Get(Unit unit)
        {
            if (unit == null) return 0.0f;
            Missile missile = unit as Missile;
            if (missile == null) return unit.radarAlt;

            int id = missile.GetInstanceID();
            float now = Time.time;
            Sample sample;
            if (s_missiles.TryGetValue(id, out sample) && now - sample.Time < RefreshInterval) return sample.Height;

            // The rule of vanilla Missile.UpdateRadarAlt: terrain or ship below the missile, else the sea
            Vector3 pos = missile.transform.position;
            RaycastHit hit;
            int mask = (int)PhysicsLayers.StaticsMask | (int)PhysicsLayers.ShipsMask;
            bool found = Physics.Linecast(pos, pos - Vector3.up * CastLength, out hit, mask);
            sample.Time = now;
            sample.Height = FromSurface(found, found ? hit.distance : 0.0f, pos.y - Datum.LocalSeaY);
            s_missiles[id] = sample;
            return sample.Height;
        }

        /// <summary>Height above the surface below: the hit, but not lower than the sea surface.</summary>
        public static float FromSurface(bool hit, float hitDistance, float heightAboveSea)
        {
            float height = hit ? Mathf.Min(hitDistance, heightAboveSea) : heightAboveSea;
            return Mathf.Max(0.0f, height);
        }

        public static void Forget(int missileId)
        {
            s_missiles.Remove(missileId);
        }

        public static void ClearAll()
        {
            s_missiles.Clear();
        }
    }
}
