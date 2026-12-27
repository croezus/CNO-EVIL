using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using CnoEvil.Config;
using CnoEvil.Patches;

namespace CnoEvil.Core
{
    /// <summary>
    /// AI emission control against anti-radiation missiles (ADR-74). An AI radar (air defense, ship, radar site, AI
    /// aircraft) stops transmission when its knowledge shows an ARM that flies at it inside AIRadarShutdownRange_m:
    /// - ground and ship radars: the faction missile picture (MissilePicture, faction radars, dead reckoning); with
    ///   EnableAlliedDatalink off only the missiles that the radar itself detects (A-066);
    /// - AI aircraft: the missile warning model of the aircraft (MAWS, own radar, faction picture).
    /// "Flies at it": closest approach of the known path (3D or horizontal) within AIRadarShutdownMissDistance_m.
    /// After a reaction delay of 0.5 to 2 s the radar goes off until the estimated impact time plus
    /// AIRadarShutdownMargin_s (the missile picture loses the ARM 3 s after the own radar stops, so the off time comes
    /// from the estimate, not from a live track). A new ARM extends the off time, up to AIRadarShutdownMaxOff_s from the
    /// switch-off; after that cap the radar transmits for at least LockoutSeconds.
    /// The ARM seeker then flies to its datum with the launch miss (ARMSeeker_EmitterLoss_Patch). A mobile ground vehicle
    /// also drives away from that datum (RadarRelocation, ADR-78).
    /// ADR-100: an AI aircraft with more than one radar switches all of them off and on together.
    /// ADR-84: an ARM launched at a radar (ADR-82 hold) threatens only that radar and the radars of the same ship or aircraft, so neighbouring air defense stays on
    /// and helps; surface radars assess the whole salvo (ArmInterceptAssessor.AssessSalvo); a silent radar transmits
    /// again 1.5 s after every ARM that silenced it is gone.
    /// Host only. Only radars that this class switched off are switched on again (also when the mod or the option
    /// goes off). Ground and ship states go to clients with RadarEmissionSync; aircraft use the vanilla RpcToggleRadar.
    /// </summary>
    public static class RadarEmcon
    {
        private const float TickInterval = 0.25f;
        private const float LockoutSeconds = 10.0f;
        private const float MinReactionSeconds = 0.5f;
        private const float MaxReactionSeconds = 2.0f;
        // A missile-warning entry older than this is not current knowledge (s, Time.time)
        private const float WarningMaxAge = 1.0f;

        private sealed class State
        {
            public Radar Radar;
            public Unit Unit;
            public Aircraft Aircraft;
            public bool Off;
            public float OffSince;
            public float OffUntil;
            public float PendingAt = -1.0f;
            public float LockoutUntil;
            // ADR-80: the radar is held on while its weapons engage the ARM
            public bool Engaging;
            public bool GaveUpLogged;
            public ArmInterceptAssessor.SalvoVerdict LastVerdict;
            // ADR-84: the ARMs that silenced the radar; when all are gone the radar transmits again early
            public readonly List<Missile> Causes = new List<Missile>();
            public float CausesGoneSince = -1.0f;
            // ADR-100: the other radars of the aircraft that went off together with this one
            public readonly List<Radar> Others = new List<Radar>();
        }

        // ADR-84: seconds after the last ARM that silenced a radar is gone (impact, shot down) before it transmits again
        private const float CausesGoneDelay = 1.5f;
        // ADR-84: an ARM launched at this radar counts with this closest approach (m); a lofted path converges late
        private const float DesignatedMissDistance = 3000.0f;
        // ADR-84: horizontal-only closest approach counts for a free-search ARM only in a dive steeper than this (deg)
        private const float HorizontalMissDiveAngle = 30.0f;

        private static readonly List<ArmInterceptAssessor.ArmThreat> s_threats = new List<ArmInterceptAssessor.ArmThreat>();

        private static readonly Dictionary<Radar, State> s_states = new Dictionary<Radar, State>();
        private static readonly HashSet<Radar> s_seen = new HashSet<Radar>();
        private static readonly List<Radar> s_remove = new List<Radar>();
        private static readonly List<State> s_unseen = new List<State>();
        private static readonly List<Unit> s_silencedUnits = new List<Unit>();
        private static float s_nextTick;
        private static bool s_silencedDirty;

