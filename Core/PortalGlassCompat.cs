using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using CnoEvil.Components;

namespace CnoEvil.Core
{
    /// <summary>
    /// PortalMFD on cockpits whose glass does not show the TacScreen texture (ADR-91): the A-55B draws its pages with an
    /// own camera on five face renderers, the FS-20 E family has a glass mesh with an own atlas. The portal still draws
    /// on the TacScreen canvas, which the pilot does not see there, in slots with the shape of the real faces. While the
    /// portal is on, the glass of the plugin shows these slots (PortalGlassPatches). When it goes off, the plugin draws
    /// its own pages again.
    /// </summary>
    public static class PortalGlassCompat
    {
        public const string VortexGuid = "fs20vortexfamily";
        public const string MercatorGuid = "jp.nuclearoption.mercatorvtol";
        public const string EvictorGuid = "evictor.a55b";
        public const string IfritTandemGuid = "jp.kr67ifritfamily.tandem";
        public const string IfritBomberGuid = "jp.kr67ifritfamily.krb67a";

        // Keys of TacScreenPortalMFD.s_layouts that no prefab name contains
        public const string EvictorLayout = "glass:A55B";
        public const string VortexLayout = "glass:FS20E";

        // Slots in pixels of the 1024 x 512 canvas, origin bottom left. Each has the aspect of its face, because the
        // plugin maps its rect to the full face.
        // A-55B, sizes from the face meshes, aspects as in the bundle (A55BScreens): engines (left) 0.163 x 0.212 m,
        // centre 0.272 x 0.253 m, right 0.185 x 0.212 m, below the centre 0.174 x 0.164 m. The names healthFace
        // and mapFace belong to the right and the lower face.
        public static readonly Rect EvictorLeft = new Rect(0f, 0f, 195f, 253.6f);
        public static readonly Rect EvictorRight = new Rect(198f, 0f, 221f, 253.3f);
        public static readonly Rect EvictorLower = new Rect(422f, 0f, 268f, 252f);
        public static readonly Rect EvictorCenter = new Rect(693f, 0f, 331f, 307.6f);

        // FS-20 E family, from the telemetry glass in Fs20EPilotPanel.bin: one upper glass 0.581 x 0.187 m (two pages)
        // and two lower MFDs 0.257 x 0.203 m and 0.261 x 0.203 m
        public static readonly Rect VortexUpper = new Rect(0f, 210f, 940f, 302f);
        public static readonly Rect VortexUpperLeft = new Rect(0f, 210f, 470f, 302f);
        public static readonly Rect VortexUpperRight = new Rect(470f, 210f, 470f, 302f);
        public static readonly Rect VortexLowerLeft = new Rect(0f, 0f, 261f, 206f);
        public static readonly Rect VortexLowerRight = new Rect(265f, 0f, 264f, 206f);

        private const float CanvasWidth = 1024f;
        private const float CanvasHeight = 512f;

        private static bool s_resolved;
        private static Type s_evictorScreens;
        private static Type s_vortexPanel;
        private static FieldInfo s_evictorReady;
        private static FieldInfo s_evictorBootGate;
        private static FieldInfo s_vortexScreen;
        private static FieldInfo s_vortexNative;
        private static FieldInfo s_vortexCustom;
        private static FieldInfo s_vortexSingleLens;
        private static FieldInfo s_vortexLens;
        private static MethodInfo s_vortexSetMaterial;
        private static MethodInfo s_vortexSetSingleRender;
        private static MethodInfo s_vortexCloseViewport;
        private static readonly object[] s_false = { false };

        private sealed class VortexGlass
        {
            public Mesh Mesh;
            public Material Material;
        }

        private static readonly Dictionary<Component, VortexGlass> s_vortexGlass = new Dictionary<Component, VortexGlass>();

