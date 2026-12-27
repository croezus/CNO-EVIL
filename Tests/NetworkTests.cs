using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using CnoEvil.Components;
using CnoEvil.Config;
using CnoEvil.Core;
using Mirage.Serialization;
using Mono.Cecil;
using Mono.Cecil.Cil;
using UnityEngine;
using Xunit;

namespace CnoEvil.Tests
{
    /// <summary>
    /// Handshake, wire formats, packet sizes and lifecycle of the network layer (audit phase 8).
    /// </summary>
    public class NetworkTests
    {
        public NetworkTests()
        {
            ConfigFixture.Ensure();
        }

        private static NetworkReader ReaderOf(NetworkWriter w)
        {
            var r = new NetworkReader();
            r.Reset(w.ToArraySegment());
            return r;
        }

        private static T RoundTrip<T>(Action<NetworkWriter> write, Func<NetworkReader, T> read)
        {
            var w = new NetworkWriter(1300);
            write(w);
            // A marker after the value: the reader must stop exactly at the end of the value
            w.WriteByte(0xA5);
            NetworkReader r = ReaderOf(w);
            T value = read(r);
            Assert.Equal(0xA5, r.ReadByte());
            return value;
        }

        // ---------------------------------------------------------------- handshake

        /// <summary>
        /// A-074: a client with another settings list turns its mod off, so it must not become a peer.
        /// </summary>
        [Theory]
        [InlineData(13, 7u, HelloResult.Accept)]
        [InlineData(12, 7u, HelloResult.OtherProtocol)]
        [InlineData(13, 8u, HelloResult.OtherSettings)]
        public void Hello_IsAcceptedOnlyFromTheSameBuild(int protocol, uint hash, HelloResult expected)
        {
            Assert.Equal(expected, NetLogic.CheckHello((ushort)protocol, hash, 13, 7u));
        }

        [Fact]
        public void Hello_RoundTrip()
        {
            ushort protocol = 0;
            uint hash = RoundTrip(w => NetLogic.WriteHello(w, 13, 0xDEADBEEFu), r =>
            {
                uint h;
                NetLogic.ReadHello(r, 13, out protocol, out h);
                return h;
            });
            Assert.Equal(13, protocol);
            Assert.Equal(0xDEADBEEFu, hash);
        }