        private static readonly Action<Aircraft, bool> s_rpcToggleRadar = CreateToggle();

        private static Action<Aircraft, bool> CreateToggle()
        {
            try
            {
                MethodInfo m = AccessTools.Method(typeof(Aircraft), "RpcToggleRadar", new Type[] { typeof(bool) });
                if (m == null) return null;
                return (Action<Aircraft, bool>)Delegate.CreateDelegate(typeof(Action<Aircraft, bool>), m);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("RadarEmcon.CreateToggle", ex);
                return null;
            }
        }

        /// <summary>
        /// Ground and ship units whose main radar (Unit.radar) this class holds off (for RadarEmissionSync). Another radar
        /// of a ship does not count: Unit.HasRadarEmission reads only the main radar (A-076).
        /// </summary>
        public static List<Unit> SilencedSurfaceUnits
        {
            get { return s_silencedUnits; }
        }

        /// <summary>
        /// True once after the list of silenced ground and ship radars changed.
        /// </summary>
        public static bool ConsumeSilencedChanged()
        {
            bool dirty = s_silencedDirty;
            s_silencedDirty = false;
            return dirty;
        }

        /// <summary>
        /// Called every frame from the plugin, also while the mod is off (to restore the radars).
        /// </summary>
        public static void Update()
        {
            try
            {
                if (CnoEvilNet.IsMirrorClient) return;
                bool run = CnoEvilConfig.IsModActive && CnoEvilConfig.AIRadarShutdownEnabled != null && CnoEvilConfig.AIRadarShutdownEnabled.Value;
                if (!run)
                {
                    if (s_states.Count > 0) RestoreAll();
                    return;
                }

                float now = Time.time;
                if (now < s_nextTick) return;
                s_nextTick = now + TickInterval;

                PruneDead();
                bool armInFlight = AnyArmInFlight();
                if (!armInFlight && s_states.Count == 0)
                {
                    s_silencedUnits.Clear();
                    return;
                }

                List<Unit> units = UnitRegistry.allUnits;
                if (units == null) return;
                s_seen.Clear();
                for (int i = 0; i < units.Count; i++)
                {
                    Unit u = units[i];
                    if (u == null || u.disabled || u is Missile) continue;
                    if (ColdWarCompat.IsCwspNonScanningRadar(u)) continue;

                    Ship ship = u as Ship;
                    if (ship != null)
                    {
                        Radar[] shipRadars = ColdWarCompat.GetShipRadars(ship);
                        if (shipRadars != null && shipRadars.Length > 0)
                        {
                            for (int ri = 0; ri < shipRadars.Length; ri++)
                            {
                                EvaluateUnitRadar(shipRadars[ri], u, armInFlight, now);
                            }
                            continue;
                        }
                    }
                    EvaluateUnitRadar(u.radar as Radar, u, armInFlight, now);
                }
                EvaluateUnseen(armInFlight, now);
                RebuildSilencedList();
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("RadarEmcon.Update", ex);
            }
        }

        /// <summary>
        /// Radars with a state that the unit loop did not reach: vanilla clears or replaces Unit.radar (Turret.SetStowed,
        /// SearchForRadar, RegisterTargetDetector). Without this a radar that EMCON holds off stays off (A-067).
        /// </summary>
        private static void EvaluateUnseen(bool armInFlight, float now)
        {
            if (s_states.Count == 0) return;
            s_unseen.Clear();
            foreach (KeyValuePair<Radar, State> kv in s_states)
            {
                if (!s_seen.Contains(kv.Key)) s_unseen.Add(kv.Value);
            }
            for (int i = 0; i < s_unseen.Count; i++) EvaluateUnitRadar(s_unseen[i].Radar, s_unseen[i].Unit, armInFlight, now);
            s_unseen.Clear();
        }

        /// <summary>
        /// Ends the control of one radar and switches it on again if EMCON holds it off.
        /// </summary>
        private static void Release(Radar radar, string why)
        {
            State state;
            if (!s_states.TryGetValue(radar, out state)) return;
            if (state.Off) SwitchOn(state, why);
            s_states.Remove(radar);
        }

