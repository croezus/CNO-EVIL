using System;
using System.Collections.Generic;
using UnityEngine;
using CnoEvil.Config;

namespace CnoEvil.Core
{
    /// <summary>
    /// One chaff cloud or active decoy in flight: the vanilla RadarChaff object (position, velocity) and its launch time.
    /// A towed decoy of another mod (HuntsmenCompat, ADR-89) has no RadarChaff: TowedBody gives its position, the tow gives
    /// its power, so it transmits until the tow is cut.
    /// </summary>
    public sealed class ChaffCloud
    {
        public RadarChaff Chaff;
        // Towed decoy: the body on the cable and its velocity, written by HuntsmenCompat; null for every other cloud
        public Transform TowedBody;
        public Vector3 TowedVelocity;
        public bool Towed;
        public Unit Owner;
        public float LaunchTime;
        public int Id;
        // Active decoy (DecoyDispenserSetup): a DRFM repeater instead of a dipole cloud
        public bool IsDecoy;

        /// <summary>
        /// The object of the cloud still exists.
        /// </summary>
        public bool Exists
        {
            get { return Towed ? TowedBody != null : Chaff != null; }
        }

        /// <summary>
        /// Towed decoy: until the tow is cut. Chaff: younger than ChaffLifetime_s. Decoy: its battery is not empty (DecoyArmDelay_s + DecoyActiveTime_s).
        /// </summary>
        public bool Alive
        {
            get
            {
                if (Towed) return TowedBody != null;
                if (Chaff == null) return false;
                float age = Time.timeSinceLevelLoad - LaunchTime;
                if (IsDecoy) return age < CnoEvilConfig.DecoyArmDelay_s.Value + CnoEvilConfig.DecoyActiveTime_s.Value;
                return age < CnoEvilConfig.ChaffLifetime_s.Value;
            }
        }

        /// <summary>
        /// Seconds of battery left while a decoy transmits; 0 before arming, after the battery, and for chaff.
        /// A towed decoy has no battery: infinity after arming.
        /// </summary>
        public float TransmitTimeLeft
        {
            get
            {
                if (!IsDecoy || !Exists) return 0.0f;
                float age = Time.timeSinceLevelLoad - LaunchTime;
                float arm = CnoEvilConfig.DecoyArmDelay_s.Value;
                if (age < arm) return 0.0f;
                if (Towed) return float.PositiveInfinity;
                return Mathf.Max(0.0f, arm + CnoEvilConfig.DecoyActiveTime_s.Value - age);
            }
        }

        /// <summary>
        /// Radar cross section that a transmitter at this range sees (m2, game scale). Chaff: Rcs. Decoy: a repeater with a
        /// fixed output power has the equivalent RCS 4 pi R^2 ERP / (Pt Gt), so it increases with the square of the
        /// transmitter range up to the gain limit DecoyMaxRcs_m2; 0 while it does not transmit.
        /// </summary>
        public float EquivalentRcs(float transmitterRange)
        {
            if (!IsDecoy) return Rcs;
            if (TransmitTimeLeft <= 0.0f) return 0.0f;
            float reference = Mathf.Max(1.0f, CnoEvilConfig.DecoyReferenceRange_m.Value);
            float ratio = transmitterRange / reference;
            float rcs = Mathf.Max(0.0f, CnoEvilConfig.DecoyRcsAtReference_m2.Value) * ratio * ratio;
            return Mathf.Min(rcs, Mathf.Max(0.0f, CnoEvilConfig.DecoyMaxRcs_m2.Value));
        }

        public Vector3 Position
        {
            get { return Towed ? TowedBody.position : Chaff.transform.position; }
        }

        public Vector3 Velocity
        {
            get { return Towed ? TowedVelocity : ChaffCloudRegistry.ReadVelocity(Chaff); }
        }

        /// <summary>
        /// Radar cross section of the cloud (m2, game scale) at its age: bloom 1 - exp(-3 t / bloom time), full until 40 % of
        /// the lifetime, then a linear fade to 0 as the dipoles spread out of one seeker cell.
        /// </summary>
        public float Rcs
        {
            get
            {
                float age = Time.timeSinceLevelLoad - LaunchTime;
                float bloomTime = Mathf.Max(0.05f, CnoEvilConfig.ChaffBloomTime_s.Value);
                float life = Mathf.Max(1.0f, CnoEvilConfig.ChaffLifetime_s.Value);
                float bloom = 1.0f - Mathf.Exp(-3.0f * age / bloomTime);
                float fade = Mathf.Clamp01((life - age) / (0.6f * life));
                return Mathf.Max(0.0f, CnoEvilConfig.ChaffCartridgeRcs_m2.Value) * bloom * fade;
            }
        }

