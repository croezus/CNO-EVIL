using System.ComponentModel;
using BepInEx.Configuration;
using UnityEngine;

namespace CnoEvil.Config
{
    public static partial class CnoEvilConfig
    {
        // 12. HUD & Markers
        public static ConfigEntry<bool> EnableHUDMarkerQualityTint;
        public static ConfigEntry<bool> EnableHMDTargetIdentDegradation;
        public static ConfigEntry<float> IdentMidQuality;
        public static ConfigEntry<float> IdentHighQuality;
        public static ConfigEntry<bool> EnableHUDEWCues;
        public static ConfigEntry<float> HUDEWCueOffsetY_px;
        public static ConfigEntry<bool> DisableVanillaNotchAids;
        public static ConfigEntry<bool> EnableHUDDetectionStatus;
        public static ConfigEntry<float> DetectionStatusInterval_s;
        public static ConfigEntry<bool> EnableHUDOwnRCS;
        public static ConfigEntry<bool> EnableHUDSnrIndicator;
        public static ConfigEntry<bool> EnableHMDJamCue;
        public static ConfigEntry<float> HMDJamSectorTier1_deg;
        public static ConfigEntry<float> HMDJamSectorTier2_deg;
        public static ConfigEntry<float> HMDJamSectorTier3_deg;
        public static ConfigEntry<float> DatalinkAlarmPitch;

        // 13. Tactical Map & Minimap
        public static ConfigEntry<bool> EnableMapRWRZones;
        public static ConfigEntry<bool> EnableMinimapRWRZones;
        public static ConfigEntry<bool> HideUnlocatedThreatIcons;
        public static ConfigEntry<float> MapRWRZoneNearRange_m;
        public static ConfigEntry<float> MapRWRZoneNearRadius_m;
        public static ConfigEntry<float> MapRWRZoneFarRange_m;
        public static ConfigEntry<float> MapRWRZoneFarRadius_m;
        public static ConfigEntry<float> RWRSearchStrobeOpacity;
        public static ConfigEntry<float> RWRTrackStrobeOpacity;
        public static ConfigEntry<float> RWRMissileStrobeOpacity;
        public static ConfigEntry<float> MapRWRZoneOpacity;
        public static ConfigEntry<bool> EnableDatalinkStrobes;
        public static ConfigEntry<float> RWRDatalinkStrobeOpacity;
        public static ConfigEntry<bool> EnableMapDatalinkMissiles;
        public static ConfigEntry<bool> ShowMissileAimpointOnMap;
        public static ConfigEntry<bool> MissileAimpointPlayerOnly;
        public static ConfigEntry<float> MinimapZoom;
        public static ConfigEntry<KeyCode> MinimapZoomInKey;
        public static ConfigEntry<KeyCode> MinimapZoomOutKey;
        public static ConfigEntry<float> MinimapLookAhead_m;

        // 14. Cockpit TacScreen
        public enum CockpitPage
        {
            Attitude,
            Datalink
        }

        public enum TacScreenPreset
        {
            AdvancedCanvas,  // Vector display: velocity leaders, data block of the selected target
            NativeEnhanced,  // Vanilla MFD with threat ping colours
            [Description("PortalMFD")]
            PortalMFD        // Portal display: two halves, or one slot per cockpit screen (two to four); one page per slot, hotkeys only
        }

        // [Description] keeps ConfigurationManager from spacing the capitals ("R A D A R")
        public enum PortalMFDPage
        {
            [Description("RADAR")] RADAR,
            [Description("TSD")] TSD,
            [Description("RWR")] RWR,
            [Description("EOTS")] EOTS,
            [Description("NAV")] NAV
        }

        public enum TacScreenThreatDisplayMode
        {
            EmScanRing,  // EM scan ring only
            Cones,       // RWR strobes only
            Both,
            None
        }

