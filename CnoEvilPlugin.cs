using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using CnoEvil.Config;

namespace CnoEvil
{
    [BepInPlugin(ModGuid, ModName, ModVersion)]
    // Loads the Aryx Weapons Pack first when it is installed, so its types exist when the patches are applied
    [BepInDependency(CnoEvil.Core.AryxWeaponsCompat.PluginGuid, BepInDependency.DependencyFlags.SoftDependency)]
    // Loads Balance and Variety Rework first when it is installed: its values are set before CNO-EVIL reads them
    [BepInDependency(CnoEvil.Core.BvrCompat.PluginGuid, BepInDependency.DependencyFlags.SoftDependency)]
    // Loads Revert To Stone Age first when it is installed: its radar coverage limits win over CNO-EVIL detection
    [BepInDependency(CnoEvil.Core.RtsaCompat.PluginGuid, BepInDependency.DependencyFlags.SoftDependency)]
    // Loads the plugins of the MiG-29 mods first when they are installed, so their chaff types exist for the patches
    [BepInDependency(CnoEvil.Core.MiG29Compat.FulcrumGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CnoEvil.Core.MiG29Compat.SmtGuid, BepInDependency.DependencyFlags.SoftDependency)]
    // Loads M2K.dll of the Mirage 2000D mod first when it is installed: the M2K patches find its types by name (ADR-64)
    [BepInDependency(CnoEvil.Core.M2KCompat.EwGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CnoEvil.Core.M2KCompat.MfdGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CnoEvil.Core.M2KCompat.RadarGuid, BepInDependency.DependencyFlags.SoftDependency)]
    // Soft dependencies for Cold War SAM Pack and Cold War Naval Pack (cooperation with CWSP CnoBridge & CWNP multi-radar ships)
    [BepInDependency(CnoEvil.Core.ColdWarCompat.SamPackGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CnoEvil.Core.ColdWarCompat.NavalPackGuid, BepInDependency.DependencyFlags.SoftDependency)]
    // Loads the FR-80 Huntsman, FS-20 Vortex and Mercator families first when they are installed: the FR-80 patches find
    // its types by name, and the pages of all three exist when the portal looks for covered panels
    [BepInDependency(CnoEvil.Core.HuntsmenCompat.PluginGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CnoEvil.Core.PortalGlassCompat.VortexGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CnoEvil.Core.PortalGlassCompat.MercatorGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CnoEvil.Core.PortalGlassCompat.EvictorGuid, BepInDependency.DependencyFlags.SoftDependency)]
    // KR-67 and KRB-67: the patch on their rear seat target list finds the types by name
    [BepInDependency(CnoEvil.Core.PortalGlassCompat.IfritTandemGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CnoEvil.Core.PortalGlassCompat.IfritBomberGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class CnoEvilPlugin : BaseUnityPlugin
    {
        public const string ModGuid = "com.cnoevil.nuclearoption.overhaul";
        public const string ModName = "CNO-EVIL";
        public const string ModVersion = "1.2.0";

        public static CnoEvilPlugin Instance { get; private set; }
        public static ManualLogSource Log { get; private set; }

        private Harmony _harmony;

        private const float HousekeepingIntervalSeconds = 2.0f;
        private float _nextHousekeeping;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            CnoEvil.Core.EvilLog.Initialize();

            Log.LogInfo(string.Format("Initializing {0} v{1} (game {2}, Unity {3})...", ModName, ModVersion, UnityEngine.Application.version, UnityEngine.Application.unityVersion));

            // Carry the config over from the old Radio Wars GUID once, so player settings survive the rename
            MigrateLegacyConfigFile();

            // Initialize BepInEx Configuration
            CnoEvilConfig.Initialize(Config);

            // Apply Harmony Patches safely per-class
            try
            {
                _harmony = new Harmony(ModGuid);
                int successCount = 0;
                int failCount = 0;
                Type[] allTypes = System.Reflection.Assembly.GetExecutingAssembly().GetTypes();
                for (int i = 0; i < allTypes.Length; i++)
                {
                    Type patchType = allTypes[i];
                    if (patchType.IsDefined(typeof(HarmonyPatch), true))
                    {
                        try
                        {
                            _harmony.CreateClassProcessor(patchType).Patch();
                            successCount++;
                        }
                        catch (Exception ex)
                        {
                            failCount++;
                            Log.LogError(string.Format("Failed to apply patch class {0}: {1}", patchType.FullName, ex));
                        }
                    }
                }
                Log.LogInfo(string.Format("CNO-EVIL Harmony patches applied: {0} succeeded, {1} failed.", successCount, failCount));
            }
            catch (Exception ex)
            {
                Log.LogError(string.Format("Failed to initialize Harmony: {0}", ex));
            }

            if (CnoEvil.Core.BvrCompat.Installed)
            {
                Log.LogInfo("Balance and Variety Rework found: its weapon values apply, the CNO-EVIL countermeasure budget sets the flare count.");
            }
            if (CnoEvil.Core.RtsaCompat.Installed)
            {
                Log.LogInfo(CnoEvil.Core.RtsaCompat.HasRadarPatch
                    ? "Revert To Stone Age found: its radar blind cone and horizon reject targets before CNO-EVIL detection; its clutter scale applies only with CNO-EVIL off."
                    : "Revert To Stone Age found: its turret, laser, salvo and missile malfunction rules apply together with CNO-EVIL.");
            }
            if (CnoEvil.Core.ColdWarCompat.SamPackInstalled)
            {
                Log.LogInfo("Cold War SAM Pack found: director sectors/channels, RWR STT lock, dynamic radar ranges, and 1 km battery links enabled.");
            }
            if (CnoEvil.Core.ColdWarCompat.NavalPackInstalled)
            {
                Log.LogInfo("Cold War Naval Pack found: ship/munition RCS tables, Osa X-band profiles, and multi-radar ship EMCON/ARM support enabled.");
            }

            Log.LogInfo(string.Format("CNO-EVIL mod active: {0}", CnoEvilConfig.IsModActive));
            Log.LogInfo(string.Format("Clutter Notch Velocity: {0} m/s", CnoEvilConfig.EffectiveNotchThreshold));
            Log.LogInfo(string.Format("Minimum Detection SNR: {0} dB", CnoEvilConfig.EffectiveMinSNR));
            Log.LogInfo(string.Format("4/3 Earth Curvature Refraction: {0}", CnoEvilConfig.EarthCurvatureEnabled.Value));

            // Attach Telemetry & Visualizer HUD. A dedicated server without graphics gets no overlays: they only draw
            // (textures, Shader.Find, IMGUI) and read the keyboard.
            if (CnoEvil.Core.Headless.IsHeadless)
            {
                Log.LogInfo("CNO-EVIL: no graphics device (dedicated server), debug overlays are not attached.");
            }
            else
            {
                gameObject.AddComponent<CnoEvil.Components.CnoEvilDebugHUD>();
                gameObject.AddComponent<CnoEvil.Components.RadarDebugVisualizer>();
                gameObject.AddComponent<CnoEvil.Components.DatalinkDebugVisualizer>();
                Log.LogInfo("CNO-EVIL Debug Visualizer (F11 Gizmos), Datalink Visualizer (F8), & Telemetry HUD (F9) attached.");
            }

            // Listen for scene/match lifecycle to clear tactical intelligence on mission reset
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private const string LegacyModGuid = "com.radiowars.nuclearoption.overhaul";

        private void MigrateLegacyConfigFile()
        {
            try
            {
                string legacyPath = System.IO.Path.Combine(Paths.ConfigPath, LegacyModGuid + ".cfg");
                if (System.IO.File.Exists(Config.ConfigFilePath) || !System.IO.File.Exists(legacyPath)) return;

                System.IO.File.Copy(legacyPath, Config.ConfigFilePath);
                Config.Reload();
                Log.LogInfo(string.Format("Config carried over from {0}.cfg", LegacyModGuid));
            }
            catch (Exception ex)
            {
                Log.LogWarning("Legacy config migration skipped: " + ex.Message);
            }
        }

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            // Vanilla loads mission and menu scenes as Single; an additive scene (another mod) keeps the mission
            if (mode == UnityEngine.SceneManagement.LoadSceneMode.Additive) return;
            if (Log != null)
            {
                Log.LogInfo(string.Format("Scene loaded ({0}). Resetting electronic intelligence & target memory tracks.", scene.name));
            }
            ResetAll();
            CnoEvil.Core.EvilLog.BeginScene(scene.name);
            // Mirror client: the host does not know that the mirrored data is gone
            CnoEvil.Core.CnoEvilNet.RequestResync();

            // Self-healing census for newly loaded mission scene
            CnoEvil.Core.DatalinkNetwork.CensusSceneUnitsAndRadars(false);
            CnoEvil.Core.ShipRadarReturn.CensusScene();
        }

        /// <summary>
        /// Clears the static data of every class (tracks, registries, caches, net state). Called on scene load and on unload.
        /// </summary>
        private static void ResetAll()
        {
            CnoEvil.Core.NetStats.EndScene();
            CnoEvil.Core.EvilLog.EndScene();
            CnoEvil.Core.EvilEvents.ClearAll();
            CnoEvil.Core.RWRTriangulationProcessor.ClearAll();
            CnoEvil.Core.VanillaKnowledgeExpiry.ClearAll();
            CnoEvil.Core.TrackUncertaintyCalculator.Clear();
            CnoEvil.Core.DatalinkNetwork.ClearAll();
            CnoEvil.Core.RadarTelemetry.ClearAll();
            CnoEvil.Components.PhysRadarEmitter.ClearAll();
            CnoEvil.Components.PhysRadarTarget.ClearAll();
            CnoEvil.Components.PhysRWRReceiver.ClearAll();
            CnoEvil.Patches.DynamicMapPatches.ClearAll();
            CnoEvil.Patches.NozzleGaugePatches.ClearAll();
            CnoEvil.Patches.TargetInfoText.ClearAll();
            CnoEvil.Patches.ThreatListPatches.ClearAll();
            CnoEvil.Patches.ARHSeeker_GetRadarReturn_Patch.ClearAllCoastTimers();
            CnoEvil.Patches.SARHSeeker_GetTrackingStrength_Patch.ClearAllCoastTimers();
            CnoEvil.Patches.SeekerDispersionHelper.ClearAll();
            CnoEvil.Core.MunitionRCSDatabase.ClearAll();
            CnoEvil.Core.ShipRcsDatabase.ClearAll();
            CnoEvil.Core.ShipRadarReturn.ClearAll();
            CnoEvil.Core.RadarHeight.ClearAll();
            CnoEvil.Core.MunitionCatalog.ClearCache();
            CnoEvil.Core.MissileThreatInference.ClearAll();
            CnoEvil.Core.MissilePicture.ClearAll();
            CnoEvil.Core.MissileWarningModel.ClearAll();
            CnoEvil.Core.JammingConeProcessor.ClearAll();
            CnoEvil.Core.StandoffJamming.ClearAll();
            CnoEvil.Core.DetectionStatusNet.ClearAll();
            CnoEvil.Core.TrackSync.ClearAll();
            CnoEvil.Core.RwrFeedSync.ClearAll();
            CnoEvil.Core.MissileSync.ClearAll();
            CnoEvil.Core.JamBeamSync.ClearAll();
            CnoEvil.Core.IrstSync.ClearAll();
            CnoEvil.Core.IRSourceRegistry.ClearAll();
            CnoEvil.Core.ChaffCloudRegistry.ClearAll();
            CnoEvil.Core.ChaffDispenserSetup.ClearAll();
            CnoEvil.Core.ChaffSeduction.ClearAll();
            CnoEvil.Core.RadarDecoySeduction.ClearAll();
            CnoEvil.Core.DecoyDispenserSetup.ClearAll();
            CnoEvil.Core.EcmChargeBudget.ClearAll();
            CnoEvil.Core.CountermeasureSync.ClearAll();
            CnoEvil.Core.AIMissileTactics.ClearAll();
            CnoEvil.Core.CountermeasureProgram.ClearAll();
            CnoEvil.Components.CockpitAttitudeDisplay.ClearAll();
            CnoEvil.Core.AryxWeaponsCompat.ClearAll();
            CnoEvil.Core.ColdWarCompat.ClearAll();
            CnoEvil.Core.HuntsmenCompat.ClearAll();
            CnoEvil.Core.PortalGlassCompat.ClearAll();
            CnoEvil.Core.DynamicPlacement.ClearAll();
            CnoEvil.Patches.MiG29InstrumentDriver_Sample_Patch.ClearAll();
            CnoEvil.Components.TacScreenPortalMFD.ClearAll();
            CnoEvil.Core.PortalTerrainProcessor.ClearAll();
            CnoEvil.Patches.M2KMfd_CameraOnRight_Patch.ClearAll();
            CnoEvil.Core.CountermeasureLoadout.ClearAll();
            CnoEvil.Core.RadarEmcon.ClearAll();
            CnoEvil.Core.RadarRelocation.ClearAll();
            CnoEvil.Core.ArmInterceptAssessor.ClearAll();
            CnoEvil.Core.RadarEmissionSync.ClearAll();
        }

        private void Update()
        {
            // Network registration and hello also run while the mod is off
            CnoEvil.Core.CnoEvilNet.Update();
            CnoEvil.Core.ConfigSync.Update();
            CnoEvil.Core.DetectionStatusNet.Update();
            CnoEvil.Core.TrackSync.Update();
            CnoEvil.Core.RwrFeedSync.Update();
            CnoEvil.Core.MissileSync.Update();
            CnoEvil.Core.JamBeamSync.Update();
            CnoEvil.Core.CountermeasureSync.Update();
            CnoEvil.Core.VanillaKnowledgeExpiry.UpdateNet();
            // Also while the mod is off: a running program ends and selects the pilot's station again
            CnoEvil.Core.CountermeasureProgram.Update();
            // Also while the mod is off: radars held off by EMCON transmit again
            CnoEvil.Core.RadarEmcon.Update();
            CnoEvil.Core.RadarRelocation.Update();
            CnoEvil.Core.RadarEmissionSync.Update();

            // Registries whose entries are not always removed by an event (IR sources without RemoveIRSource,
            // decoy captures that no radar evaluates again)
            float unscaled = UnityEngine.Time.unscaledTime;
            if (unscaled >= _nextHousekeeping)
            {
                _nextHousekeeping = unscaled + HousekeepingIntervalSeconds;
                CnoEvil.Core.IRSourceRegistry.Prune();
                CnoEvil.Core.RadarDecoySeduction.PruneDead();
                CnoEvil.Core.EvilEvents.Housekeeping();
                CnoEvil.Core.EvilLog.Flush();
            }

            if (!CnoEvilConfig.IsModActive) return;

            CnoEvil.Components.CockpitAttitudeDisplay.HandlePageKey();

            // Each step has its own try: an exception in one step must not stop the steps after it
            try
            {
                // Universal multi-agent datalink cycle (fuses bot/player visual reconnaissance and radar tracks)
                CnoEvil.Core.DatalinkNetwork.ProcessDatalinkCycle();
            }
            catch (Exception ex)
            {
                CnoEvil.Core.PatchErrorLog.Once("CnoEvilPlugin.Update.DatalinkCycle", ex);
            }
            try
            {
                CnoEvil.Core.MissileWarningModel.Tick();
            }
            catch (Exception ex)
            {
                CnoEvil.Core.PatchErrorLog.Once("CnoEvilPlugin.Update.MissileWarning", ex);
            }
            try
            {
                CnoEvil.Core.RWRTriangulationProcessor.UpdateAllTracks(UnityEngine.Time.deltaTime);
            }
            catch (Exception ex)
            {
                CnoEvil.Core.PatchErrorLog.Once("CnoEvilPlugin.Update.Tracks", ex);
            }
            try
            {
                CnoEvil.Core.EvilEvents.Tick();
            }
            catch (Exception ex)
            {
                CnoEvil.Core.PatchErrorLog.Once("CnoEvilPlugin.Update.LogEvents", ex);
            }
        }

        private void OnDestroy()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            ResetAll();
            // Plugin unload: also drop the net handlers (a scene change keeps them)
            CnoEvil.Core.DetectionStatusNet.Shutdown();
            CnoEvil.Core.TrackSync.Shutdown();
            CnoEvil.Core.RwrFeedSync.Shutdown();
            CnoEvil.Core.MissileSync.Shutdown();
            CnoEvil.Core.JamBeamSync.Shutdown();
            CnoEvil.Core.RadarEmissionSync.Shutdown();
            CnoEvil.Core.CountermeasureSync.Shutdown();
            CnoEvil.Core.VanillaKnowledgeExpiry.Shutdown();
            CnoEvil.Core.ConfigSync.Shutdown();
            CnoEvil.Core.CnoEvilNet.Shutdown();
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
            }
            CnoEvil.Core.EvilLog.Close();
        }
    }
}