        /// <summary>
        /// The Hello of protocol 12 has no key hash: the host must still read it to log the protocol.
        /// </summary>
        [Fact]
        public void Hello_OfAnOlderProtocol_IsReadWithoutTheHash()
        {
            var w = new NetworkWriter(16);
            w.WriteUInt16(12);
            ushort protocol;
            uint hash;
            NetLogic.ReadHello(ReaderOf(w), 13, out protocol, out hash);
            Assert.Equal(12, protocol);
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void HostState_RoundTrip(bool active, bool stations)
        {
            bool gotStations = false;
            bool gotActive = RoundTrip(w => NetLogic.WriteHostState(w, active, stations), r =>
            {
                bool a;
                NetLogic.ReadHostState(r, out a, out gotStations);
                return a;
            });
            Assert.Equal(active, gotActive);
            Assert.Equal(stations, gotStations);
        }

        /// <summary>
        /// A-075: host and client A with the mod, player B without it. A must not send the index of a chaff station.
        /// </summary>
        [Theory]
        [InlineData(NetRole.Authority, false, false, true)]
        [InlineData(NetRole.Authority, true, true, false)]
        [InlineData(NetRole.Mirror, false, true, true)]
        [InlineData(NetRole.Mirror, false, false, false)]
        [InlineData(NetRole.Pending, false, true, false)]
        [InlineData(NetRole.Inert, false, true, false)]
        public void ModStations_NeedTheModOnEveryComputer(NetRole role, bool unmodded, bool hostFlag, bool expected)
        {
            Assert.Equal(expected, NetLogic.StationsUsable(role, unmodded, hostFlag));
        }

        // ---------------------------------------------------------------- values

        [Theory]
        [InlineData(100.0f, 90.0f, 90.0f)]
        [InlineData(100.0f, 100.0f, 100.0f)]
        [InlineData(100.0f, 0.0f, 0.0f)]           // no timestamp
        [InlineData(1000.0f, 1.0f, 344.66f)]       // older than the range: the oldest age
        public void Age_RoundTrip(float now, float time, float expected)
        {
            Assert.Equal(expected, RoundTrip(w => CnoEvilNet.WriteAge(w, now, time), r => CnoEvilNet.ReadAge(r, now)), 1);
        }

        /// <summary>
        /// A client that joined late has a younger level clock: the time is negative, but it is still a time.
        /// </summary>
        [Theory]
        [InlineData(5.0f, 590.0f, -5.0f)]
        [InlineData(10.0f, 590.0f, -0.0001f)]      // exactly 0 means "no timestamp"
        public void Age_OnALateClient_IsNotTheNoTimeValue(float clientNow, float time, float expected)
        {
            float t = RoundTrip(w => CnoEvilNet.WriteAge(w, 600.0f, time), r => CnoEvilNet.ReadAge(r, clientNow));
            Assert.Equal(expected, t, 2);
            Assert.True(t != 0.0f);
        }

        [Theory]
        [InlineData(100.0f, 103.0f, 53.0f)]
        [InlineData(100.0f, 99.0f, 0.0f)]
        public void Remaining_RoundTrip(float hostNow, float until, float expected)
        {
            Assert.Equal(expected, RoundTrip(w => CnoEvilNet.WriteRemaining(w, hostNow, until), r => CnoEvilNet.ReadRemaining(r, 50.0f)), 1);
        }

        [Theory]
        [InlineData(-5.0f, 0.0f, 0.0f)]
        [InlineData(32767.0f, 32767.0f, 0.0f)]
        [InlineData(32768.0f, 32768.0f, 0.0f)]
        [InlineData(150000.0f, 150000.0f, 16.0f)]
        [InlineData(1e7f, 557040.0f, 16.0f)]
        public void Meters_RoundTrip(float meters, float expected, float tolerance)
        {
            float got = RoundTrip(w => CnoEvilNet.WriteMeters(w, meters), CnoEvilNet.ReadMeters);
            Assert.InRange(got, expected - tolerance, expected + tolerance);
        }

        [Fact]
        public void VelocityAndPosition_RoundTrip()
        {
            Assert.Equal(new Vector3(-350.0f, 12.0f, 32767.0f),
                RoundTrip(w => CnoEvilNet.WriteVelocity(w, new Vector3(-350.2f, 12.4f, 1e6f)), CnoEvilNet.ReadVelocity));
            var p = new GlobalPosition { x = -81234.5f, y = 9000.25f, z = 0.125f };
            GlobalPosition got = RoundTrip(w => CnoEvilNet.WriteGlobal(w, p), CnoEvilNet.ReadGlobal);
            Assert.Equal(p.x, got.x);
            Assert.Equal(p.y, got.y);
            Assert.Equal(p.z, got.z);
        }

        // ---------------------------------------------------------------- RWR feed

        [Theory]
        [InlineData(RwrThreatState.Search, 0.0f, false, false, 0.0f)]
        [InlineData(RwrThreatState.Track, 0.5f, false, false, 0.2f)]
        [InlineData(RwrThreatState.MissileGuidance, 1.0f, true, false, 0.4f)]
        [InlineData(RwrThreatState.MissileGuidance, 1.0f, false, true, 0.02f)]
        [InlineData(RwrThreatState.MissileGuidance, 1.0f, true, true, 5.1f)]
        public void FeedPing_RoundTrip(RwrThreatState state, float signal, bool seeker, bool fresh, float age)
        {
            foreach (Vector3 d in new[] { new Vector3(0, 0, 1), new Vector3(-1, 0.3f, -0.01f), new Vector3(0.1f, -1, 0), new Vector3(-0.001f, 0, 1) })
            {
                var p = new FeedPing { State = state, Signal01 = signal, IsSeeker = seeker, GuidanceFresh = fresh, Direction = d, Age = age };
                FeedPing got = RoundTrip(w => NetLogic.WritePing(w, p), NetLogic.ReadPing);
                Assert.Equal(state, got.State);
                Assert.Equal(seeker, got.IsSeeker);
                Assert.Equal(fresh, got.GuidanceFresh);
                Assert.InRange(got.Signal01, signal - 0.003f, signal + 0.003f);
                Assert.InRange(got.Age, age - 0.011f, age + 0.011f);
                Assert.True(Vector3.Dot(d.normalized, got.Direction) > 0.9999f, d + " -> " + got.Direction);
            }
        }

        /// <summary>
        /// A-059: one guidance ping at 10 s, then a search radar once per second. The host holds the state to 13 s; the
        /// client must not count the held state as new guidance pings.
        /// </summary>
        [Fact]
        public void HeldGuidance_DoesNotMoveTheGuidanceTimeOfTheClient()
        {
            var host = new RwrThreatEntry();
            var client = new RwrThreatEntry();
            RwrStateLogic.RegisterPing(host, RwrThreatState.MissileGuidance, 10.0f);
            for (float t = 10.0f; t < 12.9f; t += 1.0f)
            {
                if (t > 10.0f) RwrStateLogic.RegisterPing(host, RwrThreatState.Search, t);
                RwrStateLogic.RegisterHostPing(client, host.State, RwrStateLogic.IsGuidanceFresh(host, t + 0.1f - 0.4f), host.LastPingTime);
                Assert.Equal(RwrThreatState.MissileGuidance, client.State);
            }
            Assert.Equal(10.0f, client.LastGuidanceTime);
            Assert.Equal(12.0f, client.LastPingTime);
        }

        // ---------------------------------------------------------------- settings

        /// <summary>
        /// A-012: every key of the list is a host entry. A key with a typing error would stay a client setting.
        /// </summary>
        [Fact]
        public void HostDisplayKeys_AreHostEntries()
        {
            var keys = (string[])typeof(CnoEvilConfig).GetField("HostDisplayKeys", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            var entries = new HashSet<string>(CnoEvilConfig.HostEntries.Select(e => e.Definition.Key));
            List<string> missing = keys.Where(k => !entries.Contains(k)).ToList();
            Assert.Empty(missing);
            Assert.Equal(keys.Length, keys.Distinct().Count());
        }

        [Theory]
        [InlineData("HMDThermalGroundTargets")]
        [InlineData("HMDThermalGroundHeat")]
        [InlineData("HMDThermalShipHeat")]
        public void IrstTargetSettings_AreDecidedByTheHost(string key)
        {
            Assert.Contains(CnoEvilConfig.HostEntries, e => e.Definition.Key == key);
        }

        [Fact]
        public void HostEntries_HaveAWireFormat_AndAChunkFits()
        {
            MethodInfo write = typeof(ConfigSync).GetMethod("WriteValue", BindingFlags.NonPublic | BindingFlags.Static);
            var sizes = new List<int>();
            foreach (ConfigEntryBase entry in CnoEvilConfig.HostEntries)
            {
                var w = new NetworkWriter(64);
                write.Invoke(null, new object[] { w, entry });
                // An int or enum can grow to a type byte and 5 bytes
                bool packed = entry.SettingType == typeof(int) || entry.SettingType.IsEnum;
                sizes.Add(packed ? 6 : w.ByteLength);
            }
            int chunk = Const(typeof(ConfigSync), "ChunkSize");
            int worst = sizes.OrderByDescending(x => x).Take(chunk).Sum();
            Assert.InRange(1 + 6 + worst, 1, CnoEvilNet.MaxPacketBytes);
        }

        // ---------------------------------------------------------------- worst-case sizes

        private const int UnitBytes = 5; // packed uint, largest id

        private static int Const(Type type, string name)
        {
            return Convert.ToInt32(type.GetField(name, BindingFlags.NonPublic | BindingFlags.Static).GetRawConstantValue());
        }

        private static int SizeOf(Action<NetworkWriter> write)
        {
            var w = new NetworkWriter(1300);
            write(w);
            return w.ByteLength;
        }

        [Fact]
        public void LargestUnitId_NeedsFiveBytes()
        {
            Assert.Equal(UnitBytes, SizeOf(w => w.WritePackedUInt32(uint.MaxValue)));
        }

        [Fact]
        public void WorstCasePackets_FitTheLimit()
        {
            int ping = UnitBytes + SizeOf(w => NetLogic.WritePing(w, new FeedPing { Direction = Vector3.forward }));
            int global = SizeOf(w => CnoEvilNet.WriteGlobal(w, default(GlobalPosition)));
            int velocity = SizeOf(w => CnoEvilNet.WriteVelocity(w, Vector3.zero));
            int meters = SizeOf(w => CnoEvilNet.WriteMeters(w, 1.0f));
            Type feed = typeof(RwrFeedSync);

            var sizes = new Dictionary<string, int>
            {
                { "Feed", 1 + UnitBytes + 3 + (Const(feed, "MaxThreats") + Const(feed, "MaxBelowThreshold")) * ping +
                          Const(feed, "MaxDatalinkThreats") * (2 * UnitBytes + global + velocity + 2) },
                { "RadarEmission", 2 + Const(typeof(RadarEmissionSync), "MaxUnits") * UnitBytes },
                { "Forget", 2 + Const(typeof(VanillaKnowledgeExpiry), "MaxIdsPerPacket") * UnitBytes },
                { "MissileState", 2 + Const(typeof(MissileSync), "MaxMissiles") * (UnitBytes + 1 + global + 4) },
                { "JamBeams", 2 + Const(typeof(JamBeamSync), "MaxBeams") * (2 * UnitBytes + 2 + meters) }
            };
            List<string> tooLarge = sizes.Where(s => s.Value > CnoEvilNet.MaxPacketBytes).Select(s => s.Key + " " + s.Value).ToList();
            Assert.Empty(tooLarge);
            // The counts are one byte
            Assert.True(Const(typeof(RadarEmissionSync), "MaxUnits") <= byte.MaxValue);
            Assert.True(Const(typeof(MissileSync), "MaxMissiles") <= byte.MaxValue);

            // TrackBatch splits when less than the reserve is left: one record (plus the end tag) must fit the reserve
            int record = 1 + UnitBytes + 2 + 9 * 2 + 3 * meters + 2 * global + 2 * velocity;
            Assert.InRange(record + 1, 1, Const(typeof(TrackSync), "RecordReserveBytes"));
        }

        // ---------------------------------------------------------------- scene code (IL)

        private static MethodDefinition Method(ModuleDefinition module, string type, string method)
        {
            return module.Types.Single(x => x.Name == type).Methods.Single(x => x.Name == method);
        }

        private static ModuleDefinition Mod()
        {
            return ModuleDefinition.ReadModule(typeof(RadarPhysics).Assembly.Location);
        }

        private static IEnumerable<MethodReference> Calls(MethodDefinition m)
        {
            return m.Body.Instructions.Select(i => i.Operand as MethodReference).Where(r => r != null);
        }

        /// <summary>
        /// The Write or Read calls of a method in IL order, without the prefix. Calls of private helpers of the mod
        /// (a method with the NetworkWriter or NetworkReader) are opened, except the pairs tested above.
        /// </summary>
        private static List<string> Fields(MethodDefinition m, string prefix)
        {
            var list = new List<string>();
            foreach (MethodReference c in Calls(m))
            {
                if (!c.Name.StartsWith(prefix, StringComparison.Ordinal) || c.Name == "WriteLine" || c.Name == prefix) continue;
                bool wire = c.Parameters.Any(p => p.ParameterType.Name == "NetworkWriter" || p.ParameterType.Name == "NetworkReader") ||
                            c.DeclaringType.Name == "NetworkWriter" || c.DeclaringType.Name == "NetworkReader";
                if (!wire) continue;
                string name = c.Name.Substring(prefix.Length);
                // ReadUnit is a packed id, some senders write the id directly
                list.Add(name == "PackedUInt32" ? "Unit" : name);
            }
            return list;
        }

        [Theory]
        [InlineData("RwrFeedSync", "SendPeer", "RwrFeedSync", "OnFeed")]
        [InlineData("RwrFeedSync", "WritePings", "RwrFeedSync", "ReadPings")]
        [InlineData("MissileSync", "SendPeer", "MissileSync", "OnMissileState")]
        [InlineData("MissileSync", "WriteHorizontal", "MissileSync", "ReadHorizontal")]
        [InlineData("JamBeamSync", "SendPeer", "JamBeamSync", "OnJamBeams")]
        [InlineData("RadarEmissionSync", "SendPeer", "RadarEmissionSync", "OnRadarEmission")]
        [InlineData("CountermeasureSync", "SendCounts", "CountermeasureSync", "OnCounts")]
        [InlineData("CountermeasureSync", "SubmitChoice", "CountermeasureSync", "OnServerChoice")]
        [InlineData("CountermeasureSync", "WriteCounts", "CountermeasureSync", "ReadCounts")]
        [InlineData("IrstSync", "Submit", "IrstSync", "OnServerBearing")]
        [InlineData("DetectionStatusNet", "UpdateServer", "DetectionStatusNet", "OnDetection")]
        [InlineData("CnoEvilNet", "SendWelcome", null, null)]
        public void ReadOrder_IsTheWriteOrder(string writerType, string writer, string readerType, string reader)
        {
            using (ModuleDefinition module = Mod())
            {
                List<string> written = Fields(Method(module, writerType, writer), "Write");
                Assert.NotEmpty(written);
                if (reader == null)
                {
                    // Welcome: the client reads it first in OnClientPacket, after the kind byte
                    List<string> packet = Fields(Method(module, "CnoEvilNet", "OnClientPacket"), "Read");
                    Assert.Equal(written, packet.Skip(1).Take(written.Count));
                    return;
                }
                Assert.Equal(written, Fields(Method(module, readerType, reader), "Read"));
            }
        }

        /// <summary>
        /// TrackBatch: the tag selects the record, so only the upsert record is compared (after its tag byte).
        /// </summary>
        [Fact]
        public void TrackRecord_ReadOrder_IsTheWriteOrder()
        {
            using (ModuleDefinition module = Mod())
            {
                List<string> written = Fields(Method(module, "TrackSync", "WriteRecord"), "Write");
                List<string> read = Fields(Method(module, "TrackSync", "OnTrackBatch"), "Read");
                Assert.Equal(new[] { "Byte", "Unit" }, read.Take(2));   // tag, removed unit
                Assert.Equal(written.Skip(1), read.Skip(2));
            }
        }

        [Theory]
        // A-074
        [InlineData("CnoEvilNet", "OnHello", "CheckHello")]
        [InlineData("CnoEvilNet", "UpdateClient", "WriteHello")]
        // A-075
        [InlineData("ChaffDispenserSetup", "get_Usable", "get_ModStationsUsable")]
        [InlineData("DecoyDispenserSetup", "get_Usable", "get_ModStationsUsable")]
        [InlineData("CnoEvilNet", "UpdateServer", "WriteHostState")]
        // A-076
        [InlineData("RadarEmcon", "RebuildSilencedList", "radar")]
        // A-077
        [InlineData("CnoEvilNet", "ResetClient", "s_inertLogged")]
        public void SceneCode_UsesTheRule(string type, string method, string rule)
        {
            using (ModuleDefinition module = Mod())
            {
                Assert.Contains(rule, Method(module, type, method).Body.Instructions.Select(i => i.Operand as MemberReference).Where(r => r != null).Select(r => r.Name));
            }
        }

        /// <summary>
        /// A-076: the client switches off only the main radar of a unit, not all radars of a ship.
        /// </summary>
        [Fact]
        public void ClientEmission_DoesNotTouchTheOtherShipRadars()
        {
            using (ModuleDefinition module = Mod())
            {
                TypeDefinition type = module.Types.Single(x => x.Name == "RadarEmissionSync");
                Assert.DoesNotContain("GetShipRadars", type.Methods.Where(m => m.HasBody).SelectMany(Calls).Select(c => c.Name));
            }
        }

        // ---------------------------------------------------------------- lifecycle (IL)

        private static IEnumerable<TypeDefinition> AllTypes(IEnumerable<TypeDefinition> types)
        {
            return types.SelectMany(t => new[] { t }.Concat(AllTypes(t.NestedTypes)));
        }

        /// <summary>
        /// Every static ClearAll is reached from ResetAll, directly or through another ClearAll.
        /// </summary>
        [Fact]
        public void ResetAll_ReachesEveryClearAll()
        {
            using (ModuleDefinition module = Mod())
            {
                var reached = new HashSet<string>();
                var open = new Queue<MethodDefinition>();
                open.Enqueue(Method(module, "CnoEvilPlugin", "ResetAll"));
                while (open.Count > 0)
                {
                    foreach (MethodReference c in Calls(open.Dequeue()))
                    {
                        if (c.DeclaringType.Scope != module) continue;
                        MethodDefinition d = c.Resolve();
                        if (d != null && d.HasBody && reached.Add(d.FullName)) open.Enqueue(d);
                    }
                }
                List<string> missed = AllTypes(module.Types).SelectMany(t => t.Methods)
                    .Where(m => m.IsStatic && m.HasBody && m.Parameters.Count == 0 && m.Name.StartsWith("ClearAll", StringComparison.Ordinal))
                    .Select(m => m.FullName).Where(n => !reached.Contains(n)).ToList();
                Assert.Empty(missed);
            }
        }

        /// <summary>
        /// Every class with a NetChannel shuts all its channels down, and OnDestroy calls it. Every kind that the client
        /// receives has a channel.
        /// </summary>
        [Fact]
        public void EveryNetChannel_IsShutDown()
        {
            using (ModuleDefinition module = Mod())
            {
                List<string> onDestroy = Calls(Method(module, "CnoEvilPlugin", "OnDestroy")).Where(c => c.Name == "Shutdown").Select(c => c.DeclaringType.Name).ToList();
                Assert.Contains("CnoEvilNet", onDestroy);
                int channels = 0;
                foreach (TypeDefinition t in module.Types)
                {
                    List<string> fields = t.Fields.Where(f => f.FieldType.Name == "NetChannel").Select(f => f.Name).ToList();
                    if (fields.Count == 0) continue;
                    channels += fields.Count;
                    Assert.Contains(t.Name, onDestroy);
                    MethodDefinition shutdown = t.Methods.Single(m => m.Name == "Shutdown");
                    Assert.Equal(fields.Count, Calls(shutdown).Count(c => c.Name == "Shutdown" && c.DeclaringType.Name == "NetChannel"));
                }
                // All kinds except Hello, Welcome, HostState, Resync, IrstBearing and CmChoice (read by CnoEvilNet)
                Assert.Equal((int)NetKind.Count - 1 - 6, channels);
            }
        }
    }
}