        public static ConfigEntry<TacScreenPreset> TacScreenDisplayPreset;
        public static ConfigEntry<TacScreenThreatDisplayMode> TacScreenThreatDisplay;
        public static ConfigEntry<bool> RWRStrobeCones;
        public static ConfigEntry<float> TacScreenEmScanRingRange_m;
        public static ConfigEntry<float> TacScreenEmScanRingSpacing;
        public static ConfigEntry<float> TacScreenEmScanRingBumpHeight;
        public static ConfigEntry<float> TacScreenEmScanRingNoise;
        public static ConfigEntry<bool> CockpitAttitudeDisplay;
        public static ConfigEntry<CockpitPage> CockpitDisplayPage;
        public static ConfigEntry<KeyCode> CockpitDisplayPageKey;
        public static ConfigEntry<float> TacScreenEmScanRingThickness_px;
        public static ConfigEntry<float> RWRSearchStrobeAngle_deg;
        public static ConfigEntry<float> RWRTrackStrobeAngle_deg;
        public static ConfigEntry<float> RWRMissileStrobeAngle_deg;
        public static ConfigEntry<float> DatalinkStrobeLengthRatio;
        public static ConfigEntry<float> RadarVelocityVectorScale;
        public static ConfigEntry<float> TargetCamMaxZoom;
        public static ConfigEntry<bool> EnableTargetCamIdentDegradation;
        public static ConfigEntry<KeyCode> PortalMFDLeftPageKey;
        public static ConfigEntry<KeyCode> PortalMFDRightPageKey;
        public static ConfigEntry<PortalMFDPage> PortalMFDLeftPage;
        public static ConfigEntry<PortalMFDPage> PortalMFDRightPage;
        public static ConfigEntry<KeyCode> PortalMFDCenterPageKey;
        public static ConfigEntry<PortalMFDPage> PortalMFDCenterPage;
        public static ConfigEntry<KeyCode> PortalMFDLowerPageKey;
        public static ConfigEntry<PortalMFDPage> PortalMFDLowerPage;
        public static ConfigEntry<KeyCode> PortalMFDRangeModifierKey;
        public static ConfigEntry<bool> PortalMFDAutoEots;
        public static ConfigEntry<float> PortalMFDTsdRange_km;
        public static ConfigEntry<bool> PortalMFDTsdTerrain;
        public static ConfigEntry<float> PortalMFDNavRange_km;
        public static ConfigEntry<float> PortalMFDRenderScale;
        public static ConfigEntry<float> PortalUncertaintyRingScale;

        // 15. HMD Thermal Window
        public static ConfigEntry<bool> EnableHMDThermalWindow;
        public static ConfigEntry<KeyCode> HMDThermalWindowKey;
        public static ConfigEntry<KeyCode> HMDThermalZoomKey;
        public static ConfigEntry<string> HMDThermalZoomLevels;
        public static ConfigEntry<float> HMDThermalWindowSize;
        public static ConfigEntry<float> HMDThermalWindowAspect;
        public static ConfigEntry<float> HMDThermalWindowOffsetY;
        public static ConfigEntry<float> HMDThermalWindowOpacity;
        public static ConfigEntry<float> HMDThermalResolutionScale;
        public static ConfigEntry<float> HMDThermalLodBias;
        public static ConfigEntry<float> HMDThermalNearClip_m;
        public static ConfigEntry<float> HMDThermalMaxRange_m;
        public static ConfigEntry<float> HMDThermalContrast;
        public static ConfigEntry<float> HMDThermalHotSpotScale;
        public static ConfigEntry<bool> HMDThermalIrstEnabled;
        public static ConfigEntry<float> HMDThermalIrstRange_m;
        public static ConfigEntry<float> HMDThermalIrstZoomExponent;
        public static ConfigEntry<float> HMDThermalIrstBearingError_deg;
        public static ConfigEntry<bool> HMDThermalGroundTargets;
        public static ConfigEntry<float> HMDThermalGroundHeat;
        public static ConfigEntry<float> HMDThermalShipHeat;

        // 18. HMD Portal Pages
        public enum HMDPortalSlot
        {
            None,
            Left,
            Right,
            Center,
            Lower
        }

        public const int HMDPortalWindowCount = 4;
        public static ConfigEntry<bool> EnableHMDPortalPages;
        public static ConfigEntry<KeyCode> HMDPortalPagesKey;
        public static ConfigEntry<float> HMDPortalPagesOpacity;
        public static ConfigEntry<float> HMDPortalPagesAspect;
        public static readonly ConfigEntry<HMDPortalSlot>[] HMDPortalPageSlot = new ConfigEntry<HMDPortalSlot>[HMDPortalWindowCount];
        public static readonly ConfigEntry<float>[] HMDPortalPageX = new ConfigEntry<float>[HMDPortalWindowCount];
        public static readonly ConfigEntry<float>[] HMDPortalPageY = new ConfigEntry<float>[HMDPortalWindowCount];
        public static readonly ConfigEntry<float>[] HMDPortalPageSize = new ConfigEntry<float>[HMDPortalWindowCount];

        private const string SectionHud = "12. HUD & Markers";
        private const string SectionMap = "13. Tactical Map & Minimap";
        private const string SectionTacScreen = "14. Cockpit TacScreen";
        private const string SectionThermal = "15. HMD Thermal Window";
        private const string SectionHmdPortal = "18. HMD Portal Pages";

