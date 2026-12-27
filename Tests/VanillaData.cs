using System.Collections.Generic;

namespace CnoEvil.Tests
{
    /// <summary>
    /// Serialized values of game 0.35.4 for the tests, from Tools/extract_game_data.py. Units: m, s, deg, m2.
    /// </summary>
    internal static class VanillaData
    {
        public sealed class Arh
        {
            public float RadarSize, MaxRange, MinSignal, TerminalRange, MaxTrackingAngle, MinReacquireRange, LockPerseverance, HomingLockDelay, JamTolerance;
            public bool HomeOnJam;
        }

        public sealed class Sarh
        {
            public float RadarSize, SeekerAngle, LockPersistence, JamTolerance;
        }

        public sealed class RadarData
        {
            public float MaxRange, MinSignal, ConeDeg;
        }

        /// <summary>ARH missiles by jsonKey.</summary>
        public static readonly Dictionary<string, Arh> ArhMissiles = new Dictionary<string, Arh>
        {
            { "AAM2", new Arh { RadarSize = 0.01f, MaxRange = 15000.0f, MinSignal = 0.5f, TerminalRange = 12000.0f, MaxTrackingAngle = 60.0f,
                MinReacquireRange = 250.0f, LockPerseverance = 3.0f, HomingLockDelay = 0.5f, JamTolerance = 0.85f, HomeOnJam = false } },
            { "AAM4", new Arh { RadarSize = 0.01f, MaxRange = 15000.0f, MinSignal = 0.5f, TerminalRange = 12000.0f, MaxTrackingAngle = 45.0f,
                MinReacquireRange = 500.0f, LockPerseverance = 4.0f, HomingLockDelay = 2.0f, JamTolerance = 0.8f, HomeOnJam = true } },
            { "ARH1", new Arh { RadarSize = 0.05f, MaxRange = 15000.0f, MinSignal = 0.5f, TerminalRange = 12000.0f, MaxTrackingAngle = 50.0f,
                MinReacquireRange = 500.0f, LockPerseverance = 2.0f, HomingLockDelay = 1.0f, JamTolerance = 0.8f, HomeOnJam = false } },
        };

        /// <summary>SARH missiles by jsonKey.</summary>
        public static readonly Dictionary<string, Sarh> SarhMissiles = new Dictionary<string, Sarh>
        {
            { "SAM_Radar1", new Sarh { RadarSize = 0.05f, SeekerAngle = 45.0f, LockPersistence = 2.0f, JamTolerance = 0.7f } },
            { "SAM_Radar2", new Sarh { RadarSize = 0.1f, SeekerAngle = 45.0f, LockPersistence = 3.0f, JamTolerance = 0.7f } },
        };

