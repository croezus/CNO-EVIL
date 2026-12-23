using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CnoEvil.Core
{
    /// <summary>
    /// MRB-100 Centurion (baanish.centurion): its RadarSuite writes the master switch to the front, rear and AWACS radars
    /// every frame. The switch follows the user code of Aircraft.RpcToggleRadar, which a dedicated host does not run, so
    /// there a radar that RadarEmcon silenced came on again in the next frame.
    /// </summary>
    public static class CenturionCompat
    {
        public const string PluginGuid = "baanish.centurion";

        private static bool s_resolved;
        private static Type s_suite;
        private static MethodInfo s_setMaster;
        private static readonly object[] s_args = { null, "CNO-EVIL EMCON" };

        /// <summary>
        /// Gives the state that RadarEmcon set to the master switch of the aircraft. Called on a switch only.
        /// </summary>
        public static void SyncMaster(Aircraft aircraft, bool on)
        {
            if (!s_resolved)
            {
                s_resolved = true;
                Type plugin = AccessTools.TypeByName("Centurion.RadarSuite");
                if (plugin != null)
                {
                    s_setMaster = AccessTools.DeclaredMethod(plugin, "SetMaster", new Type[] { typeof(bool), typeof(string) });
                    if (s_setMaster != null) s_suite = plugin;
                }
            }
            if (s_suite == null || aircraft == null) return;
            Component suite = aircraft.GetComponent(s_suite);
            if (suite == null) return;
            s_args[0] = on;
            s_setMaster.Invoke(suite, s_args);
        }
    }
}