        private static void EvaluateUnitRadar(Radar radar, Unit u, bool armInFlight, float now)
        {
            if (radar == null || !s_seen.Add(radar)) return;
            Unit owner = radar.GetAttachedUnit();
            if (owner == null) owner = u;
            if (IsHumanControlled(owner))
            {
                // A player took the aircraft while its radar was held off (A-067)
                Release(radar, "player control");
                return;
            }

            State state;
            s_states.TryGetValue(radar, out state);
            if (state == null && !armInFlight) return;
            Evaluate(radar, owner, state, now);
        }

        private static void Evaluate(Radar radar, Unit owner, State state, float now)
        {
            if (!radar.IsOperational())
            {
                if (state != null)
                {
                    s_states.Remove(radar);
                    RestoreAircraftSwitch(state);
                }
                return;
            }

            float timeToGo;
            Vector3 armPos, armVel;
            bool threat = FindArmThreat(radar, owner, now, out timeToGo, out armPos, out armVel);
            float margin = Mathf.Max(0.0f, CnoEvilConfig.AIRadarShutdownMargin_s.Value);
            float maxOff = Mathf.Max(1.0f, CnoEvilConfig.AIRadarShutdownMaxOff_s.Value);

            if (state != null && state.Off)
            {
                if (threat)
                {
                    state.OffUntil = AiLogic.ExtendOff(now, state.OffSince, state.OffUntil, maxOff, timeToGo, margin);
                    AddCauses(state);
                }
                // ADR-84: every ARM that silenced the radar has hit or was shot down: transmit again, no lockout
                if (!AllCausesGone(state)) state.CausesGoneSince = -1.0f;
                else if (state.CausesGoneSince < 0.0f) state.CausesGoneSince = now;

                AiLogic.EmconStep step = AiLogic.OffStep(now, state.OffSince, state.OffUntil, maxOff, state.CausesGoneSince, CausesGoneDelay);
                if (step == AiLogic.EmconStep.StayOff) return;
                bool capped = step == AiLogic.EmconStep.MaxOffTime;
                SwitchOn(state, capped ? "max off time" : (step == AiLogic.EmconStep.ArmGone ? "ARM gone" : "estimated impact passed"));
                state.LockoutUntil = capped ? now + LockoutSeconds : 0.0f;
                return;
            }

            if (!threat)
            {
                if (state != null)
                {
                    state.PendingAt = -1.0f;
                    state.Engaging = false;
                    state.GaveUpLogged = false;
                    if (now >= state.LockoutUntil) s_states.Remove(radar);
                }
                return;
            }

            if (state == null)
            {
                state = new State();
                state.Radar = radar;
                state.Unit = owner;
                state.Aircraft = owner as Aircraft;
                s_states[radar] = state;
            }
            if (now < state.LockoutUntil) return;
            // A radar that vanilla (or another mod) holds off is not ours to switch
            if (!radar.activated)
            {
                state.PendingAt = -1.0f;
                return;
            }

            // ADR-80: a surface radar stays on while its own or linked weapons can still shoot the ARM down in time.
            // AI aircraft keep the ADR-74 behaviour (their weapons do not intercept ARMs).
            bool interceptOpt = CnoEvilConfig.AIRadarInterceptEnabled != null && CnoEvilConfig.AIRadarInterceptEnabled.Value;
            if (state.Aircraft == null && interceptOpt && s_threats.Count > 0)
            {
                bool relocates = RadarRelocation.WillRelocate(owner);
                float reserve = (relocates
                    ? CnoEvilConfig.AIRadarInterceptReserveMobile_s.Value
                    : CnoEvilConfig.AIRadarInterceptReserveFixed_s.Value) + MaxReactionSeconds;
                int armCount = s_threats.Count;
                float holdFor;
                int covered;
                string why;
                ArmInterceptAssessor.SalvoVerdict verdict = ArmInterceptAssessor.AssessSalvo(radar, owner, s_threats, reserve,
                    out holdFor, out covered, out why);
                if (verdict != ArmInterceptAssessor.SalvoVerdict.GiveUp)
                {
                    // Keep transmitting and engaging; re-evaluated every tick. A salvo hold ends at the deadline of the
                    // first ARM that no station can cover (ADR-84).
                    state.PendingAt = -1.0f;
                    state.GaveUpLogged = false;
                    if (!state.Engaging || state.LastVerdict != verdict)
                    {
                        if (EvilLog.On(LogCat.AI))
                        {
                            if (verdict == ArmInterceptAssessor.SalvoVerdict.Covered)
                            {
                                EvilLog.Write(LogCat.AI, "EMCON {0}: engage {1} ARM, all covered, nearest time to go {2:F1} s",
                                    EvilLog.Name(owner), armCount, timeToGo);
                            }
                            else
                            {
                                EvilLog.Write(LogCat.AI, "EMCON {0}: engage salvo of {1} ARM, {2} covered, gives up in {3:F1} s",
                                    EvilLog.Name(owner), armCount, covered, holdFor);
                            }
                        }
                    }
                    state.Engaging = true;
                    state.LastVerdict = verdict;
                    return;
                }
                if (!state.GaveUpLogged && EvilLog.On(LogCat.AI))
                {
                    EvilLog.Write(LogCat.AI, "EMCON {0}: cannot intercept ({1}), {2} ARM, {3} covered, nearest time to go {4:F1} s, radar goes off after the reaction delay",
                        EvilLog.Name(owner), why, armCount, covered, timeToGo);
                }
                state.GaveUpLogged = true;
                state.Engaging = false;
            }

            if (state.PendingAt < 0.0f)
            {
                state.PendingAt = now + UnityEngine.Random.Range(MinReactionSeconds, MaxReactionSeconds);
                return;
            }
            if (now < state.PendingAt) return;

            state.Off = true;
            state.OffSince = now;
            state.OffUntil = now + Mathf.Min(maxOff, timeToGo + margin);
            state.PendingAt = -1.0f;
            state.Causes.Clear();
            state.CausesGoneSince = -1.0f;
            AddCauses(state);
            SetEmission(state, false);
            if (EvilLog.On(LogCat.AI))
            {
                EvilLog.Write(LogCat.AI, "EMCON {0}: radar off, ARM time to go {1:F1} s, back on in {2:F1} s",
                    EvilLog.Name(owner), timeToGo, state.OffUntil - now);
            }
            // A mobile radar vehicle also leaves the position that the missile flies to (ADR-78)
            if (state.Aircraft == null) RadarRelocation.TryStart(radar, owner, armPos, armVel);
        }