        /// <summary>Radars by the jsonKey of the unit; the two radar mounts by prefab name.</summary>
        public static readonly Dictionary<string, RadarData> Radars = new Dictionary<string, RadarData>
        {
            { "radarStation1", new RadarData { MaxRange = 50000.0f, MinSignal = 0.5f, ConeDeg = 360.0f } },
            { "Radar_CJ1", new RadarData { MaxRange = 150000.0f, MinSignal = 0.5f, ConeDeg = 180.0f } },
            { "Radome1", new RadarData { MaxRange = 100000.0f, MinSignal = 0.5f, ConeDeg = 180.0f } },
            { "AssaultCarrier1", new RadarData { MaxRange = 50000.0f, MinSignal = 0.5f, ConeDeg = 360.0f } },
            { "Corvette1", new RadarData { MaxRange = 25000.0f, MinSignal = 0.5f, ConeDeg = 360.0f } },
            { "Darkreach", new RadarData { MaxRange = 50000.0f, MinSignal = 0.5f, ConeDeg = 60.0f } },
            { "Destroyer1", new RadarData { MaxRange = 60000.0f, MinSignal = 0.5f, ConeDeg = 360.0f } },
            { "EW1", new RadarData { MaxRange = 50000.0f, MinSignal = 0.5f, ConeDeg = 60.0f } },
            { "FastBomber1", new RadarData { MaxRange = 50000.0f, MinSignal = 0.5f, ConeDeg = 60.0f } },
            { "Fighter1", new RadarData { MaxRange = 40000.0f, MinSignal = 0.5f, ConeDeg = 30.0f } },
            { "FleetCarrier1", new RadarData { MaxRange = 50000.0f, MinSignal = 0.5f, ConeDeg = 360.0f } },
            { "Frigate1", new RadarData { MaxRange = 60000.0f, MinSignal = 0.5f, ConeDeg = 360.0f } },
            { "HLT-R", new RadarData { MaxRange = 50000.0f, MinSignal = 0.5f, ConeDeg = 360.0f } },
            { "Multirole1", new RadarData { MaxRange = 50000.0f, MinSignal = 0.5f, ConeDeg = 30.0f } },
            { "RadarContainer1", new RadarData { MaxRange = 17000.0f, MinSignal = 0.5f, ConeDeg = 360.0f } },
            { "RadarSAM1", new RadarData { MaxRange = 25000.0f, MinSignal = 0.5f, ConeDeg = 360.0f } },
            { "SmallCarrier1", new RadarData { MaxRange = 25000.0f, MinSignal = 0.5f, ConeDeg = 360.0f } },
            { "SmallFighter1", new RadarData { MaxRange = 50000.0f, MinSignal = 0.5f, ConeDeg = 30.0f } },
            { "Truck2-R", new RadarData { MaxRange = 50000.0f, MinSignal = 0.5f, ConeDeg = 360.0f } },
            { "VTOLTrainer1", new RadarData { MaxRange = 35000.0f, MinSignal = 0.7f, ConeDeg = 30.0f } },
        };

        /// <summary>UnitDefinition.radarSize of the aircraft by jsonKey.</summary>
        public static readonly Dictionary<string, float> AircraftRadarSize = new Dictionary<string, float>
        {
            { "AttackHelo1", 0.02f },
            { "CAS1", 0.6f },
            { "CargoJet1", 20.0f },
            { "COIN", 0.5f },
            { "Darkreach", 0.01f },
            { "EW1", 0.006f },
            { "FastBomber1", 0.0025f },
            { "Multirole1", 0.0015f },
            { "QuadVTOL1", 3.0f },
            { "Fighter1", 0.08f },
            { "SmallFighter1", 0.001f },
            { "trainer", 0.12f },
            { "UCAV1", 0.001f },
            { "UFO", 0.08f },
            { "UtilityHelo1", 0.03f },
            { "VTOLTrainer1", 0.12f },
        };

        /// <summary>UnitDefinition.radarSize of the munitions by jsonKey.</summary>
        public static readonly Dictionary<string, float> MunitionRadarSize = new Dictionary<string, float>
        {
            { "AAM2", 0.01f },
            { "AAM4", 0.01f },
            { "ARH1", 0.05f },
            { "ARM1", 0.02f },
            { "ARM2", 0.05f },
            { "ballisticMissile1", 0.1f },
            { "ballisticMissile1_tacNuke", 0.1f },
            { "AAM1", 0.01f },
            { "AAM3", 0.01f },
            { "SAM_IR1", 0.01f },
            { "Rocket_MLRS1", 0.01f },
            { "Shell_155mm_guided", 0.01f },
            { "Rocket1", 0.01f },
            { "Rocket2", 0.01f },
            { "AGM1", 0.02f },
            { "AGM2", 0.02f },
            { "AGM_heavy", 0.05f },
            { "AGM_scanner1", 0.02f },
            { "AIR-2_Genie", 0.25f },
            { "AShM3", 0.07f },
            { "bomb_250_glide", 0.1f },
            { "bomb_500_glide", 0.001f },
            { "bomb_glide1", 0.001f },
            { "Missile_G2G", 0.02f },
            { "missile_ufo", 1.0f },
            { "submunition1", 0.005f },
            { "bomb500", 0.15f },
            { "bomb_125_1", 0.05f },
            { "bomb_125_HD", 0.05f },
            { "bomb_250_1", 0.1f },
            { "bomb_cluster_1", 0.15f },
            { "bomb_demolition", 1.0f },
            { "bomb_penetrator1", 0.2f },
            { "bomb_ufo", 1.0f },
            { "nuclearBomb1", 0.2f },
            { "nuclearBomb1_strategic", 0.2f },
            { "AShM1", 0.005f },
            { "AShM2", 0.008f },
            { "CruiseMissile1", 0.005f },
            { "CruiseMissile20kt", 0.005f },
            { "Shell_127mm_guided", 0.01f },
            { "Shell_76mm_guided", 0.01f },
            { "SAM_Radar1", 0.05f },
            { "SAM_Radar2", 0.1f },
        };

