using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using CnoEvil.Components;
using CnoEvil.Config;
using CnoEvil.Core;

namespace CnoEvil.Patches
{
    // PortalMFD on the own glass of other plugins (PortalGlassCompat, ADR-91), and the target lists of their rear seat
    // displays. Prepare skips each class when the plugin is not installed.

    /// <summary>
    /// A-55B: the plugin gives each face its texture and its rect every frame. While the portal is on, the four MFD faces
    /// get the portal texture and the rect of their slot. The black texture (power off) and the failure page of the
    /// plugin stay, and the long strip above the glass keeps its readouts.
    /// </summary>
    [HarmonyPatch]
    public static class A55BScreens_Show_Patch
    {
        private static readonly Vector4 s_left = PortalGlassCompat.ScaleOffset(PortalGlassCompat.EvictorLeft);
        private static readonly Vector4 s_right = PortalGlassCompat.ScaleOffset(PortalGlassCompat.EvictorRight);
        private static readonly Vector4 s_center = PortalGlassCompat.ScaleOffset(PortalGlassCompat.EvictorCenter);
        private static readonly Vector4 s_lower = PortalGlassCompat.ScaleOffset(PortalGlassCompat.EvictorLower);

        public static bool Prepare()
        {
            return PortalGlassCompat.EvictorInstalled;
        }

        public static MethodBase TargetMethod()
        {
            return PortalGlassCompat.EvictorShow();
        }

        [HarmonyPrefix]
        public static void Prefix(Renderer __0, ref Texture __1, ref Vector4 __2, Component ___tac, RenderTexture ___ourRT,
            Renderer ___centreFace, Renderer ___mapFace, Renderer ___enginesFace, Renderer ___healthFace)
        {
            try
            {
                if ((object)___ourRT == null || (object)__1 != (object)___ourRT) return;
                TacScreenPortalMFD portal = TacScreenPortalMFD.EngagedOn(___tac as TacScreen);
                if (portal == null || portal.ScreenTexture == null) return;
                Vector4 st;
                if ((object)__0 == (object)___centreFace) st = s_center;
                else if ((object)__0 == (object)___enginesFace) st = s_left;
                else if ((object)__0 == (object)___healthFace) st = s_right;
                else if ((object)__0 == (object)___mapFace) st = s_lower;
                else return;
                __1 = portal.ScreenTexture;
                __2 = st;
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("A55BScreens_Show_Patch", ex);
            }
        }
    }

    /// <summary>
    /// A-55B: the plugin fits the camera windows to its centre face every frame. While the portal is on they belong to
    /// the EOTS page.
    /// </summary>
    [HarmonyPatch]
    public static class A55BScreens_FitCameraWindow_Patch
    {
        public static bool Prepare()
        {
            return PortalGlassCompat.EvictorFitWindow() != null;
        }

        public static MethodBase TargetMethod()
        {
            return PortalGlassCompat.EvictorFitWindow();
        }

        [HarmonyPrefix]
        public static bool Prefix(Component ___tac, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            return !TacScreenPortalMFD.IsEngagedOn(___tac as TacScreen);
        }
    }

    /// <summary>
    /// A-55B: the engine, stores and radar pages are meshes above the glass, not part of its texture. The plugin turns
    /// them on after the boot. While the portal is on it gets "not in the cockpit" and turns them off itself; they come
    /// back on the next frame after the portal goes off.
    /// </summary>
    [HarmonyPatch]
    public static class A55BScreens_PagesFrame_Patch
    {
        public static bool Prepare()
        {
            return PortalGlassCompat.EvictorInstalled && PortalGlassCompat.EvictorPagesFrame() != null;
        }

        public static MethodBase TargetMethod()
        {
            return PortalGlassCompat.EvictorPagesFrame();
        }

        [HarmonyPrefix]
        public static void Prefix(ref bool __0, Component ___tac)
        {
            try
            {
                if (__0 && TacScreenPortalMFD.IsEngagedOn(___tac as TacScreen)) __0 = false;
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("A55BScreens_PagesFrame_Patch", ex);
            }
        }
    }