        private static void BindHudMarkers(ConfigFile c)
        {
            EnableHUDMarkerQualityTint = Bind(c, SectionHud, "EnableHUDMarkerQualityTint", true,
                "Tint the vanilla HUD markers of tracked threats by the faction's tracking quality Q: pale white (low) -> amber -> red (fire-control quality). Markers, positions and locking stay vanilla.");
            EnableHMDTargetIdentDegradation = Bind(c, SectionHud, "EnableHMDTargetIdentDegradation", true,
                "Selected target info on the HMD and in the target box of the PortalMFD TSD page follows the faction's tracking quality Q. " +
                "Low: domain only (AIR? / GRND? / SHIP?) and range to the nearest 10 km. " +
                "Mid: class (FTR, ATK, BMR, EW, HELO / AAA, SAM, RDR, building type, GRND / SHIP) and range to the nearest 2 km. " +
                "High (Q only; a radar / visual contact counts through the Q it fills): vanilla designation (ships: hull class), exact range and pilot name. Coarse ranges are " +
                "always in km. The label also shows the Q grade (Q>0, Q>25, Q>50, Q>75; none at Q = 0 and at full quality). " +
                "Untracked units stay vanilla.");
            IdentMidQuality = Bind(c, SectionHud, "IdentMidQuality", 0.40f,
                "Tracking quality Q of the mid ident tier (class, range to 2 km). Used by the HMD, the target camera, the PortalMFD TSD " +
                "target box and the enemy tiers of the detection status line.");
            IdentHighQuality = Bind(c, SectionHud, "IdentHighQuality", 0.75f,
                "Tracking quality Q of the high ident tier (full vanilla target info). Same users as IdentMidQuality.");
            EnableHUDEWCues = Bind(c, SectionHud, "EnableHUDEWCues", true,
                "EW and missile cues on the flight HUD compass: [ NOTCH OK ], [ NO CLUTTER ], [ BEAMING ], [ LOCK ], [ ECM ON ], " +
                "[ ECM NOTCH ], [ HOJ RISK ], [ BURN-THROUGH ], [ PITBULL ], [ MISSILE ].");
            HUDEWCueOffsetY_px = Bind(c, SectionHud, "HUDEWCueOffsetY_px", 0.0f,
                "Vertical offset (px) of the HUD EW cue above the top edge of the heading compass. Positive moves the cue up, " +
                "negative moves it down. Applies in both 2D and 3D HUD modes.");
            DisableVanillaNotchAids = Bind(c, SectionHud, "DisableVanillaNotchAids", true,
                "Hide the vanilla notch director box (with exact missile range) on the HUD and the notch line on the map.");
            EnableHUDDetectionStatus = Bind(c, SectionHud, "EnableHUDDetectionStatus", true,
                "Show one more line below the altitude on the HUD: the best track that a hostile faction has on your aircraft. " +
                "ID NO: no track. ID MEM: the enemy lost contact and keeps the track in memory. ID LOW / ID MED / ID HIGH: active track, " +
                "with the ident tiers (IdentMidQuality, IdentHighQuality; the tracking quality Q alone sets the tier). ID OPT: visual contact. " +
                "In multiplayer the host sends the value to clients that have the mod. A client on a host without the mod does not show the line. " +
                "The line is not shown until the landing gear is retracted and locked.");
            DetectionStatusInterval_s = Bind(c, SectionHud, "DetectionStatusInterval_s", 1.0f,
                "Interval (s, minimum 0.25) at which the detection status line and the RCS line are calculated. The host also sends detection status changes to clients at this interval.");
            EnableHUDOwnRCS = Bind(c, SectionHud, "EnableHUDOwnRCS", true,
                "Show one more line below the detection status line on the HUD: the frontal RCS (m2) of your aircraft, " +
                "with external stores and open bay doors. Your computer calculates the value, also in multiplayer. " +
                "The line is not shown until the landing gear is retracted and locked.");
            EnableHUDSnrIndicator = Bind(c, SectionHud, "EnableHUDSnrIndicator", true,
                "Show a bar below the G readout on the HUD: the signal (SNR) of the strongest hostile radar on your aircraft, " +
                "-20 dB to +20 dB from its detection threshold (center mark). The bar is amber when the radar detects you " +
                "and red when it guides a missile. Active missile seekers are not shown.");
            EnableHMDJamCue = Bind(c, SectionHud, "EnableHMDJamCue", true,
                "TRUE: when a jammer jams your aircraft, the HMD shows dense flickering vertical noise dashes in an azimuth sector " +
                "around the horizon and not the jammer position. The sector width comes from your RWR tier (HMDJamSectorTier1..3_deg). " +
                "The jammer is in the sector, but not always at its centre. The game jamming marker is hidden. " +
                "FALSE: the game marker at the jammer position.");
            HMDJamSectorTier1_deg = Bind(c, SectionHud, "HMDJamSectorTier1_deg", 50.0f,
                "Full azimuth width (deg, 1-180) of the HMD noise sector of a jammer for a Tier 1 RWR. The jammer is in the sector, " +
                "but not always at its centre. Smaller = more precise direction.");
            HMDJamSectorTier2_deg = Bind(c, SectionHud, "HMDJamSectorTier2_deg", 25.0f,
                "Full azimuth width (deg, 1-180) of the HMD noise sector of a jammer for a Tier 2 RWR. Same rule as HMDJamSectorTier1_deg.");
            HMDJamSectorTier3_deg = Bind(c, SectionHud, "HMDJamSectorTier3_deg", 15.0f,
                "Full azimuth width (deg, 1-180) of the HMD noise sector of a jammer for a Tier 3 RWR. Same rule as HMDJamSectorTier1_deg.");
            DatalinkAlarmPitch = Bind(c, SectionHud, "DatalinkAlarmPitch", 0.75f,
                "Pitch (0.1-3, 1 = vanilla) of the missile alarm while all warned missiles of that alarm are known only over the " +
                "datalink. A contact of your own RWR or MAWS on one of them sets the vanilla pitch.");
        }