        private static void SwitchOn(State state, string why)
        {
            state.Off = false;
            state.PendingAt = -1.0f;
            state.Causes.Clear();
            state.CausesGoneSince = -1.0f;
            SetEmission(state, true);
            if (EvilLog.On(LogCat.AI))
            {
                EvilLog.Write(LogCat.AI, "EMCON {0}: radar on ({1})", EvilLog.Name(state.Unit), why);
            }
        }

        /// <summary>
        /// The radar that EMCON held off is destroyed. An aircraft with more radars (baanish.centurion) has one switch for
        /// all of them, so the switch goes on again; without this the other radars stay off for good (A-090).
        /// </summary>
        private static void RestoreAircraftSwitch(State state)
        {
            Aircraft aircraft = state.Aircraft;
            if (!state.Off || aircraft == null || aircraft.disabled) return;
            state.Off = false;
            Radar other = aircraft.radar as Radar;
            State otherState;
            if (other != null && s_states.TryGetValue(other, out otherState) && otherState.Off)
            {
                // The aircraft stays silent; that state now switches the other radars on
                for (int i = 0; i < state.Others.Count; i++)
                {
                    if (!otherState.Others.Contains(state.Others[i])) otherState.Others.Add(state.Others[i]);
                }
                state.Others.Clear();
                return;
            }
            try
            {
                SwitchOnOtherRadars(state);
                CenturionCompat.SyncMaster(aircraft, true);
                // Vanilla reads Aircraft.radar in the RPC without a null test
                if (other != null && other.IsOperational() && s_rpcToggleRadar != null)
                {
                    s_rpcToggleRadar(aircraft, true);
                    other.activated = true;
                }
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("RadarEmcon.RestoreAircraftSwitch", ex);
            }
            if (EvilLog.On(LogCat.AI))
            {
                EvilLog.Write(LogCat.AI, "EMCON {0}: radar destroyed while off, radar switch on", EvilLog.Name(aircraft));
            }
        }