    /// <summary>
    /// FS-20 E family: while the portal is on, the plugin does not move the TacScreen panels to its own atlas.
    /// </summary>
    [HarmonyPatch]
    public static class Fs20EPilotPanel_SetSingleRender_Patch
    {
        public static bool Prepare()
        {
            return PortalGlassCompat.VortexInstalled;
        }

        public static MethodBase TargetMethod()
        {
            return PortalGlassCompat.VortexMethod("SetSingleRender");
        }

        [HarmonyPrefix]
        public static void Prefix(ref bool __0, TacScreen ___tacticalScreen)
        {
            if (TacScreenPortalMFD.IsEngagedOn(___tacticalScreen)) __0 = false;
        }
    }

    /// <summary>
    /// FS-20 E family: while the portal is on, the target camera image belongs to the EOTS page.
    /// </summary>
    [HarmonyPatch]
    public static class Fs20EPilotPanel_ShowTargetViewport_Patch
    {
        public static bool Prepare()
        {
            return PortalGlassCompat.VortexMethod("ShowTargetViewport") != null;
        }

        public static MethodBase TargetMethod()
        {
            return PortalGlassCompat.VortexMethod("ShowTargetViewport");
        }

        [HarmonyPrefix]
        public static bool Prefix(TacScreen __0, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            return !TacScreenPortalMFD.IsEngagedOn(__0);
        }
    }

    /// <summary>
    /// FS-20 E family: the plugin sets the mesh and the materials of its glass. While the portal is on, the glass shows the
    /// portal slots. The dark glass, the boot pages and the failure page of the plugin stay.
    /// </summary>
    [HarmonyPatch]
    public static class Fs20EPilotPanel_SetMaterial_Patch
    {
        public static bool Prepare()
        {
            return PortalGlassCompat.VortexInstalled;
        }

        public static MethodBase TargetMethod()
        {
            return PortalGlassCompat.VortexMethod("SetMaterial");
        }

        [HarmonyPostfix]
        public static void Postfix(Component __instance, TacScreen ___tacticalScreen, bool ___powered, bool ___bootGlass, Material ___failurePage)
        {
            try
            {
                if (!___powered || ___bootGlass || ___failurePage != null) return;
                TacScreenPortalMFD portal = TacScreenPortalMFD.EngagedOn(___tacticalScreen);
                if (portal != null) PortalGlassCompat.ShowPortalOnVortex(__instance, portal);
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("Fs20EPilotPanel_SetMaterial_Patch", ex);
            }
        }
    }

    /// <summary>
    /// Rear seat displays of the KR-67 and FS-20 families: the target list takes every entry of the vanilla tracking
    /// database. A threat that the faction has not located is not in the list, as on the map (ADR-90).
    /// </summary>
    [HarmonyPatch]
    public static class WsoControls_CanSelectTarget_Patch
    {
        public static bool Prepare()
        {
            return Find().Count > 0;
        }

        public static IEnumerable<MethodBase> TargetMethods()
        {
            return Find();
        }

        // KR-67 and KRB-67 are two plugins with the same type name: every assembly is searched
        private static List<MethodBase> Find()
        {
            List<MethodBase> list = new List<MethodBase>();
            string[] names = { "Japensou.NuclearOption.Kr67Family.Kr67WsoControls", "Vortex.StrikeCrew.Fs20WsoControls" };
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                for (int i = 0; i < names.Length; i++)
                {
                    Type t = assembly.GetType(names[i], false);
                    MethodInfo m = t != null ? AccessTools.DeclaredMethod(t, "CanSelectTarget", new Type[] { typeof(Aircraft), typeof(Unit) }) : null;
                    if (m != null && m.IsStatic && m.ReturnType == typeof(bool)) list.Add(m);
                }
            }
            return list;
        }

        [HarmonyPostfix]
        public static void Postfix(Aircraft __0, Unit __1, ref bool __result)
        {
            try
            {
                if (__result && __0 != null && HuntsmenCompat.IsUnlocated(__0.NetworkHQ, __1)) __result = false;
            }
            catch (Exception ex)
            {
                PatchErrorLog.Once("WsoControls_CanSelectTarget_Patch", ex);
            }
        }
    }
}