        private static void BindTacticalMap(ConfigFile c)
        {
            EnableMapRWRZones = Bind(c, SectionMap, "EnableMapRWRZones", true,
                "RWR emitter zones on the full map (M) from your receiver, replacing vanilla's exact ping lines: a translucent circle " +
                "that contains the emitter at a random point (never known to be its center) and a cone from the aircraft to it. " +
                "A located emitter (LocatedQualityThreshold) gets the cone only.");
            EnableMinimapRWRZones = Bind(c, SectionMap, "EnableMinimapRWRZones", true,
                "Same zones on the cockpit minimap.");
            HideUnlocatedThreatIcons = Bind(c, SectionMap, "HideUnlocatedThreatIcons", true,
                "Hide map and minimap icons of enemy tracked threats (aircraft, ships, air defense, radars) the faction has not located: " +
                "no recent radar / visual contact and Q below LocatedQualityThreshold. Their HMD markers are hidden below " +
                "HMDMarkerQualityThreshold. Hidden icons and markers cannot be selected. FALSE: vanilla icons and markers.");
            MapRWRZoneNearRange_m = Bind(c, SectionMap, "MapRWRZoneNearRange_m", 3000.0f,
                "Emitter range (m) at which the map zone has its smallest radius (MapRWRZoneNearRadius_m).");
            MapRWRZoneNearRadius_m = Bind(c, SectionMap, "MapRWRZoneNearRadius_m", 1000.0f,
                "Map zone radius (m) at MapRWRZoneNearRange_m and closer.");
            MapRWRZoneFarRange_m = Bind(c, SectionMap, "MapRWRZoneFarRange_m", 80000.0f,
                "Emitter range (m) at which the map zone has its largest radius (MapRWRZoneFarRadius_m); linear in between.");
            MapRWRZoneFarRadius_m = Bind(c, SectionMap, "MapRWRZoneFarRadius_m", 10000.0f,
                "Map zone radius (m) at MapRWRZoneFarRange_m and beyond.");
            RWRSearchStrobeOpacity = Bind(c, SectionMap, "RWRSearchStrobeOpacity", 0.10f,
                "Opacity (0.01-1) of search strobes (yellow) on the map and on the AdvancedCanvas TacScreen.");
            RWRTrackStrobeOpacity = Bind(c, SectionMap, "RWRTrackStrobeOpacity", 0.40f,
                "Opacity (0.01-1) of tracking strobes (orange) on the map and on the AdvancedCanvas TacScreen.");
            RWRMissileStrobeOpacity = Bind(c, SectionMap, "RWRMissileStrobeOpacity", 0.75f,
                "Opacity (0.01-1) of missile guidance strobes (red) on the map and on the AdvancedCanvas TacScreen.");
            MapRWRZoneOpacity = Bind(c, SectionMap, "MapRWRZoneOpacity", 0.10f,
                "Opacity (0.01-1) of the map emitter zone circles.");
            EnableDatalinkStrobes = Bind(c, SectionMap, "EnableDatalinkStrobes", false,
                "Draw threats relayed over the datalink as cyan strobes on the map (needs EnableMapRWRZones or EnableMinimapRWRZones) " +
                "and on the AdvancedCanvas TacScreen. The relay itself works without them.");
            RWRDatalinkStrobeOpacity = Bind(c, SectionMap, "RWRDatalinkStrobeOpacity", 0.35f,
                "Opacity (0.01-1) of datalink strobes.");
            EnableMapDatalinkMissiles = Bind(c, SectionMap, "EnableMapDatalinkMissiles", false,
                "Show hostile missiles that your faction's radars see (relayed over the datalink, up to 35 km) and missiles your " +
                "aircraft warns of, on the map and the minimap: a diamond at the reported position and a 10 s velocity line. " +
                "Cyan: no warning. Flashing red: on a collision course with your aircraft.");
            ShowMissileAimpointOnMap = Bind(c, SectionMap, "ShowMissileAimpointOnMap", false,
                "Show missile aim points, CEP offsets and seeker baskets on the map.");
            MissileAimpointPlayerOnly = Bind(c, SectionMap, "MissileAimpointPlayerOnly", true,
                "With ShowMissileAimpointOnMap: only your own missiles. FALSE: all missiles of your faction.");
            MinimapZoom = Bind(c, SectionMap, "MinimapZoom", 1.0f,
                "Cockpit minimap scale relative to vanilla (0.25-8): above 1 zooms in, below 1 zooms out. Changed in game by MinimapZoomInKey / MinimapZoomOutKey.");
            MinimapZoomInKey = Bind(c, SectionMap, "MinimapZoomInKey", KeyCode.RightBracket,
                "Hotkey that zooms the minimap in (x1.25 per press, saved to MinimapZoom).");
            MinimapZoomOutKey = Bind(c, SectionMap, "MinimapZoomOutKey", KeyCode.LeftBracket,
                "Hotkey that zooms the minimap out (x1.25 per press, saved to MinimapZoom).");
            MinimapLookAhead_m = Bind(c, SectionMap, "MinimapLookAhead_m", 0.0f,
                "Distance (m) ahead of the aircraft the minimap is centered on: 0 puts the aircraft in the center (vanilla 4000, centered on the camera).");
        }

