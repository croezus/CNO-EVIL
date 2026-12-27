using System;
using System.Collections.Generic;
using UnityEngine;
using CnoEvil.Config;

namespace CnoEvil.Core
{
    /// <summary>
    /// Transmit budget of the self-protection jammer (RadarJammer) on the shared aircraft power supply (the kJ of the
    /// vanilla charge indicator). Vanilla draws only powerUsage x supply curve, and the engines refill the supply quickly,
    /// so the jammer never runs dry. With the mod the jammer drains totalMaxCharge / EcmJamDuration_s kJ/s on standard
    /// aircraft: a full supply is empty after that many seconds of jamming. The jamming power is proportional to the
    /// charge (full supply = full power, empty = none). The engine refill is limited to totalMaxCharge / EcmRechargeTime_s
    /// kJ/s plus the power drawn by the other users (radar, ...), so they keep their vanilla supply and only the jammer
    /// deficit refills slowly. An aircraft with a jamming pod, a laser, or auxiliary power modules keeps the vanilla
    /// refill and drains ECM at the base maxCharge rate (floored at vanilla powerUsage), while clamping to full capacity
    /// (maxCharge + extraCapacitance). Fire only records the jamming; the supply tick applies the drain, where the charge
    /// field is writable.
    /// </summary>
    public static class EcmChargeBudget
    {
        // Below this charge (3 s of jamming with the default budget) the AI prefers chaff
        private const float AiMinCharge = 0.25f;
        // Seconds between searches for a jamming pod, laser, or power module on the aircraft (the loadout can change on rearm)
        private const float HeavyUserScanInterval = 5.0f;

        private static readonly Func<RadarJammer, float> s_getJammerPowerUsage =
            FastReflection.CreateFieldGetter<RadarJammer, float>("powerUsage");
        private static readonly Func<RadarJammer, float> s_getJammerCapacitance =
            FastReflection.CreateFieldGetter<RadarJammer, float>("capacitance");
        private static readonly Func<RadarJammer, float> s_getJammerExtraGenPower =
            FastReflection.CreateFieldGetter<RadarJammer, float>("extraGenPower");

        private class SupplyState
        {
            // Since the last supply tick: sum of the vanilla jammer draw rates (kW), to separate the other users,
            // energy the vanilla jammer drew (kJ) and seconds of jamming (sum of all jammers of the aircraft)
            public float JammerRate;
            public float JammerEnergy;
            public float JammerTime;
            public float ChargeBefore;
            public float DrawnBefore;
            public bool HasHeavyUser;
            public float NextScan;
        }

        private static readonly Dictionary<PowerSupply, SupplyState> s_states = new Dictionary<PowerSupply, SupplyState>();

        public static bool Enabled
        {
            get { return CnoEvilConfig.EcmJamDuration_s.Value > 0.0f; }
        }

        /// <summary>
        /// Called after each vanilla Fire with the power the jammer drew (kW). Returns the output fraction (charge of the
        /// supply, 0-1).
        /// </summary>
        public static float OnFire(PowerSupply supply, float vanillaDrawn)
        {
            SupplyState state;
            if (!s_states.TryGetValue(supply, out state))
            {
                state = new SupplyState();
                s_states[supply] = state;
            }
            float dt = Time.deltaTime;
            state.JammerRate += vanillaDrawn;
            state.JammerEnergy += vanillaDrawn * dt;
            state.JammerTime += dt;
            return Mathf.Clamp01(supply.GetCharge());
        }

        /// <summary>
        /// Before the vanilla supply tick: saves the charge and the power drawn (vanilla resets it).
        /// </summary>
        public static void BeforeSupplyTick(PowerSupply supply, float charge, float powerDrawn)
        {
            SupplyState state;
            if (!s_states.TryGetValue(supply, out state)) return;
            state.ChargeBefore = charge;
            state.DrawnBefore = powerDrawn;
        }