        private static void SetEmission(State state, bool on)
        {
            Radar radar = state.Radar;
            if ((object)radar == null || radar == null) return;
            if (state.Aircraft != null)
            {
                // Before the vanilla switch: a plugin can change the other radars with it
                if (on) SwitchOnOtherRadars(state);
                else SwitchOffOtherRadars(state);
            }
            if (state.Aircraft != null && s_rpcToggleRadar != null)
            {
                // Vanilla ClientRpc: sets the flag on every client; a dedicated host does not run it locally
                try { s_rpcToggleRadar(state.Aircraft, on); }
                catch (Exception ex) { PatchErrorLog.Once("RadarEmcon.RpcToggleRadar", ex); }
                try { CenturionCompat.SyncMaster(state.Aircraft, on); }
                catch (Exception ex) { PatchErrorLog.Once("RadarEmcon.CenturionMaster", ex); }
            }
            else
            {
                s_silencedDirty = true;
            }
            radar.activated = on;
            // Vanilla keeps the last scan while off: the contacts are not current
            if (!on && radar.detectedTargets != null) radar.detectedTargets.Clear();
        }

        /// <summary>
        /// Vanilla switches only Unit.radar. An aircraft with a second radar (FS-3) would still transmit (ADR-100). Only
        /// the radars that transmit now are kept in the state. Called on a switch only.
        /// </summary>
        private static void SwitchOffOtherRadars(State state)
        {
            state.Others.Clear();
            Radar[] radars = state.Aircraft.GetComponentsInChildren<Radar>(true);
            for (int i = 0; i < radars.Length; i++)
            {
                Radar other = radars[i];
                // Cargo on the aircraft has its own unit
                if (other == state.Radar || !other.activated || other.GetAttachedUnit() != state.Aircraft) continue;
                other.activated = false;
                if (other.detectedTargets != null) other.detectedTargets.Clear();
                state.Others.Add(other);
            }
        }

        private static void SwitchOnOtherRadars(State state)
        {
            for (int i = 0; i < state.Others.Count; i++)
            {
                if (state.Others[i] != null) state.Others[i].activated = true;
            }
            state.Others.Clear();
        }

        /// <summary>
        /// Known ARMs that fly at this radar inside the shutdown range, into s_threats; the nearest (by time to its
        /// closest approach) comes out. ADR-84: an ARM launched at a radar that holds it (ADR-82,
        /// ArmActivationGate.HoldsDesignated) threatens only that radar; a free-search ARM threatens every radar near its
        /// path.
        /// </summary>
        private static bool FindArmThreat(Radar radar, Unit owner, float now, out float timeToGo, out Vector3 armPos, out Vector3 armVel)
        {
            timeToGo = 0.0f;
            armPos = Vector3.zero;
            armVel = Vector3.zero;
            s_threats.Clear();
            Transform scan = radar.GetScanPoint();
            Vector3 radarPos = scan != null ? scan.position : radar.transform.position;
            Vector3 radarVel = RadarPhysics.GetRadarVelocity(radar);
            float range = CnoEvilConfig.AIRadarShutdownRange_m.Value;
            float miss = Mathf.Max(0.0f, CnoEvilConfig.AIRadarShutdownMissDistance_m.Value);
            float best = float.MaxValue;

            Aircraft aircraft = owner as Aircraft;
            if (aircraft != null)
            {
                Dictionary<Missile, MissileWarningModel.Warning> warnings = MissileWarningModel.GetWarnings(aircraft);
                if (warnings == null) return false;
                foreach (KeyValuePair<Missile, MissileWarningModel.Warning> kv in warnings)
                {
                    MissileWarningModel.Warning w = kv.Value;
                    if (kv.Key == null || kv.Key.disabled || !w.HasKinematics || now - w.LastKnown > WarningMaxAge) continue;
                    if (!IsArm(kv.Key)) continue;
                    ConsiderThreat(kv.Key, w.Position.ToLocalPosition(), w.Velocity, radar, radarPos, radarVel, range, miss, ref best, ref armPos, ref armVel);
                }
            }
            else if (!CnoEvilConfig.EnableAlliedDatalink.Value)
            {
                // No datalink, no faction picture: only the contacts of this radar (A-066)
                List<Unit> contacts = radar.activated ? radar.detectedTargets : null;
                if (contacts == null) return false;
                FactionHQ hq = DatalinkNetwork.GetUnitFactionHQ(owner);
                for (int i = 0; i < contacts.Count; i++)
                {
                    Missile m = contacts[i] as Missile;
                    if (m == null || m.disabled || m.rb == null || m.NetworkHQ == hq || !IsArm(m)) continue;
                    ConsiderThreat(m, m.transform.position, m.rb.linearVelocity, radar, radarPos, radarVel, range, miss, ref best, ref armPos, ref armVel);
                }
            }
            else
            {
                FactionHQ hq = DatalinkNetwork.GetUnitFactionHQ(owner);
                Dictionary<Missile, MissilePicture.Sighting> picture = MissilePicture.GetPicture(hq);
                if (picture == null) return false;
                foreach (KeyValuePair<Missile, MissilePicture.Sighting> kv in picture)
                {
                    Missile m = kv.Key;
                    if (m == null || m.disabled || m.NetworkHQ == hq || !IsArm(m)) continue;
                    Vector3 pos, vel;
                    if (!MissilePicture.TryGet(hq, m, now, out pos, out vel)) continue;
                    ConsiderThreat(m, pos, vel, radar, radarPos, radarVel, range, miss, ref best, ref armPos, ref armVel);
                }
            }
            if (s_threats.Count == 0) return false;
            timeToGo = best;
            return true;
        }