        private static void BindCockpitTacScreen(ConfigFile c)
        {
            TacScreenDisplayPreset = Bind(c, SectionTacScreen, "TacScreenDisplayPreset", TacScreenPreset.PortalMFD,
                "'AdvancedCanvas': vector display with velocity leaders and a data block of the selected target. 'NativeEnhanced': vanilla " +
                "MFD with threat ping colours. 'PortalMFD': portal display with two halves (or one slot on each cockpit screen, two to four); each half shows one page (TSD, RADAR, RWR, " +
                "EOTS, SMS, NAV, HSI). PortalMFDLeftPageKey, PortalMFDRightPageKey, PortalMFDCenterPageKey and PortalMFDLowerPageKey cycle the pages; " +
                "with PortalMFDRangeModifierKey held they cycle the range. " +
                "A change applies at once, also in flight.");
            CockpitAttitudeDisplay = Bind(c, SectionTacScreen, "CockpitAttitudeDisplay", true,
                "TRUE: the small cockpit flight instrument screen shows an attitude display (sky and ground, pitch ladder, heading, speed, radar altitude). " +
                "FALSE: the vanilla screen with AOA and VSI scales. A change applies at once, also in flight.");
            CockpitDisplayPage = Bind(c, SectionTacScreen, "CockpitDisplayPage", CockpitPage.Attitude,
                "Page of the small cockpit flight instrument screen with CockpitAttitudeDisplay. 'Attitude': attitude display. 'Datalink': list of the nearest friendly " +
                "datalink nodes with their distance, and the counts NODE (friendly nodes), TX (hostile contacts of your own sensors) and RX (located contacts from the network). Changed in game by CockpitDisplayPageKey.");
            CockpitDisplayPageKey = Bind(c, SectionTacScreen, "CockpitDisplayPageKey", KeyCode.RightShift,
                "Hotkey that changes CockpitDisplayPage (saved to the config). A modifier key such as RightShift acts on a tap of " +
                "0.5 s or less with no other key.");
            TacScreenThreatDisplay = Bind(c, SectionTacScreen, "TacScreenThreatDisplay", TacScreenThreatDisplayMode.EmScanRing,
                "RWR threats on the TacScreen. 'EmScanRing': EM scan ring, received radar and jammer energy by bearing " +
                "(yellow middle circle = search, track and noise jamming; orange outer circle = SARH missile guidance; red inner circle = " +
                "active radar seeker); the bumps show no range. 'Cones': RWR strobes, length by received signal strength. 'Both' or 'None'. " +
                "The PortalMFD TSD page draws only the ring ('EmScanRing' or 'Both'). Datalink strobes have their own setting.");
            RWRStrobeCones = Bind(c, SectionTacScreen, "RWRStrobeCones", true,
                "AdvancedCanvas with 'Cones' or 'Both': draw RWR strobes as cones of the angles below. FALSE: thin lines.");
            TacScreenEmScanRingRange_m = Bind(c, SectionTacScreen, "TacScreenEmScanRingRange_m", 25000.0f,
                "Range (m) on the TacScreen scale at which the yellow EM scan circle is drawn; kept between 10% and 75% of the scope radius.");
            TacScreenEmScanRingSpacing = Bind(c, SectionTacScreen, "TacScreenEmScanRingSpacing", 0.02f,
                "Distance of the orange (outside) and red (inside) EM scan circles from the yellow one, as a fraction of the scope radius.");
            TacScreenEmScanRingBumpHeight = Bind(c, SectionTacScreen, "TacScreenEmScanRingBumpHeight", 0.5f,
                "Outward offset of the strongest signal on the EM scan ring, as a fraction of the scope radius.");
            TacScreenEmScanRingNoise = Bind(c, SectionTacScreen, "TacScreenEmScanRingNoise", 0.5f,
                "Strength of the random receiver noise twitches on the EM scan ring (0 = off).");
            TacScreenEmScanRingThickness_px = Bind(c, SectionTacScreen, "TacScreenEmScanRingThickness_px", 0.5f,
                "Line thickness (px, 0.5-6) of the EM scan circles.");
            RWRSearchStrobeAngle_deg = Bind(c, SectionTacScreen, "RWRSearchStrobeAngle_deg", 20.0f,
                "Full cone angle (deg, 1-90) of search strobes (yellow) on the AdvancedCanvas TacScreen; also used for datalink strobes. " +
                "A strobe of the own RWR is never narrower than the receiver's bearing error.");
            RWRTrackStrobeAngle_deg = Bind(c, SectionTacScreen, "RWRTrackStrobeAngle_deg", 12.0f,
                "Full cone angle (deg, 1-90) of tracking strobes (orange) on the AdvancedCanvas TacScreen. Never narrower than the receiver's bearing error.");
            RWRMissileStrobeAngle_deg = Bind(c, SectionTacScreen, "RWRMissileStrobeAngle_deg", 7.0f,
                "Full cone angle (deg, 1-90) of missile guidance strobes (red) on the AdvancedCanvas TacScreen. Never narrower than the receiver's bearing error.");
            DatalinkStrobeLengthRatio = Bind(c, SectionTacScreen, "DatalinkStrobeLengthRatio", 0.85f,
                "Datalink strobes on the AdvancedCanvas TacScreen (EnableDatalinkStrobes) extend to this fraction (0.05-2) of the reported " +
                "distance. RWR strobes use the signal strength.");
            RadarVelocityVectorScale = Bind(c, SectionTacScreen, "RadarVelocityVectorScale", 1.0f,
                "Length multiplier (minimum 0.1) of the target velocity leader lines on the AdvancedCanvas TacScreen.");
            TargetCamMaxZoom = Bind(c, SectionTacScreen, "TargetCamMaxZoom", 15.0f,
                "Maximum magnification of the target camera on the TacScreen (1-40; vanilla 40).");
            EnableTargetCamIdentDegradation = Bind(c, SectionTacScreen, "EnableTargetCamIdentDegradation", true,
                "Target camera info on the TacScreen follows the faction's tracking quality Q, with the ident tiers (IdentMidQuality, IdentHighQuality). " +
                "Low: HMD label (AIR? / GRND? / SHIP?) with the Q grade, range to the nearest 10 km, no grid, heading, altitude or speed. " +
                "Mid: class label, range to the nearest 2 km, heading to 45 deg, altitude and relative altitude to 1000 m (5000 ft), speed to 100 km/h (50 kt); no grid and no closure speed. " +
                "High: vanilla values, full unit name with the Q grade and pilot name. Untracked units stay vanilla. " +
                "The map target marker, the map tooltip and the TGT page rows use the same tiers; below High the tooltip shows no range circles and the TGT row no grid.");
            PortalMFDLeftPageKey = Bind(c, SectionTacScreen, "PortalMFDLeftPageKey", KeyCode.Semicolon,
                "PortalMFD: hotkey that shows the next page on the left half (TSD, RADAR, RWR, EOTS, NAV; the pages on the other halves are skipped). " +
                "With PortalMFDRangeModifierKey held: the next range of the page (TSD, NAV, RADAR), the shortest after the longest. Ignored while typing in a text field.");
            PortalMFDRightPageKey = Bind(c, SectionTacScreen, "PortalMFDRightPageKey", KeyCode.Quote,
                "PortalMFD: the same as PortalMFDLeftPageKey for the right half.");
            PortalMFDLeftPage = Bind(c, SectionTacScreen, "PortalMFDLeftPage", PortalMFDPage.TSD,
                "PortalMFD: page on the left half at spawn. A change in flight shows the page at once.");
            PortalMFDRightPage = Bind(c, SectionTacScreen, "PortalMFDRightPage", PortalMFDPage.RWR,
                "PortalMFD: page on the right half at spawn. A change in flight shows the page at once. When it equals the left page, " +
                "the right half shows TSD (or RADAR when the left page is TSD).");
            PortalMFDCenterPageKey = Bind(c, SectionTacScreen, "PortalMFDCenterPageKey", KeyCode.Slash,
                "PortalMFD: the same as PortalMFDLeftPageKey for the centre screen. Only cockpits with a centre portal screen.");
            PortalMFDCenterPage = Bind(c, SectionTacScreen, "PortalMFDCenterPage", PortalMFDPage.RADAR,
                "PortalMFD: page on the centre screen at spawn (only cockpits with a centre portal screen). A change in flight shows the page at once. " +
                "When the left or right half shows it, the centre screen shows the first free page of TSD, RADAR, RWR, EOTS, NAV.");
            PortalMFDLowerPageKey = Bind(c, SectionTacScreen, "PortalMFDLowerPageKey", KeyCode.Period,
                "PortalMFD: the same as PortalMFDLeftPageKey for the lower centre screen. Only cockpits with a lower centre portal screen.");
            PortalMFDLowerPage = Bind(c, SectionTacScreen, "PortalMFDLowerPage", PortalMFDPage.NAV,
                "PortalMFD: page on the lower centre screen at spawn (only cockpits with a lower centre portal screen). A change in flight shows " +
                "the page at once. When an other screen shows it, the lower centre screen shows the first free page of TSD, RADAR, RWR, EOTS, NAV.");
            PortalMFDRangeModifierKey = Bind(c, SectionTacScreen, "PortalMFDRangeModifierKey", KeyCode.LeftShift,
                "PortalMFD: hold this key and push a page key to change the range of that page instead of the page. " +
                "None = the page keys change only the page.");
            PortalMFDAutoEots = Bind(c, SectionTacScreen, "PortalMFDAutoEots", true,
                "PortalMFD: when the target camera or the landing camera comes on and no screen shows EOTS, the EOTS page comes on: on the screen " +
                "of the vanilla target camera (cockpits with a portal slot on each screen), else on the right half. When the camera goes off, " +
                "the screen shows its previous page again (the next free page if an other screen shows it now).");
            PortalMFDTsdRange_km = Bind(c, SectionTacScreen, "PortalMFDTsdRange_km", 40.0f,
                "PortalMFD: range (km, 5-80) of the TSD page, from the aircraft to the outer ring. PortalMFDRangeModifierKey + the page key steps through 5, 10, 20, 40, 80.");
            PortalMFDTsdTerrain = Bind(c, SectionTacScreen, "PortalMFDTsdTerrain", true,
                "PortalMFD: show a faint emerald terrain relief map inside the TSD scope.");
            PortalMFDNavRange_km = Bind(c, SectionTacScreen, "PortalMFDNavRange_km", 80.0f,
                "PortalMFD: range (km, 5-80) of the NAV page, from the aircraft to the outer ring. PortalMFDRangeModifierKey + the page key steps through 5, 10, 20, 40, 80.");
            PortalMFDRenderScale = c.Bind(SectionTacScreen, "PortalMFDRenderScale", 2f, new ConfigDescription(
                "PortalMFD: resolution of the cockpit screen texture, times the vanilla 1024 x 512 (1, 1.5 or 2). " +
                "A larger texture of a modded cockpit keeps its size if it is already at this resolution or above. " +
                "A cockpit with a very small screen slot gets a larger texture, up to 4096 px wide. " +
                "Higher values give sharper text and lines; the texture also gets mipmaps, so it does not shimmer at an angle. " +
                "A change applies at once.", new AcceptableValueList<float>(1f, 1.5f, 2f)));
            PortalUncertaintyRingScale = Bind(c, SectionTacScreen, "PortalUncertaintyRingScale", 0.30f,
                "PortalMFD TSD / NAV: radius of the uncertainty ring of a hostile track in memory, as a fraction (0.2-3) of the track's CEP " +
                "(larger for weak RWR signals). The ring shrinks while Q fills.");
        }

