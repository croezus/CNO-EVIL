using System;
using System.Collections.Generic;
using UnityEngine;

namespace CnoEvil.Core
{
    public struct AspectRCSProfile
    {
        public float NoseRCS;    // θ = 0°, φ = 0° (m²)
        public float BeamRCS;    // θ = ±90°, φ = 0° (m²)
        public float TailRCS;    // θ = ±180°, φ = 0° (m²)
        public float DorsalRCS;  // φ = +90° (top) (m²)
        public float VentralRCS; // φ = -90° (belly) (m²)
        public bool IsHelicopter;
        public float RotorHERM_RCS; // Micro-Doppler spike RCS

        // Game radarSize: VLO airframes 0.001-0.01 (FS-20, KR-67, AB-4, EW-25, SFB-81); lowest conventional
        // fixed-wing is FS-12 / UFO at 0.08. The class boundary (RWR tier, radar template) sits in that gap.
        public const float StealthRcsThreshold = 0.02f;
        // The aspect profile blends from stealth to conventional across this window (log scale, 0.5 at the threshold)
        public const float StealthBlendLowRcs = 0.01f;
        public const float StealthBlendHighRcs = 0.04f;

        // Stealth multipliers (nose, beam, tail, dorsal, ventral)
        private const float StealthNose = 0.2f, StealthBeam = 3.5f, StealthTail = 1.5f, StealthDorsal = 4.0f, StealthVentral = 3.5f;

        /// <summary>Discrete stealth class of an airframe: radarSize at or below StealthRcsThreshold.</summary>
        public static bool IsStealthAirframe(float radarSize)
        {
            return radarSize > 0.0f && radarSize <= StealthRcsThreshold;
        }

        /// <summary>Weight of the stealth profile: 1 at or below StealthBlendLowRcs, 0 at or above StealthBlendHighRcs, log-linear between.</summary>
        public static float StealthWeight(float radarSize)
        {
            if (radarSize <= StealthBlendLowRcs) return 1.0f;
            if (radarSize >= StealthBlendHighRcs) return 0.0f;
            return Mathf.InverseLerp(Mathf.Log10(StealthBlendHighRcs), Mathf.Log10(StealthBlendLowRcs), Mathf.Log10(radarSize));
        }

        public static AspectRCSProfile CreateFighter(float baseRcs)
        {
            // Conventional 4th gen fighter / attack aircraft multipliers, blended toward stealth (FS-20, KR-67, EW-25)
            return CreateBlended(baseRcs, 0.7f, 2.8f, 1.6f, 3.2f, 2.5f);
        }

        private static AspectRCSProfile CreateBlended(float baseRcs, float nose, float beam, float tail, float dorsal, float ventral)
        {
            float w = StealthWeight(baseRcs);

            AspectRCSProfile p;
            p.IsHelicopter = false;
            p.RotorHERM_RCS = 0.0f;
            p.NoseRCS = Mathf.Max(0.0002f, baseRcs * Mathf.Lerp(nose, StealthNose, w));
            p.BeamRCS = baseRcs * Mathf.Lerp(beam, StealthBeam, w);
            p.TailRCS = baseRcs * Mathf.Lerp(tail, StealthTail, w);
            p.DorsalRCS = baseRcs * Mathf.Lerp(dorsal, StealthDorsal, w);
            p.VentralRCS = baseRcs * Mathf.Lerp(ventral, StealthVentral, w);
            return p;
        }

        public static AspectRCSProfile CreateHelicopter(float baseRcs)
        {
            AspectRCSProfile p;
            p.IsHelicopter = true;
            p.NoseRCS = baseRcs * 0.8f;
            p.BeamRCS = baseRcs * 3.0f;
            p.TailRCS = baseRcs * 1.4f;
            p.DorsalRCS = baseRcs * 3.5f;
            p.VentralRCS = baseRcs * 2.2f;
            p.RotorHERM_RCS = baseRcs * 0.5f; // Blade reflection flash, on the scale of the game's helicopter radarSize (0.02-0.03)
            return p;
        }

        // Smallest base RCS of a munition (most missiles have radarSize 0.01): smaller game values (0.001-0.008) use it (ADR-94)
        public const float MinMissileBaseRcs = 0.01f;

