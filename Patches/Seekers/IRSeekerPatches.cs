using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using CnoEvil.Core;
using CnoEvil.Config;

namespace CnoEvil.Patches
{
    /// <summary>
    /// Gimbal limit of the infrared seeker (ADR-72). Vanilla IRSeeker has no angle limit: a locked seeker tracks its
    /// IR source at any angle, so a missile that overshoots turns back. After the vanilla lock check, a source more than
    /// IRSeekerGimbal_deg off the missile axis is lost the vanilla way (LoseLock, IRTarget = null, the same path as a
    /// blocked line of sight); vanilla then flies the drift datum. 0 = vanilla.
    /// </summary>
    [HarmonyPatch(typeof(IRSeeker), "IRLockCheck")]
    public static class IRSeeker_IRLockCheck_Patch
    {
        private static readonly Action<IRSeeker> s_loseLock = CreateLoseLock();

        private static Action<IRSeeker> CreateLoseLock()
        {
            try
            {
                MethodInfo mi = AccessTools.Method(typeof(IRSeeker), "LoseLock");
                if (mi == null) return null;
                return (Action<IRSeeker>)Delegate.CreateDelegate(typeof(Action<IRSeeker>), null, mi);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("IRSeeker_IRLockCheck_Patch.LoseLock", ex);
                return null;
            }
        }

        [HarmonyPostfix]
        public static void Postfix(
            IRSeeker __instance,
            ref bool __result,
            Missile ___missile,
            ref IRSource ___IRTarget)
        {
            try
            {
                if (!__result || s_loseLock == null) return;
                if (!SeekerDispersionHelper.ShouldRun(__instance, ___missile) || CnoEvilNet.IsMirrorClient) return;
                float limit = CnoEvilConfig.IRSeekerGimbal_deg.Value;
                if (limit <= 0.0f || ___IRTarget == null || ___IRTarget.transform == null) return;

                Transform missileTf = ___missile.transform;
                float angle = Vector3.Angle(missileTf.forward, ___IRTarget.transform.position - missileTf.position);
                if (angle <= limit) return;

                if (EvilLog.On(LogCat.Missile))
                {
                    EvilLog.Write(LogCat.Missile, "IR seeker {0} lost its {1} outside the gimbal limit ({2:F0} deg > {3:F0} deg)",
                        ___missile.GetInstanceID(), ___IRTarget.flare ? "flare" : "target", angle, limit);
                }
                EvilEvents.SeekerReturn(___missile, SeekerLoss.SeekerAngle);
                s_loseLock(__instance);
                ___IRTarget = null;
                __result = false;
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("IRSeeker_IRLockCheck_Patch", ex);
            }
        }
    }

    /// <summary>
    /// AAM-98i (Vortex family) before its infrared handoff: the plugin flies to FactionHQ.TryGetKnownPosition, the exact
    /// position of a target that the faction sees. For a target the mod guides, the datum is the faction track + dispersion,
    /// as for the other datalink missiles (SeekerDispersionHelper.CorrectDatum). The seeker takes over only when the target
    /// is within the vanilla lock limit of that datum; until then the missile flies on to the datum (A-094, ADR-101).
    /// </summary>
    [HarmonyPatch]
    public static class Aam98iSeeker_Seek_Patch
    {
        private static readonly MethodInfo s_known = AccessTools.Method(typeof(FactionHQ), "TryGetKnownPosition",
            new Type[] { typeof(Unit), typeof(GlobalPosition).MakeByRefType() });
        private static readonly FieldInfo s_missile = AccessTools.Field(typeof(MissileSeeker), "missile");

        public static bool Prepare()
        {
            return VortexMissileCompat.DatumField != null && VortexMissileCompat.DatumField.FieldType == typeof(GlobalPosition) &&
                   s_known != null && s_missile != null;
        }

        public static MethodBase TargetMethod()
        {
            return AccessTools.DeclaredMethod(VortexMissileCompat.SeekerType, "Seek", Type.EmptyTypes);
        }

        /// <summary>
        /// TryGetKnownPosition(target, out position) -> KnownPosition(hq, target, out position, this.missile, ref this.lastContact).
        /// </summary>
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceQuery(instructions, VortexMissileCompat.DatumField);
        }

        internal static List<CodeInstruction> ReplaceQuery(IEnumerable<CodeInstruction> instructions, FieldInfo datum)
        {
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            int i = codes.FindIndex(c => c.operand != null && c.operand.Equals(s_known));
            if (i < 0)
            {
                if (CnoEvilPlugin.Log != null)
                    CnoEvilPlugin.Log.LogWarning("Aam98iSeeker_Seek_Patch: TryGetKnownPosition call not found, the missile keeps the exact position");
                return codes;
            }
            CodeInstruction first = new CodeInstruction(OpCodes.Ldarg_0);
            first.labels.AddRange(codes[i].labels);
            codes[i].labels.Clear();
            codes[i].opcode = OpCodes.Call;
            codes[i].operand = AccessTools.Method(typeof(Aam98iSeeker_Seek_Patch), "KnownPosition");
            codes.InsertRange(i, new CodeInstruction[]
            {
                first,
                new CodeInstruction(OpCodes.Ldfld, s_missile),
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldflda, datum)
            });
            return codes;
        }

        // false: the plugin flies to lastContact and does not try the handoff in this step
        public static bool KnownPosition(FactionHQ hq, Unit target, out GlobalPosition position, Missile missile, ref GlobalPosition lastContact)
        {
            if (!hq.TryGetKnownPosition(target, out position)) return false;
            try
            {
                if (!CnoEvilConfig.IsModActive || CnoEvilNet.IsMirrorClient) return true;
                if (!SeekerDispersionHelper.IsModGuided(missile, target)) return true;

                GlobalPosition datum = position;
                Vector3 velocity = Vector3.zero;
                SeekerDispersionHelper.CorrectDatum(missile, target, ref datum, ref velocity, lastContact, true);
                position = datum;
                if (SeekerLogic.FindsAtHandoff(Vector3.Distance(datum.ToLocalPosition(), target.transform.position))) return true;
                lastContact = datum;
                return false;
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("Aam98iSeeker_Seek_Patch", ex);
                return true;
            }
        }
    }
}
