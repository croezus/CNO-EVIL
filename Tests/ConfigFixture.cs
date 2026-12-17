using System;
using System.IO;
using BepInEx.Configuration;
using CnoEvil.Config;

namespace CnoEvil.Tests
{
    /// <summary>
    /// Binds the mod config once with its default values (a temporary file), as CnoEvilPlugin.Awake does in game.
    /// </summary>
    internal static class ConfigFixture
    {
        private static readonly object s_lock = new object();
        private static bool s_bound;

        public static void Ensure()
        {
            lock (s_lock)
            {
                if (s_bound) return;
                string path = Path.Combine(Path.GetTempPath(), "cnoevil-tests-" + Guid.NewGuid().ToString("N") + ".cfg");
                CnoEvilConfig.Initialize(new ConfigFile(path, true));
                s_bound = true;
            }
        }
    }
}
