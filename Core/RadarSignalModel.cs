using UnityEngine;
using CnoEvil.Config;
using CnoEvil.Components;

namespace CnoEvil.Core
{
    /// <summary>
    /// Skin-return signal of a search/track radar against one target, with every term of the SNR.
    /// </summary>
    public struct RadarSkinSignal
    {
        public float DynamicRcs;
        // RCS after the Doppler filter (only a HERM helicopter in the notch loses its hull line)
        public float FilteredRcs;
        public float StoresRcs;
        public float EcmIntensity;
        public bool JammerActive;
        public DopplerResult Doppler;
        public float EchoPower;
        public float NoiseFloor;
        public float ClutterPower;
        public float JammerPower;      // self-screen ECM of the target + stand-off jamming
        public float StandoffJamPower; // stand-off jamming part (jamming pods)
        public float BurnRange;
        public float SnrDb;
        public float MultipathDb;      // two-way surface reflection factor of the echo (dB, ADR-71)
    }

    /// <summary>
    /// Signal calculation shared by the server (radar scan, ARH seeker) and the client RWR. The client gets only
    /// the emitter in the warning RPC and runs the same calculation, so its strobe matches the host value.
    /// No side effects: callers do LOS, horizon, memory coast and telemetry.
    /// </summary>
    public static class RadarSignalModel
    {
        /// <summary>The echo passes the SNR threshold and the Doppler notch.</summary>
        public static bool IsTrackValid(float snrDb, bool notchRejected)
        {
            return snrDb >= CnoEvilConfig.EffectiveMinSNR && !notchRejected;
        }

        /// <summary>
        /// The radar scan needs no path check: no valid track and no held decoy. The debug telemetry (F9 / F11) continues
        /// for display only, so the result stays "not detected" (IsDetected).
        /// </summary>
        public static bool StopsBeforePath(bool telemetryWanted, bool decoyHeld, bool trackValid)
        {
            return !telemetryWanted && !decoyHeld && !trackValid;
        }

        /// <summary>Detection result of a radar scan, the same with the debug telemetry on and off.</summary>
        public static bool IsDetected(bool trackValid, bool masked, bool decoyCaptured)
        {
            return trackValid && !masked && !decoyCaptured;
        }

        /// <summary>
        /// Echo power of a target with the two-way surface reflection factor. The factor is on the power, not on the RCS:
        /// the radar equation has an RCS floor, which would limit the loss of a small target.
        /// </summary>
        public static float TargetEchoPower(float dist, float rcs, float multipathTwoWay, ref RadarSpecs specs)
        {
            return RadarPhysics.CalculateEchoPower(dist, rcs, ref specs) * Mathf.Max(0.0f, multipathTwoWay);
        }

        /// <summary>
        /// Stand-off jamming (jamming pods) in a seeker receiver at seekerPos that looks at the target.
        /// </summary>
        public static float SeekerStandoffJamPower(Missile missile, Vector3 seekerPos, Vector3 targetPos, ref RadarSpecs receiverSpecs)
        {
            if (missile == null) return 0.0f;
            return StandoffJamming.JamPowerAtReceiver(seekerPos, targetPos - seekerPos, ref receiverSpecs,
                CnoEvilConfig.EffectiveSeekerSidelobeClutterDb, missile.NetworkHQ, missile.GetInstanceID());
        }