        private static void Resolve()
        {
            if (s_resolved) return;
            s_resolved = true;
            Type evictor = AccessTools.TypeByName("A55BEvictor.A55BScreens");
            if (evictor != null)
            {
                s_evictorReady = AccessTools.Field(evictor, "ready");
                // Optional: without it the portal can show for a moment before the boot pages
                s_evictorBootGate = AccessTools.Field(evictor, "bootGate");
                bool complete = s_evictorReady != null && s_evictorReady.FieldType == typeof(bool) && EvictorShow() != null &&
                                AccessTools.Field(evictor, "tac") != null;
                if (complete) s_evictorScreens = evictor;
                else Warn("A-55B");
                if (complete && EvictorPagesFrame() == null && CnoEvilPlugin.Log != null)
                    CnoEvilPlugin.Log.LogWarning("A-55B: PagesFrame not found, the pages of the plugin stay above PortalMFD.");
            }
            Type vortex = AccessTools.TypeByName("Fs20EPilotPanel");
            if (vortex != null)
            {
                s_vortexScreen = AccessTools.Field(vortex, "tacticalScreen");
                s_vortexNative = AccessTools.Field(vortex, "native");
                s_vortexCustom = AccessTools.Field(vortex, "custom");
                s_vortexSingleLens = AccessTools.Field(vortex, "singleLens");
                s_vortexLens = AccessTools.Field(vortex, "lens");
                s_vortexSetMaterial = AccessTools.DeclaredMethod(vortex, "SetMaterial", Type.EmptyTypes);
                s_vortexSetSingleRender = AccessTools.DeclaredMethod(vortex, "SetSingleRender", new Type[] { typeof(bool) });
                s_vortexCloseViewport = AccessTools.DeclaredMethod(vortex, "CloseTargetViewport", Type.EmptyTypes);
                bool complete = s_vortexScreen != null && s_vortexNative != null && s_vortexCustom != null && s_vortexSingleLens != null &&
                                s_vortexLens != null && s_vortexSetMaterial != null && s_vortexSetSingleRender != null && s_vortexCloseViewport != null &&
                                AccessTools.Field(vortex, "powered") != null && AccessTools.Field(vortex, "bootGlass") != null &&
                                AccessTools.Field(vortex, "failurePage") != null;
                if (complete) s_vortexPanel = vortex;
                else Warn("FS-20 E");
            }
            if (s_vortexPanel != null)
            {
                TacScreenPortalMFD.BeforeEngage += ReleaseVortex;
                TacScreenPortalMFD.GlassChanged += RefreshVortex;
            }
        }

        private static void Warn(string name)
        {
            if (CnoEvilPlugin.Log != null)
                CnoEvilPlugin.Log.LogWarning(name + ": the display code of the plugin changed, its own pages stay on while PortalMFD is on.");
        }

        public static bool EvictorInstalled
        {
            get { Resolve(); return s_evictorScreens != null; }
        }

        public static bool VortexInstalled
        {
            get { Resolve(); return s_vortexPanel != null; }
        }

        /// <summary>A55BScreens.Show(face renderer, texture, scale and offset): every face, every frame.</summary>
        public static MethodInfo EvictorShow()
        {
            Type t = AccessTools.TypeByName("A55BEvictor.A55BScreens");
            return t != null ? AccessTools.DeclaredMethod(t, "Show", new Type[] { typeof(Renderer), typeof(Texture), typeof(Vector4) }) : null;
        }

        public static MethodInfo EvictorFitWindow()
        {
            return EvictorInstalled ? AccessTools.DeclaredMethod(s_evictorScreens, "FitCameraWindow", new Type[] { typeof(GameObject) }) : null;
        }

        /// <summary>A55BScreens.PagesFrame(in cockpit, camera shown): the mesh pages above the glass, every frame.</summary>
        public static MethodInfo EvictorPagesFrame()
        {
            return s_evictorScreens != null ? AccessTools.DeclaredMethod(s_evictorScreens, "PagesFrame", new Type[] { typeof(bool), typeof(bool) }) : null;
        }

        public static MethodInfo VortexMethod(string name)
        {
            return VortexInstalled ? AccessTools.DeclaredMethod(s_vortexPanel, name) : null;
        }