        /// <summary>
        /// After the vanilla supply tick: limits the engine refill to totalMaxCharge / EcmRechargeTime_s plus the draw of
        /// the other users (unless the aircraft has a heavy power user or auxiliary power module), then applies the jammer
        /// drain clamped to totalMaxCharge = maxCharge + extraCapacitance.
        /// </summary>
        public static void AfterSupplyTick(PowerSupply supply, Aircraft aircraft, ref float charge,
                                           float maxCharge, float extraCapacitance)
        {
            SupplyState state;
            if (!s_states.TryGetValue(supply, out state)) return;
            float jammerRate = state.JammerRate;
            float jammerEnergy = state.JammerEnergy;
            float jammerTime = state.JammerTime;
            state.JammerRate = 0.0f;
            state.JammerEnergy = 0.0f;
            state.JammerTime = 0.0f;

            float now = Time.timeSinceLevelLoad;
            if (now >= state.NextScan)
            {
                state.NextScan = now + HeavyUserScanInterval;
                state.HasHeavyUser = HasHeavyPowerSystem(aircraft);
            }

            charge = ComputeTickCharge(
                charge,
                state.ChargeBefore,
                state.DrawnBefore,
                maxCharge,
                extraCapacitance,
                jammerRate,
                jammerEnergy,
                jammerTime,
                state.HasHeavyUser,
                Time.deltaTime,
                CnoEvilConfig.EcmJamDuration_s.Value,
                CnoEvilConfig.EcmRechargeTime_s.Value);
        }

        public static float ComputeTickCharge(
            float charge,
            float chargeBefore,
            float drawnBefore,
            float maxCharge,
            float extraCapacitance,
            float jammerRate,
            float jammerEnergy,
            float jammerTime,
            bool hasHeavyUser,
            float dt,
            float jamDurationS,
            float rechargeTimeS)
        {
            float totalMaxCharge = maxCharge + extraCapacitance;
            if (totalMaxCharge <= 0.0f) return charge;

            float gain = charge - chargeBefore;
            if (!hasHeavyUser && gain > 0.0f)
            {
                float others = Mathf.Max(0.0f, drawnBefore - jammerRate);
                float limit = (totalMaxCharge / Mathf.Max(0.1f, rechargeTimeS) + others) * dt;
                if (gain > limit) charge = chargeBefore + limit;
            }

            // Two ECM pods both report the time of the tick, but the budget is time of jamming: each pod has half the power
            // and half the intensity of a built-in jammer (A-053)
            jammerTime = Mathf.Min(jammerTime, dt);
            if (jammerTime > 0.0f)
            {
                float duration = Mathf.Max(0.1f, jamDurationS);
                float drain;
                if (hasHeavyUser)
                {
                    float baseDrain = (maxCharge > 0.0f) ? (maxCharge / duration * jammerTime) : 0.0f;
                    drain = Mathf.Max(jammerEnergy, baseDrain);
                }
                else
                {
                    drain = totalMaxCharge / duration * jammerTime;
                }
                charge = Mathf.Clamp(charge + jammerEnergy - drain, 0.0f, totalMaxCharge);
            }

            return charge;
        }

        private static bool HasHeavyPowerSystem(Aircraft aircraft)
        {
            if (aircraft == null) return false;
            if (aircraft.GetComponentInChildren<JammingPod>(true) != null) return true;
            if (aircraft.GetComponentInChildren<Laser>(true) != null) return true;

            // Auxiliary power/capacitor modules (e.g. Mercator power modules) are RadarJammer components with
            // powerUsage <= 0 that add capacitance and/or generator charge rate via ModifyCapacitance/ModifyChargeRate.
            if (s_getJammerPowerUsage != null && (s_getJammerCapacitance != null || s_getJammerExtraGenPower != null))
            {
                RadarJammer[] jammers = aircraft.GetComponentsInChildren<RadarJammer>(true);
                for (int i = 0; i < jammers.Length; i++)
                {
                    RadarJammer jammer = jammers[i];
                    if (jammer == null) continue;
                    if (s_getJammerPowerUsage(jammer) > 0.0f) continue;
                    float cap = (s_getJammerCapacitance != null) ? s_getJammerCapacitance(jammer) : 0.0f;
                    float gen = (s_getJammerExtraGenPower != null) ? s_getJammerExtraGenPower(jammer) : 0.0f;
                    if (cap > 0.0f || gen > 0.0f) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// True while the supply of the jammer has too little charge for the AI to rely on it.
        /// </summary>
        public static bool IsLow(RadarJammer jammer)
        {
            PowerSupply supply = (jammer != null && jammer.aircraft != null) ? jammer.aircraft.GetPowerSupply() : null;
            return supply != null && supply.GetCharge() < AiMinCharge;
        }

        public static void Remove(PowerSupply supply)
        {
            if ((object)supply != null) s_states.Remove(supply);
        }

        public static void ClearAll()
        {
            s_states.Clear();
        }
    }
}