        /// <summary>
        /// Aspect RCS, ECM, Doppler notch, radar equation, jamming, clutter and SNR of a radar against a target.
        /// </summary>
        public static RadarSkinSignal EvaluateRadar(Radar radar, IRadarReturn radarReturn, Unit target, Vector3 radarPos, Vector3 radarVel, float dist)
        {
            RadarSkinSignal s = new RadarSkinSignal();

            Vector3 targetPos = target.transform.position;
            Vector3 targetVel = target.rb != null ? target.rb.linearVelocity : Vector3.zero;

            // Dynamic 3D aspect RCS & HERM
            PhysRadarTarget physTarget = PhysRadarTarget.Get(target);
            s.DynamicRcs = target.RCS;
            bool isHeliHERM = false;
            float rotorFlashRcs = 0.0f;
            if (physTarget != null)
            {
                s.DynamicRcs = physTarget.GetDynamicRCS(radarPos);
                s.StoresRcs = physTarget.CachedStoresPenalty;
                isHeliHERM = physTarget.IsHelicopterWithHERM();
                rotorFlashRcs = physTarget.GetRotorFlashRCS();
            }

            // Electronic jamming status
            s.EcmIntensity = (radarReturn != null) ? radarReturn.GetECMIntensity() : 0.0f;
            s.JammerActive = s.EcmIntensity > 0.01f;

            Unit radarUnit = radar.GetAttachedUnit();
            float radarHeightAgl = (radarUnit != null) ? RadarHeight.Get(radarUnit) : 0.0f;

            // Pulse-Doppler ground clutter notch filter (widened by ECM Doppler noise)
            s.Doppler = DopplerClutterProcessor.ProcessDopplerAndClutter(
                radarPos,
                radarVel,
                targetPos,
                targetVel,
                CnoEvilConfig.EffectiveNotchThreshold,
                isHeliHERM,
                s.EcmIntensity,
                RadarHeight.Get(target),
                target is Ship,
                radarHeightAgl
            );

            // Radar range equation (cached specs from the emitter when available)
            PhysRadarEmitter emitter = PhysRadarEmitter.Get(radar);
            if (emitter != null) emitter.EnsureCalibrated();
            RadarSpecs specs;
            if (emitter != null && emitter.ThermalNoiseFloor > 0.0f)
            {
                specs = emitter.Specs;
                s.NoiseFloor = emitter.ThermalNoiseFloor;
            }
            else
            {
                specs = RadarSpecs.CreateFromVanilla(
                    radar.RadarParameters.maxRange,
                    radar.RadarParameters.minSignal
                );
                s.NoiseFloor = RadarPhysics.CalculateThermalNoiseFloor(specs.BandwidthHz, specs.NoiseFigureLinear);
            }

            // The notch itself is the TrackRejectedByNotch gate plus the main-lobe clutter power below.
            // Only a HERM helicopter in the notch loses echo: its hull line is filtered, the rotor flash passes.
            float filteredRcs = DopplerClutterProcessor.FilteredTargetRcs(ref s.Doppler, s.DynamicRcs, rotorFlashRcs);
            s.FilteredRcs = filteredRcs;
            // Surface reflection (multipath): the direct and the reflected echo add or cancel (ADR-71)
            float multipath = RadarPhysics.MultipathTwoWay(radarPos, target, specs.WavelengthMeters, specs.AntennaGainLinear);
            s.MultipathDb = 10.0f * Mathf.Log10(Mathf.Max(1e-6f, multipath));
            float effectiveRcs = filteredRcs * multipath;
            s.EchoPower = TargetEchoPower(dist, filteredRcs, multipath, ref specs);

            if (s.JammerActive)
            {
                JammerSpecs jammer = JammerSpecs.CreateForIntensity(s.EcmIntensity);
                float burnThroughRatio = ElectronicWarfare.BurnThroughRatio;
                s.JammerPower = ElectronicWarfare.CalculateJammerPowerAtReceiver(dist, ref jammer, ref specs) / burnThroughRatio;
                s.BurnRange = ElectronicWarfare.CalculateBurnThroughRange(effectiveRcs, CnoEvilConfig.EffectiveMinSNR, ref jammer, ref specs, burnThroughRatio);
            }

            // Stand-off jamming of the radar receiver (jamming pod beams): main lobe toward the target, sidelobes elsewhere
            s.StandoffJamPower = StandoffJamming.JamPowerAtReceiver(radarPos, targetPos - radarPos, ref specs,
                CnoEvilConfig.EffectiveRadarSidelobeClutterDb, (radarUnit != null) ? radarUnit.NetworkHQ : null, radar.GetInstanceID());
            if (s.StandoffJamPower > 0.0f)
            {
                s.JammerPower += s.StandoffJamPower;
                s.JammerActive = true;
            }

            // Ground clutter left in the target Doppler filter (main lobe in the notch, sidelobes in the clutter band)
            s.ClutterPower = RadarPhysics.CalculateClutterPower(dist, s.Doppler.ElevationAngleDeg, radarHeightAgl, s.Doppler.TargetHeightAgl, ref specs, s.Doppler.SeaSurfaceTarget) *
                             DopplerClutterProcessor.ClutterDopplerSuppression(ref s.Doppler, CnoEvilConfig.EffectiveRadarSidelobeClutterDb);
            s.SnrDb = RadarPhysics.CalculateSNRdB(s.EchoPower, s.NoiseFloor, s.ClutterPower, s.JammerPower);
            return s;
        }