        public static AspectRCSProfile CreateMissile(float baseRcs)
        {
            AspectRCSProfile p;
            p.IsHelicopter = false;
            p.RotorHERM_RCS = 0.0f;
            float rcs = Mathf.Max(MinMissileBaseRcs, baseRcs);
            p.NoseRCS = rcs * 0.3f;
            p.BeamRCS = rcs * 1.8f;
            p.TailRCS = rcs * 1.0f;
            p.DorsalRCS = rcs * 1.5f;
            p.VentralRCS = rcs * 1.5f;
            return p;
        }

        /// <summary>
        /// Ships, ground vehicles and structures, seen mostly along near-horizontal paths:
        /// the broadside dominates, the bow/stern return scales with the beam-to-length ratio,
        /// and the top-down return with the beam-to-height ratio (radar looking down on the deck).
        /// </summary>
        public static AspectRCSProfile CreateSurface(float broadsideRcs, float length, float width, float height)
        {
            AspectRCSProfile p;
            p.IsHelicopter = false;
            p.RotorHERM_RCS = 0.0f;

            float beamToLength = (length > 0.1f && width > 0.1f) ? width / length : 0.5f;
            float beamToHeight = (width > 0.1f && height > 0.1f) ? width / height : 1.0f;

            p.BeamRCS = broadsideRcs;
            p.NoseRCS = broadsideRcs * Mathf.Max(0.2f, beamToLength);
            p.TailRCS = p.NoseRCS * 1.2f;
            p.DorsalRCS = broadsideRcs * Mathf.Clamp(beamToHeight, 0.3f, 2.0f);
            p.VentralRCS = p.NoseRCS; // Hull below the waterline / ground is practically never illuminated
            return p;
        }

        /// <summary>Broadside RCS of a vehicle or building that keeps the mean of the bow and broadside returns at meanRcs.</summary>
        public static float BroadsideFromMean(float meanRcs, float length, float width)
        {
            float bowRatio = (length > 0.1f && width > 0.1f) ? Mathf.Max(0.2f, width / length) : 0.5f;
            return meanRcs * 2.0f / (1.0f + bowRatio);
        }

        // Game airframe sizes: fighters 13-19 m long / 9-19 m span; VL-49 28.5 x 22.7 m
        private const float LargeAirframeLengthMeters = 24.0f;
        private const float LargeAirframeSpanMeters = 22.0f;

        public static bool IsLargeAirframe(float length, float span)
        {
            return length >= LargeAirframeLengthMeters || span >= LargeAirframeSpanMeters;
        }

        public static AspectRCSProfile CreateLargeAircraft(float baseRcs)
        {
            // Large conventional airframe (VL-49); stealth flying wings (SFB-81, AB-4) blend to the stealth multipliers
            return CreateBlended(baseRcs, 0.75f, 3.5f, 2.0f, 4.5f, 4.0f);
        }
    }

    /// <summary>
    /// Sum of the stores RCS of one unit. The hardpoint term (pylon, pod shell, bay cavity) counts once for each hardpoint, also
    /// when its weapons are in more than one station; a hardpoint on a detached part and its rounds add nothing.
    /// </summary>
    public sealed class StoreRcsSum
    {
        private readonly List<object> _counted = new List<object>();

        public float Total { get; private set; }

        public void Clear()
        {
            _counted.Clear();
            Total = 0.0f;
        }

        public bool IsCounted(object hardpoint)
        {
            for (int i = 0; i < _counted.Count; i++)
            {
                if (ReferenceEquals(_counted[i], hardpoint)) return true;
            }
            return false;
        }

        public void AddHardpoint(object hardpoint, bool detached, bool isInternal, float emptyRcs, float doorOpen, bool gunBay = false)
        {
            if (IsCounted(hardpoint)) return;
            _counted.Add(hardpoint);
            if (!detached) Total += AspectRCS.HardpointRcs(isInternal, emptyRcs, doorOpen, gunBay);
        }

        public void AddRounds(bool detached, bool isInternal, float flightRcs, float carriageRcs, int ammo, float doorOpen)
        {
            if (!detached) Total += AspectRCS.RoundsRcs(isInternal, flightRcs, carriageRcs, ammo, doorOpen);
        }
    }