        /// <summary>
        /// Layout key of an aircraft whose glass is not the TacScreen texture; null for every other aircraft.
        /// </summary>
        public static string LayoutKey(Aircraft aircraft)
        {
            if (aircraft == null) return null;
            if (EvictorInstalled && EvictorScreens(aircraft) != null) return EvictorLayout;
            if (VortexInstalled && aircraft.GetComponent(s_vortexPanel) != null) return VortexLayout;
            return null;
        }

        private static Component EvictorScreens(Aircraft aircraft)
        {
            return aircraft.GetComponentInChildren(s_evictorScreens, true);
        }

        /// <summary>
        /// The component that must be ready before the portal turns on (A-55B: it moves the camera windows when it binds
        /// to the TacScreen, some frames after the spawn); null when there is nothing to wait for.
        /// </summary>
        public static Component GateOf(Aircraft aircraft)
        {
            return aircraft != null && EvictorInstalled ? EvictorScreens(aircraft) : null;
        }

        public static bool IsGateOpen(Component gate)
        {
            return gate == null || (bool)s_evictorReady.GetValue(gate);
        }

        /// <summary>
        /// A-55B: the plugin replaces the BootHandler of the TacScreen and holds the new one in bootGate until the pilot
        /// sits in the cockpit; BootHandler.IsBooting is false until then. In the air there is no boot, but the plugin
        /// keeps bootGate for 20 s, so the portal waits only on the ground.
        /// </summary>
        public static bool IsBootPending(Component gate, Aircraft aircraft)
        {
            if (gate == null || aircraft == null || s_evictorBootGate == null) return false;
            return (s_evictorBootGate.GetValue(gate) as Component) != null && aircraft.IsLanded();
        }

        /// <summary>Canvas pixels to the scale and offset of a material texture.</summary>
        public static Vector4 ScaleOffset(Rect px)
        {
            return new Vector4(px.width / CanvasWidth, px.height / CanvasHeight, px.x / CanvasWidth, px.y / CanvasHeight);
        }

        #region FS-20 E

        private static Component VortexPanel(Aircraft aircraft, TacScreen screen)
        {
            Component panel = aircraft != null ? aircraft.GetComponent(s_vortexPanel) : null;
            if (panel == null) return null;
            TacScreen bound = s_vortexScreen.GetValue(panel) as TacScreen;
            return bound != null && bound == screen ? panel : null;
        }

        /// <summary>
        /// Before the portal turns on: the plugin puts the radar, stores and camera panels back on the TacScreen canvas
        /// and turns the TacScreen camera on (its single atlas moves them to its own canvas).
        /// </summary>
        private static void ReleaseVortex(TacScreen screen)
        {
            TacScreenPortalMFD portal = TacScreenPortalMFD.EngagedOn(screen);
            Component panel = portal != null ? VortexPanel(portal.Aircraft, screen) : null;
            if (panel == null) return;
            s_vortexSetSingleRender.Invoke(panel, s_false);
            s_vortexCloseViewport.Invoke(panel, null);
        }

        /// <summary>
        /// The portal went on or off or its texture changed. The material of the plugin that repeats the TacScreen
        /// texture gets the texture that the camera renders into now, then the plugin sets its glass again.
        /// </summary>
        private static void RefreshVortex(TacScreenPortalMFD portal)
        {
            Component panel = VortexPanel(portal.Aircraft, portal.TacScreen);
            if (panel == null) return;
            Material native = s_vortexNative.GetValue(panel) as Material;
            if (native != null && portal.ScreenTexture != null)
            {
                native.SetTexture("_BaseMap", portal.ScreenTexture);
                native.SetTexture("_EmissionMap", portal.ScreenTexture);
            }
            s_vortexSetMaterial.Invoke(panel, null);
        }