        /// <summary>
        /// Aspect RCS, ECM and Doppler notch of an ARH seeker against its target (before memory coast).
        /// dynamicRcs is the RCS that passes the Doppler filter.
        /// </summary>
        public static DopplerResult EvaluateArhDoppler(Vector3 missilePos, Vector3 missileVel, float missileHeightAgl, Unit target, out float dynamicRcs, out float ecmIntensity)
        {
            Vector3 targetPos = target.transform.position;
            Vector3 targetVel = target.rb != null ? target.rb.linearVelocity : Vector3.zero;

            // Aspect-dependent RCS & HERM
            PhysRadarTarget physTarget = PhysRadarTarget.Get(target);
            dynamicRcs = target.RCS;
            bool isHeliHERM = false;
            float rotorFlashRcs = 0.0f;
            if (physTarget != null)
            {
                dynamicRcs = physTarget.GetDynamicRCS(missilePos);
                isHeliHERM = physTarget.IsHelicopterWithHERM();
                rotorFlashRcs = physTarget.GetRotorFlashRCS();
            }

            // Electronic jamming status
            IRadarReturn radarReturn = target as IRadarReturn;
            ecmIntensity = (radarReturn != null) ? radarReturn.GetECMIntensity() : 0.0f;

            // Pulse-Doppler notch filter (expanded by ECM Doppler smearing / VGPO)
            DopplerResult doppler = DopplerClutterProcessor.ProcessDopplerAndClutter(
                missilePos,
                missileVel,
                targetPos,
                targetVel,
                CnoEvilConfig.EffectiveNotchThreshold,
                isHeliHERM,
                ecmIntensity,
                RadarHeight.Get(target),
                target is Ship,
                missileHeightAgl
            );

            // Seeker SNR uses the RCS that passes the Doppler filter (HERM helicopter in the notch: rotor flash only)
            dynamicRcs = DopplerClutterProcessor.FilteredTargetRcs(ref doppler, dynamicRcs, rotorFlashRcs);
            return doppler;
        }

        /// <summary>
        /// Ku-band active seeker SNR (calibrated Tier 0), with the target ECM and the stand-off jamming at the seeker.
        /// multipathTwoWay: two-way surface reflection factor of the echo (ArhMultipath for a target, 1 for a cloud).
        /// </summary>
        public static float EvaluateArhSnrDb(Missile missile, Vector3 targetPos, float dist, float dynamicRcs, float ecmIntensity, ref DopplerResult doppler, float multipathTwoWay, out float echoPower)
        {
            RadarSpecs specs = RadarSpecs.CreateSeekerRadar();

            float noiseFloor = RadarPhysics.CalculateThermalNoiseFloor(specs.BandwidthHz, specs.NoiseFigureLinear);
            echoPower = TargetEchoPower(dist, dynamicRcs, multipathTwoWay, ref specs);

            float jammerPower = 0.0f;
            if (ecmIntensity > 0.01f)
            {
                JammerSpecs jammer = JammerSpecs.CreateForIntensity(ecmIntensity);
                jammerPower = ElectronicWarfare.CalculateJammerPowerAtReceiver(dist, ref jammer, ref specs) / ElectronicWarfare.BurnThroughRatio;
            }
            float seekerHeightAgl = 0.0f;
            if (missile != null)
            {
                seekerHeightAgl = RadarHeight.Get(missile);
                jammerPower += SeekerStandoffJamPower(missile, missile.transform.position, targetPos, ref specs);
            }

            float clutterPower = RadarPhysics.CalculateClutterPower(dist, doppler.ElevationAngleDeg, seekerHeightAgl, doppler.TargetHeightAgl, ref specs, doppler.SeaSurfaceTarget) *
                                 DopplerClutterProcessor.ClutterDopplerSuppression(ref doppler, CnoEvilConfig.EffectiveSeekerSidelobeClutterDb);
            return RadarPhysics.CalculateSNRdB(echoPower, noiseFloor, clutterPower, jammerPower);
        }