    public static class AspectRCS
    {
        private static Func<Weapon, Hardpoint> _weaponHardpointRef;
        private static Func<Weapon, WeaponMount> _weaponMountRef;
        private static Func<BayDoor, float> _bayDoorOpenAmountRef;
        private static bool _fieldRefsInitialized;

        // Cavity resonance at fully open doors: airframe bay, smaller enclosed pod
        private const float InternalBayCavityRCS = 0.25f;
        private const float EnclosedPodCavityRCS = 0.15f;
        // Bay with only a gun: a small port. The value of the vanilla external 20 mm gun pod (ADR-95)
        private const float GunBayCavityRCS = 0.01f;
        private const float DoorOpenThreshold = 0.05f;
        // Pylon fallback when a weapon has no WeaponMount at all
        private const float FallbackPylonRCS = 0.015f;

        private static void EnsureFieldRefs()
        {
            if (_fieldRefsInitialized) return;
            _fieldRefsInitialized = true;
            _weaponHardpointRef = FastReflection.CreateFieldGetter<Weapon, Hardpoint>("hardpoint");
            _weaponMountRef = FastReflection.CreateFieldGetter<Weapon, WeaponMount>("mount");
            _bayDoorOpenAmountRef = FastReflection.CreateFieldGetter<BayDoor, float>("openAmount");
        }
        /// <summary>
        /// Calculates the dynamic 3D aspect-dependent RCS (m²) for a target seen from a radar position.
        /// Evaluates spherical azimuth and elevation relative to the target's body orientation.
        /// </summary>
        public static float CalculateAspectRCS(
            Transform targetTransform,
            Vector3 radarPosition,
            ref AspectRCSProfile profile)
        {
            if (targetTransform == null) return profile.NoseRCS;

            Vector3 toRadar = radarPosition - targetTransform.position;
            float sqrMag = toRadar.sqrMagnitude;
            if (sqrMag < 0.001f) return profile.NoseRCS;

            // Normalized line of sight vector in world space
            Vector3 losWorld = toRadar / Mathf.Sqrt(sqrMag);

            // Convert to target local frame: +Z forward, +X right, +Y up
            return AspectRcs(targetTransform.InverseTransformDirection(losWorld), ref profile);
        }

        /// <summary>
        /// RCS (m²) toward a radar in the direction losLocal (unit vector in the target frame: +Z nose, +X right, +Y top).
        /// </summary>
        public static float AspectRcs(Vector3 losLocal, ref AspectRCSProfile profile)
        {
            float rxzSq = losLocal.x * losLocal.x + losLocal.z * losLocal.z;
            float rxz = Mathf.Sqrt(rxzSq);
            float cosAz = (rxz > 0.0001f) ? (losLocal.z / rxz) : 1.0f;
            float sinAz = (rxz > 0.0001f) ? (losLocal.x / rxz) : 0.0f;
            float sinEl = Mathf.Clamp(losLocal.y, -1.0f, 1.0f);

            // Horizontal aspect components
            float noseWeight = Mathf.Max(0.0f, cosAz);
            noseWeight = noseWeight * noseWeight * noseWeight * noseWeight; // cos^4 (narrow forward lobe)

            float tailWeight = Mathf.Max(0.0f, -cosAz);
            tailWeight = tailWeight * tailWeight * tailWeight; // cos^3

            float beamWeight = sinAz * sinAz; // sin^2 (broad beam specular lobe)

            // Vertical elevation components
            float dorsalWeight = Mathf.Max(0.0f, sinEl);
            float ventralWeight = Mathf.Max(0.0f, -sinEl);
            float horizontalPlaneWeight = rxzSq; // cosEl^2 = 1 - sinEl^2 = rxzSq

            // Combine horizontal aspect with normalized weights
            float totalHorizWeight = noseWeight + beamWeight + tailWeight;
            float rcsHoriz = (totalHorizWeight > 0.0001f)
                ? ((profile.NoseRCS * noseWeight) + (profile.BeamRCS * beamWeight) + (profile.TailRCS * tailWeight)) / totalHorizWeight
                : profile.NoseRCS;

            // Blend with vertical aspect
            float totalRcs = (rcsHoriz * horizontalPlaneWeight) +
                             (profile.DorsalRCS * dorsalWeight * dorsalWeight) +
                             (profile.VentralRCS * ventralWeight * ventralWeight);

            return Mathf.Max(0.0002f, totalRcs);
        }