        /// <summary>A unit definition: class name without "Definition", radarSize and the size in m.</summary>
        public sealed class UnitSize
        {
            public string Kind, Name;
            public float RadarSize, Length, Width, Height;
        }

        /// <summary>All unit definitions except munitions and scenery, by jsonKey.</summary>
        public static readonly Dictionary<string, UnitSize> Units = new Dictionary<string, UnitSize>
        {
            { "AttackHelo1", new UnitSize { Kind = "Aircraft", Name = "SAH-46 Chicane", RadarSize = 0.02f, Length = 16.6f, Width = 7.4f, Height = 4.1f } },
            { "CAS1", new UnitSize { Kind = "Aircraft", Name = "A-19 Brawler", RadarSize = 0.6f, Length = 18.0f, Width = 19.0f, Height = 3.5f } },
            { "CargoJet1", new UnitSize { Kind = "Aircraft", Name = "C-75 Mercator", RadarSize = 20.0f, Length = 51.3f, Width = 75.0f, Height = 13.8f } },
            { "COIN", new UnitSize { Kind = "Aircraft", Name = "CI-22 Cricket", RadarSize = 0.5f, Length = 10.4f, Width = 11.6f, Height = 3.4f } },
            { "Darkreach", new UnitSize { Kind = "Aircraft", Name = "SFB-81 Darkreach", RadarSize = 0.01f, Length = 27.4f, Width = 36.5f, Height = 3.95f } },
            { "EW1", new UnitSize { Kind = "Aircraft", Name = "EW-25 Medusa", RadarSize = 0.006f, Length = 19.2f, Width = 18.1f, Height = 4.5f } },
            { "FastBomber1", new UnitSize { Kind = "Aircraft", Name = "Alkyon AB-4", RadarSize = 0.0025f, Length = 24.9f, Width = 31.6f, Height = 4.38f } },
            { "Multirole1", new UnitSize { Kind = "Aircraft", Name = "KR-67 Ifrit", RadarSize = 0.0015f, Length = 19.0f, Width = 14.3f, Height = 4.6f } },
            { "QuadVTOL1", new UnitSize { Kind = "Aircraft", Name = "VL-49 Tarantula", RadarSize = 3.0f, Length = 28.5f, Width = 22.7f, Height = 6.1f } },
            { "Fighter1", new UnitSize { Kind = "Aircraft", Name = "FS-12 Revoker", RadarSize = 0.08f, Length = 15.8f, Width = 11.0f, Height = 5.2f } },
            { "SmallFighter1", new UnitSize { Kind = "Aircraft", Name = "FS-20 Vortex", RadarSize = 0.001f, Length = 14.1f, Width = 9.3f, Height = 3.1f } },
            { "trainer", new UnitSize { Kind = "Aircraft", Name = "T/A-30 Compass", RadarSize = 0.12f, Length = 13.2f, Width = 12.1f, Height = 3.3f } },
            { "UCAV1", new UnitSize { Kind = "Aircraft", Name = "Q-4D Hammerhead", RadarSize = 0.001f, Length = 9.0f, Width = 6.0f, Height = 1.5f } },
            { "UFO", new UnitSize { Kind = "Aircraft", Name = "???", RadarSize = 0.08f, Length = 13.6f, Width = 13.6f, Height = 3.5f } },
            { "UtilityHelo1", new UnitSize { Kind = "Aircraft", Name = "UH-90 Ibis", RadarSize = 0.03f, Length = 14.16f, Width = 6.36f, Height = 4.62f } },
            { "VTOLTrainer1", new UnitSize { Kind = "Aircraft", Name = "VT-7 Vagrant", RadarSize = 0.12f, Length = 13.4f, Width = 9.8f, Height = 3.85f } },
            { "Frigate1", new UnitSize { Kind = "Ship", Name = "Argus Class Frigate", RadarSize = 1.0f, Length = 112.0f, Width = 15.0f, Height = 38.0f } },
            { "AssaultCarrier1", new UnitSize { Kind = "Ship", Name = "Annex Class Carrier", RadarSize = 1.0f, Length = 242.0f, Width = 40.0f, Height = 50.0f } },
            { "Corvette1", new UnitSize { Kind = "Ship", Name = "Shard Class Corvette", RadarSize = 1.0f, Length = 76.2f, Width = 10.5f, Height = 13.8f } },
            { "Destroyer1", new UnitSize { Kind = "Ship", Name = "Dynamo Class Destroyer", RadarSize = 1.0f, Length = 162.0f, Width = 22.0f, Height = 32.0f } },
            { "FleetCarrier1", new UnitSize { Kind = "Ship", Name = "Hyperion Class Carrier", RadarSize = 1.0f, Length = 267.0f, Width = 64.0f, Height = 48.0f } },
            { "LandingCraft1", new UnitSize { Kind = "Ship", Name = "OTB-31 landing craft", RadarSize = 1.0f, Length = 26.1f, Width = 13.9f, Height = 7.5f } },
            { "PatrolBoat1", new UnitSize { Kind = "Ship", Name = "Surf Class Patrol Boat", RadarSize = 1.0f, Length = 30.0f, Width = 8.0f, Height = 9.2f } },
            { "SmallCarrier1", new UnitSize { Kind = "Ship", Name = "Cursor Class LFD", RadarSize = 1.0f, Length = 96.0f, Width = 36.0f, Height = 28.0f } },
            { "6x6_1_AA", new UnitSize { Kind = "Vehicle", Name = "AFV6 AA", RadarSize = 1.0f, Length = 7.2f, Width = 3.1f, Height = 2.5f } },
            { "6x6_1_APC", new UnitSize { Kind = "Vehicle", Name = "AFV6 APC", RadarSize = 1.0f, Length = 7.2f, Width = 3.1f, Height = 2.5f } },
            { "6x6_1_AT", new UnitSize { Kind = "Vehicle", Name = "AFV6 AT", RadarSize = 1.0f, Length = 7.2f, Width = 3.1f, Height = 2.5f } },
            { "6x6_1_IFV", new UnitSize { Kind = "Vehicle", Name = "AFV6 IFV", RadarSize = 1.0f, Length = 7.2f, Width = 3.1f, Height = 2.5f } },
            { "AFV8_APC", new UnitSize { Kind = "Vehicle", Name = "AFV8 APC", RadarSize = 1.0f, Length = 8.2f, Width = 3.1f, Height = 2.8f } },
            { "AFV8_IFV", new UnitSize { Kind = "Vehicle", Name = "AFV8 IFV", RadarSize = 1.0f, Length = 8.2f, Width = 3.1f, Height = 3.4f } },
            { "AFV8_SAM", new UnitSize { Kind = "Vehicle", Name = "AFV8 Mobile Air Defense", RadarSize = 1.0f, Length = 8.2f, Width = 3.1f, Height = 4.0f } },
            { "CRAMTrailer1", new UnitSize { Kind = "Vehicle", Name = "HLT-CRAM", RadarSize = 1.0f, Length = 10.5f, Width = 2.8f, Height = 5.0f } },
            { "HLT-E", new UnitSize { Kind = "Vehicle", Name = "HLT CEV", RadarSize = 1.0f, Length = 11.3639f, Width = 2.7f, Height = 3.0f } },
            { "HLT-FC", new UnitSize { Kind = "Vehicle", Name = "HLT Fire Control", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 4.1f } },
            { "HLT-FT", new UnitSize { Kind = "Vehicle", Name = "HLT Fuel Tanker", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.0f } },
            { "HLT-L", new UnitSize { Kind = "Vehicle", Name = "HLT Flatbed", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.0f } },
            { "HLT-M", new UnitSize { Kind = "Vehicle", Name = "HLT Munitions Truck", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 4.2f } },
            { "HLT-MART", new UnitSize { Kind = "Vehicle", Name = "HLT Mobile Artillery", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.0f } },
            { "HLT-R", new UnitSize { Kind = "Vehicle", Name = "HLT Radar Truck", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.99f } },
            { "HLT-T", new UnitSize { Kind = "Vehicle", Name = "HLT Tractor", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.0f } },
            { "HLT-TBM-N", new UnitSize { Kind = "Vehicle", Name = "HLT Nuclear TBM Launcher", RadarSize = 1.0f, Length = 10.5f, Width = 2.7f, Height = 3.0f } },
            { "HLT-TBM", new UnitSize { Kind = "Vehicle", Name = "HLT TBM Launcher", RadarSize = 1.0f, Length = 10.5f, Width = 2.7f, Height = 3.0f } },
            { "LCV45", new UnitSize { Kind = "Vehicle", Name = "LCV45 Recon Truck", RadarSize = 1.0f, Length = 6.6f, Width = 2.5f, Height = 3.6f } },
            { "LaserTrailer1", new UnitSize { Kind = "Vehicle", Name = "HLT-HEL", RadarSize = 1.0f, Length = 10.5f, Width = 2.8f, Height = 7.9f } },
            { "LightTruck1_AA", new UnitSize { Kind = "Vehicle", Name = "LCV25 AA", RadarSize = 1.0f, Length = 5.5f, Width = 2.4f, Height = 2.6f } },
            { "LightTruck1_AT", new UnitSize { Kind = "Vehicle", Name = "LCV25 AT", RadarSize = 1.0f, Length = 5.5f, Width = 2.4f, Height = 2.6f } },
            { "Linebreaker_APC", new UnitSize { Kind = "Vehicle", Name = "Linebreaker APC", RadarSize = 1.0f, Length = 7.9f, Width = 3.9f, Height = 2.7f } },
            { "Linebreaker_IFV", new UnitSize { Kind = "Vehicle", Name = "Linebreaker IFV", RadarSize = 1.0f, Length = 7.9f, Width = 3.9f, Height = 3.3f } },
            { "Linebreaker_SAM", new UnitSize { Kind = "Vehicle", Name = "Linebreaker SAM", RadarSize = 1.0f, Length = 7.9f, Width = 3.9f, Height = 4.1f } },
            { "MBT", new UnitSize { Kind = "Vehicle", Name = "Type-12 MBT", RadarSize = 1.0f, Length = 8.2f, Width = 4.2f, Height = 2.8f } },
            { "MBT1", new UnitSize { Kind = "Vehicle", Name = "Spearhead MBT", RadarSize = 1.0f, Length = 8.5f, Width = 4.2f, Height = 3.2f } },
            { "RadarContainer1", new UnitSize { Kind = "Vehicle", Name = "Radar Container", RadarSize = 1.0f, Length = 4.8f, Width = 1.6f, Height = 1.6f } },
            { "RadarSAM1", new UnitSize { Kind = "Vehicle", Name = "T9K41 Boltstrike", RadarSize = 1.0f, Length = 8.6f, Width = 3.8f, Height = 4.2f } },
            { "SAMTrailer1", new UnitSize { Kind = "Vehicle", Name = "StratoLance R9 Launcher", RadarSize = 1.0f, Length = 10.5f, Width = 2.8f, Height = 7.9f } },
            { "SAMTurret1", new UnitSize { Kind = "Vehicle", Name = "Boltstrike RAM45 Launcher", RadarSize = 1.0f, Length = 4.8f, Width = 1.6f, Height = 1.6f } },
            { "SPAAG1", new UnitSize { Kind = "Vehicle", Name = "AeroSentry SPAAG", RadarSize = 1.0f, Length = 8.4f, Width = 3.6f, Height = 3.4f } },
            { "SPAAG2", new UnitSize { Kind = "Vehicle", Name = "FGA-57 Anvil", RadarSize = 1.0f, Length = 7.9f, Width = 3.9f, Height = 3.4f } },
            { "Truck2-CRAM", new UnitSize { Kind = "Vehicle", Name = "MSV CRAM", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 5.0f } },
            { "Truck2-FC", new UnitSize { Kind = "Vehicle", Name = "MSV Fire Control", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.4f } },
            { "Truck2-FT", new UnitSize { Kind = "Vehicle", Name = "MSV Fuel Tanker", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.4f } },
            { "Truck2-L", new UnitSize { Kind = "Vehicle", Name = "MSV Flatbed", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.4f } },
            { "Truck2-LADS", new UnitSize { Kind = "Vehicle", Name = "MSV LADS", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 4.1f } },
            { "Truck2-M", new UnitSize { Kind = "Vehicle", Name = "MSV Munitions", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.4f } },
            { "Truck2-MLRS", new UnitSize { Kind = "Vehicle", Name = "MSV MLRS", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.4f } },
            { "Truck2-MRAP", new UnitSize { Kind = "Vehicle", Name = "MSV MRAP", RadarSize = 1.0f, Length = 6.6f, Width = 2.6f, Height = 3.6f } },
            { "Truck2-R", new UnitSize { Kind = "Vehicle", Name = "MSV Radar", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 4.1f } },
            { "Truck2-RSAM", new UnitSize { Kind = "Vehicle", Name = "MSV R9 Stratolance Launcher", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.4f } },
            { "Truck2-T", new UnitSize { Kind = "Vehicle", Name = "MSV Tractor", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.4f } },
            { "Truck2-TBM-N", new UnitSize { Kind = "Vehicle", Name = "MSV Nuclear Ballistic Missile Launcher", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.4f } },
            { "Truck2-TBM", new UnitSize { Kind = "Vehicle", Name = "MSV Ballistic Missile Launcher", RadarSize = 1.0f, Length = 10.1f, Width = 2.7f, Height = 3.4f } },
            { "UGV1_grenade", new UnitSize { Kind = "Vehicle", Name = "Hexhound GMG", RadarSize = 1.0f, Length = 2.7f, Width = 1.6f, Height = 1.2f } },
            { "UGV1_SAM", new UnitSize { Kind = "Vehicle", Name = "Hexhound SAM", RadarSize = 1.0f, Length = 2.7f, Width = 1.6f, Height = 1.2f } },
            { "UGVDozer1", new UnitSize { Kind = "Vehicle", Name = "M12 Jackknife", RadarSize = 1.0f, Length = 4.2f, Width = 1.7f, Height = 1.65f } },
            { "Dam1", new UnitSize { Kind = "Building", Name = "Baftan Dam", RadarSize = 1.0f, Length = 137.0f, Width = 1050.0f, Height = 60.7f } },
            { "Emplacement1_23mm", new UnitSize { Kind = "Building", Name = "23mm AAA Emplacement", RadarSize = 1.0f, Length = 5.0f, Width = 5.0f, Height = 1.8f } },
            { "Emplacement1_ATGM", new UnitSize { Kind = "Building", Name = "AT-145 Emplacement", RadarSize = 1.0f, Length = 5.0f, Width = 5.0f, Height = 1.6f } },
            { "Emplacement1_MANPADS", new UnitSize { Kind = "Building", Name = "IRM-S1 Emplacement", RadarSize = 1.0f, Length = 5.0f, Width = 5.0f, Height = 1.8f } },
            { "Emplacement1_MG", new UnitSize { Kind = "Building", Name = "12.7mm MG Emplacement", RadarSize = 1.0f, Length = 5.0f, Width = 5.0f, Height = 1.6f } },
            { "enrichmentPlant1", new UnitSize { Kind = "Building", Name = "Enrichment Plant", RadarSize = 1.0f, Length = 197.0f, Width = 240.0f, Height = 55.0f } },
            { "orbitalRocket1", new UnitSize { Kind = "Building", Name = "Orbital Rocket", RadarSize = 1.0f, Length = 10.0f, Width = 10.0f, Height = 25.0f } },
            { "shelter1", new UnitSize { Kind = "Building", Name = "Hardened Aircraft Shelter", RadarSize = 1.0f, Length = 34.2f, Width = 33.2f, Height = 7.9f } },
            { "ammoDump", new UnitSize { Kind = "Building", Name = "Ammo Dump", RadarSize = 1.0f, Length = 11.3f, Width = 12.7f, Height = 2.7f } },
            { "ammunitionBunker", new UnitSize { Kind = "Building", Name = "Munitions Bunker", RadarSize = 1.0f, Length = 27.0f, Width = 20.0f, Height = 4.5f } },
            { "gabionBunker1", new UnitSize { Kind = "Building", Name = "Infantry Bunker", RadarSize = 1.0f, Length = 10.0f, Width = 10.0f, Height = 4.5f } },
            { "pillbox", new UnitSize { Kind = "Building", Name = "Pillbox", RadarSize = 1.0f, Length = 10.0f, Width = 10.0f, Height = 4.0f } },
            { "controlTower1", new UnitSize { Kind = "Building", Name = "Control Tower", RadarSize = 1.0f, Length = 20.9f, Width = 39.7f, Height = 46.2f } },
            { "factory_large", new UnitSize { Kind = "Building", Name = "Large Factory", RadarSize = 1.0f, Length = 137.0f, Width = 257.0f, Height = 60.9f } },
            { "factory_tall", new UnitSize { Kind = "Building", Name = "Vertical Factory", RadarSize = 1.0f, Length = 55.3f, Width = 111.0f, Height = 74.6f } },
            { "fuelTank1", new UnitSize { Kind = "Building", Name = "Fuel Depot", RadarSize = 1.0f, Length = 30.0f, Width = 30.0f, Height = 22.5f } },
            { "guardTower1", new UnitSize { Kind = "Building", Name = "Guard Tower", RadarSize = 1.0f, Length = 10.0f, Width = 10.0f, Height = 25.0f } },
            { "hangar_large1", new UnitSize { Kind = "Building", Name = "Large Aircraft Hangar", RadarSize = 1.0f, Length = 80.0f, Width = 120.0f, Height = 25.0f } },
            { "hangar_med", new UnitSize { Kind = "Building", Name = "Medium Aircraft Hangar", RadarSize = 1.0f, Length = 45.1f, Width = 79.9f, Height = 14.0f } },
            { "Helipad", new UnitSize { Kind = "Building", Name = "Helipad", RadarSize = 1.0f, Length = 40.0f, Width = 40.0f, Height = 3.0f } },
            { "radarStation1", new UnitSize { Kind = "Building", Name = "Radar Station", RadarSize = 1.0f, Length = 20.0f, Width = 25.8f, Height = 36.6f } },
            { "refinery_main", new UnitSize { Kind = "Building", Name = "Refinery Structure", RadarSize = 1.0f, Length = 150.0f, Width = 354.0f, Height = 120.0f } },
            { "storageTank", new UnitSize { Kind = "Building", Name = "Storage Tank", RadarSize = 1.0f, Length = 141.0f, Width = 141.0f, Height = 37.5f } },
            { "revetment1", new UnitSize { Kind = "Building", Name = "Aircraft Revetment", RadarSize = 1.0f, Length = 34.2f, Width = 33.2f, Height = 7.9f } },
            { "hangar_underground_med", new UnitSize { Kind = "Building", Name = "Medium Underground Hangar", RadarSize = 1.0f, Length = 100.0f, Width = 100.0f, Height = 100.0f } },
            { "hangar_underground_small", new UnitSize { Kind = "Building", Name = "Small Underground Hangar", RadarSize = 1.0f, Length = 100.0f, Width = 100.0f, Height = 100.0f } },
            { "VehicleDepot1", new UnitSize { Kind = "Building", Name = "Vehicle Depot", RadarSize = 1.0f, Length = 67.0f, Width = 67.0f, Height = 12.5f } },
            { "Palace1", new UnitSize { Kind = "Building", Name = "Palace", RadarSize = 1.0f, Length = 200.0f, Width = 300.0f, Height = 150.0f } },
            { "Habitat1_part1", new UnitSize { Kind = "Building", Name = "Borealis Habitat Wall", RadarSize = 1.0f, Length = 1000.0f, Width = 1000.0f, Height = 345.0f } },
            { "Habitat1_part2", new UnitSize { Kind = "Building", Name = "Habitat1", RadarSize = 1.0f, Length = 1000.0f, Width = 1000.0f, Height = 345.0f } },
            { "Habitat1_part3", new UnitSize { Kind = "Building", Name = "Borealis Habitat Entry", RadarSize = 1.0f, Length = 1000.0f, Width = 1000.0f, Height = 345.0f } },
            { "MunitionsContainer1", new UnitSize { Kind = "Unit", Name = "Munitions Container", RadarSize = 0.0f, Length = 6.0f, Width = 2.4f, Height = 2.6f } },
            { "NavalSupplyContainer1", new UnitSize { Kind = "Unit", Name = "Naval Container", RadarSize = 0.0f, Length = 6.0f, Width = 2.4f, Height = 2.6f } },
            { "FuelContainer1", new UnitSize { Kind = "Unit", Name = "Fuel Container 1500L", RadarSize = 0.0f, Length = 2.3f, Width = 1.25f, Height = 1.25f } },
            { "FuelContainer2", new UnitSize { Kind = "Unit", Name = "Fuel Container 6000L", RadarSize = 0.0f, Length = 5.2f, Width = 1.65f, Height = 1.65f } },
            { "FuelContainer3", new UnitSize { Kind = "Unit", Name = "Fuel Container 10000L", RadarSize = 0.0f, Length = 6.0f, Width = 2.4f, Height = 2.6f } },
            { "MunitionsPallet1", new UnitSize { Kind = "Unit", Name = "Munitions Pallet", RadarSize = 0.0f, Length = 5.2f, Width = 1.65f, Height = 1.65f } },
            { "MunitionsPallet2", new UnitSize { Kind = "Unit", Name = "Small Munitions Pallet", RadarSize = 0.0f, Length = 1.5f, Width = 1.5f, Height = 1.45f } },
            { "NavalPallet1", new UnitSize { Kind = "Unit", Name = "Naval Supply Pallet", RadarSize = 0.0f, Length = 5.2f, Width = 1.65f, Height = 1.65f } },
            { "pilotDismounted", new UnitSize { Kind = "Unit", Name = "Pilot", RadarSize = 0.0f, Length = 1.0f, Width = 1.0f, Height = 1.8f } },
        };
    }
}