        private static void ConsiderThreat(Missile m, Vector3 pos, Vector3 vel, Radar radar, Vector3 radarPos, Vector3 radarVel,
            float range, float miss, ref float best, ref Vector3 armPos, ref Vector3 armVel)
        {
            int designation = DesignationFor(m, radar);
            if (designation < 0) return;
            bool designated = designation > 0;
            float t;
            if (!Approaches(pos, vel, radarPos, radarVel, range, designated ? Mathf.Max(miss, DesignatedMissDistance) : miss,
                designated, out t)) return;

            ArmInterceptAssessor.ArmThreat threat;
            threat.Arm = m;
            threat.Pos = pos;
            threat.Vel = vel;
            threat.TimeToGo = t;
            s_threats.Add(threat);
            if (t < best)
            {
                best = t;
                armPos = pos;
                armVel = vel;
            }
        }

        /// <summary>
        /// 1 = the ARM was launched at this radar and holds it (ADR-82), or at a radar of the same ship or aircraft; -1 = it holds another
        /// radar (also a destroyed one: it then flies to its datum); 0 = free search (no designation, hold option off, or a seeker of another mod).
        /// </summary>
        private static int DesignationFor(Missile m, Radar radar)
        {
            ARMSeeker seeker = SeekerDispersionHelper.GetSeeker(m) as ARMSeeker;
            if (seeker == null) return 0;
            Radar designated;
            if (!ArmActivationGate.HoldsDesignated(seeker, out designated)) return 0;
            // A destroyed radar still knows its unit
            Unit carrier = designated.GetAttachedUnit();
            return AiLogic.ArmDesignation(ReferenceEquals(designated, radar), HasOneEmissionControl(carrier) && radar.GetAttachedUnit() == carrier);
        }

        /// <summary>
        /// The radars of a ship and of an aircraft are on one target: an ARM at one of them threatens all (A-048, ADR-100).
        /// </summary>
        private static bool HasOneEmissionControl(Unit carrier)
        {
            return carrier != null && (carrier is Ship || carrier is Aircraft);
        }

        /// <summary>
        /// The missile is inside range and closes to within miss metres: 3D, or horizontal only for an ARM launched at this
        /// radar (lofted path) or one that dives at the radar steeper than HorizontalMissDiveAngle (ADR-84: a cruising
        /// free-search ARM does not silence the radars that it overflies).
        /// </summary>
        private static bool Approaches(Vector3 missilePos, Vector3 missileVel, Vector3 radarPos, Vector3 radarVel,
            float range, float miss, bool allowHorizontal, out float timeToGo)
        {
            timeToGo = 0.0f;
            Vector3 rel = radarPos - missilePos;
            if (rel.sqrMagnitude > range * range) return false;
            Vector3 vRel = missileVel - radarVel;
            float v2 = vRel.sqrMagnitude;
            if (v2 < 1.0f) return false;
            float t = Vector3.Dot(rel, vRel) / v2;
            if (t <= 0.0f) return false;
            float miss3d = (rel - vRel * t).magnitude;
            if (miss3d <= miss)
            {
                timeToGo = t;
                return true;
            }

            Vector3 relH = new Vector3(rel.x, 0.0f, rel.z);
            if (!allowHorizontal)
            {
                float above = -rel.y;
                allowHorizontal = above > relH.magnitude * Mathf.Tan(HorizontalMissDiveAngle * Mathf.Deg2Rad);
            }
            if (!allowHorizontal) return false;

            Vector3 vH = new Vector3(vRel.x, 0.0f, vRel.z);
            float vH2 = vH.sqrMagnitude;
            float tH = vH2 > 1.0f ? Vector3.Dot(relH, vH) / vH2 : -1.0f;
            float missH = tH > 0.0f ? (relH - vH * tH).magnitude : float.MaxValue;
            if (missH <= miss)
            {
                timeToGo = tH;
                return true;
            }
            return false;
        }

