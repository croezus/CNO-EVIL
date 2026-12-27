using System.Collections.Generic;
using UnityEngine;

namespace CnoEvil.Tests
{
    /// <summary>
    /// Physical screens (UV islands of the cockpit meshes) that show a PortalMFD slot, measured from the game 0.35 and the
    /// installed aircraft mods with Tools/inspect_modded_aircraft.py. Pixels of a 1024 x 512 texture, origin bottom left.
    /// Stretch and rotation as the pilot sees the panel. A new entry in TacScreenPortalMFD.s_layouts needs a row here.
    /// </summary>
    internal static class CockpitScreens
    {
        public struct Screen
        {
            public string Prefab;
            public Rect Px;
            public float Stretch;
            public float Rotation;

            public Screen(string prefab, float x, float y, float width, float height, float stretch, float rotation)
            {
                Prefab = prefab;
                Px = new Rect(x, y, width, height);
                Stretch = stretch;
                Rotation = rotation;
            }
        }

        public static readonly List<Screen> All = new List<Screen>
        {
            new Screen("tacScreen_CAS1", 0.5f, 149f, 1022.6f, 361.4f, 1.005f, 0f),
            new Screen("tacScreen_trainer", 0f, 148.8f, 1023.4f, 363.2f, 1f, 0f),
            new Screen("tacScreen_VTOLTrainer", 1f, 147f, 1022.5f, 364.6f, 1.001f, 0f),
            new Screen("tacScreen_CargoJet1", 0f, 146.1f, 512f, 365.9f, 1f, 0f),
            new Screen("tacScreen_fighter1", 0f, 151f, 1024f, 361f, 0.957f, 0f),
            new Screen("tacScreen_smallFighter1", 2.6f, 150f, 1020.4f, 361.9f, 1f, 0f),
            new Screen("tacScreen_UFO", 0f, 0f, 1024f, 512f, 0.5f, 0f),
            new Screen("tacScreen_EW1", 0.3f, 130.1f, 572.7f, 381.8f, 1.062f, 0f),
            new Screen("tacScreen_EW1", 568.8f, 130.1f, 454.3f, 381.8f, 1.04f, 0f),
            new Screen("tacScreen_Multirole1", 0f, 127.9f, 768f, 384f, 1.058f, 0f),
            new Screen("tacScreen_AttackHelo1", 0.2f, 129.1f, 768f, 382.9f, 1.031f, 0f),
            new Screen("tacScreen_UtilityHelo1", 0f, 127.4f, 538f, 384.6f, 0.999f, 0f),
            new Screen("tacScreen_SFB", 0f, 143.5f, 588.1f, 368.5f, 0.998f, 0f),
            new Screen("tacScreen_fastBomber1", 2.8f, 146.1f, 582.9f, 342.4f, 1.001f, 0f),
            new Screen("tacScreen_cricket", 1.1f, 0.1f, 808.5f, 511.9f, 1.026f, 0f),
            new Screen("tacScreen_QuadVTOL1", 1f, 141.7f, 511.4f, 367.5f, 1.092f, 0f),
            new Screen("tacScreen_QuadVTOL1", 512.1f, 227.8f, 388.6f, 282.9f, 1.102f, 0f),
            new Screen("Aryx_PropAttacker1_TacScreen", 6.3f, 199f, 741.3f, 310.3f, 1f, 0f),
            new Screen("Aryx_F16M_TacScreen", 1.5f, 0.8f, 312.4f, 291f, 1f, 0f),
            new Screen("Aryx_F16M_TacScreen", 317.1f, 0.8f, 312.4f, 291f, 1f, 0f),
            new Screen("Aryx_F16M_TacScreen", 632.5f, 150.4f, 390f, 359.3f, 1f, 0f),
            new Screen("Aryx_KingRaptor_TacScreen", 3.2f, 0.8f, 253.8f, 253.8f, 1f, 0f),
            new Screen("Aryx_KingRaptor_TacScreen", 257.5f, 0.8f, 289.7f, 279.2f, 1f, 0f),
            new Screen("Aryx_KingRaptor_TacScreen", 549.1f, 1.7f, 253.8f, 253.8f, 1f, 0f),
            new Screen("Aryx_KingRaptor_TacScreen", 767.4f, 256.9f, 252.3f, 252.3f, 1f, 0f),
            new Screen("Aryx_LightFighter1_TacScreen", 540.5f, 0f, 399.5f, 282.2f, 1f, 0f),
            new Screen("Aryx_LightFighter1_TacScreen", 1.2f, 1.2f, 536.8f, 373.3f, 1f, 0f),
            new Screen("Aryx_LightFighter1_TacScreen", 540.5f, 288.2f, 398.5f, 219.3f, 1f, 0f),
            new Screen("Aryx_Interceptor1_TacScreen", 352f, 2.9f, 345f, 505.6f, 1f, -90f),
            new Screen("Aryx_Interceptor1_TacScreen", 2.3f, 2.9f, 346.2f, 506.1f, 1f, -90f),
            new Screen("Aryx_MC260_Chimera_TacScreen", 326.8f, 256.2f, 321.2f, 254.2f, 1f, 0f),
            new Screen("Aryx_MC260_Chimera_TacScreen", 3.6f, 256.2f, 321.4f, 254f, 1f, 0f),
            new Screen("Aryx_LightHeli1_TacScreen", 43.1f, 36.2f, 939.8f, 267.3f, 1f, 0f),
            new Screen("kestrel_tacScreen", 0f, 151f, 1024f, 361f, 0.957f, 0f),
            new Screen("tacScreen_P_Trisurface1", 591.1f, 260.1f, 427.5f, 247.9f, 1f, 0f),
            new Screen("tacScreen_P_Trisurface1", 6.2f, 152.3f, 578.3f, 354.9f, 1f, 0f),
            new Screen("1509_tacScreen_PalaFighter1_Tacscreen", 0f, 128.6f, 766.7f, 383.4f, 1f, 0f),
            new Screen("tacScreen_Su30", 8f, 8f, 640f, 257.5f, 1f, 0f),
            new Screen("tacScreen_MiG21K", 449.9f, 150.5f, 569.9f, 356.3f, 0.98f, 0f),
            new Screen("tacScreen_MiG21K", 94f, 157f, 351.4f, 352.3f, 1.086f, 0f),
            new Screen("Icarus_TacScreen", 0f, 150f, 590f, 362f, 1f, 0f),
            new Screen("Icarus_TacScreen", 592f, 150f, 432f, 362f, 1f, 0f),
            new Screen("AH31_Kukri_tacScreen", 0f, 129f, 768f, 383f, 1.001f, 0f),
            new Screen("PB22_tacScreen", 0f, 112f, 440f, 400f, 1.002f, 0f),
            new Screen("PB22_tacScreen", 440f, 0f, 310f, 282f, 1.002f, 0f),
            new Screen("M2K_tacScreen", 796.5f, 1.7f, 185.3f, 144.7f, 1f, 0f),
            new Screen("M2K_tacScreen", 92.2f, 154.1f, 357.7f, 357.6f, 1f, 0f),
            new Screen("M2K_tacScreen", 590.8f, 151f, 433.1f, 361f, 1f, 0f),
            new Screen("NX_TacScreen", 0f, 134f, 768f, 378f, 1f, 0f),
            new Screen("Centurion_TacScreen", 2.8f, 146.1f, 582.9f, 342.4f, 1.024f, 0f),
            new Screen("tacScreen_Multirole1", 0f, 128f, 768f, 384f, 1.047f, 0f), // MiG-29 Fu
            new Screen("tacScreen_Multirole1", 0f, 128f, 768f, 384f, 1.05f, 0f), // MiG-29SMT
        };
    }
}