        /// <summary>
        /// Deceleration of the cloud (m/s2, vector) from the vanilla quadratic drag of RadarChaff: drag x |v| x v.
        /// </summary>
        public Vector3 Acceleration
        {
            get
            {
                Vector3 v = Velocity;
                return -CnoEvilConfig.ChaffDrag.Value * v.magnitude * v;
            }
        }
    }

    /// <summary>
    /// All chaff clouds in flight (RadarChaff.LaunchChaff adds them). Seekers read them in ChaffSeduction.
    /// </summary>
    public static class ChaffCloudRegistry
    {
        private static readonly List<ChaffCloud> s_clouds = new List<ChaffCloud>();
        private static readonly Stack<ChaffCloud> s_pool = new Stack<ChaffCloud>();
        private static int s_nextId = 1;

        private static readonly Func<RadarChaff, Vector3> f_velocity = FastReflection.CreateFieldGetter<RadarChaff, Vector3>("velocity");

        public static List<ChaffCloud> Clouds
        {
            get { return s_clouds; }
        }

        public static bool Any
        {
            get { return s_clouds.Count > 0; }
        }

        /// <summary>
        /// True when at least one active decoy is in flight (it may not transmit yet).
        /// </summary>
        public static bool AnyDecoy
        {
            get
            {
                for (int i = 0; i < s_clouds.Count; i++)
                {
                    if (s_clouds[i].IsDecoy) return true;
                }
                return false;
            }
        }

        public static Vector3 ReadVelocity(RadarChaff chaff)
        {
            return (f_velocity != null && chaff != null) ? f_velocity(chaff) : Vector3.zero;
        }

        public static void Add(RadarChaff chaff, Unit owner, bool isDecoy)
        {
            if (chaff == null) return;
            ChaffCloud cloud = Take(owner, isDecoy);
            cloud.Chaff = chaff;
        }

        /// <summary>
        /// Adds a towed active decoy. The caller keeps the result to write its velocity and to remove it (RemoveTowed).
        /// </summary>
        public static ChaffCloud AddTowed(Transform body, Unit owner)
        {
            if (body == null) return null;
            ChaffCloud cloud = Take(owner, true);
            cloud.TowedBody = body;
            cloud.Towed = true;
            return cloud;
        }

        /// <summary>
        /// The tow is cut: the decoy is spent at once. The id check protects a cloud object that the pool gave out again.
        /// </summary>
        public static void RemoveTowed(ChaffCloud cloud, int id)
        {
            if (cloud == null || cloud.Id != id || !cloud.Towed) return;
            cloud.TowedBody = null;
            Prune();
        }

        private static ChaffCloud Take(Unit owner, bool isDecoy)
        {
            ChaffCloud cloud = s_pool.Count > 0 ? s_pool.Pop() : new ChaffCloud();
            cloud.Owner = owner;
            cloud.LaunchTime = Time.timeSinceLevelLoad;
            cloud.Id = s_nextId++;
            cloud.IsDecoy = isDecoy;
            s_clouds.Add(cloud);
            return cloud;
        }

        private static void Recycle(ChaffCloud cloud)
        {
            cloud.Chaff = null;
            cloud.TowedBody = null;
            cloud.TowedVelocity = Vector3.zero;
            cloud.Towed = false;
            cloud.Owner = null;
            s_pool.Push(cloud);
        }

        /// <summary>
        /// Longest battery time left of the decoys of this unit that transmit now (for the cockpit indicator); 0 = none.
        /// Towed decoys have no battery and are not counted: they have the indicator of their own mod.
        /// </summary>
        public static float DecoyTransmitTimeLeft(Unit owner)
        {
            float best = 0.0f;
            if (owner == null) return best;
            for (int i = 0; i < s_clouds.Count; i++)
            {
                ChaffCloud cloud = s_clouds[i];
                if (!cloud.IsDecoy || cloud.Towed || cloud.Owner != owner) continue;
                best = Mathf.Max(best, cloud.TransmitTimeLeft);
            }
            return best;
        }

        /// <summary>
        /// Removes the clouds that are destroyed or older than ChaffLifetime_s.
        /// </summary>
        public static void Prune()
        {
            for (int i = s_clouds.Count - 1; i >= 0; i--)
            {
                ChaffCloud cloud = s_clouds[i];
                if (cloud.Alive) continue;
                s_clouds.RemoveAt(i);
                Recycle(cloud);
            }
        }

        public static void ClearAll()
        {
            for (int i = 0; i < s_clouds.Count; i++)
            {
                Recycle(s_clouds[i]);
            }
            s_clouds.Clear();
        }
    }
}