        private static void AddCauses(State state)
        {
            for (int i = 0; i < s_threats.Count; i++)
            {
                Missile m = s_threats[i].Arm;
                if (m != null && !state.Causes.Contains(m)) state.Causes.Add(m);
            }
        }

        private static bool AllCausesGone(State state)
        {
            if (state.Causes.Count == 0) return false;
            for (int i = 0; i < state.Causes.Count; i++)
            {
                Missile m = state.Causes[i];
                if (m != null && !m.disabled) return false;
            }
            return true;
        }

        private static bool IsArm(Missile m)
        {
            MunitionProfile p = MunitionCatalog.Get(m);
            if (p.Kind == SeekerKind.AntiRadiation) return true;
            return p.Kind == SeekerKind.OtherHoming && SeekerLogic.IsArmType(p.SeekerType);
        }

        // Cheap gate only (no knowledge): skip the unit loop while no ARM flies
        private static bool AnyArmInFlight()
        {
            List<Missile> missiles = DatalinkNetwork.ActiveMissiles;
            for (int i = 0; i < missiles.Count; i++)
            {
                Missile m = missiles[i];
                if (m != null && !m.disabled && IsArm(m)) return true;
            }
            return false;
        }

        private static bool IsHumanControlled(Unit unit)
        {
            Aircraft a = unit as Aircraft;
            if (a == null) return false;
            return a.Player != null || (CombatHUD.i != null && CombatHUD.i.aircraft == a);
        }

        private static void PruneDead()
        {
            s_remove.Clear();
            foreach (KeyValuePair<Radar, State> kv in s_states)
            {
                if (kv.Key == null || kv.Value.Unit == null || kv.Value.Unit.disabled) s_remove.Add(kv.Key);
            }
            for (int i = 0; i < s_remove.Count; i++)
            {
                State st;
                bool found = s_states.TryGetValue(s_remove[i], out st);
                s_states.Remove(s_remove[i]);
                if (!found) continue;
                if (st.Off && st.Aircraft == null) s_silencedDirty = true;
                RestoreAircraftSwitch(st);
            }
            s_remove.Clear();
        }

        private static void RebuildSilencedList()
        {
            s_silencedUnits.Clear();
            foreach (KeyValuePair<Radar, State> kv in s_states)
            {
                State st = kv.Value;
                if (st.Off && st.Aircraft == null && st.Unit != null && st.Unit.radar == kv.Key && !s_silencedUnits.Contains(st.Unit))
                {
                    s_silencedUnits.Add(st.Unit);
                }
            }
        }

        /// <summary>
        /// Switches on every radar this class holds off (mod or option off).
        /// </summary>
        public static void RestoreAll()
        {
            foreach (KeyValuePair<Radar, State> kv in s_states)
            {
                State st = kv.Value;
                if (!st.Off) continue;
                if (kv.Key == null)
                {
                    RestoreAircraftSwitch(st);
                    continue;
                }
                try
                {
                    SwitchOn(st, "EMCON off");
                }
                catch (Exception ex)
                {
                    PatchErrorLog.Once("RadarEmcon.RestoreAll", ex);
                }
            }
            s_states.Clear();
            s_silencedUnits.Clear();
            s_silencedDirty = true;
        }

        public static void ClearAll()
        {
            s_states.Clear();
            s_seen.Clear();
            s_remove.Clear();
            s_unseen.Clear();
            s_silencedUnits.Clear();
            s_nextTick = 0.0f;
            s_silencedDirty = false;
        }
    }
}
