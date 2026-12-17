using UnityEngine;
using UnityEngine.Rendering;

namespace CnoEvil.Core
{
    /// <summary>
    /// True on a dedicated server without graphics (batch mode or the null graphics device). The value does not change
    /// during the process, so it is read once and has no ClearAll. Code that only draws (debug overlays, textures,
    /// shaders, IMGUI) is not made when this is true. Gameplay objects (chaff and decoy templates, sensor components)
    /// are always made: the server needs them for the physics.
    /// </summary>
    public static class Headless
    {
        private static int s_state; // 0 = not read, 1 = headless, 2 = graphics

        public static bool IsHeadless
        {
            get
            {
                if (s_state == 0)
                {
                    bool headless = Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
                    s_state = headless ? 1 : 2;
                }
                return s_state == 1;
            }
        }
    }
}