        private static void BindHmdThermalWindow(ConfigFile c)
        {
            EnableHMDThermalWindow = Bind(c, SectionThermal, "EnableHMDThermalWindow", true,
                "Thermal window on the HMD: an IR image of the view in front of your head, through the airframe. " +
                "Only on aircraft with a target camera, only in the cockpit view. HUD and HMD symbols stay on top of it.");
            HMDThermalWindowKey = Bind(c, SectionThermal, "HMDThermalWindowKey", KeyCode.B,
                "Hotkey that opens and closes the HMD thermal window. It opens only while the window can show.");
            HMDThermalZoomKey = Bind(c, SectionThermal, "HMDThermalZoomKey", KeyCode.V,
                "Hotkey that cycles the zoom of the HMD thermal window through the levels of HMDThermalZoomLevels.");
            HMDThermalZoomLevels = Bind(c, SectionThermal, "HMDThermalZoomLevels", "1, 5, 10",
                "Zoom levels of the HMD thermal window, cycled by HMDThermalZoomKey, comma separated (for example 1, 5, 20 or 1, 3, 10). " +
                "Each 1-20; up to 3 levels, extra ones are ignored. The window opens at the first level.");
            HMDThermalWindowSize = Bind(c, SectionThermal, "HMDThermalWindowSize", 0.417f,
                "Height of the window as a fraction of the screen height (0.1-1). 0.417 = 450 px at 1080p.");
            HMDThermalWindowAspect = Bind(c, SectionThermal, "HMDThermalWindowAspect", 1.444f,
                "Width of the window divided by its height (0.5-3). 1.444 = 650 x 450.");
            HMDThermalWindowOffsetY = Bind(c, SectionThermal, "HMDThermalWindowOffsetY", 0.0f,
                "Vertical position of the window center from the screen center, as a fraction of the screen height (negative = down).");
            HMDThermalWindowOpacity = Bind(c, SectionThermal, "HMDThermalWindowOpacity", 0.35f,
                "Opacity of the thermal window (0-1). Hot spots fade with it.");
            HMDThermalResolutionScale = Bind(c, SectionThermal, "HMDThermalResolutionScale", 0.85f,
                "Render resolution of the window relative to its size on the screen (0.25-1). Lower values cost less GPU time.");
            HMDThermalLodBias = Bind(c, SectionThermal, "HMDThermalLodBias", 0.5f,
                "Level of detail of the thermal image as a fraction of the game's LOD bias (0.1-1), times the zoom. Lower values draw " +
                "simpler models in the window and cost less CPU time.");
            HMDThermalNearClip_m = Bind(c, SectionThermal, "HMDThermalNearClip_m", 25.0f,
                "Distance (m, minimum 0.3) from the eye at which the thermal image starts. Everything nearer (your own airframe) is not shown.");
            HMDThermalMaxRange_m = Bind(c, SectionThermal, "HMDThermalMaxRange_m", 15000.0f,
                "Maximum range (m) at 1x zoom at which engines, rocket motors and flares show as hot spots in the window; it grows with the zoom.");
            HMDThermalContrast = Bind(c, SectionThermal, "HMDThermalContrast", 20.0f,
                "Contrast of the thermal image (-100 to 100; the vanilla target camera IR mode uses 1).");
            HMDThermalHotSpotScale = Bind(c, SectionThermal, "HMDThermalHotSpotScale", 1.0f,
                "Size multiplier of the hot spots (0 = no hot spots).");
            HMDThermalIrstEnabled = Bind(c, SectionThermal, "HMDThermalIrstEnabled", true,
                "Passive IR search and track in the thermal window. A hostile aircraft engine, ground vehicle or ship in the window gives a bearing without " +
                "range to the passive track of your faction, the same as an RWR bearing. A green bracket marks the source.");
            HMDThermalIrstRange_m = Bind(c, SectionThermal, "HMDThermalIrstRange_m", 15000.0f,
                "IRST range (m) on a source of IR intensity 1 at 1x zoom. The range is this x sqrt(intensity) x zoom ^ " +
                "HMDThermalIrstZoomExponent, so a hot engine gives a bearing from farther than an engine at low power.");
            HMDThermalIrstZoomExponent = Bind(c, SectionThermal, "HMDThermalIrstZoomExponent", 0.5f,
                "Range increase from the zoom: range x zoom ^ this value. 0.5 = 3.16 x the range at 10x, 0 = no increase.");
            HMDThermalIrstBearingError_deg = Bind(c, SectionThermal, "HMDThermalIrstBearingError_deg", 1.0f,
                "1-sigma IRST bearing error (degrees) at 1x zoom. The error is this value divided by the zoom.");
            HMDThermalGroundTargets = Bind(c, SectionThermal, "HMDThermalGroundTargets", true,
                "Ground vehicles and ships show as hot spots in the thermal window, and hostile ones give IRST bearings. Buildings do not.");
            HMDThermalGroundHeat = Bind(c, SectionThermal, "HMDThermalGroundHeat", 0.6f,
                "IR intensity (0-2) of a moving ground vehicle. A stationary vehicle (engine at idle) has half of it.");
            HMDThermalShipHeat = Bind(c, SectionThermal, "HMDThermalShipHeat", 1.0f,
                "IR intensity (0-2) of a ship.");
        }