        /// <summary>
        /// Calculates the additive RCS (m²) of pylons and stores from the game's own carriage data.
        /// External mounts follow the vanilla model (Hardpoint.SpawnMount / MountedMissile.AttachToHardpoint):
        /// WeaponMount.emptyRCS once per hardpoint plus WeaponMount.GetRCSPerRound() for every loaded round.
        /// Internal bays and enclosed pods (bay doors with a pod shell emptyRCS) are shielded while closed; opening the doors adds a cavity
        /// resonance (once per hardpoint) plus the exposed munitions' own radarSize.
        /// The hardpoint terms come from the hardpoints, not from the weapon stations: a radome, a flare pod or another add-on
        /// has no Weapon. A hardpoint on a detached part (torn off wing) and its weapons add nothing.
        /// </summary>
        public static float CalculateStoresRCSPenalty(Unit unit)
        {
            if (unit == null) return 0.0f;

            EnsureFieldRefs();
            s_sum.Clear();

            Aircraft aircraft = unit as Aircraft;
            HardpointSet[] sets = (aircraft != null && aircraft.weaponManager != null) ? aircraft.weaponManager.hardpointSets : null;
            if (sets != null)
            {
                for (int i = 0; i < sets.Length; i++)
                {
                    HardpointSet set = sets[i];
                    if (set == null || set.hardpoints == null) continue;
                    for (int h = 0; h < set.hardpoints.Count; h++)
                    {
                        Hardpoint hp = set.hardpoints[h];
                        if (hp != null && hp.mount.WeaponMount != null) AddHardpoint(hp, hp.mount.WeaponMount);
                    }
                }
            }

            if (unit.weaponStations != null)
            {
                for (int i = 0; i < unit.weaponStations.Count; i++)
                {
                    WeaponStation st = unit.weaponStations[i];
                    if (st != null && st.Weapons != null) AddStation(st);
                }
            }

            float total = s_sum.Total;
            s_sum.Clear();
            return total;
        }

        private static readonly StoreRcsSum s_sum = new StoreRcsSum();

        private static void AddStation(WeaponStation st)
        {
            for (int w = 0; w < st.Weapons.Count; w++)
            {
                Weapon weapon = st.Weapons[w];
                if (weapon == null) continue;

                Hardpoint hp = (_weaponHardpointRef != null) ? _weaponHardpointRef(weapon) : null;
                WeaponMount mount = (_weaponMountRef != null) ? _weaponMountRef(weapon) : null;
                WeaponInfo info = weapon.info != null ? weapon.info : st.WeaponInfo;
                bool isMunition = MunitionRCSDatabase.IsMunition(info);
                bool isInternal = IsInternal(hp, mount);

                // A hardpoint outside the HardpointSets, or a weapon built into the unit: the term comes from the first weapon.
                // Without a hardpoint the station is the key.
                object key = (hp != null) ? (object)hp : st;
                if (!s_sum.IsCounted(key))
                {
                    if (mount != null || isInternal) AddHardpoint(key, hp, mount);
                    else if (isMunition) s_sum.AddHardpoint(key, IsDetached(hp), false, FallbackPylonRCS, 0.0f);
                }

                float carriageRcs = 0.0f;
                if (!isInternal && mount != null)
                {
                    float emptyRcs;
                    MunitionRCSDatabase.GetMountRCS(mount, out emptyRcs, out carriageRcs);
                    if (mount.ammo <= 0) carriageRcs = 0.0f;
                }
                else if (!isInternal)
                {
                    // Munition without a WeaponMount: the database carriage value. Built-in guns add nothing, as in vanilla.
                    carriageRcs = MunitionRCSDatabase.GetFallbackCarriageRCS(info, 1);
                }
                float flightRcs = (isInternal && isMunition) ? MunitionRCSDatabase.GetMunitionRadarSize(info) : 0.0f;
                s_sum.AddRounds(IsDetached(hp), isInternal, flightRcs, carriageRcs, weapon.ammo, isInternal ? GetMaxDoorOpen(hp) : 0.0f);
            }
        }

        private static void AddHardpoint(Hardpoint hp, WeaponMount mount)
        {
            AddHardpoint(hp, hp, mount);
        }

