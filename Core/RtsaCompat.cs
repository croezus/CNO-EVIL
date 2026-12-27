using BepInEx.Bootstrap;
using HarmonyLib;

namespace CnoEvil.Core
{
    /// <summary>
    /// Run-time binding to Revert To Stone Age (RTSA). The mod has no reference to its assembly: the plugin is found by
    /// its GUID, and nothing changes when RTSA is not installed. RTSA patches turrets, lasers, FireControl timing, missile
    /// launch / motor / steering and gun lead; CNO-EVIL does not patch these methods or only adds independent gates, so
    /// both apply. RTSA 1.9.0 also had a radar coverage patch (HasRadarPatch; 1.11.2 has none): a prefix on
    /// Radar.CanSeeRadarReturn. The RTSA prefix runs first (HarmonyAfter on Radar_CanSeeRadarReturn_Patch); when it
    /// rejects the target (surface radar upper blind cone, extra radar horizon), CNO-EVIL keeps that result
    /// (__runOriginal). The RTSA clutterFactor scale has no effect while CNO-EVIL is active: the CNO-EVIL clutter and
    /// Doppler physics replace the vanilla clutter term (owner decision, ADR-41).
    /// </summary>
    public static class RtsaCompat
    {
        public const string PluginGuid = "com.xbarni.reverttostoneage";

        public static bool Installed
        {
            get { return Chainloader.PluginInfos.ContainsKey(PluginGuid); }
        }

        /// <summary>
        /// The installed RTSA version changes the radar coverage (1.9.0).
        /// </summary>
        public static bool HasRadarPatch
        {
            get { return Installed && AccessTools.TypeByName("RevertToStoneAge.RadarClutterPatch") != null; }
        }
    }
}