        /// <summary>
        /// After the plugin set its glass: the telemetry glass with UVs on the portal slots and the portal texture.
        /// </summary>
        public static void ShowPortalOnVortex(Component panel, TacScreenPortalMFD portal)
        {
            MeshRenderer lens = s_vortexLens.GetValue(panel) as MeshRenderer;
            Mesh source = s_vortexSingleLens.GetValue(panel) as Mesh;
            Material custom = s_vortexCustom.GetValue(panel) as Material;
            MeshFilter filter = lens != null ? lens.GetComponent<MeshFilter>() : null;
            if (filter == null || source == null || custom == null || portal.ScreenTexture == null) return;

            VortexGlass glass;
            if (!s_vortexGlass.TryGetValue(panel, out glass))
            {
                glass = new VortexGlass();
                glass.Mesh = BuildVortexMesh(source);
                glass.Material = new Material(custom);
                glass.Material.name = "CNO-EVIL PortalMFD glass";
                glass.Material.SetColor("_EmissionColor", Color.white);
                glass.Material.SetTextureScale("_BaseMap", Vector2.one);
                glass.Material.SetTextureOffset("_BaseMap", Vector2.zero);
                s_vortexGlass.Add(panel, glass);
            }
            glass.Material.SetTexture("_BaseMap", portal.ScreenTexture);
            glass.Material.SetTexture("_EmissionMap", portal.ScreenTexture);
            filter.sharedMesh = glass.Mesh;
            lens.sharedMaterials = new Material[] { glass.Material };
        }

        private static Mesh BuildVortexMesh(Mesh source)
        {
            int[] triangles = source.GetTriangles(source.subMeshCount - 1);
            Vector2[] uv = source.uv;
            Rect[] from = new Rect[3];
            bool[] any = new bool[3];
            for (int i = 0; i < triangles.Length; i++)
            {
                Vector2 p = uv[triangles[i]];
                int part = VortexPart(p);
                Rect r = any[part] ? from[part] : new Rect(p, Vector2.zero);
                from[part] = Rect.MinMaxRect(Mathf.Min(r.xMin, p.x), Mathf.Min(r.yMin, p.y), Mathf.Max(r.xMax, p.x), Mathf.Max(r.yMax, p.y));
                any[part] = true;
            }
            Vector2[] mapped = new Vector2[uv.Length];
            for (int i = 0; i < uv.Length; i++) mapped[i] = MapVortexUv(uv[i], from[VortexPart(uv[i])]);
            Mesh mesh = new Mesh();
            mesh.name = "CNO-EVIL PortalMFD glass";
            mesh.indexFormat = source.indexFormat;
            mesh.vertices = source.vertices;
            mesh.normals = source.normals;
            mesh.tangents = source.tangents;
            mesh.uv = mapped;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Part of the glass atlas: 0 the upper glass, 1 the lower left MFD, 2 the lower right MFD.
        /// </summary>
        public static int VortexPart(Vector2 uv)
        {
            if (uv.y > 0.5f) return 0;
            return uv.x < 0.5f ? 1 : 2;
        }

        /// <summary>
        /// UV on the canvas of a point of the glass atlas; from: the atlas rect of its part.
        /// </summary>
        public static Vector2 MapVortexUv(Vector2 uv, Rect from)
        {
            int part = VortexPart(uv);
            Rect to = part == 0 ? VortexUpper : (part == 1 ? VortexLowerLeft : VortexLowerRight);
            float x = from.width > 0f ? (uv.x - from.xMin) / from.width : 0f;
            float y = from.height > 0f ? (uv.y - from.yMin) / from.height : 0f;
            return new Vector2((to.x + x * to.width) / CanvasWidth, (to.y + y * to.height) / CanvasHeight);
        }

        #endregion

        public static void ClearAll()
        {
            foreach (VortexGlass glass in s_vortexGlass.Values)
            {
                if (glass.Mesh != null) UnityEngine.Object.Destroy(glass.Mesh);
                if (glass.Material != null) UnityEngine.Object.Destroy(glass.Material);
            }
            s_vortexGlass.Clear();
        }
    }
}
