using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using CnoEvil.Config;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>
    /// Binds the mod config once with its default values (a temporary file), as CnoEvilPlugin.Awake does in game.
    /// A test that changes a value uses Override() and [Collection(ConfigFixture.Exclusive)]: the config is static, and
    /// this collection does not run in parallel with other tests.
    /// </summary>
    internal static class ConfigFixture
    {
        public const string Exclusive = "Config changes";

        private static readonly object s_lock = new object();
        private static ConfigFile s_file;

        public static void Ensure()
        {
            lock (s_lock)
            {
                if (s_file != null) return;
                string path = Path.Combine(Path.GetTempPath(), "cnoevil-tests-" + Guid.NewGuid().ToString("N") + ".cfg");
                ConfigFile file = new ConfigFile(path, true);
                CnoEvilConfig.Initialize(file);
                file.SaveOnConfigSet = false;
                s_file = file;
            }
        }

        /// <summary>
        /// Start of a test that changes config values. Dispose gives each entry the value it had before.
        /// </summary>
        public static IDisposable Override()
        {
            Ensure();
            return new Snapshot(s_file);
        }

        private sealed class Snapshot : IDisposable
        {
            private readonly List<KeyValuePair<ConfigEntryBase, object>> _values = new List<KeyValuePair<ConfigEntryBase, object>>();

            public Snapshot(ConfigFile file)
            {
                foreach (ConfigDefinition key in file.Keys)
                {
                    ConfigEntryBase entry = file[key];
                    _values.Add(new KeyValuePair<ConfigEntryBase, object>(entry, entry.BoxedValue));
                }
            }

            public void Dispose()
            {
                foreach (KeyValuePair<ConfigEntryBase, object> pair in _values)
                {
                    if (!Equals(pair.Key.BoxedValue, pair.Value)) pair.Key.BoxedValue = pair.Value;
                }
            }
        }
    }

    [CollectionDefinition(ConfigFixture.Exclusive, DisableParallelization = true)]
    public class ConfigChangesCollection
    {
    }
}