        private static void AddHardpoint(object key, Hardpoint hp, WeaponMount mount)
        {
            if (IsInternal(hp, mount))
            {
                s_sum.AddHardpoint(key, IsDetached(hp), true, (mount != null) ? mount.emptyRCS : 0.0f, GetMaxDoorOpen(hp),
                    MunitionRCSDatabase.IsGunMount(mount));
                return;
            }
            // External mount: vanilla carriage data (or the database / override for gaps)
            float emptyRcs, perRoundRcs;
            MunitionRCSDatabase.GetMountRCS(mount, out emptyRcs, out perRoundRcs);
            s_sum.AddHardpoint(key, IsDetached(hp), false, emptyRcs, 0.0f);
        }

        /// <summary>
        /// RCS (m²) of one hardpoint without its rounds. External: the pylon. Internal: nothing while the doors are closed,
        /// an enclosed pod (own shell, emptyRcs above 0) keeps its shell; open doors add the cavity, a small one for a gun.
        /// </summary>
        public static float HardpointRcs(bool isInternal, float emptyRcs, float doorOpen, bool gunBay = false)
        {
            float shell = Mathf.Max(0.0f, emptyRcs);
            if (!isInternal || doorOpen <= DoorOpenThreshold) return shell;
            float cavity = gunBay ? GunBayCavityRCS : (shell > 0.0f ? EnclosedPodCavityRCS : InternalBayCavityRCS);
            return shell + cavity * doorOpen;
        }

        /// <summary>
        /// RCS (m²) of the loaded rounds of one weapon: carriage value outside, in-flight value x door opening in a bay.
        /// </summary>
        public static float RoundsRcs(bool isInternal, float flightRcs, float carriageRcs, int ammo, float doorOpen)
        {
            if (ammo <= 0) return 0.0f;
            if (!isInternal) return carriageRcs * ammo;
            return (doorOpen > DoorOpenThreshold) ? flightRcs * ammo * doorOpen : 0.0f;
        }

        private static bool HasBayDoors(Hardpoint hp)
        {
            return hp != null && hp.bayDoors != null && hp.bayDoors.Length > 0;
        }

        // Bay doors are authoritative; otherwise a vanilla missileBay mount counts as internal only when the game gives it
        // no carriage RCS (vanilla internal mounts all have RCS = 0)
        private static bool IsInternal(Hardpoint hp, WeaponMount mount)
        {
            return HasBayDoors(hp) || (mount != null && mount.RCS <= 0.0f && mount.missileBay);
        }

        private static bool IsDetached(Hardpoint hp)
        {
            return hp != null && hp.part != null && hp.part.IsDetached();
        }

        private static float GetMaxDoorOpen(Hardpoint hp)
        {
            if (hp == null || hp.bayDoors == null || _bayDoorOpenAmountRef == null) return 0.0f;

            float maxOpen = 0.0f;
            for (int d = 0; d < hp.bayDoors.Length; d++)
            {
                BayDoor door = hp.bayDoors[d];
                if (door == null) continue;
                float openAmt = _bayDoorOpenAmountRef(door);
                if (openAmt > maxOpen) maxOpen = openAmt;
            }
            return maxOpen;
        }

        /// <summary>
        /// Returns effective micro-Doppler flash RCS for helicopter rotor blades (HERM). rotorSpeedRatio: speed of the
        /// fastest rotor over its nominal speed.
        /// </summary>
        public static float GetHelicopterRotorFlash(ref AspectRCSProfile profile, float rotorSpeedRatio)
        {
            if (!profile.IsHelicopter) return 0.0f;
            return profile.RotorHERM_RCS * RotorFlashFactor(rotorSpeedRatio);
        }

        // The blade flash needs a tip speed far outside the notch: none below 30 % of the nominal speed, full from 60 %
        private const float RotorFlashMinRatio = 0.3f;
        private const float RotorFlashFullRatio = 0.6f;

        /// <summary>Part of the rotor flash (0..1) at a rotor speed (ratio to nominal): a stopped rotor gives none.</summary>
        public static float RotorFlashFactor(float rotorSpeedRatio)
        {
            return Mathf.Clamp01((rotorSpeedRatio - RotorFlashMinRatio) / (RotorFlashFullRatio - RotorFlashMinRatio));
        }
    }
}