        private static void BindHmdPortalPages(ConfigFile c)
        {
            EnableHMDPortalPages = Bind(c, SectionHmdPortal, "EnableHMDPortalPages", false,
                "PortalMFD: show copies of the cockpit portal screens on the HMD, for small screens and low resolutions. " +
                "Each window shows the page of one cockpit slot; the page keys change the cockpit and the HMD together. " +
                "Only in the cockpit view, only with TacScreenDisplayPreset 'PortalMFD'. HUD and HMD symbols stay on top.");
            HMDPortalPagesKey = Bind(c, SectionHmdPortal, "HMDPortalPagesKey", KeyCode.None,
                "Hotkey that shows and hides the HMD portal windows. None = the windows show while EnableHMDPortalPages is on.");
            HMDPortalPagesOpacity = Bind(c, SectionHmdPortal, "HMDPortalPagesOpacity", 0.85f,
                "Opacity of the HMD portal windows (0-1).");
            HMDPortalPagesAspect = Bind(c, SectionHmdPortal, "HMDPortalPagesAspect", 1.41f,
                "Width of each HMD portal window divided by its height (1.0-2.5). All aircraft get the same window shape; " +
                "the page is drawn again for this shape.");
            float[] x = { 0.14f, 0.86f, 0.14f, 0.86f };
            float[] y = { 0.25f, 0.25f, 0.65f, 0.65f };
            HMDPortalSlot[] slot = { HMDPortalSlot.Left, HMDPortalSlot.Right, HMDPortalSlot.None, HMDPortalSlot.None };
            for (int i = 0; i < HMDPortalWindowCount; i++)
            {
                string name = "HMDPortalPage" + (i + 1);
                HMDPortalPageSlot[i] = Bind(c, SectionHmdPortal, name + "Slot", slot[i],
                    "Cockpit slot that window " + (i + 1) + " shows: Left, Right, Center, Lower. None = no window. " +
                    "A window of a slot that the aircraft does not have stays hidden.");
                HMDPortalPageX[i] = Bind(c, SectionHmdPortal, name + "X", x[i],
                    "Horizontal position of the center of window " + (i + 1) + " as a fraction of the screen width (0 = left edge, 1 = right edge).");
                HMDPortalPageY[i] = Bind(c, SectionHmdPortal, name + "Y", y[i],
                    "Vertical position of the center of window " + (i + 1) + " as a fraction of the screen height (0 = bottom edge, 1 = top edge).");
                HMDPortalPageSize[i] = Bind(c, SectionHmdPortal, name + "Size", 0.35f,
                    "Height of window " + (i + 1) + " as a fraction of the screen height (0.05-1). The width is HMDPortalPagesAspect times the height.");
            }
        }
    }
}