        private static readonly RadarSpecs s_seekerSpecs = RadarSpecs.CreateSeekerRadar();

        /// <summary>Two-way surface reflection factor of the ARH seeker echo from a target (ADR-71).</summary>
        public static float ArhMultipath(Vector3 seekerPos, Unit target)
        {
            return RadarPhysics.MultipathTwoWay(seekerPos, target, s_seekerSpecs.WavelengthMeters, s_seekerSpecs.AntennaGainLinear);
        }

        /// <summary>
        /// ARH seeker return strength: skin return 1..15 from SNR, Home-On-Jam strobe 3..8 from ECM, 0 if not tracked.
        /// </summary>
        public static float ArhSeekerStrength(float snrDb, float ecmIntensity, bool isHojHoming)
        {
            if (snrDb >= CnoEvilConfig.EffectiveMinSNR)
            {
                return Mathf.Clamp((snrDb - CnoEvilConfig.EffectiveMinSNR) * 0.5f + 1.0f, 1.0f, 15.0f);
            }
            if (isHojHoming)
            {
                return Mathf.Clamp(ecmIntensity * 6.0f, 3.0f, 8.0f);
            }
            return 0.0f;
        }

        // (4 pi)^2
        private const float FourPiSquared = 157.91367f;

        /// <summary>
        /// One-way power (dBm) of the radar main lobe at a receiver at dist with an isotropic antenna:
        /// Pr = Pt * Gt * lambda^2 / ((4 pi)^2 * R^2 * Lsys) * one-way atmosphere. It does not depend on the RCS or the
        /// jamming of the receiver aircraft (passive ESM intercept). receiver: one-way surface reflection factor F^2 to it
        /// (ADR-71), none when null.
        /// </summary>
        public static float EsmReceivedPowerDbm(Radar radar, float dist, Unit receiver)
        {
            if (radar == null) return -200.0f;
            PhysRadarEmitter emitter = PhysRadarEmitter.Get(radar);
            RadarSpecs specs = (emitter != null && emitter.ThermalNoiseFloor > 0.0f)
                ? emitter.Specs
                : RadarSpecs.CreateFromVanilla(radar.RadarParameters.maxRange, radar.RadarParameters.minSignal);
            float r = Mathf.Max(10.0f, dist);
            float p = specs.PeakPowerWatts * CnoEvilConfig.RadarPowerFactor * specs.AntennaGainLinear *
                      specs.WavelengthMeters * specs.WavelengthMeters /
                      (FourPiSquared * r * r * Mathf.Max(1.0f, specs.SystemLossLinear));
            p *= RadarPhysics.CalculateAtmosphericLossLinear(r, specs.AttrCoeff_dB_per_km);
            if (receiver != null && !(receiver is Ship))
            {
                Transform scan = radar.GetScanPoint();
                Vector3 antennaPos = (scan != null) ? scan.position : radar.transform.position;
                p *= RadarPhysics.MultipathPowerFactor(antennaPos, receiver.transform.position, RadarHeight.Get(receiver),
                    specs.WavelengthMeters, specs.AntennaGainLinear);
            }
            if (p <= 1e-30f) return -200.0f;
            return 10.0f * Mathf.Log10(p) + 30.0f;
        }

        /// <summary>
        /// RWR signal 0..1 of a radar ping: 0 at the detection threshold, 1 at 20 dB above it.
        /// </summary>
        public static float RadarPingSignal01(float snrDb)
        {
            return Mathf.Clamp01((snrDb - CnoEvilConfig.EffectiveMinSNR) / 20.0f);
        }

        /// <summary>
        /// EM scan ring dip 0..1 of an illumination below the detection threshold: 0 at the threshold,
        /// 1 at 20 dB below it. 0 at or above the threshold.
        /// </summary>
        public static float BelowThresholdDepth01(float snrDb)
        {
            return Mathf.Clamp01((CnoEvilConfig.EffectiveMinSNR - snrDb) / 20.0f);
        }

        /// <summary>
        /// RWR signal 0..1 of a seeker ping from the seeker return strength.
        /// </summary>
        public static float SeekerPingSignal01(float strength)
        {
            return Mathf.Clamp01(strength / 10.0f);
        }
    }
}
