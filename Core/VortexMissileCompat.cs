using System;
using System.Reflection;
using HarmonyLib;

namespace CnoEvil.Core
{
    /// <summary>
    /// AAM-98i of the Vortex family (fs20vortexfamily): the seeker derives from the vanilla IRSeeker, but until the
    /// infrared handoff (8 km) it flies to the position that the faction knows. The mod has no reference to the plugin:
    /// the type is found by name, and nothing changes when the plugin is not installed (ADR-101).
    /// </summary>
    public static class VortexMissileCompat
    {
        public static readonly Type SeekerType = AccessTools.TypeByName("Japensou.NuclearOption.Aam98i.Aam98iSeeker");

        // The last known target position, which the missile flies to
        public static readonly FieldInfo DatumField = (SeekerType != null) ? AccessTools.Field(SeekerType, "lastContact") : null;

        public static bool IsDatalinkSeeker(MissileSeeker seeker)
        {
            return SeekerType != null && seeker != null && seeker.GetType() == SeekerType;
        }
    }
}
